using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlOrganizacionDataSource : SqlCrudDataSource<Organizacion, int>, IOrganizacionDataSource
{
    public override Organizacion Add(Organizacion item)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        db.Organizaciones.Add(item);
        db.SaveChanges();
        db.StockCombustible.AddRange(SqlStockCombustibleDataSource.SaldosIniciales(item.Id));
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return item;
    }
}
