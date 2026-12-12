using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public sealed record PrestadorRemesa(ServicioZafra Servicio, ServiciosPropios Indicador, string Codigo, bool? EsPropio);
public sealed record CantidadParaCobro(ServicioZafra Servicio, string Codigo, decimal Cantidad, UnidadTarifa Unidad);

public static class CobroRemesa
{
    public const string SinServicios = "Sin servicios facturables";
    public const string RequiereRevision = "Use «Revisar prestadores» en Registro de Operación antes de facturar.";

    public static DateTime FechaTarifa(Remesa remesa) =>
        remesa.LlegadaCentral ?? remesa.FechaConfirmacion ?? DateTime.Today;

    public static IReadOnlyList<PrestadorRemesa> ClasificarPrestadores(Remesa remesa, string propio,
        IReadOnlySet<string> colaboradores) =>
        Prestadores(remesa).Select(p => p with
        {
            EsPropio = string.IsNullOrWhiteSpace(p.Codigo) ? null
                : string.Equals(p.Codigo.Trim(), propio.Trim(), StringComparison.OrdinalIgnoreCase) ? true
                : colaboradores.Contains(p.Codigo.Trim()) ? false : null
        }).ToArray();

    public static IReadOnlyList<PrestadorRemesa> Prestadores(Remesa remesa) =>
    [
        new(ServicioZafra.Corte, ServiciosPropios.Corte, remesa.NucleoCorteCodigo, null),
        new(ServicioZafra.AlzaEmpuje, ServiciosPropios.AlzaEmpuje, remesa.NucleoAlzaEmpujeCodigo, null),
        new(ServicioZafra.Transporte, ServiciosPropios.Transporte, remesa.NucleoTransporteCodigo, null)
    ];

    public static ServiciosPropios? Resolver(Remesa remesa, string propio, IReadOnlySet<string> colaboradores)
    {
        if (remesa.ServiciosConfirmadosParaCobro is { } guardados)
            return guardados;

        var prestadores = ClasificarPrestadores(remesa, propio, colaboradores);
        return prestadores.Any(p => p.EsPropio is null) ? null : AgruparPropios(prestadores);
    }

    public static ServiciosPropios AgruparPropios(IEnumerable<PrestadorRemesa> prestadores) =>
        prestadores.Where(p => p.EsPropio == true)
            .Aggregate(ServiciosPropios.Ninguno, (s, p) => s | p.Indicador);

    public static string Describir(Remesa remesa, ServiciosPropios servicios) => servicios == ServiciosPropios.Ninguno
        ? SinServicios
        : string.Join(", ", Prestadores(remesa).Where(p => servicios.HasFlag(p.Indicador))
            .Select(p => TarifaService.TextoServicio(p.Servicio)));

    public static IReadOnlyList<CantidadParaCobro> Cantidades(Remesa remesa, decimal toneladas, ServiciosPropios servicios)
    {
        var cantidades = new List<CantidadParaCobro>();
        foreach (var prestador in Prestadores(remesa).Where(p => servicios.HasFlag(p.Indicador)))
        {
            if (prestador.Servicio == ServicioZafra.Transporte)
            {
                if (remesa.KilometrosFacturables is not > 0)
                    throw new InvalidOperationException(
                        $"Complete los kilómetros de la remesa N.º {remesa.Id} para calcular el transporte.");
                cantidades.Add(new(prestador.Servicio, prestador.Codigo, remesa.KilometrosFacturables.Value,
                    UnidadTarifa.Kilometro));
            }
            else
            {
                if (toneladas <= 0)
                    throw new InvalidOperationException($"La remesa N.º {remesa.Id} no tiene pesaje registrado.");
                cantidades.Add(new(prestador.Servicio, prestador.Codigo, toneladas, UnidadTarifa.Tonelada));
            }
        }
        return cantidades;
    }
}
