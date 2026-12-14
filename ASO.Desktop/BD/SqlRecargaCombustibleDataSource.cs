using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlRecargaCombustibleDataSource : SqlCrudDataSource<RecargaCombustible, int>, IRecargaCombustibleDataSource
{
    public IEnumerable<RecargaCombustible> GetByStockCombustible(int stockCombustibleId)
        => Consultar(q => q.Where(e => e.StockCombustibleId == stockCombustibleId));

    public RecargaCombustible RegistrarConFactura(RecargaCombustible recarga, FacturaProveedor? factura, int? existenteId)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        if (existenteId is { } facturaId && db.FacturasProveedor.Any(f => f.Id == facturaId && f.OrdenCompraId != null))
            throw new InvalidOperationException("Registra esa entrada de combustible desde la recepción de su orden de compra.");
        var stock = SqlStockCombustibleDataSource.Bloquear(db, recarga.StockCombustibleId);
        if (!stock.Activo || stock.Producto != ProductoCombustible.Gasoil || stock.Clase == ClaseStockCombustible.General ||
            !CombustibleService.LitrosValidos(recarga.Litros))
            throw new InvalidOperationException("El destino o la cantidad de combustible ya no es válido.");
        SqlStockCombustibleDataSource.AjustarExistencia(stock, recarga.Litros);
        recarga.StockCombustibleNombre = stock.NombreVisible;

        db.RecargasCombustible.Add(recarga);
        db.SaveChanges();
        if (factura is not null)
            factura.RecargaCombustibleId = recarga.Id;
        recarga.FacturaProveedorId = SqlCompraDirecta.VincularFactura(db, factura, existenteId);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return recarga;
    }
}
