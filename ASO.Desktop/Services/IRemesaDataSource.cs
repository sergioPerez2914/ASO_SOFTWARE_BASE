using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Fuente de datos de Remesas de caña. La UI y los ViewModels solo conocen esta interfaz,
/// así que no saben nada de EF Core ni del filtro por organización.
/// </summary>
public interface IRemesaDataSource : ICrudDataSource<Remesa, int>
{
    IEnumerable<Remesa> ObtenerPorVehiculo(int activoId);
    IEnumerable<Remesa> ObtenerPorMaquina(int activoId);
    IEnumerable<Remesa> ObtenerRecorridosPorRemolque(int remolqueId);
    IReadOnlyList<BoletoPesaje> ObtenerBoletosPesaje(int remesaId);
    byte[]? ObtenerFotoBoleto(int remesaId, UnidadPesaje unidad);
    void GuardarFotoBoleto(int remesaId, UnidadPesaje unidad, byte[] contenido);
    void GuardarOperacion(Remesa original, Remesa actualizada,
        EventoOperacion? evento = null, BoletoPesaje? boletoPesaje = null);
    bool LiberarFactura(int remesaId, int facturaId);
}
