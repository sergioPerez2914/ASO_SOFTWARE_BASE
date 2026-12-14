using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ASO.Desktop.Services;

public interface ITasaBcvProveedor
{
    Task<(decimal Valor, DateTimeOffset Fecha)> ConsultarAsync();
}

public sealed class DolarApiTasaBcvProveedor(HttpClient http) : ITasaBcvProveedor
{
    private const string Url = "https://ve.dolarapi.com/v1/dolares/oficial";

    public async Task<(decimal Valor, DateTimeOffset Fecha)> ConsultarAsync()
    {
        try
        {
            var respuesta = await http.GetFromJsonAsync<RespuestaDolarApi>(Url);
            if (respuesta is not { Promedio: > 0, FechaActualizacion: { } fecha })
                throw new TasaBcvNoDisponibleException("El proveedor respondió sin una tasa BCV y fecha válidas.");

            return (respuesta.Promedio.Value, fecha);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            throw new TasaBcvNoDisponibleException("No se pudo consultar la tasa BCV en DolarAPI.", ex);
        }
    }

    private sealed record RespuestaDolarApi(
        [property: JsonPropertyName("promedio")] decimal? Promedio,
        [property: JsonPropertyName("fechaActualizacion")] DateTimeOffset? FechaActualizacion);
}
