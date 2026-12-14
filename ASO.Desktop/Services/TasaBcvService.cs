using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public sealed class TasaBcvNoDisponibleException(string mensaje, Exception? causa = null)
    : InvalidOperationException(mensaje, causa);

public sealed record TasaBcvParaEmision(
    int OrganizacionId, DateOnly FechaEmision, DateOnly FechaTasa, decimal Valor, bool UltimaDisponible);

public sealed class TasaBcvService(
    ITasaBcvDataSource tasas, ITasaBcvProveedor proveedor, TimeProvider reloj)
{
    private static readonly TimeZoneInfo ZonaCaracas = TimeZoneInfo.FindSystemTimeZoneById("Venezuela Standard Time");

    public event Action<int>? Actualizada;

    public static DateOnly FechaCaracas(DateTimeOffset instante) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, ZonaCaracas).DateTime);

    public async Task<string?> TextoActualAsync(int organizacionId)
    {
        var hoy = FechaCaracas(reloj.GetUtcNow());
        return tasas.ObtenerDia(organizacionId, hoy)?.Texto ??
            (await tasas.ObtenerUltimaAsync(organizacionId))?.Texto;
    }

    public TasaBcvDia? ObtenerParaMovimiento(DateOnly fecha)
    {
        var organizacionId = Ambito.Exigir();
        return tasas.ObtenerDia(organizacionId, fecha);
    }

    public async Task<TasaBcvDia> RegistrarTasaRespaldadaAsync(DateOnly fecha, decimal valor, string respaldo,
        ISesionActual sesion)
    {
        if (!sesion.Puede(Permisos.Nucleo.Editar) || sesion.UsuarioActual is not { } usuario)
            throw new InvalidOperationException("No tienes permiso para registrar tasas BCV.");

        var ahora = reloj.GetUtcNow();
        if (fecha == default || fecha > FechaCaracas(ahora) || !ValorValido(valor))
            throw new InvalidOperationException("Indica una fecha vigente y una tasa positiva de hasta cuatro decimales.");
        if (string.IsNullOrWhiteSpace(respaldo) || respaldo.Trim().Length > 500)
            throw new InvalidOperationException("Indica la referencia del respaldo de la tasa (hasta 500 caracteres).");

        var guardada = await tasas.GuardarDiaAsync(new TasaBcvDia
        {
            OrganizacionId = Ambito.Exigir(), Fecha = fecha, FechaFuente = fecha, Valor = valor,
            Respaldo = respaldo.Trim(), RegistradaPorId = usuario.Id, RegistradaUtc = ahora
        });
        NotificarTasa(guardada.OrganizacionId);
        return guardada;
    }

    internal static bool ValorValido(decimal valor) =>
        valor > 0 && valor < 100_000_000_000_000m && valor == Math.Round(valor, 4);

    public async Task<TasaBcv> ActualizarAsync(int organizacionId)
    {
        var (valor, fechaProveedor) = await proveedor.ConsultarAsync();
        var consultadaUtc = reloj.GetUtcNow();
        var fecha = FechaCaracas(fechaProveedor);
        valor = Math.Round(valor, 4, MidpointRounding.AwayFromZero);
        if (valor is <= 0 or >= 100_000_000_000_000m || fecha == default || fecha > FechaCaracas(consultadaUtc))
            throw new TasaBcvNoDisponibleException("El proveedor respondió con una tasa BCV o fecha fuera del rango válido.");

        var ultima = await tasas.ObtenerUltimaAsync(organizacionId);
        if (ultima is not null && fecha < ultima.Fecha)
            throw new TasaBcvNoDisponibleException("El proveedor respondió con una fecha anterior a la última tasa guardada.");

        var guardada = await tasas.GuardarAsync(new TasaBcv
        {
            OrganizacionId = organizacionId, Fecha = fecha, Valor = valor, ConsultadaUtc = consultadaUtc
        });
        await tasas.GuardarDiaAsync(new TasaBcvDia
        {
            OrganizacionId = organizacionId, Fecha = FechaCaracas(consultadaUtc), FechaFuente = guardada.Fecha,
            Valor = guardada.Valor, Respaldo = "DolarAPI · USD oficial", RegistradaUtc = consultadaUtc
        });
        NotificarTasa(organizacionId);
        return guardada;
    }

    public async Task<TasaBcvParaEmision> PrepararEmisionAsync(int organizacionId)
    {
        var ultima = await tasas.ObtenerUltimaAsync(organizacionId);
        var hoy = FechaCaracas(reloj.GetUtcNow());
        if (tasas.ObtenerDia(organizacionId, hoy) is { } delDia)
            return new(organizacionId, hoy, delDia.FechaFuente, delDia.Valor, false);
        if (ultima is not null && FechaCaracas(ultima.ConsultadaUtc) == hoy)
            return ParaEmision(ultima, hoy, ultimaDisponible: false);

        try
        {
            var actualizada = await ActualizarAsync(organizacionId);
            hoy = FechaCaracas(reloj.GetUtcNow());
            if (tasas.ObtenerDia(organizacionId, hoy) is { } confirmada)
                return new(organizacionId, hoy, confirmada.FechaFuente, confirmada.Valor, false);
            if (FechaCaracas(actualizada.ConsultadaUtc) == hoy)
                return ParaEmision(actualizada, hoy, ultimaDisponible: false);
        }
        catch (TasaBcvNoDisponibleException)
        {
            // Otra estación puede haber confirmado la tasa durante la consulta.
        }

        ultima = await tasas.ObtenerUltimaAsync(organizacionId);
        hoy = FechaCaracas(reloj.GetUtcNow());
        if (tasas.ObtenerDia(organizacionId, hoy) is { } porDia)
            return new(organizacionId, hoy, porDia.FechaFuente, porDia.Valor, false);
        if (ultima is null)
            throw new TasaBcvNoDisponibleException(
                "El núcleo todavía no tiene una tasa BCV guardada. Intenta actualizarla en Administración → Núcleo.");

        return ParaEmision(ultima, hoy, FechaCaracas(ultima.ConsultadaUtc) != hoy);
    }

    private static TasaBcvParaEmision ParaEmision(TasaBcv tasa, DateOnly hoy, bool ultimaDisponible) =>
        new(tasa.OrganizacionId, hoy, tasa.Fecha, tasa.Valor, ultimaDisponible);

    private void NotificarTasa(int organizacionId)
    {
        if (Ambito.OrganizacionId == organizacionId)
            CambiosDeDatos.Publicar();
        Actualizada?.Invoke(organizacionId);
    }
}
