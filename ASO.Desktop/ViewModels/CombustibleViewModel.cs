using System;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>Vales, existencias e historial de movimientos de combustible.</summary>
public sealed class CombustibleViewModel : PantallaCrudViewModel<ValeCombustible, int>
{
    public const string VistaVales = "Vales";
    public const string VistaCombustibleRecibido = "CombustibleRecibido";

    private const string FiltroTodos = "Todos";

    private readonly IValeCombustibleDataSource _vales;
    private readonly IStockCombustibleDataSource _stockCombustible;
    private readonly IServicioDialogo _dialogos;
    private readonly SolicitudesDeCambio _solicitudes;
    private readonly ISesionActual _sesionActual;
    private readonly CombustibleService _servicio;
    private readonly BancoService _banco;

    private string _filtroEstado = FiltroTodos;

    public CombustibleViewModel(Modulo modulo, Submodulo submodulo)
        : this(modulo, submodulo, DataSourceFactory.CrearValesCombustible(), new ServicioDialogo(), SesionActual.Instancia)
    {
    }

    private CombustibleViewModel(Modulo modulo,
                                 Submodulo submodulo,
                                 IValeCombustibleDataSource vales,
                                 IServicioDialogo dialogos,
                                 ISesionActual sesion)
        : base(modulo, submodulo, vales, dialogos, sesion)
    {
        _vales = vales;
        _dialogos = dialogos;
        _solicitudes = new SolicitudesDeCambio(sesion, dialogos);
        _sesionActual = sesion;
        _stockCombustible = DataSourceFactory.CrearStockCombustible();
        _banco = new BancoService(DataSourceFactory.CrearMovimientosBanco(), DataSourceFactory.CrearCuentasBancarias(), sesion);

        _servicio = new CombustibleService(
            vales, _stockCombustible, DataSourceFactory.CrearRecargasCombustible(), _banco, sesion);

        CombustibleRecibido = new CombustibleRecibidoViewModel(_stockCombustible,
            DataSourceFactory.CrearRecepcionesMercancia(), Items, _servicio, dialogos);

        CambiarVistaCommand = new RelayCommand<string>(vista => VistaActual = vista);

        CambiarFiltroEstadoCommand = new RelayCommand<string>(filtro =>
        {
            _filtroEstado = filtro;
            ItemsView.Refresh();
        });

        ConfirmarCommand = new RelayCommand(Confirmar,
            () => SelectedItem is { } v && _servicio.PuedeConfirmar(v));
        VerDetalleCompraCommand = new RelayCommand(VerDetalleCompra, () => SelectedItem is { EsCompraEnRuta: true });

        // Anular un vale y recargar el stock son de administrador; el remesero las solicita.
        AnularCommand = new RelayCommand(Anular,
            () => SelectedItem is { } v && _servicio.PuedeAnular(v) && _solicitudes.PuedeIntentar(Permisos.Combustible.Anular));

        RegistrarRecargaCommand = new RelayCommand(RegistrarRecarga,
            () => _solicitudes.PuedeIntentar(Permisos.Combustible.Recargar));
    }

    // --- Encabezado de la pantalla ---

    public ICommand CambiarVistaCommand { get; }
    public ICommand CambiarFiltroEstadoCommand { get; }
    public ICommand ConfirmarCommand { get; }
    public ICommand VerDetalleCompraCommand { get; }
    public ICommand AnularCommand { get; }
    public ICommand RegistrarRecargaCommand { get; }

    /// <summary>Pestaña "Combustible": cuánto diésel tiene la empresa y el historial de litros
    /// recibidos por Compras — ver <see cref="CombustibleRecibidoViewModel"/>.</summary>
    public CombustibleRecibidoViewModel CombustibleRecibido { get; }

    private string _vistaActual = VistaVales;

    /// <summary>
    /// Enlazada en DOS VÍAS al <c>IsChecked</c> del botón de pestaña, como en
    /// <see cref="RepuestosViewModel"/>: si algo cambiara <see cref="VistaActual"/> desde el
    /// código, un simple <c>Command</c> dejaría el botón marcado en la otra pestaña.
    /// </summary>
    public string VistaActual
    {
        get => _vistaActual;
        set
        {
            if (SetProperty(ref _vistaActual, value))
                OnTodasLasPropiedadesCambiaron();
        }
    }

    public bool MostrarVales => VistaActual == VistaVales;
    public bool MostrarCombustibleRecibido => VistaActual == VistaCombustibleRecibido;

    public bool EsVales
    {
        get => MostrarVales;
        set { if (value) VistaActual = VistaVales; }
    }

    public bool EsCombustibleRecibido
    {
        get => MostrarCombustibleRecibido;
        set { if (value) VistaActual = VistaCombustibleRecibido; }
    }

    /// <summary>
    /// Rendimiento del centro en la última semana: litros despachados por tonelada recibida.
    /// Es el número que el reglamento vuelve comparable entre zafras.
    /// </summary>
    public string RendimientoTexto
    {
        get
        {
            var litrosPorTonelada = _servicio.LitrosPorTonelada(DataSourceFactory.CrearRemesas());
            return litrosPorTonelada is { } valor
                ? $"Rendimiento (7 días): {valor:N2} L/t"
                : "Rendimiento (7 días): sin caña recibida en el período";
        }
    }

    // --- Puntos de extensión del CRUD ---

    protected override string ModuloPermiso => "Combustible";

    protected override bool CoincideBusqueda(ValeCombustible item, string texto) =>
        item.ActivoCodigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.ActivoEtiqueta.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.OrigenTexto.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.ComprobanteCompra.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.ResponsableNombre.Contains(texto, StringComparison.OrdinalIgnoreCase);

    protected override bool PasaFiltroExtra(ValeCombustible item) => _filtroEstado switch
    {
        "Borrador" => item.Estado == EstadoVale.Borrador,
        "Confirmado" => item.Estado == EstadoVale.Confirmado,
        "Anulado" => item.Estado == EstadoVale.Anulado,
        "Alerta" => item.AlertaConsumo,
        _ => true
    };

    protected override bool PuedeEditar(ValeCombustible item) => _servicio.PuedeEditar(item);

    protected override bool PuedeEliminar(ValeCombustible item) => _servicio.PuedeEliminar(item);

    protected override ValeCombustible CrearNuevo() => new()
    {
        Fecha = DateTime.Today,
        Estado = EstadoVale.Borrador,
        CreadoPorId = _sesionActual.UsuarioActual?.Id ?? 0,
        FechaCreacion = DateTime.Now
    };

    protected override CrudEditorViewModelBase<ValeCombustible> CrearEditor(ValeCombustible item) =>
        new ValeCombustibleEditorViewModel(item, _stockCombustible, DataSourceFactory.CrearActivosFlota());

    protected override void Editar() => OperarSobreBorrador(base.Editar);
    protected override void Eliminar() => OperarSobreBorrador(base.Eliminar);

    private void OperarSobreBorrador(Action operacion)
    {
        try { operacion(); }
        catch (InvalidOperationException ex) { _dialogos.Informar("Vale de combustible", ex.Message); }
    }

    // --- Transiciones ---

    private void Confirmar()
    {
        if (SelectedItem is not { } vale)
            return;

        if (!vale.EsCompraEnRuta)
        {
            Aplicar(() => _servicio.Confirmar(vale));
            return;
        }

        if (!CombustibleService.EstaCompleto(vale, out var faltantes) || vale.TotalCompraUsd is not { } total)
        {
            _dialogos.Informar("Completa el vale", $"Antes de confirmar, edita el vale e indica {faltantes}.");
            return;
        }

        var editor = new AsientoBancoEditorViewModel("Registrar pago del combustible",
            $"Vale Nº {vale.Id} · {vale.EstacionServicio} · {vale.LitrosTexto}",
            total, Moneda.USD, false, _banco.CuentasActivas(), _dialogos, "Confirmar vale y pago",
            fechaInicial: vale.Fecha, comprobanteInicial: vale.ComprobanteCompra, requiereComprobante: true, elegirCuenta: true);
        if (_dialogos.MostrarEditor(editor))
            Aplicar(() => _servicio.Confirmar(vale, editor.Resultado));
    }

    private void VerDetalleCompra()
    {
        if (SelectedItem is not { EsCompraEnRuta: true } vale)
            return;
        var pago = _banco.ObtenerAsiento(OrigenMovimiento.ValeCompraCombustible, vale.Id, incluirAnulados: true);
        _dialogos.MostrarEditor(new DetalleValeCompraEnRutaViewModel(vale, pago));
    }

    private void Anular()
    {
        if (SelectedItem is not { } vale)
            return;

        if (_solicitudes.RequierePeticion(Permisos.Combustible.Anular))
        {
            _solicitudes.Solicitar(Permisos.Combustible.Anular, "Anular vale de combustible",
                nameof(ValeCombustible), vale.Id.ToString(),
                $"Vale Nº {vale.Id} · {vale.ActivoEtiqueta} — {vale.LitrosTexto}");
            return;
        }

        var editor = new MotivoEditorViewModel(
            $"Anular vale Nº {vale.Id}",
            $"{vale.ActivoEtiqueta} · {vale.LitrosTexto} · {vale.OrigenTexto}",
            "Motivo de la anulación",
            vale.EsCompraEnRuta && vale.Estado == EstadoVale.Confirmado
                ? "Indica el motivo para anular el vale y su asiento de Banco."
                : "Indique el motivo de la anulación.");

        if (!_dialogos.MostrarEditor(editor))
            return;

        Aplicar(() => _servicio.Anular(vale, editor.Motivo));
    }

    private void RegistrarRecarga()
    {
        if (_solicitudes.RequierePeticion(Permisos.Combustible.Recargar))
        {
            _solicitudes.Solicitar(Permisos.Combustible.Recargar, "Registrar recarga de stock de combustible",
                nameof(StockCombustible), string.Empty, "Entrada de combustible al stock");
            return;
        }

        var editor = new RecargaEditorViewModel(_stockCombustible);
        if (!_dialogos.MostrarEditor(editor))
            return;

        try
        {
            _servicio.RegistrarRecarga(editor.ObtenerRecarga(_sesionActual.UsuarioActual?.Id ?? 0), editor.Compra);
        }
        catch (InvalidOperationException ex)
        {
            _dialogos.Informar("No se pudo registrar la recarga", ex.Message);
        }
    }

    /// <summary>
    /// Ejecuta una transición. Si el servicio la rechaza se informa en vez de tragarse el error:
    /// el botón habilitado es cortesía, la regla la impone el servicio.
    ///
    /// Ni la lista ni el stock se tocan aquí. Confirmar un vale escribe el vale, descuenta el
    /// stock y adelanta la lectura del activo; esas escrituras disparan por sí solas la recarga
    /// de la pantalla (ver <see cref="Recargar"/> y <c>Services/CambiosDeDatos</c>), que es justo
    /// lo que antes había que acordarse de cablear en cada acción nueva.
    /// </summary>
    private void Aplicar(Func<ValeCombustible> transicion)
    {
        try
        {
            var actualizado = transicion();
            SeleccionarTrasRecargar(actualizado.Id);

            if (actualizado.AlertaConsumo)
                _dialogos.Informar("Consumo por encima de lo habitual",
                    $"El vale Nº {actualizado.Id} marca {actualizado.ConsumoTexto} frente a un promedio de " +
                    $"{actualizado.PromedioTexto} en {actualizado.ActivoEtiqueta}. Conviene revisar la unidad.");
        }
        catch (InvalidOperationException ex)
        {
            _dialogos.Informar("No se pudo completar la operación", ex.Message);
        }
    }

    /// <summary>Relee los vales, existencias y movimientos.</summary>
    public override void Recargar()
    {
        base.Recargar();

        CombustibleRecibido.Recargar();
    }
}
