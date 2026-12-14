using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;
using ASO.Desktop.Configuration;
using System.Globalization;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Registro de un mantenimiento realizado. La entidad resultante pasa por
/// <see cref="MantenimientoService.Registrar"/>, que aplica las reglas de negocio; aquí solo se
/// valida el formulario.
/// </summary>
public sealed class MantenimientoEditorViewModel : CrudEditorViewModelBase<MantenimientoRegistro>
{
    private const string FormatoHora = @"hh\:mm";

    private readonly MantenimientoRegistro _original;
    private readonly IRemesaDataSource _remesas;
    private readonly BancoService _banco;
    private readonly IServicioDialogo _dialogos;

    public MantenimientoEditorViewModel(MantenimientoRegistro original,
                                        IReadOnlyList<ActivoFlota> activos,
                                        IRemesaDataSource remesas,
                                        BancoService banco,
                                        IServicioDialogo dialogos,
                                        ActivoFlota? preseleccionado = null,
                                        string? descripcionSugerida = null)
    {
        _original = original;
        _remesas = remesas;
        _banco = banco;
        _dialogos = dialogos;

        Activos = [.. activos.Where(a => !a.EsDeTerceros)];
        Empleados = DataSourceFactory.CrearEmpleados().GetAll().Where(e => e.Activo)
            .OrderBy(e => e.Nombre).ToArray();
        _articulos = new(() => DataSourceFactory.CrearInventario().GetAll()
            .Where(a => a.AdmiteDestinoFlota).OrderBy(a => a.Nombre).ToArray());
        AgregarArticuloCommand = new RelayCommand(AgregarArticulo);
        QuitarArticuloCommand = new RelayCommand(() =>
        {
            if (ArticuloCargado is { } articulo)
                ArticulosCargados.Remove(articulo);
        });
        _fecha = DateTime.Today;
        _tasaCosto = ReferenciaMonetaria.DeFecha(_fecha.Value);
        CuentaPorPagar.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ReferenciaCostoTexto));
        _hora = DateTime.Now.ToString(FormatoHora, CultureInfo.InvariantCulture);

        if (descripcionSugerida is not null)
        {
            _descripcion = descripcionSugerida;
            _tipoSeleccionado = TipoMantenimiento.Preventivo;
        }

        if (preseleccionado is not null)
            ActivoSeleccionado = Activos.FirstOrDefault(a => a.Id == preseleccionado.Id);
    }

    public override string Titulo => "Registrar mantenimiento";

    public override double AnchoEditor => Ancho.Estandar;
    public const string Interno = "Interno";
    public const string ExternoCredito = "Externo · por pagar";
    public const string ExternoDirecto = "Externo · pagar ahora";
    public string[] Modalidades { get; } = [Interno, ExternoCredito, ExternoDirecto];

    private string _modalidad = Interno;
    public string Modalidad
    {
        get => _modalidad;
        set
        {
            if (!SetProperty(ref _modalidad, value))
                return;
            OnPropertyChanged(nameof(EsInterno));
            OnPropertyChanged(nameof(EsCredito));
            OnPropertyChanged(nameof(EtiquetaCosto));
            OnPropertyChanged(nameof(ReferenciaCostoTexto));
        }
    }

    public bool EsInterno => Modalidad == Interno;
    public bool EsCredito => Modalidad == ExternoCredito;
    public string EtiquetaCosto => EsInterno ? "Extra de mano de obra (USD, opcional)" : "Costo del servicio (USD)";
    public CompraDirectaEditorViewModel CuentaPorPagar { get; } = new(soloCuentas: true);
    private TasaBcvDia? _tasaCosto;
    private decimal CostoTotal => ParseOpcional(CostoManoObraTexto) ?? 0;
    public CompraDirecta? Compra => EsCredito ? CuentaPorPagar.Obtener(CostoTotal) : null;
    public AsientoBanco? Pago { get; private set; }
    public string ReferenciaCostoTexto => CostoTotal > 0
        ? Dinero.ConReferencia(CostoTotal, Moneda.USD, _tasaCosto?.Valor, _tasaCosto?.Fecha)
        : string.Empty;

    public IReadOnlyList<Empleado> Empleados { get; }
    public Empleado? EmpleadoSeleccionado { get; set; }
    private readonly Lazy<IReadOnlyList<InventoryItem>> _articulos;
    public IReadOnlyList<InventoryItem> Articulos => _articulos.Value;
    public InventoryItem? ArticuloSeleccionado { get; set; }

    private string _cantidadArticulo = string.Empty;
    public string CantidadArticulo
    {
        get => _cantidadArticulo;
        set => SetProperty(ref _cantidadArticulo, value);
    }

    public ObservableCollection<ArticuloDeMantenimiento> ArticulosCargados { get; } = [];
    public ArticuloDeMantenimiento? ArticuloCargado { get; set; }
    public ICommand AgregarArticuloCommand { get; }
    public ICommand QuitarArticuloCommand { get; }

    private void AgregarArticulo()
    {
        if (ArticuloSeleccionado is not { } articulo || ParseOpcional(CantidadArticulo) is not { } cantidad ||
            cantidad <= 0 || cantidad >= 10_000_000_000_000_000m || cantidad != Dinero.Redondear(cantidad))
        {
            ErrorValidacion = "Selecciona un artículo e indica una cantidad positiva con hasta dos decimales.";
            return;
        }

        ArticulosCargados.Add(new ArticuloDeMantenimiento(articulo.Codigo, articulo.Nombre, cantidad, articulo.Unidad));
        CantidadArticulo = string.Empty;
        ErrorValidacion = null;
    }

    public IReadOnlyList<SalidaInventario> Salidas => EsInterno
        ? ArticulosCargados.GroupBy(a => a.Codigo, StringComparer.OrdinalIgnoreCase)
            .Select(g => new SalidaInventario { ArticuloCodigo = g.Key, Cantidad = g.Sum(a => a.Cantidad) }).ToArray()
        : [];

    internal static AsientoBancoEditorViewModel CrearEditorPago(MantenimientoRegistro registro,
        BancoService banco, IServicioDialogo dialogos) =>
        new("Registrar pago de reparación externa", registro.ActivoEtiqueta, registro.CostoTotal,
            Moneda.USD, esEntrada: false, banco.CuentasActivas(), dialogos, "Confirmar pago");

    public IReadOnlyList<ActivoFlota> Activos { get; }
    public IReadOnlyList<TipoMantenimiento> Tipos { get; } =
        [TipoMantenimiento.Preventivo, TipoMantenimiento.Correctivo];

    public List<OpcionRemesa> RemesasVinculables { get; private set; } = [new OpcionRemesa(null)];

    private ActivoFlota? _activoSeleccionado;
    public ActivoFlota? ActivoSeleccionado
    {
        get => _activoSeleccionado;
        set
        {
            if (!SetProperty(ref _activoSeleccionado, value)) return;

            OnPropertyChanged(nameof(EtiquetaLectura));
            OnPropertyChanged(nameof(ReferenciaLectura));
            OnPropertyChanged(nameof(MostrarLectura));
            RecargarRemesasVinculables();
        }
    }

    public string EtiquetaLectura => ActivoSeleccionado is { EsTransporte: true }
        ? "Odómetro (km)" : "Horómetro (h)";
    public string ReferenciaLectura => ActivoSeleccionado is { } activo ? LecturaInstrumento.Referencia(activo) : string.Empty;
    public bool MostrarLectura => ActivoSeleccionado is { TieneInstrumento: true };

    private TipoMantenimiento _tipoSeleccionado = TipoMantenimiento.Correctivo;
    public TipoMantenimiento TipoSeleccionado
    {
        get => _tipoSeleccionado;
        set => SetProperty(ref _tipoSeleccionado, value);
    }

    private DateTime? _fecha;
    public DateTime? Fecha
    {
        get => _fecha;
        set
        {
            if (!SetProperty(ref _fecha, value))
                return;
            _tasaCosto = value is { } fecha ? ReferenciaMonetaria.DeFecha(fecha) : null;
            OnPropertyChanged(nameof(ReferenciaCostoTexto));
        }
    }

    private string _hora;
    public string Hora { get => _hora; set => SetProperty(ref _hora, value); }

    private string _descripcion = string.Empty;
    public string Descripcion { get => _descripcion; set => SetProperty(ref _descripcion, value); }

    private string _lecturaTexto = string.Empty;
    public string LecturaTexto { get => _lecturaTexto; set => SetProperty(ref _lecturaTexto, value); }

    private string _costoManoObraTexto = string.Empty;
    public string CostoManoObraTexto
    {
        get => _costoManoObraTexto;
        set { if (SetProperty(ref _costoManoObraTexto, value)) OnPropertyChanged(nameof(ReferenciaCostoTexto)); }
    }

    private OpcionRemesa? _opcionRemesaSeleccionada;
    public OpcionRemesa? OpcionRemesaSeleccionada
    {
        get => _opcionRemesaSeleccionada;
        set
        {
            if (SetProperty(ref _opcionRemesaSeleccionada, value))
                OnPropertyChanged(nameof(RecorridoRemesaTexto));
        }
    }

    public string RecorridoRemesaTexto
    {
        get
        {
            if (ActivoSeleccionado is not { EsTransporte: true } activo ||
                OpcionRemesaSeleccionada?.Remesa is not { Estado: EstadoRemesa.Recibida } remesa)
                return string.Empty;
            var km = activo.Tipo == TipoActivo.Remolque ? remesa.KilometrosEstimadosRemolque : remesa.KilometrosRecorridos;
            return km is { } recorrido ? $"Recorrido de la remesa: {recorrido:N2} km" : string.Empty;
        }
    }

    /// <summary>Las 15 remesas más recientes; si el activo es de transporte, solo las suyas.</summary>
    private void RecargarRemesasVinculables()
    {
        var remesas = _remesas.GetAll().AsEnumerable();

        remesas = ActivoSeleccionado switch
        {
            { Tipo: TipoActivo.Remolque } remolque => remesas.Where(r => r.TieneRemolque(remolque.Id)),
            { Tipo: TipoActivo.Chuto or TipoActivo.CamionRigido } vehiculo => remesas.Where(r => r.VehiculoId == vehiculo.Id),
            _ => remesas
        };

        RemesasVinculables =
        [
            new OpcionRemesa(null),
            .. remesas.OrderByDescending(r => r.InicioCarga).Take(15).Select(r => new OpcionRemesa(r))
        ];

        OnPropertyChanged(nameof(RemesasVinculables));
        OpcionRemesaSeleccionada = RemesasVinculables[0];
    }

    protected override bool Validar(out string? error)
    {
        var faltantes = new List<string>();

        if (ActivoSeleccionado is null) faltantes.Add("activo");
        if (string.IsNullOrWhiteSpace(Descripcion)) faltantes.Add("descripción del trabajo");
        if (Fecha is null) faltantes.Add("fecha");
        if (EsInterno && EmpleadoSeleccionado is null) faltantes.Add("empleado");

        if (Fecha is not null &&
            !TimeSpan.TryParseExact(Hora?.Trim(), FormatoHora, CultureInfo.InvariantCulture, out _))
            faltantes.Add("hora (HH:mm)");

        if (faltantes.Count > 0)
        {
            error = $"Complete los campos: {string.Join(", ", faltantes)}.";
            return false;
        }

        if (MostrarLectura && !string.IsNullOrWhiteSpace(LecturaTexto))
        {
            if (!LecturaInstrumento.IntentarLeer(LecturaTexto, out var lectura))
            {
                error = LecturaInstrumento.FormatoEsperado;
                return false;
            }

            if (LecturaInstrumento.ErrorRegistro(ActivoSeleccionado!, lectura) is { } errorLectura)
            {
                error = errorLectura;
                return false;
            }
        }

        if (!EsNumeroOpcional(CostoManoObraTexto))
        {
            error = "El costo debe ser un número.";
            return false;
        }

        if (CostoTotal < 0 || CostoTotal >= 10_000_000_000_000_000m ||
            CostoTotal != Dinero.Redondear(CostoTotal) || (!EsInterno && CostoTotal == 0))
        {
            error = "Indica un costo válido en USD con hasta dos decimales. Para un servicio externo debe ser mayor que cero.";
            return false;
        }
        if (EsCredito)
            return CuentaPorPagar.Validar(CostoTotal, out error);

        error = null;
        if (Modalidad != ExternoDirecto)
            return true;

        var editor = CrearEditorPago(ObtenerResultado(), _banco, _dialogos);
        if (!_dialogos.MostrarEditor(editor))
            return false;

        Pago = editor.Resultado;
        return true;
    }

    private static bool EsNumeroOpcional(string texto)
        => texto.Trim().Length == 0
           || decimal.TryParse(texto.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out _);

    private static decimal? ParseOpcional(string texto)
        => decimal.TryParse(texto.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var valor)
            ? valor : null;

    public override MantenimientoRegistro ObtenerResultado()
    {
        TimeSpan.TryParseExact(Hora.Trim(), FormatoHora, CultureInfo.InvariantCulture, out var hora);

        var registro = new MantenimientoRegistro
        {
            Id = _original.Id,
            MonedaImporte = Moneda.USD,
            ActivoId = ActivoSeleccionado!.Id,
            Fecha = Fecha!.Value.Date + hora,
            Tipo = TipoSeleccionado,
            Descripcion = Descripcion.Trim(),
            LecturaUso = MostrarLectura && LecturaInstrumento.IntentarLeer(LecturaTexto, out var lectura) ? lectura : null,
            ActivoEtiqueta = ActivoSeleccionado.Etiqueta,
            EsExterno = !EsInterno,
            PagoDirecto = Modalidad == ExternoDirecto,
            EmpleadoId = EsInterno ? EmpleadoSeleccionado?.Id : null,
            CostoManoObra = ParseOpcional(CostoManoObraTexto),
            RealizadoPor = EsInterno ? EmpleadoSeleccionado!.Nombre : "Servicio externo",
            RemesaId = OpcionRemesaSeleccionada?.Remesa?.Id
        };

        return registro;
    }
}

public sealed record ArticuloDeMantenimiento(string Codigo, string Nombre, decimal Cantidad, string Unidad)
{
    public string Etiqueta => $"{Nombre} · {Cantidad:N2} {Unidad}";
}
