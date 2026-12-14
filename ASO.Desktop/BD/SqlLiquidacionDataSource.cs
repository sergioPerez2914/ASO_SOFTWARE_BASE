using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

/// <summary>La liquidacion se guarda entera con sus lineas de concepto.</summary>
public class SqlLiquidacionDataSource : SqlAgregadoDataSource<Liquidacion, int>, ILiquidacionDataSource
{
    protected override IQueryable<Liquidacion> Incluir(IQueryable<Liquidacion> consulta)
        => consulta.Include(l => l.Lineas);

    protected override Expression<Func<Liquidacion, bool>> PorId(int id) => l => l.Id == id;

    protected override IEnumerable<object> HijosDe(Liquidacion raiz) => raiz.Lineas;

    public override Liquidacion Add(Liquidacion item)
    {
        if (item.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("La liquidación debe estar en USD.");
        return base.Add(item);
    }

    public Liquidacion AgregarParaEmpleado(Liquidacion liquidacion, Empleado empleado)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();

        // Todas las generaciones del mismo empleado pasan por el mismo bloqueo.
        var filas = db.Empleados.Where(e => e.Id == empleado.Id && e.Activo &&
                e.TipoNomina == empleado.TipoNomina && e.Frecuencia == empleado.Frecuencia &&
                e.SueldoMensualUsd == empleado.SueldoMensualUsd && e.TarifaToneladaUsd == empleado.TarifaToneladaUsd)
            .ExecuteUpdate(u => u.SetProperty(e => e.Activo, e => e.Activo));
        if (filas != 1)
            throw new InvalidOperationException("La ficha del empleado cambió. Vuelve a abrir la generación.");

        var vigentes = Incluir(db.Liquidaciones.AsNoTracking().Where(l => l.SujetoTipo == SujetoLiquidacion.Empleado &&
            l.SujetoCodigo == liquidacion.SujetoCodigo && l.Estado != EstadoLiquidacion.Anulada)).ToList();

        if (vigentes.Any(l => (liquidacion.TipoNominaEmpleado == TipoNomina.Regular ||
                l.TipoNominaEmpleado is null or TipoNomina.Regular) &&
                l.PeriodoDesde.Date <= liquidacion.PeriodoHasta.Date &&
                l.PeriodoHasta.Date >= liquidacion.PeriodoDesde.Date))
            throw new InvalidOperationException("Ya hay una liquidación vigente que se cruza con este período.");

        var remesas = vigentes.SelectMany(l => l.RemesaIdsIncluidas).ToHashSet();
        if (remesas.Overlaps(liquidacion.RemesaIdsIncluidas))
            throw new InvalidOperationException("Otra liquidación ya incluyó una de estas remesas. Vuelve a generar.");

        var extras = vigentes.SelectMany(l => l.Lineas).Where(l => l.MantenimientoId.HasValue)
            .Select(l => l.MantenimientoId!.Value).ToHashSet();
        if (extras.Overlaps(liquidacion.Lineas.Where(l => l.MantenimientoId.HasValue).Select(l => l.MantenimientoId!.Value)))
            throw new InvalidOperationException("Otra liquidación ya incluyó un extra de mantenimiento. Vuelve a generar.");

        db.Liquidaciones.Add(liquidacion);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return liquidacion;
    }

    public override void Update(Liquidacion item) => ActualizarEnTransaccion(item, db =>
        db.Liquidaciones.Where(l => l.Id == item.Id && l.MonedaImporte == item.MonedaImporte &&
            (l.Estado == EstadoLiquidacion.Borrador ||
                (l.Estado == EstadoLiquidacion.Cerrada && item.Estado == EstadoLiquidacion.Anulada)))
            .ExecuteUpdate(c => c.SetProperty(l => l.Estado, l => l.Estado)));

    public override void Delete(int id) => EliminarEnTransaccion(id, db =>
        db.Liquidaciones.Where(l => l.Id == id && l.Estado == EstadoLiquidacion.Borrador)
            .ExecuteUpdate(c => c.SetProperty(l => l.Estado, l => l.Estado)));

    /// <summary>
    /// Ademas de las lineas hay que copiar RemesaIdsIncluidas: SetValues no la trae porque
    /// no es una columna escalar cualquiera, y sin ella la liquidacion perderia su trazabilidad.
    /// </summary>
    protected override void CopiarHijos(Liquidacion destino, Liquidacion origen)
    {
        destino.Lineas = origen.Lineas;
        destino.RemesaIdsIncluidas = origen.RemesaIdsIncluidas;
    }
}
