using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public readonly record struct LecturasRemesa(decimal? Vehiculo, decimal? Cosechadora, decimal? Tractor, decimal? Alzadora)
{
    public static TipoActivo[] TiposDe(Remesa remesa) =>
        [TipoActivo.Cosechadora, TipoActivo.Tractor, TipoActivo.Alzadora, remesa.TipoVehiculo];

    public static int? ActivoAsignado(Remesa remesa, TipoActivo tipo) => tipo switch
    {
        TipoActivo.Cosechadora => remesa.TipoCosecha == TipoCosecha.Mecanizada ? remesa.CosechadoraId : null,
        TipoActivo.Tractor => remesa.TractorId,
        TipoActivo.Alzadora => remesa.AlzadoraId,
        TipoActivo.Chuto or TipoActivo.CamionRigido => remesa.TipoVehiculo == tipo && remesa.VehiculoId > 0
            ? remesa.VehiculoId : null,
        _ => null
    };

    public static int? ActivoElegible(Remesa remesa, ServiciosPropios servicios, TipoActivo tipo)
    {
        var servicio = tipo switch
        {
            TipoActivo.Cosechadora => ServiciosPropios.Corte,
            TipoActivo.Tractor or TipoActivo.Alzadora => ServiciosPropios.AlzaEmpuje,
            TipoActivo.Chuto or TipoActivo.CamionRigido => ServiciosPropios.Transporte,
            _ => ServiciosPropios.Ninguno
        };
        return (servicios & servicio) != 0 ? ActivoAsignado(remesa, tipo) : null;
    }

    public static LecturasRemesa InicialesDe(Remesa remesa) => new(remesa.OdometroInicioKm,
        remesa.HorometroInicioCosechadora, remesa.HorometroInicioTractor, remesa.HorometroInicioAlzadora);

    public decimal? De(TipoActivo tipo) => tipo switch
    {
        TipoActivo.Chuto or TipoActivo.CamionRigido => Vehiculo,
        TipoActivo.Cosechadora => Cosechadora,
        TipoActivo.Tractor => Tractor,
        TipoActivo.Alzadora => Alzadora,
        _ => null
    };

    public string? Error(Remesa remesa, ServiciosPropios servicios, bool finales, LecturasRemesa inicialesFaltantes = default)
    {
        var iniciales = InicialesDe(remesa);
        foreach (var tipo in TiposDe(remesa))
        {
            var valor = De(tipo);
            var inicialCapturada = inicialesFaltantes.De(tipo);
            var nombre = tipo == TipoActivo.CamionRigido ? "Camión rígido" : tipo.ToString();
            if (ActivoElegible(remesa, servicios, tipo) is null)
            {
                if (valor.HasValue || inicialCapturada.HasValue)
                    return $"La remesa no admite una lectura de {nombre} para los servicios asignados.";
                continue;
            }

            var odometro = ActivoFlota.EsVehiculoMotorizado(tipo);
            var instrumento = odometro ? "odómetro" : "horómetro";
            var momento = finales ? "final" : "inicial";
            if (valor is not { } lectura || !LecturaInstrumento.EsValida(lectura))
                return $"Indique el {instrumento} {momento} de {nombre}, no negativo y con hasta dos decimales.";

            var inicialGuardada = iniciales.De(tipo);
            if (inicialCapturada.HasValue && (!finales || inicialGuardada.HasValue))
                return $"El {instrumento} inicial de {nombre} ya está definido para esta operación.";
            if (finales &&
                LecturaInstrumento.ErrorFinal(inicialGuardada ?? inicialCapturada, lectura, odometro, nombre) is { } error)
                return error;
        }

        return null;
    }
}

public readonly record struct LecturasRecepcion(LecturasRemesa Finales, LecturasRemesa InicialesFaltantes);
