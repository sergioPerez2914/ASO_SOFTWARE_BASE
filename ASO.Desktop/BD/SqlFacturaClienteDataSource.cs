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

    public void Emitir(FacturaCliente factura, IReadOnlyList<FacturaClienteLinea> transportes)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var filas = db.FacturasCliente.Where(f => f.Id == factura.Id && f.Estado == EstadoFacturaCliente.Borrador)
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, factura.Estado)
                .SetProperty(f => f.FechaEmision, factura.FechaEmision)
                .SetProperty(f => f.FechaVencimiento, factura.FechaVencimiento));
        if (filas == 0)
            throw new InvalidOperationException("La factura ya no está en borrador.");

        foreach (var linea in transportes.OrderBy(l => l.RemesaId))
        {
            filas = db.Remesas.Where(r => r.Id == linea.RemesaId && r.Estado == EstadoRemesa.Recibida
                && r.FacturaClienteId == null && r.OdometroLlegadaKm - r.OdometroInicioKm == linea.CantidadFacturable)
                .ExecuteUpdate(c => c.SetProperty(r => r.FacturaClienteId, factura.Id));
            if (filas == 0)
                throw new InvalidOperationException(
                    $"La remesa N.º {linea.RemesaId} ya fue facturada o su recorrido cambió. Genere el borrador de nuevo.");
        }

        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }
}
