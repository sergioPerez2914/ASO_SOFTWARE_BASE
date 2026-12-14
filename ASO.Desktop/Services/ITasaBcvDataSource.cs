using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public interface ITasaBcvDataSource
{
    Task<TasaBcv?> ObtenerUltimaAsync(int organizacionId);
    Task<TasaBcv> GuardarAsync(TasaBcv tasa);
    TasaBcvDia? ObtenerDia(int organizacionId, DateOnly fecha);
    Task<TasaBcvDia> GuardarDiaAsync(TasaBcvDia tasa);
}
