using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Alta y edición del borrador de una remesa de caña.
/// </summary>
public sealed class RemesaEditorViewModel : CrudEditorViewModelBase<Remesa>
{
    private const string FormatoHora = @"hh\:mm";

    private readonly Remesa _original;
    private DateTime _inicio;

    public RemesaEditorViewModel(Remesa original,
                                 IFincaDataSource fincas,
                                 IPersonalCampoDataSource personal,
                                 IActivoFlotaDataSource flota)
    {
        _original = original;

        Fincas = [.. fincas.GetAll()];
        Vehiculos = [.. flota.GetAll().Where(a => a.EsTransporte).OrderBy(a => a.Codigo)];

        var todoElPersonal = personal.GetAll().ToList();
        Operadores = [.. todoElPersonal.Where(p => p.Rol == RolCampo.Operador)];
        Tractoristas = [.. todoElPersonal.Where(p => p.Rol == RolCampo.Tractorista)];
        Choferes = [.. todoElPersonal.Where(p => p.Rol == RolCampo.Chofer)];
        Remeseros = [.. todoElPersonal.Where(p => p.Rol == RolCampo.Remesero)];

        if (EsEdicion)
        {
            CargarDesde(original);
        }
        else
        {
            var ahora = DateTime.Now;
            InicioCargaFecha = ahora.Date;
            InicioCargaHora = ahora.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }

    public bool EsEdicion => _original.Id != 0;
    public override string Titulo => EsEdicion ? $"Editar remesa Nº {_original.Id}" : "Nueva remesa de caña";
    public override string TextoAccion => "Guardar borrador";

    /// <summary>Son ~18 campos en dos columnas; con 420 px no entran.</summary>
    public override double AnchoEditor => Ancho.Amplio;

    // --- Catálogos ---
    public IReadOnlyList<Finca> Fincas { get; }
    /// <summary>Solo camiones y chutos: el catalogo de flota tambien trae maquinas de campo.</summary>
    public IReadOnlyList<ActivoFlota> Vehiculos { get; }
    public IReadOnlyList<PersonalCampo> Operadores { get; }
    public IReadOnlyList<PersonalCampo> Tractoristas { get; }
    public IReadOnlyList<PersonalCampo> Choferes { get; }
    public IReadOnlyList<PersonalCampo> Remeseros { get; }
    public IReadOnlyList<TipoCosecha> TiposCosecha { get; } = [TipoCosecha.Manual, TipoCosecha.Mecanizada];

    // --- Ubicación (cascada finca → lote → tablón) ---
    public ObservableCollection<Lote> Lotes { get; } = [];
    public ObservableCollection<Tablon> Tablones { get; } = [];

    private Finca? _fincaSeleccionada;
    public Finca? FincaSeleccionada
    {
        get => _fincaSeleccionada;
        set
        {
            if (!SetProperty(ref _fincaSeleccionada, value)) return;

            Lotes.Clear();
            Tablones.Clear();
            LoteSeleccionado = null;

            foreach (var lote in value?.Lotes ?? [])
                Lotes.Add(lote);
        }
    }

    private Lote? _loteSeleccionado;
    public Lote? LoteSeleccionado
    {
        get => _loteSeleccionado;
        set
        {
            if (!SetProperty(ref _loteSeleccionado, value)) return;

            Tablones.Clear();
            TablonSeleccionado = null;

            foreach (var tablon in value?.Tablones ?? [])
                Tablones.Add(tablon);
        }
    }

    private Tablon? _tablonSeleccionado;
    public Tablon? TablonSeleccionado
    {
        get => _tablonSeleccionado;
        set => SetProperty(ref _tablonSeleccionado, value);
    }

    private TipoCosecha _tipoCosecha = TipoCosecha.Mecanizada;
    public TipoCosecha TipoCosechaSeleccionado
    {
        get => _tipoCosecha;
        set => SetProperty(ref _tipoCosecha, value);
    }

    // --- Personal y vehículo ---
    private PersonalCampo? _operador;
    public PersonalCampo? OperadorSeleccionado
    {
        get => _operador;
        set
        {
            if (SetProperty(ref _operador, value))
                OnPropertyChanged(nameof(OperadorNucleoCodigo));
        }
    }

    /// <summary>C.O.D del operador: se deriva del catálogo, no se teclea.</summary>
    public string OperadorNucleoCodigo => OperadorSeleccionado?.NucleoCodigo ?? "—";

    private PersonalCampo? _tractorista;
    public PersonalCampo? TractoristaSeleccionado
    {
        get => _tractorista;
        set
        {
            if (SetProperty(ref _tractorista, value))
                OnPropertyChanged(nameof(TractoristaNucleoCodigo));
        }
    }

    public string TractoristaNucleoCodigo => TractoristaSeleccionado?.NucleoCodigo ?? "—";

    private PersonalCampo? _chofer;
    public PersonalCampo? ChoferSeleccionado
    {
        get => _chofer;
        set => SetProperty(ref _chofer, value);
    }

    private ActivoFlota? _vehiculo;
    public ActivoFlota? VehiculoSeleccionado
    {
        get => _vehiculo;
        set { if (SetProperty(ref _vehiculo, value)) OdometroTexto = string.Empty; }
    }

    private string _odometroTexto = string.Empty;
    private decimal? _odometro;
    public string OdometroTexto
    {
        get => _odometroTexto;
        set => SetProperty(ref _odometroTexto, value);
    }

    private PersonalCampo? _remesero;
    public PersonalCampo? RemeseroSeleccionado
    {
        get => _remesero;
        set => SetProperty(ref _remesero, value);
    }

    /// <summary>
    /// C.O.D del núcleo, solo para mostrarlo. No se elige: una instalación atiende a un solo
    /// núcleo y los tres servicios de la remesa (corte, alza y empuje, transporte) los presta
    /// ese mismo núcleo.
    /// </summary>
    public string NucleoCodigo => Ambito.Actual?.CodigoCam ?? "—";

    public string NucleoNombre => Ambito.Actual?.Nombre ?? string.Empty;

    // --- Tiempos de carga (WPF no trae selector de hora: fecha + "HH:mm") ---
    private DateTime? _inicioCargaFecha;
    public DateTime? InicioCargaFecha
    {
        get => _inicioCargaFecha;
        set => SetProperty(ref _inicioCargaFecha, value);
    }

    private string _inicioCargaHora = string.Empty;
    public string InicioCargaHora
    {
        get => _inicioCargaHora;
        set => SetProperty(ref _inicioCargaHora, value);
    }

    private void CargarDesde(Remesa remesa)
    {
        FincaSeleccionada = Fincas.FirstOrDefault(f => f.Id == remesa.FincaId);
        LoteSeleccionado = Lotes.FirstOrDefault(l => l.Nombre == remesa.LoteNombre);
        TablonSeleccionado = Tablones.FirstOrDefault(t => t.Nombre == remesa.TablonNombre);
        TipoCosechaSeleccionado = remesa.TipoCosecha;

        OperadorSeleccionado = Operadores.FirstOrDefault(p => p.Id == remesa.OperadorId);
        TractoristaSeleccionado = Tractoristas.FirstOrDefault(p => p.Id == remesa.TractoristaId);
        ChoferSeleccionado = Choferes.FirstOrDefault(p => p.Id == remesa.ChoferId);
        VehiculoSeleccionado = Vehiculos.FirstOrDefault(v => v.Id == remesa.VehiculoId);
        OdometroTexto = remesa.OdometroInicioKm?.ToString("0.##") ?? string.Empty;
        RemeseroSeleccionado = Remeseros.FirstOrDefault(p => p.Id == remesa.RemeseroId);

        if (remesa.InicioCarga != default)
        {
            InicioCargaFecha = remesa.InicioCarga.Date;
            InicioCargaHora = remesa.InicioCarga.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }

    protected override bool Validar(out string? error)
    {
        if (VehiculoSeleccionado is null)
        {
            error = "Seleccione la gandola de la remesa.";
            return false;
        }

        if (InicioCargaFecha is null ||
            !TimeSpan.TryParseExact(InicioCargaHora?.Trim(), FormatoHora, CultureInfo.InvariantCulture, out var hora))
        {
            error = "Indique la fecha y la hora de inicio de carga (formato HH:mm).";
            return false;
        }

        _odometro = null;
        if (EsEdicion && !string.IsNullOrWhiteSpace(OdometroTexto))
        {
            if (!OdometroRemesa.TryLeer(OdometroTexto, out var lectura))
            {
                error = OdometroRemesa.FormatoEsperado;
                return false;
            }

            _odometro = lectura;
        }

        _inicio = InicioCargaFecha.Value.Date + hora;
        error = null;
        return true;
    }

    public override Remesa ObtenerResultado()
    {
        // Se parte del original para conservar Id, estado, auditoría y los datos de recepción.
        var remesa = _original.Clonar();

        if (FincaSeleccionada is { } finca)
        {
            var mismaFinca = finca.Id == remesa.FincaId;
            var lote = LoteSeleccionado?.Nombre ?? (mismaFinca ? remesa.LoteNombre : string.Empty);
            remesa.TablonNombre = TablonSeleccionado?.Nombre ??
                (mismaFinca && lote == remesa.LoteNombre ? remesa.TablonNombre : string.Empty);
            remesa.FincaId = finca.Id;
            remesa.FincaCodigoCam = finca.CodigoCam;
            remesa.FincaNombre = finca.Nombre;
            remesa.LoteNombre = lote;
        }
        remesa.TipoCosecha = TipoCosechaSeleccionado;

        if (OperadorSeleccionado is { } operador)
        {
            remesa.OperadorId = operador.Id;
            remesa.OperadorNombre = operador.Nombre;
            remesa.OperadorNucleoCodigo = operador.NucleoCodigo;
        }

        if (TractoristaSeleccionado is { } tractorista)
        {
            remesa.TractoristaId = tractorista.Id;
            remesa.TractoristaNombre = tractorista.Nombre;
            remesa.TractoristaNucleoCodigo = tractorista.NucleoCodigo;
        }

        if (ChoferSeleccionado is { } chofer)
        {
            remesa.ChoferId = chofer.Id;
            remesa.ChoferNombre = chofer.Nombre;
        }

        remesa.VehiculoId = VehiculoSeleccionado!.Id;
        remesa.VehiculoPlaca = VehiculoSeleccionado.Placa;
        remesa.OdometroInicioKm = _odometro;

        if (RemeseroSeleccionado is { } remesero)
        {
            remesa.RemeseroId = remesero.Id;
            remesa.RemeseroNombre = remesero.Nombre;
        }

        // Los tres servicios los presta el núcleo de la instalación; se estampan como texto
        // para que la remesa conserve el C.O.D con el que se emitió.
        var codigoCam = Ambito.Actual?.CodigoCam;
        if (!string.IsNullOrWhiteSpace(codigoCam))
        {
            remesa.NucleoCorteCodigo = codigoCam;
            remesa.NucleoAlzaEmpujeCodigo = codigoCam;
            remesa.NucleoTransporteCodigo = codigoCam;
        }

        remesa.InicioCarga = _inicio;

        return remesa;
    }
}
