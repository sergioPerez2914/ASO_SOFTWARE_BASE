using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public readonly record struct LecturasRemesa(decimal? Chuto, decimal? Cosechadora, decimal? Tractor, decimal? Alzadora,
    decimal? OdometroInicialHistorico = null)
{
    public static IReadOnlyList<TipoActivo> Tipos { get; } =
        [TipoActivo.Cosechadora, TipoActivo.Tractor, TipoActivo.Alzadora, TipoActivo.Chuto];

    public static int? ActivoAsignado(Remesa remesa, TipoActivo tipo) => tipo switch
    {
        TipoActivo.Cosechadora => remesa.TipoCosecha == TipoCosecha.Mecanizada ? remesa.CosechadoraId : null,
        TipoActivo.Tractor => remesa.TractorId,
        TipoActivo.Alzadora => remesa.AlzadoraId,
        TipoActivo.Chuto => remesa.VehiculoId > 0 ? remesa.VehiculoId : null,
        _ => null
    };

    public static int? ActivoElegible(Remesa remesa, ServiciosPropios servicios, TipoActivo tipo)
    {
        var servicio = tipo switch
        {
            TipoActivo.Cosechadora => ServiciosPropios.Corte,
            TipoActivo.Tractor or TipoActivo.Alzadora => ServiciosPropios.AlzaEmpuje,
            TipoActivo.Chuto => ServiciosPropios.Transporte,
            _ => ServiciosPropios.Ninguno
        };
        return (servicios & servicio) != 0 ? ActivoAsignado(remesa, tipo) : null;
    }

    public static LecturasRemesa InicialesDe(Remesa remesa) => new(remesa.OdometroInicioKm,
        remesa.HorometroInicioCosechadora, remesa.HorometroInicioTractor, remesa.HorometroInicioAlzadora);

    public decimal? De(TipoActivo tipo) => tipo switch
    {
        TipoActivo.Chuto => Chuto,
        TipoActivo.Cosechadora => Cosechadora,
        TipoActivo.Tractor => Tractor,
        TipoActivo.Alzadora => Alzadora,
        _ => null
    };

    public static decimal? UltimaRegistrada(ActivoFlota unidad) =>
        unidad.Tipo == TipoActivo.Chuto ? unidad.OdometroKm : unidad.HorometroHoras;

    public static string? ErrorUltimaRegistrada(ActivoFlota unidad, decimal? lectura, bool finales)
    {
        if (UltimaRegistrada(unidad) is not { } ultima || lectura is not { } valor || valor >= ultima)
            return null;

        var esChuto = unidad.Tipo == TipoActivo.Chuto;
        var instrumento = esChuto ? "odómetro" : "horómetro";
        var medida = esChuto ? "km" : "h";
        var momento = finales ? "final" : "inicial";
        return $"El {instrumento} {momento} de {unidad.Etiqueta} debe ser igual o mayor que la última lectura registrada ({ultima:0.##} {medida}).";
    }

    public string? Error(Remesa remesa, ServiciosPropios servicios, bool finales)
    {
        var iniciales = InicialesDe(remesa);
        foreach (var tipo in Tipos)
        {
            var valor = De(tipo);
            var nombre = tipo.ToString().ToLowerInvariant();
            if (ActivoElegible(remesa, servicios, tipo) is null)
            {
                if (valor.HasValue)
                    return $"La remesa no admite una lectura de {nombre} para los servicios asignados.";
                continue;
            }

            var instrumento = tipo == TipoActivo.Chuto ? "odómetro" : "horómetro";
            var momento = finales ? "final" : "inicial";
            if (valor is not { } lectura || !OdometroRemesa.EsValido(lectura))
                return $"Indique un {instrumento} {momento} válido para {nombre}, no negativo y con hasta dos decimales.";
            if (!finales)
                continue;

            var inicial = iniciales.De(tipo);
            if (tipo == TipoActivo.Chuto)
            {
                if ((inicial ?? OdometroInicialHistorico) is not { } odometroInicial)
                    return "Indique el odómetro inicial del chuto.";
                if (OdometroRemesa.ErrorRecorrido(odometroInicial, lectura) is { } error)
                    return error;
            }
            else if (lectura < inicial)
            {
                return $"El horómetro final de {nombre} debe ser igual o mayor que el inicial ({inicial:0.##} h).";
            }
        }

        return OdometroInicialHistorico.HasValue &&
            (!finales || remesa.OdometroInicioKm.HasValue ||
                ActivoElegible(remesa, servicios, TipoActivo.Chuto) is null)
            ? "La remesa no admite una lectura inicial de odómetro en la recepción."
            : null;
    }
}
