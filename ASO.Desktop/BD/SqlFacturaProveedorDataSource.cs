using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

/// <summary>La factura de proveedor se guarda entera con sus líneas.</summary>
public class SqlFacturaProveedorDataSource : SqlAgregadoDataSource<FacturaProveedor, int>, IFacturaProveedorDataSource
{
    protected override IQueryable<FacturaProveedor> Incluir(IQueryable<FacturaProveedor> consulta)
        => consulta.Include(f => f.Lineas);

    protected override Expression<Func<FacturaProveedor, bool>> PorId(int id) => f => f.Id == id;

    protected override IEnumerable<object> HijosDe(FacturaProveedor raiz) => raiz.Lineas;

    protected override void CopiarHijos(FacturaProveedor destino, FacturaProveedor origen)
        => destino.Lineas = origen.Lineas;

    public override FacturaProveedor Add(FacturaProveedor item)
    {
        if (item.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("El importe de la factura debe estar en USD.");
        return base.Add(item);
    }

    public override void Update(FacturaProveedor item) => ActualizarEnTransaccion(item, db =>
        db.FacturasProveedor.Where(f => f.Id == item.Id &&
            (f.Estado == EstadoFacturaProveedor.Pendiente || f.Estado == EstadoFacturaProveedor.Borrador) &&
            f.MonedaImporte == item.MonedaImporte &&
            (f.MonedaImporte == Moneda.USD || f.Monto == item.Monto))
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, f => f.Estado)));

    public override void Delete(int id) => EliminarEnTransaccion(id, db =>
    {
        var filas = db.FacturasProveedor.Where(f => f.Id == id && f.Estado == EstadoFacturaProveedor.Pendiente &&
                f.OrdenCompraId == null && f.MantenimientoRegistroId == null && f.RecargaCombustibleId == null)
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, f => f.Estado));
        if (filas == 1 && (db.MantenimientoRegistros.Any(m => m.FacturaProveedorId == id) ||
                          db.RecargasCombustible.Any(r => r.FacturaProveedorId == id)))
            return 0;
        return filas;
    });

    public IEnumerable<FacturaProveedor> GetByProveedor(int proveedorId)
        => Consultar(q => q.Where(e => e.ProveedorId == proveedorId));
}
