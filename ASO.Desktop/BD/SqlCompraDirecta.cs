using ASO.Desktop.Models;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

internal static class SqlCompraDirecta
{
    public static int? VincularFactura(AsoDbContext db, FacturaProveedor? nueva, int? existenteId)
    {
        if (existenteId is { } id)
        {
            var filas = db.FacturasProveedor.Where(f => f.Id == id && f.Estado != EstadoFacturaProveedor.Anulada)
                .ExecuteUpdate(c => c.SetProperty(f => f.Estado, f => f.Estado));
            if (filas != 1)
                throw new InvalidOperationException("La cuenta existente ya no está disponible.");

            var existente = db.FacturasProveedor.AsNoTracking().SingleOrDefault(f => f.Id == id);
            if (existente is null || existente.Estado == EstadoFacturaProveedor.Anulada ||
                existente.MonedaImporte != Moneda.USD)
                throw new InvalidOperationException("La cuenta existente debe estar disponible y tener su importe confirmado en USD.");
            return existente.Id;
        }
        if (nueva is null)
            return null;
        if (nueva.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("El importe de la cuenta por pagar debe estar en USD.");

        var proveedor = db.Proveedores.AsNoTracking().SingleOrDefault(p => p.Id == nueva.ProveedorId && p.Activo)
            ?? throw new InvalidOperationException("Selecciona un proveedor activo.");
        nueva.ProveedorNombre = proveedor.Nombre;
        db.FacturasProveedor.Add(nueva);
        db.SaveChanges();
        return nueva.Id;
    }
}
