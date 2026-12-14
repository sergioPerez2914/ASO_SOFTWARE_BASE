using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class LecturasRemesaEditorViewModel : CrudEditorViewModelBase
{
    private readonly Remesa _remesa;
    private readonly ServiciosPropios _servicios;
    private readonly RemesaService _servicio;
    private readonly bool _finales;

    public LecturasRemesaEditorViewModel(Remesa remesa, ServiciosPropios servicios, RemesaService servicio,
        bool finales, Remesa? original = null, ServiciosPropios serviciosAnteriores = ServiciosPropios.Ninguno)
    {
        _remesa = remesa;
        _servicios = servicios;
        _servicio = servicio;
        _finales = finales;
        var filas = new List<FilaLecturaRemesa>();
        var iniciales = LecturasRemesa.InicialesDe(finales ? remesa : original ?? remesa);
        foreach (var unidad in servicio.ObtenerUnidadesLectura(remesa, servicios))
        {
            var lectura = iniciales.De(unidad.Tipo);
            FilaLecturaRemesa? inicialFaltante = null;
            if (finales && lectura is null)
            {
                inicialFaltante = new FilaLecturaRemesa(unidad, finales: false, null, inicialEnRecepcion: true);
                filas.Add(inicialFaltante);
            }

            var conservaUnidad = original is not null &&
                LecturasRemesa.ActivoElegible(original, serviciosAnteriores, unidad.Tipo) == unidad.Id;
            filas.Add(new FilaLecturaRemesa(unidad, finales, conservaUnidad || finales ? lectura : null,
                inicialFaltante: inicialFaltante));
        }
        Filas = filas;
    }

    public override string Titulo => _finales ? "Lecturas finales" : "Lecturas iniciales";
    public override string TextoAccion => "Guardar lecturas";
    public IReadOnlyList<FilaLecturaRemesa> Filas { get; }
    public bool TieneHorometros => Filas.Any(f => !ActivoFlota.EsVehiculoMotorizado(f.Tipo));
    public LecturasRemesa Lecturas { get; private set; }
    public LecturasRecepcion Recepcion { get; private set; }
    public BoletoCentralEditorViewModel? ComparacionBoleto { get; private set; }
    public bool MostrarComparacion => ComparacionBoleto is not null;

    public bool Capturar(IServicioDialogo dialogos)
    {
        ActualizarComparacion();
        return Filas.Count == 0 || dialogos.MostrarEditor(this);
    }

    internal void ConfigurarComparacion(BoletoCentralEditorViewModel boleto)
    {
        ComparacionBoleto = boleto;
        foreach (var fila in Filas.Where(f => ActivoFlota.EsVehiculoMotorizado(f.Tipo)))
            fila.PropertyChanged += (_, _) => ActualizarComparacion();
    }

    private void ActualizarComparacion() =>
        ComparacionBoleto?.CompararConOdometros(Leer(_remesa.TipoVehiculo, inicialEnRecepcion: true), Leer(_remesa.TipoVehiculo));

    protected override bool Validar(out string? error)
    {
        Lecturas = LeerFilas(inicialEnRecepcion: false);
        var inicialesFaltantes = LeerFilas(inicialEnRecepcion: true);
        Recepcion = new LecturasRecepcion(Lecturas, inicialesFaltantes);
        try
        {
            error = _servicio.ErrorLecturas(_remesa, _servicios, Lecturas, _finales, inicialesFaltantes);
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
        }
        return error is null;
    }

    private LecturasRemesa LeerFilas(bool inicialEnRecepcion) => new(
        Leer(_remesa.TipoVehiculo, inicialEnRecepcion), Leer(TipoActivo.Cosechadora, inicialEnRecepcion),
        Leer(TipoActivo.Tractor, inicialEnRecepcion), Leer(TipoActivo.Alzadora, inicialEnRecepcion));

    private decimal? Leer(TipoActivo tipo, bool inicialEnRecepcion = false)
    {
        var fila = Filas.FirstOrDefault(f => f.Tipo == tipo && f.InicialEnRecepcion == inicialEnRecepcion);
        return fila is not null && LecturaInstrumento.IntentarLeer(fila.Texto, out var valor) ? valor : null;
    }
}

public sealed class FilaLecturaRemesa : ViewModelBase
{
    private readonly ActivoFlota _unidad;
    private readonly bool _finales;
    private readonly decimal? _inicio;
    private readonly FilaLecturaRemesa? _inicialFaltante;

    public FilaLecturaRemesa(ActivoFlota unidad, bool finales, decimal? inicio, bool inicialEnRecepcion = false,
        FilaLecturaRemesa? inicialFaltante = null)
    {
        _unidad = unidad;
        _finales = finales;
        _inicio = inicio;
        _inicialFaltante = inicialFaltante;
        Tipo = unidad.Tipo;
        InicialEnRecepcion = inicialEnRecepcion;
        var marcaModelo = $"{unidad.Marca} {unidad.Modelo}".Trim();
        var nombre = string.IsNullOrWhiteSpace(unidad.Descripcion) ? marcaModelo : unidad.Descripcion.Trim();
        if (nombre.Length == 0)
            nombre = unidad.TipoTexto;
        var identificador = string.IsNullOrWhiteSpace(unidad.Placa) ? unidad.Codigo : unidad.Placa;
        var motorizado = ActivoFlota.EsVehiculoMotorizado(Tipo);
        var instrumento = motorizado ? "Odómetro" : "Horómetro";
        var medida = motorizado ? "km" : "h";
        var momento = finales ? "final" : "inicial";
        Etiqueta = $"{nombre} · {identificador} · {instrumento} {momento} ({medida})";
        if (inicialFaltante is not null)
            inicialFaltante.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Referencia));

        _texto = finales ? string.Empty : inicio?.ToString("0.##") ?? string.Empty;
    }

    public TipoActivo Tipo { get; }
    public bool InicialEnRecepcion { get; }
    public string Etiqueta { get; }
    public string Referencia
    {
        get
        {
            var referencia = LecturaInstrumento.Referencia(_unidad);
            if (!_finales)
                return referencia;

            var inicial = _inicio;
            if (_inicialFaltante is { } fila && LecturaInstrumento.IntentarLeer(fila.Texto, out var captura))
                inicial = captura;
            return inicial is { } valor
                ? $"Lectura inicial: {LecturaInstrumento.Formatear(valor, _unidad.EsTransporte)}. {referencia}"
                : $"Complete la lectura inicial. {referencia}";
        }
    }

    private string _texto;
    public string Texto
    {
        get => _texto;
        set => SetProperty(ref _texto, value);
    }
}
