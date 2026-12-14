using System.Globalization;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class BoletoPesajeEditorViewModel : CrudEditorViewModelBase
{
    private readonly Remesa _remesa;
    private readonly UnidadPesaje _unidad;
    private readonly RemesaService _servicio;
    private readonly IServicioDialogo _dialogos;
    private readonly LecturasRemesaEditorViewModel? _lecturasFinales;

    public BoletoPesajeEditorViewModel(Remesa remesa, IReadOnlyList<UnidadPesaje> pendientes,
        RemesaService servicio, IServicioDialogo dialogos)
    {
        _remesa = remesa;
        _unidad = pendientes[0];
        _servicio = servicio;
        _dialogos = dialogos;
        OrdenCosecha = remesa.OrdenCosecha;
        NumeroCarga = remesa.NumeroCarga;
        Distancia = remesa.DistanciaBoletoKm?.ToString("0.##") ?? string.Empty;
        (Placa, Motorista) = servicio.ObtenerIdentificacionPesaje(remesa, _unidad);
        PendientesTexto = pendientes.Count > 1
            ? "Boletos pendientes: " + string.Join(", ", pendientes.Select(u => RemesaService.PlacaDePesaje(remesa, u)))
            : "Último boleto de la remesa.";
        FinCarga = new FechaHoraPesaje(remesa.FinCarga == default ? null : remesa.FinCarga);
        if (pendientes.Count == 1)
            _lecturasFinales = new LecturasRemesaEditorViewModel(remesa, servicio.ServiciosParaRecepcion(remesa),
                servicio, finales: true);
    }

    public bool DatosComunesBloqueados => _remesa.VersionPesaje.HasValue;
    public bool EsUltimoBoleto => _lecturasFinales is not null;
    public string PendientesTexto { get; }
    public bool RequiereFinCarga => _lecturasFinales?.TieneHorometros == true;
    public override string Titulo => $"{_unidad.Titulo} · {Placa}";
    public override double AnchoEditor => Ancho.Amplio;
    public override string TextoAccion => EsUltimoBoleto ? "Recibir remesa" : "Guardar boleto";
    public string Finca => _remesa.FincaIdentificacionTexto;
    public string OrdenCosecha { get; set; }
    public string NumeroCarga { get; set; }
    public string Distancia { get; set; }
    public string NumeroEntrada { get; set; } = string.Empty;
    public FechaHoraPesaje Entrada { get; } = new(null);
    public FechaHoraPesaje Salida { get; } = new(null);
    public string Vehiculo { get; set; } = string.Empty;
    public string Motorista { get; }
    public string Placa { get; }
    public string Transportadora { get; set; } = string.Empty;
    public string OperadorBascula { get; set; } = string.Empty;
    public string Observaciones { get; set; } = string.Empty;
    public FechaHoraPesaje FinCarga { get; }
    public Remesa? Guardada { get; private set; }

    private string _bruto = string.Empty;
    public string Bruto
    {
        get => _bruto;
        set { if (SetProperty(ref _bruto, value)) OnPropertyChanged(nameof(Neto)); }
    }

    private string _tara = string.Empty;
    public string Tara
    {
        get => _tara;
        set { if (SetProperty(ref _tara, value)) OnPropertyChanged(nameof(Neto)); }
    }

    public string Neto => LeerToneladas(Bruto, out var bruto) && LeerToneladas(Tara, out var tara) && bruto >= tara
        ? $"{(bruto - tara) / 1000m:N3} t" : "—";

    protected override bool Validar(out string? error)
    {
        if (!Entrada.TryLeer(out var entrada) || !Salida.TryLeer(out var salida))
        {
            error = "Seleccione las fechas de entrada y salida e indique las horas y minutos (00:00 a 23:59).";
            return false;
        }
        if (!LeerToneladas(Bruto, out var bruto) || !LeerToneladas(Tara, out var tara))
        {
            error = "Ingrese el bruto y la tara en toneladas con hasta tres decimales, sin separadores de miles.";
            return false;
        }
        if (!LecturaInstrumento.IntentarLeer(Distancia, out var distancia))
        {
            error = "Indique la distancia impresa en kilómetros.";
            return false;
        }

        DateTime? fin = null;
        if (EsUltimoBoleto && (RequiereFinCarga || !FinCarga.Vacia))
        {
            if (!FinCarga.TryLeer(out var fechaFin))
            {
                error = "Seleccione la fecha del fin de carga e indique la hora y los minutos.";
                return false;
            }
            fin = fechaFin;
        }

        error = RemesaService.ErrorTiemposRecepcion(_remesa, entrada, fin);
        if (error is not null)
            return false;

        var boleto = new BoletoPesaje
        {
            Unidad = _unidad.Tipo, Posicion = _unidad.Posicion, NumeroEntrada = NumeroEntrada.Trim(),
            Entrada = entrada, Salida = salida,
            Vehiculo = Vehiculo.Trim(), Placa = Placa,
            Transportadora = Transportadora.Trim(), OperadorBascula = OperadorBascula.Trim(),
            BrutoKg = bruto, TaraKg = tara, Observaciones = Observaciones.Trim()
        };
        try
        {
            if (_lecturasFinales?.Capturar(_dialogos) == false)
                return false;

            Guardada = _servicio.RegistrarPesaje(_remesa, new DatosComunesPesaje(OrdenCosecha, NumeroCarga, distancia),
                boleto, fin, _lecturasFinales?.Recepcion ?? default);
            error = null;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static bool LeerToneladas(string texto, out int kilos)
    {
        kilos = 0;
        var entrada = texto.Trim().Replace(',', '.');
        var separador = entrada.IndexOf('.');
        if ((separador >= 0 && entrada.Length - separador - 1 is 0 or > 3) ||
            !decimal.TryParse(entrada, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var toneladas) ||
            toneladas > int.MaxValue / 1000m)
            return false;

        kilos = (int)(toneladas * 1000m);
        return true;
    }
}

public sealed class FechaHoraPesaje(DateTime? valor)
{
    public DateTime? Fecha { get; set; } = valor?.Date;
    public string Hora { get; set; } = valor?.ToString("HH", CultureInfo.InvariantCulture) ?? string.Empty;
    public string Minuto { get; set; } = valor?.ToString("mm", CultureInfo.InvariantCulture) ?? string.Empty;
    public bool Vacia => Fecha is null && Hora.Length == 0 && Minuto.Length == 0;

    public bool TryLeer(out DateTime fechaHora)
    {
        fechaHora = default;
        if (Fecha is not { } fecha || !LeerParte(Hora, 23, out var hora) || !LeerParte(Minuto, 59, out var minuto))
            return false;

        fechaHora = fecha.Date.AddHours(hora).AddMinutes(minuto);
        return true;
    }

    private static bool LeerParte(string texto, int maximo, out int valor) =>
        int.TryParse(texto, NumberStyles.None, CultureInfo.InvariantCulture, out valor) &&
        texto.Length <= 2 && valor <= maximo;
}
