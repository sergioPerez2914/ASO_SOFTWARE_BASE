using ASO.Desktop.Configuration;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public static class ReferenciaMonetaria
{
    public static DateTime Hoy => TasaBcvService.FechaCaracas(DateTimeOffset.UtcNow).ToDateTime(TimeOnly.MinValue);

    public static TasaBcvDia? DeFecha(DateTime fecha) => Ambito.EstaFijado
        ? DataSourceFactory.TasaBcv.ObtenerParaMovimiento(DateOnly.FromDateTime(fecha))
        : null;
}
