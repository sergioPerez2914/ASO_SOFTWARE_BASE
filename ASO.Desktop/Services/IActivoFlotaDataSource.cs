using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>Catálogo único de la flota: máquinas de campo y unidades de transporte.</summary>
public interface IActivoFlotaDataSource : ICrudDataSource<ActivoFlota, int>
{
    ActivoFlota ActualizarFicha(ActivoFlota activo, ActivoFlota original);
    void CambiarEstado(int activoId, EstadoActivo estado);
    void AvanzarLectura(int activoId, bool esTransporte, decimal valor);
}
