using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

/// <summary>La factura de venta se guarda entera con sus lineas.</summary>
public class SqlFacturaClienteDataSource : SqlAgregadoDataSource<FacturaCliente, int>, IFacturaClienteDataSource
{
    protected override IQueryable<FacturaCliente> Incluir(IQueryable<FacturaCliente> consulta)
        => consulta.Include(f => f.Lineas);

    protected override Expression<Func<FacturaCliente, bool>> PorId(int id) => f => f.Id == id;

    protected override IEnumerable<object> HijosDe(FacturaCliente raiz) => raiz.Lineas;

    protected override void CopiarHijos(FacturaCliente destino, FacturaCliente origen)
        => destino.Lineas = origen.Lineas;

    public FacturaCliente Emitir(FacturaCliente factura)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        var filas = db.FacturasCliente.Where(f => f.Id == factura.Id && f.Estado == EstadoFacturaCliente.Borrador)
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, factura.Estado)
                .SetProperty(f => f.FechaEmision, factura.FechaEmision)
                .SetProperty(f => f.FechaVencimiento, factura.FechaVencimiento));
        if (filas == 0)
            throw new InvalidOperationException("La factura ya no está en borrador.");

        var guardada = Incluir(db.FacturasCliente.AsNoTracking()).Single(f => f.Id == factura.Id);
        if (guardada.Lineas.Count == 0)
            throw new InvalidOperationException("La factura no tiene líneas que cobrar.");

        foreach (var grupo in guardada.Lineas.GroupBy(l => l.RemesaId).OrderBy(g => g.Key))
        {
            var consulta = db.Remesas.Where(r => r.Id == grupo.Key && r.Estado == EstadoRemesa.Recibida);
            // El vínculo toma el bloqueo de escritura. Si la validación falla, se deshacen todos los vínculos.
            filas = consulta.Where(r => r.FacturaClienteId == null)
                .ExecuteUpdate(c => c.SetProperty(r => r.FacturaClienteId, factura.Id));
            if (filas == 0)
                throw new InvalidOperationException(
                    $"La remesa N.º {grupo.Key} ya no está disponible. Genere el borrador de nuevo.");

            var remesa = consulta.AsNoTracking().Single();
            var servicios = remesa.ServiciosConfirmadosParaCobro ?? ResolverHistoricos(db, remesa);
            var esperadas = CobroRemesa.Cantidades(remesa, remesa.PesoNetoT ?? 0m, servicios);
            if (esperadas.Count != grupo.Count() || esperadas.Any(c =>
                grupo.Count(l => l.Servicio == c.Servicio && l.UnidadFacturable == c.Unidad &&
                    l.CantidadFacturable == c.Cantidad &&
                    string.Equals(l.NucleoCodigo, c.Codigo, StringComparison.OrdinalIgnoreCase)) != 1))
                throw new InvalidOperationException(
                    $"El borrador no coincide con los servicios propios o las cantidades de la remesa N.º {grupo.Key}. Genérelo de nuevo.");

            if (remesa.ServiciosConfirmadosParaCobro is null)
                consulta.ExecuteUpdate(c => c.SetProperty(r => r.ServiciosConfirmadosParaCobro, servicios));
        }

        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return guardada;
    }

    private static ServiciosPropios ResolverHistoricos(AsoDbContext db, Remesa remesa)
    {
        var propio = db.Organizaciones.Where(n => n.Id == remesa.OrganizacionId).Select(n => n.CodigoCam).Single();
        var colaboradores = db.NucleosColaboradores.Select(n => n.CodigoCam).ToList()
            .Select(c => c.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return CobroRemesa.Resolver(remesa, propio, colaboradores)
            ?? throw new InvalidOperationException(CobroRemesa.RequiereRevision);
    }
}
