using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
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
    private readonly RemesaService _servicio;
    private readonly NucleoColaboradorService _colaboradores;
    private readonly IServicioDialogo _dialogos;
    private DateTime _inicio;
    private LecturasRemesa _lecturas;

    public RemesaEditorViewModel(Remesa original,
                                 IFincaDataSource fincas,
                                 IPersonalCampoDataSource personal,
                                 IActivoFlotaDataSource flota,
                                 FlotaService gestionFlota,
                                 NucleoColaboradorService colaboradores,
                                 IServicioDialogo dialogos,
                                 SolicitudesDeCambio solicitudes,
                                 RemesaService servicio)
    {
        _original = original;
        _servicio = servicio;
        _colaboradores = colaboradores;
        _dialogos = dialogos;

        Fincas = [.. fincas.GetAll()];
        var activos = flota.GetAll().OrderBy(a => a.Codigo).ToArray();
        Vehiculos = [.. activos.Where(a => a.Tipo == TipoActivo.Chuto)];
        Remolques = [.. activos.Where(a => a.Tipo == TipoActivo.Remolque && a.Estado == EstadoActivo.Operativo)];
        Cosechadoras = [.. activos.Where(a => a.Tipo == TipoActivo.Cosechadora)];
        Tractores = [.. activos.Where(a => a.Tipo == TipoActivo.Tractor)];
        Alzadoras = [.. activos.Where(a => a.Tipo == TipoActivo.Alzadora)];
        Nucleos = [.. colaboradores.ObtenerOpciones()];
        NucleoCorte = SeleccionarNucleo(original.NucleoCorteCodigo);
        NucleoAlzaEmpuje = SeleccionarNucleo(original.NucleoAlzaEmpujeCodigo);
        NucleoTransporte = SeleccionarNucleo(original.NucleoTransporteCodigo);

        AgregarCosechadoraExternaCommand = CrearComandoRegistroExterno(TipoActivo.Cosechadora, Cosechadoras,
            activo => CosechadoraSeleccionada = activo);
        AgregarTractorExternoCommand = CrearComandoRegistroExterno(TipoActivo.Tractor, Tractores,
            activo => TractorSeleccionado = activo);
        AgregarAlzadoraExternaCommand = CrearComandoRegistroExterno(TipoActivo.Alzadora, Alzadoras,
            activo => AlzadoraSeleccionada = activo);
        AgregarChutoExternoCommand = CrearComandoRegistroExterno(TipoActivo.Chuto, Vehiculos,
            activo => VehiculoSeleccionado = activo);
        AgregarRemolqueExternoCommand = CrearComandoRegistroExterno(TipoActivo.Remolque, Remolques,
            activo => RemolqueSeleccionado = activo);
        AgregarNucleoCommand = new RelayCommand(() =>
        {
            var editor = new NucleoColaboradorEditorViewModel(colaboradores);
            if (dialogos.MostrarEditor(editor) && editor.Guardado is { } agregado)
                Nucleos.Add(agregado);
        }, () => colaboradores.PuedeRegistrar);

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

        ICommand CrearComandoRegistroExterno(TipoActivo tipo, ObservableCollection<ActivoFlota> opciones,
            Action<ActivoFlota> seleccionar) => new RelayCommand(() =>
        {
            if (solicitudes.RequierePeticion(Permisos.Flota.Crear))
            {
                solicitudes.Solicitar(Permisos.Flota.Crear, $"Registrar {tipo.ToString().ToLowerInvariant()} de terceros",
                    nameof(ActivoFlota), string.Empty, Titulo);
                return;
            }
            var editor = new ActivoEditorViewModel(new ActivoFlota { Estado = EstadoActivo.Operativo }, tipo);
            if (!dialogos.MostrarEditor(editor))
                return;
            ActivoFlota activo;
            try
            {
                activo = gestionFlota.Agregar(editor.ObtenerResultado());
            }
            catch (InvalidOperationException ex)
            {
                dialogos.Informar("Flota", ex.Message);
                return;
            }
            opciones.Add(activo);
            seleccionar(activo);
        }, () => solicitudes.PuedeIntentar(Permisos.Flota.Crear));
    }

    public bool EsEdicion => _original.Id != 0;
    public override string Titulo => EsEdicion ? $"Editar remesa Nº {_original.Id}" : "Nueva remesa de caña";
    public override string TextoAccion => "Guardar borrador";

    /// <summary>Son ~18 campos en dos columnas; con 420 px no entran.</summary>
    public override double AnchoEditor => Ancho.Amplio;

    // --- Catálogos ---
    public IReadOnlyList<Finca> Fincas { get; }
    public ObservableCollection<ActivoFlota> Vehiculos { get; }
    public ObservableCollection<ActivoFlota> Remolques { get; }
    public ObservableCollection<ActivoFlota> Cosechadoras { get; }
    public ObservableCollection<ActivoFlota> Tractores { get; }
    public ObservableCollection<ActivoFlota> Alzadoras { get; }
    public ObservableCollection<NucleoColaborador> Nucleos { get; }
    public ICommand AgregarCosechadoraExternaCommand { get; }
    public ICommand AgregarTractorExternoCommand { get; }
    public ICommand AgregarAlzadoraExternaCommand { get; }
    public ICommand AgregarChutoExternoCommand { get; }
    public ICommand AgregarRemolqueExternoCommand { get; }
    public ICommand AgregarNucleoCommand { get; }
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
        set
        {
            if (!SetProperty(ref _tipoCosecha, value))
                return;
            if (!EsCosechaMecanizada)
            {
                OperadorSeleccionado = null;
                CosechadoraSeleccionada = null;
            }
            OnPropertyChanged(nameof(EsCosechaMecanizada));
        }
    }

    public bool EsCosechaMecanizada => TipoCosechaSeleccionado == TipoCosecha.Mecanizada;

    private ActivoFlota? _tractor;
    public ActivoFlota? TractorSeleccionado
    {
        get => _tractor;
        set => SetProperty(ref _tractor, value);
    }

    private ActivoFlota? _cosechadora;
    public ActivoFlota? CosechadoraSeleccionada
    {
        get => _cosechadora;
        set => SetProperty(ref _cosechadora, value);
    }

    // --- Personal y vehículo ---
    private PersonalCampo? _operador;
    public PersonalCampo? OperadorSeleccionado
    {
        get => _operador;
        set => SetProperty(ref _operador, value);
    }

    private PersonalCampo? _tractorista;
    public PersonalCampo? TractoristaSeleccionado
    {
        get => _tractorista;
        set => SetProperty(ref _tractorista, value);
    }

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
        set => SetProperty(ref _vehiculo, value);
    }

    private ActivoFlota? _remolque;
    public ActivoFlota? RemolqueSeleccionado
    {
        get => _remolque;
        set => SetProperty(ref _remolque, value);
    }

    private PersonalCampo? _remesero;
    public PersonalCampo? RemeseroSeleccionado
    {
        get => _remesero;
        set => SetProperty(ref _remesero, value);
    }

    public NucleoColaborador? NucleoCorte { get; set; }
    public NucleoColaborador? NucleoAlzaEmpuje { get; set; }

    private bool _usaAlzadora;
    public bool UsaAlzadora
    {
        get => _usaAlzadora;
        set
        {
            if (SetProperty(ref _usaAlzadora, value) && !value)
                AlzadoraSeleccionada = null;
        }
    }

    private ActivoFlota? _alzadora;
    public ActivoFlota? AlzadoraSeleccionada
    {
        get => _alzadora;
        set => SetProperty(ref _alzadora, value);
    }

    public NucleoColaborador? NucleoTransporte { get; set; }

    private NucleoColaborador? SeleccionarNucleo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;
        var opcion = Nucleos.FirstOrDefault(n => string.Equals(n.CodigoCam, codigo, StringComparison.OrdinalIgnoreCase));
        if (opcion is not null)
            return opcion;
        var historico = new NucleoColaborador { CodigoCam = codigo, Nombre = "Registrado en la remesa" };
        Nucleos.Add(historico);
        return historico;
    }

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

        if (EsCosechaMecanizada)
        {
            OperadorSeleccionado = Operadores.FirstOrDefault(p => p.Id == remesa.OperadorId);
            CosechadoraSeleccionada = Cosechadoras.FirstOrDefault(a => a.Id == remesa.CosechadoraId);
        }
        TractoristaSeleccionado = Tractoristas.FirstOrDefault(p => p.Id == remesa.TractoristaId);
        TractorSeleccionado = Tractores.FirstOrDefault(a => a.Id == remesa.TractorId);
        UsaAlzadora = remesa.AlzadoraId.HasValue;
        AlzadoraSeleccionada = Alzadoras.FirstOrDefault(a => a.Id == remesa.AlzadoraId);
        ChoferSeleccionado = Choferes.FirstOrDefault(p => p.Id == remesa.ChoferId);
        VehiculoSeleccionado = Vehiculos.FirstOrDefault(v => v.Id == remesa.VehiculoId);
        RemolqueSeleccionado = Remolques.FirstOrDefault(r => r.Id == remesa.RemolqueId);
        RemeseroSeleccionado = Remeseros.FirstOrDefault(p => p.Id == remesa.RemeseroId);

        if (remesa.InicioCarga != default)
        {
            InicioCargaFecha = remesa.InicioCarga.Date;
            InicioCargaHora = remesa.InicioCarga.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }

    protected override bool Validar(out string? error)
    {
        if (EsCosechaMecanizada && CosechadoraSeleccionada is null)
        {
            error = "Seleccione la cosechadora de la remesa.";
            return false;
        }

        if (TractorSeleccionado is null)
        {
            error = "Seleccione el tractor de la remesa.";
            return false;
        }

        if (UsaAlzadora && AlzadoraSeleccionada is null)
        {
            error = "Seleccione la alzadora de la remesa.";
            return false;
        }

        if (VehiculoSeleccionado is null)
        {
            error = "Seleccione el chuto de la remesa.";
            return false;
        }

        if (RemolqueSeleccionado is null)
        {
            error = "Seleccione el remolque de la remesa.";
            return false;
        }

        if (InicioCargaFecha is null ||
            !TimeSpan.TryParseExact(InicioCargaHora?.Trim(), FormatoHora, CultureInfo.InvariantCulture, out var hora))
        {
            error = "Indique la fecha y la hora de inicio de carga (formato HH:mm).";
            return false;
        }

        _inicio = InicioCargaFecha.Value.Date + hora;
        try
        {
            var remesa = ObtenerResultado();
            var servicios = _servicio.ServiciosParaConfirmacion(remesa);
            var anteriores = EsEdicion
                ? _colaboradores.ResolverServiciosPropios(_original) ?? ServiciosPropios.Ninguno
                : ServiciosPropios.Ninguno;
            var editor = new LecturasRemesaEditorViewModel(remesa, servicios, _servicio, finales: false,
                _original, anteriores);
            error = null;
            if (!editor.Capturar(_dialogos))
                return false;

            _lecturas = editor.Lecturas;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
            return false;
        }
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
        remesa.CosechadoraId = EsCosechaMecanizada ? CosechadoraSeleccionada?.Id : null;
        remesa.TractorId = TractorSeleccionado?.Id;
        remesa.AlzadoraId = UsaAlzadora ? AlzadoraSeleccionada?.Id : null;

        if (!EsCosechaMecanizada)
        {
            remesa.OperadorId = 0;
            remesa.OperadorNombre = string.Empty;
            remesa.OperadorNucleoCodigo = string.Empty;
        }
        else if (OperadorSeleccionado is { } operador)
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
        remesa.RemolqueId = RemolqueSeleccionado!.Id;
        remesa.RemolquePlaca = RemolqueSeleccionado.Placa;
        remesa.OdometroInicioKm = _lecturas.Chuto;
        remesa.HorometroInicioCosechadora = _lecturas.Cosechadora;
        remesa.HorometroInicioTractor = _lecturas.Tractor;
        remesa.HorometroInicioAlzadora = _lecturas.Alzadora;

        if (RemeseroSeleccionado is { } remesero)
        {
            remesa.RemeseroId = remesero.Id;
            remesa.RemeseroNombre = remesero.Nombre;
        }

        remesa.NucleoCorteCodigo = NucleoCorte?.CodigoCam ?? string.Empty;
        remesa.NucleoAlzaEmpujeCodigo = NucleoAlzaEmpuje?.CodigoCam ?? string.Empty;
        remesa.NucleoTransporteCodigo = NucleoTransporte?.CodigoCam ?? string.Empty;

        remesa.InicioCarga = _inicio;

        return remesa;
    }
}
