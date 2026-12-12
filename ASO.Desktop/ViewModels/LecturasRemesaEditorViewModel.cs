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
            if (finales && unidad.Tipo == TipoActivo.Chuto && lectura is null)
                filas.Add(new FilaLecturaRemesa(unidad, finales: false, null, inicialHistorica: true));

            var conservaUnidad = original is not null &&
                LecturasRemesa.ActivoElegible(original, serviciosAnteriores, unidad.Tipo) == unidad.Id;
            filas.Add(new FilaLecturaRemesa(unidad, finales, conservaUnidad || finales ? lectura : null));
        }
        Filas = filas;
    }

    public override string Titulo => _finales ? "Lecturas finales" : "Lecturas iniciales";
    public override string TextoAccion => "Guardar lecturas";
    public IReadOnlyList<FilaLecturaRemesa> Filas { get; }
    public bool TieneHorometros => Filas.Any(f => f.Tipo != TipoActivo.Chuto);
    public LecturasRemesa Lecturas { get; private set; }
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
        foreach (var fila in Filas.Where(f => f.Tipo == TipoActivo.Chuto))
            fila.PropertyChanged += (_, _) => ActualizarComparacion();
    }

    private void ActualizarComparacion() =>
        ComparacionBoleto?.CompararConOdometros(Leer(TipoActivo.Chuto, inicialHistorica: true), Leer(TipoActivo.Chuto));

    protected override bool Validar(out string? error)
    {
        Lecturas = new LecturasRemesa(Leer(TipoActivo.Chuto), Leer(TipoActivo.Cosechadora),
            Leer(TipoActivo.Tractor), Leer(TipoActivo.Alzadora), Leer(TipoActivo.Chuto, inicialHistorica: true));
        try
        {
            error = _servicio.ErrorLecturas(_remesa, _servicios, Lecturas, _finales);
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
        }
        return error is null;
    }

    private decimal? Leer(TipoActivo tipo, bool inicialHistorica = false)
    {
        var fila = Filas.FirstOrDefault(f => f.Tipo == tipo && f.InicialHistorica == inicialHistorica);
        return fila is not null && OdometroRemesa.TryLeer(fila.Texto, out var valor) ? valor : null;
    }
}

public sealed class FilaLecturaRemesa : ViewModelBase
{
    public FilaLecturaRemesa(ActivoFlota unidad, bool finales, decimal? inicio, bool inicialHistorica = false)
    {
        Tipo = unidad.Tipo;
        InicialHistorica = inicialHistorica;
        var marcaModelo = $"{unidad.Marca} {unidad.Modelo}".Trim();
        var nombre = string.IsNullOrWhiteSpace(unidad.Descripcion) ? marcaModelo : unidad.Descripcion.Trim();
        if (nombre.Length == 0)
            nombre = unidad.TipoTexto;
        var identificador = string.IsNullOrWhiteSpace(unidad.Placa) ? unidad.Codigo : unidad.Placa;
        var instrumento = Tipo == TipoActivo.Chuto ? "Odómetro" : "Horómetro";
        var medida = Tipo == TipoActivo.Chuto ? "km" : "h";
        var momento = finales ? "final" : "inicial";
        Etiqueta = $"{nombre} · {identificador} · {instrumento} {momento} ({medida})";
        var inicial = finales && inicio.HasValue ? $"Inicial {inicio:0.##} {medida}" : null;
        var ultima = LecturasRemesa.UltimaRegistrada(unidad) is { } registrada
            ? $"Última registrada {registrada:0.##} {medida}"
            : null;
        Referencia = inicial is not null && ultima is not null ? $"{inicial} · {ultima}" : inicial ?? ultima ?? string.Empty;
        _texto = finales ? string.Empty : inicio?.ToString("0.##") ?? string.Empty;
    }

    public TipoActivo Tipo { get; }
    public bool InicialHistorica { get; }
    public string Etiqueta { get; }
    public string Referencia { get; }

    private string _texto;
    public string Texto
    {
        get => _texto;
        set => SetProperty(ref _texto, value);
    }
}
