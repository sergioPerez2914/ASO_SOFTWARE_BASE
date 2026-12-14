using System.Collections.Generic;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Recargas de stock de combustible. La implementa una fuente EF Core;
/// la interfaz mantiene la UI y los ViewModels ajenos a la persistencia.
/// </summary>
public interface IRecargaCombustibleDataSource : ICrudDataSource<RecargaCombustible, int>
{
    IEnumerable<RecargaCombustible> GetByStockCombustible(int stockCombustibleId);
    RecargaCombustible RegistrarConFactura(RecargaCombustible recarga, FacturaProveedor? factura, int? existenteId);
}
