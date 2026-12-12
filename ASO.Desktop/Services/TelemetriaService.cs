using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public enum OrigenLectura
{
    Campo,
    Combustible,
    Mantenimiento,
    Remesa
}

public sealed record LecturaHistorial(DateTime Fecha, decimal Valor, bool EsTransporte,
    OrigenLectura Origen, string Referencia, string Autor, string Nota)
{
    public string Unidad => EsTransporte ? "km" : "h";
}

public sealed record RecorridoRemolque(DateTime Fecha, int RemesaId, string ChutoPlaca, decimal Kilometros);

public sealed class TelemetriaService(IActivoFlotaDataSource activos, ILecturaTelemetriaDataSource lecturas,
    IValeCombustibleDataSource vales, IMantenimientoRegistroDataSource mantenimientos, IRemesaDataSource remesas,
    ISesionActual sesion)
{
    public const string Submodulo = "Flota.Telemetria";
    public const int MaximoNota = 500;
    private const decimal MaximaLectura = 9999999999999999.99m;

    public bool PuedeRegistrar => PuedeConsultar && sesion.Puede(Permisos.Telemetria.RegistrarLectura);

    public IReadOnlyList<ActivoFlota> ObtenerActivos()
    {
        ExigirConsulta();
        return activos.GetAll().OrderBy(a => a.Codigo).ToArray();
    }

    public IReadOnlyList<LecturaHistorial> ObtenerHistorial(int activoId)
    {
        ExigirConsulta();
        var activo = activos.GetById(activoId)
            ?? throw new InvalidOperationException("El activo indicado no está disponible.");

        var campo = lecturas.ObtenerPorActivo(activoId)
            .Select(l => new LecturaHistorial(l.Fecha, l.Valor, l.EsTransporte, OrigenLectura.Campo,
                "Lectura de campo", l.Autor, l.Nota));
        var combustible = vales.GetByActivo(activoId)
            .Where(v => v.Estado == EstadoVale.Confirmado && v.Lectura.HasValue)
            .Select(v => new LecturaHistorial(v.Fecha, v.Lectura!.Value, v.EsTransporte, OrigenLectura.Combustible,
                $"Vale N.º {v.Id}", v.ResponsableNombre, v.Notas));
        var taller = mantenimientos.GetByActivo(activoId)
            .Where(m => m.LecturaUso.HasValue)
            .Select(m => new LecturaHistorial(m.Fecha, m.LecturaUso!.Value, activo.EsTransporte,
                OrigenLectura.Mantenimiento, $"Mantenimiento N.º {m.Id}", m.RealizadoPor, m.Descripcion));

        var lecturasRemesa = activo.Tipo switch
        {
            TipoActivo.Chuto => remesas.ObtenerPorVehiculo(activoId).SelectMany(LecturasDeRemesa),
            TipoActivo.Cosechadora or TipoActivo.Tractor or TipoActivo.Alzadora =>
                remesas.ObtenerPorMaquina(activoId).SelectMany(r => HorometrosDeRemesa(r, activoId)),
            _ => []
        };

        return campo.Concat(combustible).Concat(taller).Concat(lecturasRemesa)
            .OrderByDescending(l => l.Fecha).ThenBy(l => l.Origen).ThenBy(l => l.Referencia).ToArray();
    }

    public IReadOnlyList<RecorridoRemolque> ObtenerRecorridosRemolque(int remolqueId)
    {
        ExigirConsulta();
        if (activos.GetById(remolqueId) is not { Tipo: TipoActivo.Remolque })
            throw new InvalidOperationException("El remolque indicado no está disponible.");

        return remesas.ObtenerRecorridosPorRemolque(remolqueId)
            .Select(r => new RecorridoRemolque(r.LlegadaCentral!.Value, r.Id, r.VehiculoPlaca,
                r.KilometrosEstimadosRemolque!.Value))
            .OrderByDescending(r => r.Fecha).ThenByDescending(r => r.RemesaId).ToArray();
    }

    private static IEnumerable<LecturaHistorial> LecturasDeRemesa(Remesa remesa)
    {
        if (remesa.OdometroInicioKm is { } inicio)
            yield return new LecturaHistorial(remesa.InicioCarga, inicio, true, OrigenLectura.Remesa,
                $"Remesa N.º {remesa.Id} · Inicio", string.Empty, remesa.VehiculoPlaca);

        if (remesa.OdometroLlegadaKm is { } llegada && remesa.LlegadaCentral is { } fecha)
            yield return new LecturaHistorial(fecha, llegada, true, OrigenLectura.Remesa,
                $"Remesa N.º {remesa.Id} · Llegada", string.Empty, remesa.VehiculoPlaca);
    }

    private static IEnumerable<LecturaHistorial> HorometrosDeRemesa(Remesa remesa, int activoId)
    {
        var (inicio, fin, codigo) = remesa.HorometrosDe(activoId);
        if (inicio is { } lecturaInicial)
            yield return new LecturaHistorial(remesa.InicioCarga, lecturaInicial, false, OrigenLectura.Remesa,
                $"Remesa N.º {remesa.Id} · Inicio de carga", string.Empty, codigo ?? string.Empty);
        if (fin is { } lecturaFinal && remesa.FinCarga != default)
            yield return new LecturaHistorial(remesa.FinCarga, lecturaFinal, false, OrigenLectura.Remesa,
                $"Remesa N.º {remesa.Id} · Fin de carga", string.Empty, codigo ?? string.Empty);
    }

    public void Registrar(Guid id, int activoId, bool esTransporte, decimal valor, string nota)
    {
        if (!PuedeRegistrar || sesion.UsuarioActual is not { } usuario)
            throw new InvalidOperationException("No tienes permiso para registrar lecturas de telemetría.");

        if (activos.GetById(activoId) is { Tipo: TipoActivo.Remolque })
            throw new InvalidOperationException("El uso del remolque se estima a partir de sus remesas.");

        if (id == Guid.Empty)
            throw new InvalidOperationException("La captura no tiene un identificador válido.");

        if (valor is < 0 or > MaximaLectura || decimal.Round(valor, 2) != valor)
            throw new InvalidOperationException("Ingrese una lectura no negativa, con hasta 16 cifras enteras y dos decimales.");

        nota = nota.Trim();
        if (nota.Length > MaximoNota)
            throw new InvalidOperationException($"La nota puede tener hasta {MaximoNota} caracteres.");

        lecturas.Registrar(new LecturaTelemetria
        {
            Id = id,
            ActivoId = activoId,
            EsTransporte = esTransporte,
            Valor = valor,
            Fecha = DateTime.Now,
            UsuarioId = usuario.Id,
            Autor = usuario.NombreCompleto,
            Nota = nota
        });
    }

    private bool PuedeConsultar => sesion.Puede(Permisos.Ver(Submodulo));

    private void ExigirConsulta()
    {
        if (!PuedeConsultar)
            throw new InvalidOperationException("No tienes permiso para consultar telemetría.");
    }
}
