using System;
using System.Collections.Generic;
using System.Globalization;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Alta y edición de la ficha de un activo de flota. El tipo solo se elige en el alta: cambiar
/// el tipo de un activo ya referenciado por remesas rompería su historial. El estado operativo
/// tampoco se edita aquí: se cambia por comando en la pantalla de gestión.
/// </summary>
public sealed class ActivoEditorViewModel : CrudEditorViewModelBase<ActivoFlota>
{
    private readonly ActivoFlota _original;
    private readonly bool _esNuevo;
    private readonly TipoActivo? _tipoExterno;

    public ActivoEditorViewModel(ActivoFlota original, TipoActivo? tipoExterno = null)
    {
        _original = original;
        _esNuevo = original.Id == 0;
        _tipoExterno = tipoExterno;

        if (tipoExterno is { } tipo)
        {
            _tipoSeleccionado = tipo;
            _esDeTerceros = true;
        }

        if (!_esNuevo)
        {
            _tipoSeleccionado = original.Tipo;
            Codigo = original.Codigo;
            Marca = original.Marca;
            Modelo = original.Modelo;
            AnioTexto = original.Anio == 0 ? string.Empty : original.Anio.ToString();
            Placa = original.Placa;
            Descripcion = original.Descripcion;
            Notas = original.Notas;
            EsDeTerceros = original.EsDeTerceros;
            Propietario = original.Propietario;
            LecturaTexto = (original.EsTransporte ? original.OdometroKm : original.HorometroHoras)
                ?.ToString("0.##", CultureInfo.CurrentCulture) ?? string.Empty;
        }
    }

    public override string Titulo => _tipoExterno is { } tipo
        ? $"Registrar {tipo.ToString().ToLowerInvariant()} de terceros"
        : _esNuevo ? "Nuevo activo de flota" : $"Editar {_original.Codigo}";

    public override double AnchoEditor => Ancho.Estandar;

    public IReadOnlyList<ActivoFlota> Tipos { get; } = Enum.GetValues<TipoActivo>()
        .Select(tipo => new ActivoFlota { Tipo = tipo }).ToList();

    /// <summary>El tipo queda fijo tras el alta.</summary>
    public bool PuedeCambiarTipo => _esNuevo && _tipoExterno is null;
    public bool PuedeCambiarPropiedad => _tipoExterno is null;

    private TipoActivo _tipoSeleccionado = TipoActivo.Cosechadora;
    public TipoActivo TipoSeleccionado
    {
        get => _tipoSeleccionado;
        set
        {
            if (!SetProperty(ref _tipoSeleccionado, value)) return;
            OnPropertyChanged(nameof(EsTransporte));
            OnPropertyChanged(nameof(MostrarLectura));
            OnPropertyChanged(nameof(EtiquetaLectura));
        }
    }

    public bool EsTransporte => ActivoFlota.EsVehiculoMotorizado(TipoSeleccionado) || TipoSeleccionado == TipoActivo.Remolque;
    public bool MostrarLectura => MostrarDatosPropios && TipoSeleccionado != TipoActivo.Remolque;

    public string EtiquetaLectura => EsTransporte ? "Odómetro (km)" : "Horómetro (h)";
    public string ReferenciaLectura => LecturaInstrumento.Referencia(_original);

    private bool _esDeTerceros;
    public bool EsDeTerceros
    {
        get => _esDeTerceros;
        set
        {
            if (!SetProperty(ref _esDeTerceros, value))
                return;
            OnPropertyChanged(nameof(MostrarDatosPropios));
            OnPropertyChanged(nameof(MostrarLectura));
        }
    }
    public bool MostrarDatosPropios => !EsDeTerceros;
    public string Propietario { get; set; } = string.Empty;

    private string _codigo = string.Empty;
    public string Codigo { get => _codigo; set => SetProperty(ref _codigo, value); }

    private string _marca = string.Empty;
    public string Marca { get => _marca; set => SetProperty(ref _marca, value); }

    private string _modelo = string.Empty;
    public string Modelo { get => _modelo; set => SetProperty(ref _modelo, value); }

    private string _anioTexto = string.Empty;
    public string AnioTexto { get => _anioTexto; set => SetProperty(ref _anioTexto, value); }

    private string _placa = string.Empty;
    public string Placa { get => _placa; set => SetProperty(ref _placa, value); }

    private string _descripcion = string.Empty;
    public string Descripcion { get => _descripcion; set => SetProperty(ref _descripcion, value); }

    private string _lecturaTexto = string.Empty;
    public string LecturaTexto { get => _lecturaTexto; set => SetProperty(ref _lecturaTexto, value); }

    private string _notas = string.Empty;
    public string Notas { get => _notas; set => SetProperty(ref _notas, value); }

    protected override bool Validar(out string? error)
    {
        var faltantes = new List<string>();

        if (MostrarDatosPropios && string.IsNullOrWhiteSpace(Codigo)) faltantes.Add("código");
        if (string.IsNullOrWhiteSpace(Marca)) faltantes.Add("marca");
        if (string.IsNullOrWhiteSpace(Modelo)) faltantes.Add("modelo");
        if (EsTransporte && string.IsNullOrWhiteSpace(Placa)) faltantes.Add("placa");
        if (EsDeTerceros && string.IsNullOrWhiteSpace(Propietario)) faltantes.Add("propietario");

        if (faltantes.Count > 0)
        {
            error = $"Complete los campos: {string.Join(", ", faltantes)}.";
            return false;
        }

        if (MostrarDatosPropios && AnioTexto.Trim().Length > 0 && !int.TryParse(AnioTexto.Trim(), out _))
        {
            error = "El año debe ser un número.";
            return false;
        }

        if (MostrarLectura)
        {
            if (string.IsNullOrWhiteSpace(LecturaTexto))
            {
                if (LecturaInstrumento.UltimaRegistrada(_original).HasValue)
                {
                    error = $"La lectura registrada no se puede borrar. {ReferenciaLectura}";
                    return false;
                }
            }
            else
            {
                if (!LecturaInstrumento.IntentarLeer(LecturaTexto, out var lectura))
                {
                    error = LecturaInstrumento.FormatoEsperado;
                    return false;
                }

                if (LecturaInstrumento.ErrorRegistro(_original, lectura) is { } errorLectura)
                {
                    error = errorLectura;
                    return false;
                }
            }
        }

        error = null;
        return true;
    }

    public override ActivoFlota ObtenerResultado()
    {
        var activo = _original.Clonar();

        activo.Tipo = TipoSeleccionado;
        activo.Marca = Marca.Trim();
        activo.Modelo = Modelo.Trim();
        activo.Placa = EsTransporte ? Placa.Trim().ToUpperInvariant() : string.Empty;
        activo.EsDeTerceros = EsDeTerceros;
        activo.Propietario = EsDeTerceros ? Propietario.Trim() : string.Empty;

        if (EsDeTerceros)
            return activo;

        activo.Codigo = Codigo.Trim();
        activo.Anio = int.TryParse(AnioTexto.Trim(), out var anio) ? anio : 0;
        activo.Descripcion = Descripcion.Trim();
        activo.Notas = Notas.Trim();

        if (MostrarLectura &&
            LecturaInstrumento.IntentarLeer(LecturaTexto, out var lectura))
        {
            if (EsTransporte) { activo.OdometroKm = lectura; activo.HorometroHoras = null; }
            else { activo.HorometroHoras = lectura; activo.OdometroKm = null; }
        }

        return activo;
    }
}
