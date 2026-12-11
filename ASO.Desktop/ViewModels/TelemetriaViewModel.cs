using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;
using System.Windows.Input;

namespace ASO.Desktop.ViewModels;

public sealed class TelemetriaViewModel : PantallaViewModelBase
{
    public sealed record OpcionOrigen(string Nombre, OrigenLectura? Origen);

    private readonly TelemetriaService _servicio;
    private readonly IServicioDialogo _dialogos;
    private IReadOnlyList<ActivoFlota> _activos = [];
    private IReadOnlyList<LecturaHistorial> _historial = [];

    public TelemetriaViewModel(Modulo modulo, Submodulo submodulo)
        : this(modulo, submodulo, new TelemetriaService(DataSourceFactory.CrearActivosFlota(),
            DataSourceFactory.CrearLecturasTelemetria(), DataSourceFactory.CrearValesCombustible(),
            DataSourceFactory.CrearMantenimientos(), DataSourceFactory.CrearRemesas(), SesionActual.Instancia),
            new ServicioDialogo())
    {
    }

    internal TelemetriaViewModel(Modulo modulo, Submodulo submodulo, TelemetriaService servicio,
        IServicioDialogo dialogos) : base(modulo, submodulo)
    {
        _servicio = servicio;
        _dialogos = dialogos;
        RegistrarCommand = new RelayCommand(Registrar, () => ActivoSeleccionado is not null && _servicio.PuedeRegistrar);
        _origenSeleccionado = Origenes[0];
        Recargar();
    }

    public ICommand RegistrarCommand { get; }
    public IReadOnlyList<ActivoFlota> ActivosVisibles { get; private set; } = [];
    public IReadOnlyList<LecturaHistorial> LecturasVisibles { get; private set; } = [];
    public string MensajeHistorial { get; private set; } = string.Empty;

    private ActivoFlota? _activoSeleccionado;
    public ActivoFlota? ActivoSeleccionado
    {
        get => _activoSeleccionado;
        set
        {
            if (!SetProperty(ref _activoSeleccionado, value))
                return;

            OnPropertyChanged(nameof(LecturaActual));
            CommandManager.InvalidateRequerySuggested();
            _historial = value is null ? [] : _servicio.ObtenerHistorial(value.Id);
            AplicarFiltros();
        }
    }

    public string LecturaActual => ActivoSeleccionado switch
    {
        { EsTransporte: true, OdometroKm: { } km } => $"Odómetro · {km:N2} km",
        { EsTransporte: false, HorometroHoras: { } horas } => $"Horómetro · {horas:N2} h",
        { EsTransporte: true } => "Odómetro sin lectura",
        { EsTransporte: false } => "Horómetro sin lectura",
        _ => string.Empty
    };

    private string _busqueda = string.Empty;
    public string Busqueda
    {
        get => _busqueda;
        set { if (SetProperty(ref _busqueda, value)) FiltrarActivos(); }
    }

    private DateTime? _desde;
    public DateTime? Desde
    {
        get => _desde;
        set { if (SetProperty(ref _desde, value)) AplicarFiltros(); }
    }

    private DateTime? _hasta;
    public DateTime? Hasta
    {
        get => _hasta;
        set { if (SetProperty(ref _hasta, value)) AplicarFiltros(); }
    }

    public IReadOnlyList<OpcionOrigen> Origenes { get; } =
    [
        new("Todos los orígenes", null),
        new("Campo", OrigenLectura.Campo),
        new("Combustible", OrigenLectura.Combustible),
        new("Mantenimiento", OrigenLectura.Mantenimiento),
        new("Remesa", OrigenLectura.Remesa)
    ];

    private OpcionOrigen? _origenSeleccionado;
    public OpcionOrigen? OrigenSeleccionado
    {
        get => _origenSeleccionado;
        set { if (SetProperty(ref _origenSeleccionado, value)) AplicarFiltros(); }
    }

    public override void Recargar()
    {
        _activos = _servicio.ObtenerActivos();
        FiltrarActivos();
    }

    private void FiltrarActivos()
    {
        var seleccionadoId = ActivoSeleccionado?.Id;
        var texto = Busqueda.Trim();
        ActivosVisibles = _activos.Where(a => a.Codigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
            || a.Placa.Contains(texto, StringComparison.OrdinalIgnoreCase)).ToArray();
        OnPropertyChanged(nameof(ActivosVisibles));
        ActivoSeleccionado = ActivosVisibles.FirstOrDefault(a => a.Id == seleccionadoId)
            ?? ActivosVisibles.FirstOrDefault();
        AplicarFiltros();
    }

    private void AplicarFiltros()
    {
        var origen = OrigenSeleccionado?.Origen;
        var desde = Desde?.Date;
        var hasta = Hasta?.Date;
        LecturasVisibles = _historial.Where(l => (origen is null || l.Origen == origen)
            && (desde is null || l.Fecha.Date >= desde) && (hasta is null || l.Fecha.Date <= hasta)).ToArray();

        MensajeHistorial = ActivoSeleccionado is null ? "No hay activos que coincidan con la búsqueda."
            : desde > hasta ? "La fecha «Desde» debe ser igual o anterior a «Hasta»."
            : _historial.Count == 0 ? "Este activo no tiene lecturas en el historial."
            : LecturasVisibles.Count == 0 ? "No hay lecturas para los filtros seleccionados."
            : string.Empty;

        OnPropertyChanged(nameof(LecturasVisibles));
        OnPropertyChanged(nameof(MensajeHistorial));
    }

    private void Registrar()
    {
        if (ActivoSeleccionado is { } activo)
            _dialogos.MostrarEditor(new LecturaTelemetriaEditorViewModel(activo, _servicio));
    }
}
