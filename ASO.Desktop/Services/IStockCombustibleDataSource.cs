using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Existencias de combustible por depósito y presentación. La implementa una fuente EF Core;
/// la interfaz mantiene la UI y los ViewModels ajenos a la persistencia.
/// </summary>
public interface IStockCombustibleDataSource : ICrudDataSource<StockCombustible, int>
{
    IReadOnlyList<TrasladoCombustible> ObtenerTraslados();
    void RegistrarTraslado(TrasladoCombustible traslado);
    IReadOnlyList<AjusteCombustible> ObtenerAjustes();
    void RegistrarAjuste(AjusteCombustible ajuste);
    void AnularAjuste(Guid id, string motivo, int usuarioId, string usuarioNombre);
}
