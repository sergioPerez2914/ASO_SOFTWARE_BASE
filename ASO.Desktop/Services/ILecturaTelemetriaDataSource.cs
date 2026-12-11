using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public interface ILecturaTelemetriaDataSource
{
    IReadOnlyList<LecturaTelemetria> ObtenerPorActivo(int activoId);
    void Registrar(LecturaTelemetria lectura);
}
