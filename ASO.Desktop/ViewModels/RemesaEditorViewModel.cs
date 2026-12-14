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
                                 IEmpleadoDataSource personal,
                                 IActivoFlotaDataSource flota,
                                 NucleoColaboradorService colaboradores,
                                 IServicioDialogo dialogos,
                                 RemesaService servicio)
    {
        _original = original;
        _servicio = servicio;
        _colaboradores = colaboradores;
        _dialogos = dialogos;

        Fincas = [.. fincas.GetAll()];
        var todosLosActivos = flota.GetAll().OrderBy(a => a.Codigo).ToArray();
        var activos = todosLosActivos.Where(a => !a.EsDeTerceros).ToArray();
        Vehiculos = [.. activos.Where(a => ActivoFlota.EsVehiculoMotorizado(a.Tipo))];
        Remolques = [.. activos.Where(a => a.Tipo == TipoActivo.Remolque && a.Estado == EstadoActivo.Operativo)];
        Cosechadoras = [.. activos.Where(a => a.Tipo == TipoActivo.Cosechadora)];
        Tractores = [.. activos.Where(a => a.Tipo == TipoActivo.Tractor)];
        Alzadoras = [.. activos.Where(a => a.Tipo == TipoActivo.Alzadora)];
        Nucleos = [.. colaboradores.ObtenerOpciones()];

        var propios = personal.GetAll().Where(p => p.Activo).OrderBy(p => p.Nombre).ToArray();
        var operadores = propios.Where(p => p.Roles.HasFlag(RolEmpleado.Operador)).ToArray();
        OperadorCosechadora = new(operadores, p => p.Nombre);
        OperadorTractor = new(operadores, p => p.Nombre);
        OperadorAlzadora = new(operadores, p => p.Nombre);
        Chofer = new(propios.Where(p => p.Roles.HasFlag(RolEmpleado.Chofer)), p => p.Nombre);
        Remesero = new(propios.Where(p => p.Roles.HasFlag(RolEmpleado.Remesero)), p => p.Nombre);
        Supervisor = new(propios.Where(p => p.Roles.HasFlag(RolEmpleado.Supervisor)), p => p.Nombre);
        Cosechadora = new(Cosechadoras, a => a.Etiqueta, 30);
        Tractor = new(Tractores, a => a.Etiqueta, 30);
        Alzadora = new(Alzadoras, a => a.Etiqueta, 30);
        Vehiculo = new(Vehiculos, a => a.EtiquetaTransporte, 20);
        Remolque = new(Remolques, a => a.Etiqueta, 20);

        Vehiculo.PropertyChanged += (_, _) => OnPropertyChanged(nameof(MostrarRemolques));
        NucleoCorte = SeleccionarNucleo(original.NucleoCorteCodigo);
        NucleoAlzaEmpuje = SeleccionarNucleo(original.NucleoAlzaEmpujeCodigo);
        NucleoTransporte = SeleccionarNucleo(original.NucleoTransporteCodigo);

        AgregarRemolqueCommand = new RelayCommand(() =>
        {
            var placa = Remolque.EsExterno ? Remolque.Texto.Trim() : Remolque.Seleccion?.Placa;
            if (string.IsNullOrWhiteSpace(placa))
                return;
            RemolquesAsignados.Add(new RemolqueRemesa { ActivoId = Remolque.Id, Placa = placa });
            Remolque.Seleccion = null;
            Remolque.Texto = string.Empty;
        }, () => MostrarRemolques && (Remolque.EsExterno ? Remolque.TieneTexto &&
            !RemolquesAsignados.Any(r => r.Placa.Equals(Remolque.Texto.Trim(), StringComparison.OrdinalIgnoreCase))
            : Remolque.Seleccion is { } remolque && !RemolquesAsignados.Any(r => r.ActivoId == remolque.Id)));

        QuitarRemolqueCommand = new RelayCommand(() =>
        {
            if (RemolqueAsignadoSeleccionado is { } remolque)
                RemolquesAsignados.Remove(remolque);
        }, () => RemolqueAsignadoSeleccionado is not null);
        AgregarNucleoCommand = new RelayCommand(() =>
        {
            var editor = new NucleoColaboradorEditorViewModel(colaboradores);
            if (dialogos.MostrarEditor(editor) && editor.Guardado is { } agregado)
                Nucleos.Add(agregado);
        }, () => colaboradores.PuedeRegistrar);

        if (EsEdicion)
        {
            CargarDesde(original, todosLosActivos);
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
    public ObservableCollection<ActivoFlota> Vehiculos { get; }
    public ObservableCollection<ActivoFlota> Remolques { get; }
    public ObservableCollection<RemolqueRemesa> RemolquesAsignados { get; } = [];
    public ObservableCollection<ActivoFlota> Cosechadoras { get; }
    public ObservableCollection<ActivoFlota> Tractores { get; }
    public ObservableCollection<ActivoFlota> Alzadoras { get; }
    public ObservableCollection<NucleoColaborador> Nucleos { get; }
    public ICommand AgregarRemolqueCommand { get; }
    public ICommand QuitarRemolqueCommand { get; }
    public ICommand AgregarNucleoCommand { get; }
    public AsignacionRemesa<Empleado> OperadorCosechadora { get; }
    public AsignacionRemesa<Empleado> OperadorTractor { get; }
    public AsignacionRemesa<Empleado> OperadorAlzadora { get; }
    public AsignacionRemesa<Empleado> Chofer { get; }
    public AsignacionRemesa<Empleado> Remesero { get; }
    public AsignacionRemesa<Empleado> Supervisor { get; }
    public AsignacionRemesa<ActivoFlota> Cosechadora { get; }
    public AsignacionRemesa<ActivoFlota> Tractor { get; }
    public AsignacionRemesa<ActivoFlota> Alzadora { get; }
    public AsignacionRemesa<ActivoFlota> Vehiculo { get; }
    public AsignacionRemesa<ActivoFlota> Remolque { get; }
    public TipoActivo[] TiposVehiculo { get; } = [TipoActivo.Chuto, TipoActivo.CamionRigido];
    public TipoActivo TipoVehiculoExterno { get; set; } = TipoActivo.Chuto;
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
            OnPropertyChanged(nameof(EsCosechaMecanizada));
        }
    }

    public bool EsCosechaMecanizada => TipoCosechaSeleccionado == TipoCosecha.Mecanizada;

    public bool MostrarRemolques => Vehiculo.Id.HasValue || Vehiculo.TieneTexto;
    public RemolqueRemesa? RemolqueAsignadoSeleccionado { get; set; }

    private NucleoColaborador? _nucleoCorte, _nucleoAlzaEmpuje, _nucleoTransporte;
    public NucleoColaborador? NucleoCorte
    {
        get => _nucleoCorte;
        set { if (SetProperty(ref _nucleoCorte, value)) ActualizarOpcionesExternas(); }
    }
    public NucleoColaborador? NucleoAlzaEmpuje
    {
        get => _nucleoAlzaEmpuje;
        set { if (SetProperty(ref _nucleoAlzaEmpuje, value)) ActualizarOpcionesExternas(); }
    }
    public NucleoColaborador? NucleoTransporte
    {
        get => _nucleoTransporte;
        set { if (SetProperty(ref _nucleoTransporte, value)) ActualizarOpcionesExternas(); }
    }

    private void ActualizarOpcionesExternas()
    {
        var propio = Nucleos.FirstOrDefault()?.CodigoCam;
        bool EsOtro(NucleoColaborador? nucleo) => nucleo is not null &&
            !string.Equals(nucleo.CodigoCam, propio, StringComparison.OrdinalIgnoreCase);
        OperadorCosechadora.PermitirExterno = Cosechadora.PermitirExterno = EsOtro(NucleoCorte);
        OperadorTractor.PermitirExterno = OperadorAlzadora.PermitirExterno =
            Tractor.PermitirExterno = Alzadora.PermitirExterno = EsOtro(NucleoAlzaEmpuje);
        Chofer.PermitirExterno = Vehiculo.PermitirExterno = Remolque.PermitirExterno = EsOtro(NucleoTransporte);
        Remesero.PermitirExterno = Supervisor.PermitirExterno =
            EsOtro(NucleoCorte) || EsOtro(NucleoAlzaEmpuje) || EsOtro(NucleoTransporte);
    }

    private bool _usaAlzadora;
    public bool UsaAlzadora
    {
        get => _usaAlzadora;
        set => SetProperty(ref _usaAlzadora, value);
    }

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

    private void CargarDesde(Remesa remesa, IReadOnlyList<ActivoFlota> activos)
    {
        FincaSeleccionada = Fincas.FirstOrDefault(f => f.Id == remesa.FincaId);
        LoteSeleccionado = Lotes.FirstOrDefault(l => l.Nombre == remesa.LoteNombre);
        TablonSeleccionado = Tablones.FirstOrDefault(t => t.Nombre == remesa.TablonNombre);
        TipoCosechaSeleccionado = remesa.TipoCosecha;

        OperadorCosechadora.Cargar(remesa.EmpleadoCosechadoraId, remesa.OperadorNombre);
        OperadorTractor.Cargar(remesa.EmpleadoTractorId, remesa.TractoristaNombre);
        OperadorAlzadora.Cargar(remesa.EmpleadoAlzadoraId, remesa.OperadorAlzadoraNombre);
        Chofer.Cargar(remesa.EmpleadoChoferId, remesa.ChoferNombre);
        Remesero.Cargar(remesa.EmpleadoRemeseroId, remesa.RemeseroNombre);
        Supervisor.Cargar(remesa.EmpleadoSupervisorId, remesa.SupervisorNombre);
        Cosechadora.Cargar(remesa.CosechadoraId, remesa.CosechadoraCodigo);
        Tractor.Cargar(remesa.TractorId, remesa.TractorCodigo);
        UsaAlzadora = remesa.AlzadoraId.HasValue || !string.IsNullOrWhiteSpace(remesa.AlzadoraCodigo);
        Alzadora.Cargar(remesa.AlzadoraId, remesa.AlzadoraCodigo);
        Vehiculo.Cargar(remesa.VehiculoId, remesa.VehiculoPlaca);
        TipoVehiculoExterno = remesa.TipoVehiculo;

        foreach (var asignado in remesa.Remolques.OrderBy(r => r.Posicion))
        {
            var id = Remolque.PermitirExterno && activos.Any(a => a.Id == asignado.ActivoId && a.EsDeTerceros)
                ? null : asignado.ActivoId;
            RemolquesAsignados.Add(new RemolqueRemesa { ActivoId = id, Placa = asignado.Placa });
        }

        if (remesa.InicioCarga != default)
        {
            InicioCargaFecha = remesa.InicioCarga.Date;
            InicioCargaHora = remesa.InicioCarga.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
    }

    protected override bool Validar(out string? error)
    {
        if (EsCosechaMecanizada && !Cosechadora.Indicada)
        {
            error = "Seleccione la cosechadora de la remesa.";
            return false;
        }

        if (!Tractor.Indicada)
        {
            error = "Seleccione el tractor de la remesa.";
            return false;
        }

        if (UsaAlzadora && !Alzadora.Indicada)
        {
            error = "Seleccione la alzadora de la remesa.";
            return false;
        }

        if (!Vehiculo.Indicada)
        {
            error = "Seleccione el chuto o camión rígido de la remesa.";
            return false;
        }

        if (new[] { OperadorCosechadora, OperadorTractor, OperadorAlzadora, Chofer, Remesero, Supervisor }
            .Any(campo => campo.EsExterno && !campo.TieneTexto))
        {
            error = "Escriba el nombre de cada persona marcada como externa.";
            return false;
        }
        if (!Remolque.PermitirExterno && RemolquesAsignados.Any(r => r.ActivoId is null))
        {
            error = "Quite los remolques externos si el transporte lo presta nuestro núcleo.";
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
        remesa.CosechadoraId = EsCosechaMecanizada ? Cosechadora.Id : null;
        remesa.CosechadoraCodigo = EsCosechaMecanizada ? Cosechadora.Identificacion : null;
        remesa.TractorId = Tractor.Id;
        remesa.TractorCodigo = Tractor.Identificacion;
        remesa.AlzadoraId = UsaAlzadora ? Alzadora.Id : null;
        remesa.AlzadoraCodigo = UsaAlzadora ? Alzadora.Identificacion : null;

        remesa.EmpleadoCosechadoraId = EsCosechaMecanizada ? OperadorCosechadora.Id : null;
        remesa.OperadorNombre = EsCosechaMecanizada ? OperadorCosechadora.Identificacion : string.Empty;
        remesa.EmpleadoTractorId = OperadorTractor.Id;
        remesa.TractoristaNombre = OperadorTractor.Identificacion;
        remesa.EmpleadoAlzadoraId = UsaAlzadora ? OperadorAlzadora.Id : null;
        remesa.OperadorAlzadoraNombre = UsaAlzadora ? OperadorAlzadora.Identificacion : string.Empty;
        remesa.EmpleadoChoferId = Chofer.Id;
        remesa.ChoferNombre = Chofer.Identificacion;
        remesa.EmpleadoRemeseroId = Remesero.Id;
        remesa.RemeseroNombre = Remesero.Identificacion;
        remesa.EmpleadoSupervisorId = Supervisor.Id;
        remesa.SupervisorNombre = Supervisor.Identificacion;

        remesa.VehiculoId = Vehiculo.Id ?? 0;
        remesa.TipoVehiculo = Vehiculo.EsExterno ? TipoVehiculoExterno : Vehiculo.Seleccion!.Tipo;
        remesa.VehiculoPlaca = Vehiculo.EsExterno ? Vehiculo.Identificacion : Vehiculo.Seleccion!.Placa;
        remesa.NucleoTransporteNombre = NucleoTransporte?.Nombre ?? string.Empty;
        remesa.Remolques = RemolquesAsignados.Select((r, i) => new RemolqueRemesa
        {
            ActivoId = r.ActivoId, Placa = r.Placa, Posicion = i + 1
        }).ToList();
        remesa.OdometroInicioKm = _lecturas.Vehiculo;
        remesa.HorometroInicioCosechadora = _lecturas.Cosechadora;
        remesa.HorometroInicioTractor = _lecturas.Tractor;
        remesa.HorometroInicioAlzadora = _lecturas.Alzadora;

        remesa.NucleoCorteCodigo = NucleoCorte?.CodigoCam ?? string.Empty;
        remesa.NucleoAlzaEmpujeCodigo = NucleoAlzaEmpuje?.CodigoCam ?? string.Empty;
        remesa.NucleoTransporteCodigo = NucleoTransporte?.CodigoCam ?? string.Empty;

        remesa.InicioCarga = _inicio;

        return remesa;
    }
}
