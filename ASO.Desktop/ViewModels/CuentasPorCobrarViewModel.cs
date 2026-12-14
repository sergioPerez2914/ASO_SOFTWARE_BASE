using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;
using Microsoft.Win32;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Una remesa cerrada que todavía no está en ninguna factura: plata por cobrar esperando.
///
/// Compara el estimado con los conceptos propios declarados en el boleto histórico.
/// </summary>
public sealed class RemesaPorFacturar
{
    public RemesaPorFacturar(Remesa remesa, ServiciosPropios? servicios, decimal? cobroEstimado, string? bloqueo = null)
    {
        Remesa = remesa;
        Servicios = servicios;
        CobroEstimado = cobroEstimado;
        Bloqueo = bloqueo;
    }

    public Remesa Remesa { get; }
    public ServiciosPropios? Servicios { get; }
    public decimal? CobroEstimado { get; }
    public string? Bloqueo { get; }
    public bool PuedeFacturarse => CobroEstimado.HasValue;

    public int Id => Remesa.Id;
    public string FincaNombre => Remesa.FincaNombre;
    public string FechaTexto => Remesa.LlegadaCentral?.ToString("dd/MM/yyyy") ?? "—";
    public string BoletoTexto => Remesa.ReferenciaBoleto;
    public string ToneladasTexto => (Remesa.PesoNetoT ?? 0m).ToString("N3", CultureInfo.CurrentCulture);
    public decimal? KilometrosParaCobro => Servicios?.HasFlag(ServiciosPropios.Transporte) == true
        ? Remesa.KilometrosFacturables : null;
    public string KilometrosTexto => KilometrosParaCobro is { } km ? $"{km:N2} km" : "—";

    public string CobroEstimadoTexto => Texto(CobroEstimado);
    public string DeclaradoTexto => Texto(Declarado);

    private decimal? Declarado => Remesa.Boleto is { } boleto && Servicios is { } servicios &&
        servicios != ServiciosPropios.Ninguno && Remesa.PesoNetoT is { } neto
        ? neto * ((servicios.HasFlag(ServiciosPropios.Corte) ? boleto.DescuentoCorte : 0m)
            + (servicios.HasFlag(ServiciosPropios.AlzaEmpuje) ? boleto.DescuentoAlzaEmpuje : 0m)
            + (servicios.HasFlag(ServiciosPropios.Transporte) ? boleto.DescuentoTransporte : 0m))
        : null;

    private decimal? Diferencia => Declarado - CobroEstimado;

    public string DiferenciaTexto => Diferencia is { } d
        ? d.ToString("+#,##0.00;-#,##0.00;0,00", CultureInfo.CurrentCulture)
        : "—";

    /// <summary>Sin comparación posible se da por cuadrada: no hay nada que reclamar todavía.</summary>
    public bool Cuadra => Diferencia is not { } d || Math.Abs(d) < 0.01m;

    private static string Texto(decimal? valor) =>
        valor is { } v ? v.ToString("N2", CultureInfo.CurrentCulture) : "—";
}

/// <summary>
/// Finanzas · Cuentas por Cobrar: la facturación al ingenio por la caña entregada.
///
/// Como en Liquidaciones, la factura no se captura a mano: se genera desde las remesas
/// recibidas y el tarifario. Por eso el alta y la edición heredados del CRUD quedan
/// deshabilitados y en su lugar están Generar, Emitir, Registrar cobro y Anular.
///
/// La pantalla enseña DOS padrones con una pestaña: las facturas y las remesas cerradas que
/// todavía esperan factura. El segundo existe porque esas remesas son dinero por cobrar y hasta
/// ahora solo se veían dentro del diálogo de generar y como un número suelto en el resumen.
/// </summary>
public sealed class CuentasPorCobrarViewModel : PantallaCrudViewModel<FacturaCliente, int>
{
    private const string FiltroTodas = "Todas";

    private readonly IServicioDialogo _dialogos;
    private readonly ISesionActual _sesionActual;
    private readonly IFacturaClienteDataSource _facturas;
    private readonly FacturaClienteService _servicio;
    private readonly BancoService _banco;
    private readonly TasaBcvService _tasas;

    private string _filtroEstado = FiltroTodas;
    private bool _emitiendo;

    public CuentasPorCobrarViewModel(Modulo modulo, Submodulo submodulo)
        : this(modulo, submodulo, DataSourceFactory.CrearFacturasCliente(), new ServicioDialogo(), SesionActual.Instancia,
            DataSourceFactory.TasaBcv)
    {
    }

    private CuentasPorCobrarViewModel(Modulo modulo,
                                      Submodulo submodulo,
                                      IFacturaClienteDataSource facturas,
                                      IServicioDialogo dialogos,
                                      ISesionActual sesion,
                                      TasaBcvService tasas)
        : base(modulo, submodulo, facturas, dialogos, sesion)
    {
        _dialogos = dialogos;
        _sesionActual = sesion;
        _facturas = facturas;
        _tasas = tasas;
        var tarifas = new TarifaService(DataSourceFactory.CrearTarifas(), sesion);
        _banco = new BancoService(DataSourceFactory.CrearMovimientosBanco(),
                                  DataSourceFactory.CrearCuentasBancarias(), sesion);
        _servicio = new FacturaClienteService(facturas, DataSourceFactory.CrearRemesas(), tarifas,
            _banco, sesion,
            new NucleoColaboradorService(DataSourceFactory.CrearNucleosColaboradores(), sesion));

        CambiarFiltroEstadoCommand = new RelayCommand<string>(filtro =>
        {
            _filtroEstado = filtro;
            ItemsView.Refresh();
        });

        GenerarCommand = new RelayCommand(Generar,
            () => _sesionActual.Puede("Finanzas.Facturar"));

        EmitirCommand = new RelayCommand(() => _ = EmitirAsync(),
            () => !_emitiendo && SelectedItem is { } f && _servicio.PuedeEmitir(f)
                && _sesionActual.Puede(Permisos.Finanzas.Facturar));

        GuardarPdfCommand = new RelayCommand(() =>
        {
            if (SelectedItem is { } factura && _sesionActual.Puede(submodulo.Permiso))
                GuardarPdf(factura.Id);
        }, () => SelectedItem?.FechaEmision is not null && _sesionActual.Puede(submodulo.Permiso));

        RegistrarCobroCommand = new RelayCommand(RegistrarCobro,
            () => SelectedItem is { } f && _servicio.PuedeRegistrarCobro(f) && _sesionActual.Puede("Finanzas.RegistrarCobro"));

        AnularCommand = new RelayCommand(Anular,
            () => SelectedItem is { } f && _servicio.PuedeAnular(f) && _sesionActual.Puede("Finanzas.Anular"));

        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(SelectedItem))
                return;

            OnPropertyChanged(nameof(HayDetalle));
            OnPropertyChanged(nameof(TotalesTexto));
            OnPropertyChanged(nameof(ResumenCobro));
        };

        // El padrón de pendientes se puebla aquí y no solo en Recargar: la lista heredada la llena
        // el constructor de la base, así que sin esta llamada la pestaña saldría vacía al entrar y
        // no se llenaría hasta el primer cambio de datos.
        RefrescarPendientes();
    }

    // --- Encabezado de la pantalla ---

    public ICommand CambiarFiltroEstadoCommand { get; }
    public ICommand GenerarCommand { get; }
    public ICommand EmitirCommand { get; }
    public ICommand GuardarPdfCommand { get; }
    public ICommand RegistrarCobroCommand { get; }
    public ICommand AnularCommand { get; }

    public bool HayDetalle => SelectedItem is not null && MostrarFacturas;
    public string ResumenCobro => SelectedItem is { Estado: EstadoFacturaCliente.Cobrada } factura
        ? _banco.ResumenDocumento(OrigenMovimiento.FacturaCliente, factura.Id) : string.Empty;

    // --- Los dos padrones ---

    public const string VistaFacturas = "Facturas";
    public const string VistaPendientes = "Pendientes";

    /// <summary>Las remesas cerradas que esperan factura, con su comparación contra el tarifario.</summary>
    public ObservableCollection<RemesaPorFacturar> RemesasPorFacturar { get; } = [];

    private string _vistaActual = VistaFacturas;
    public string VistaActual
    {
        get => _vistaActual;
        set
        {
            // Notifica todas, igual que Cuentas por Pagar: enumerar aquí un OnPropertyChanged por
            // cada Mostrar… es la lista que se queda corta el día que se agregue otro padrón.
            if (SetProperty(ref _vistaActual, value))
                OnTodasLasPropiedadesCambiaron();
        }
    }

    public bool MostrarFacturas => VistaActual == VistaFacturas;
    public bool MostrarPendientes => VistaActual == VistaPendientes;

    /// <summary>El setter solo actúa al marcar: al desmarcar ya hay otro botón del grupo encendiéndose.</summary>
    public bool EsFacturas
    {
        get => MostrarFacturas;
        set { if (value) VistaActual = VistaFacturas; }
    }

    public bool EsPendientes
    {
        get => MostrarPendientes;
        set { if (value) VistaActual = VistaPendientes; }
    }

    public string PendientesTexto => $"Remesas por facturar ({RemesasPorFacturar.Count(r => r.Servicios != ServiciosPropios.Ninguno)})";

    public string TotalesTexto => SelectedItem is { } f
        ? $"{f.RemesasTexto} · {f.Toneladas:N3} t · total {f.TotalTexto} USD"
        : string.Empty;

    /// <summary>Estado de la cartera, visible sin ir al dashboard del módulo.</summary>
    public string ResumenCartera
    {
        get
        {
            var facturables = _servicio.RemesasFacturables().Count;
            return $"Por cobrar {_servicio.TotalPorCobrar():N2} USD · vencido {_servicio.TotalVencido():N2} USD · " +
                   $"{facturables} remesa(s) sin facturar";
        }
    }

    // --- Puntos de extensión del CRUD ---

    /// <summary>
    /// El padrón de pendientes se repuebla con cada recarga, no solo al entrar: cerrar una remesa
    /// en Operaciones dispara la recarga de esta pantalla, y sin esto la lista se quedaría vieja.
    /// </summary>
    public override void Recargar()
    {
        base.Recargar();
        RefrescarPendientes();
    }

    private void RefrescarPendientes()
    {
        RemesasPorFacturar.Clear();

        foreach (var remesa in _servicio.RemesasFacturables())
            RemesasPorFacturar.Add(EvaluarRemesa(remesa));

        OnPropertyChanged(nameof(PendientesTexto));
    }

    private RemesaPorFacturar EvaluarRemesa(Remesa remesa)
    {
        var servicios = _servicio.ServiciosParaCobro(remesa);
        if (servicios == ServiciosPropios.Ninguno)
            return new RemesaPorFacturar(remesa, servicios, null, CobroRemesa.SinServicios);

        try
        {
            return new RemesaPorFacturar(remesa, servicios, _servicio.CalcularCobros(remesa).Sum(c => c.Monto));
        }
        catch (InvalidOperationException ex)
        {
            return new RemesaPorFacturar(remesa, servicios, null, ex.Message);
        }
    }

    protected override string ModuloPermiso => "FacturasCliente";

    protected override bool CoincideBusqueda(FacturaCliente item, string texto) =>
        item.NumeroTexto.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.ClienteNombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.Lineas.Any(l => l.FincaNombre.Contains(texto, StringComparison.OrdinalIgnoreCase));

    protected override bool PasaFiltroExtra(FacturaCliente item) => _filtroEstado switch
    {
        "Borrador" => item.Estado == EstadoFacturaCliente.Borrador,
        "Emitida" => item.Estado == EstadoFacturaCliente.Emitida,
        "Vencida" => item.EstaVencida,
        "Cobrada" => item.Estado == EstadoFacturaCliente.Cobrada,
        "Anulada" => item.Estado == EstadoFacturaCliente.Anulada,
        _ => true
    };

    /// <summary>Una factura no se edita: un borrador mal generado se elimina y se rehace.</summary>
    protected override bool PuedeEditar(FacturaCliente item) => false;

    protected override bool PuedeEliminar(FacturaCliente item) => _servicio.PuedeEliminar(item);

    protected override FacturaCliente CrearNuevo() =>
        throw new NotSupportedException("Las facturas se generan con GenerarCommand, que pasa por FacturaClienteService.");

    protected override CrudEditorViewModelBase<FacturaCliente> CrearEditor(FacturaCliente item) =>
        throw new NotSupportedException("La factura no se edita en un formulario: se genera desde las remesas.");

    // --- Acciones ---

    private void Generar()
    {
        var facturables = _servicio.RemesasFacturables();

        if (facturables.Count == 0)
        {
            _dialogos.Informar("Sin remesas por facturar",
                "Todas las remesas recibidas ya están facturadas. " +
                "Registre la recepción de nuevas remesas en Operaciones para poder facturar.");
            return;
        }

        var editor = new GenerarFacturaEditorViewModel(facturables.Select(EvaluarRemesa).ToArray());
        if (!_dialogos.MostrarEditor(editor))
            return;

        try
        {
            var generada = _servicio.GenerarBorrador(editor.Seleccionadas, _sesionActual.UsuarioActual?.Id ?? 0);
            SeleccionarTrasRecargar(generada.Id);
        }
        catch (InvalidOperationException ex)
        {
            _dialogos.Informar("No se pudo generar la factura", ex.Message);
        }
    }

    private async Task EmitirAsync()
    {
        if (_emitiendo || SelectedItem is not { } factura || !_servicio.PuedeEmitir(factura)
            || !_sesionActual.Puede(Permisos.Finanzas.Facturar))
            return;

        var usuario = _sesionActual.UsuarioActual;
        _emitiendo = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            var tasa = await _tasas.PrepararEmisionAsync(factura.OrganizacionId);
            if (!ReferenceEquals(usuario, _sesionActual.UsuarioActual) || Ambito.OrganizacionId != factura.OrganizacionId)
                return;

            var aviso = tasa.UltimaDisponible
                ? "No se pudo confirmar la tasa BCV de hoy. Se usará la última tasa guardada.\n\n"
                : string.Empty;
            if (!_dialogos.Confirmar("Emitir factura",
                    $"{aviso}¿Emitir la factura {factura.NumeroTexto} por {factura.TotalTexto} USD?\n" +
                    $"Tasa BCV del {tasa.FechaTasa:dd/MM/yyyy}: Bs. {tasa.Valor:N4} por USD.\n" +
                    $"Equivalente referencial: Bs. {factura.TotalReferencialBs(tasa.Valor):N2}.\n\n" +
                    "Sus remesas quedarán marcadas como facturadas."))
                return;

            if (Aplicar(() => _servicio.Emitir(factura, tasa)) is { } emitida)
                GuardarPdf(emitida.Id);
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(usuario, _sesionActual.UsuarioActual))
                _dialogos.Informar("No se pudo emitir la factura", ex.Message);
        }
        finally
        {
            _emitiendo = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private void GuardarPdf(int facturaId)
    {
        try
        {
            var factura = _facturas.GetById(facturaId);
            if (factura?.FechaEmision is null)
                throw new InvalidOperationException("No se encontró la factura emitida.");

            var dialogo = new SaveFileDialog
            {
                Title = "Guardar factura no fiscal",
                FileName = $"Factura-{factura.NumeroTexto}.pdf",
                Filter = "Documento PDF|*.pdf",
                DefaultExt = ".pdf"
            };
            if (dialogo.ShowDialog() != true)
                return;

            var emisorActual = factura.EmisorRazonSocial is null
                ? DataSourceFactory.CrearOrganizaciones().GetById(factura.OrganizacionId)
                : null;
            var cobro = factura.Estado == EstadoFacturaCliente.Cobrada
                ? _banco.ObtenerAsiento(OrigenMovimiento.FacturaCliente, factura.Id) : null;
            PdfFacturaCliente.Guardar(dialogo.FileName, factura, emisorActual, cobro);
        }
        catch (Exception ex)
        {
            _dialogos.Informar("No se pudo guardar el PDF", $"{ex.Message}\n\nPuedes reintentar desde Guardar PDF.");
        }
    }

    /// <summary>
    /// Pregunta a qué cuenta entró el dinero y lo anota en el libro de banco, además de dar la
    /// factura por cobrada.
    ///
    /// Antes esto era un Confirmar de sí/no. El paso extra no es burocracia: sin cuenta, fecha
    /// valor y referencia, el cobro quedaba como un cambio de estado y no había forma de saber
    /// después de qué bolsillo entró — que es justo lo que Finanzas · Banco viene a resolver.
    /// </summary>
    private void RegistrarCobro()
    {
        if (SelectedItem is not { } factura)
            return;

        var editor = new AsientoBancoEditorViewModel(
            $"Registrar cobro de {factura.NumeroTexto}",
            $"{factura.ClienteNombre} — {factura.RemesasTexto}",
            factura.Total,
            Moneda.USD,
            esEntrada: true,
            _banco.CuentasActivas(),
            _dialogos,
            "Registrar cobro");

        if (!_dialogos.MostrarEditor(editor))
            return;

        Aplicar(() => _servicio.RegistrarCobro(factura, editor.Resultado,
                                               _sesionActual.UsuarioActual?.Id ?? 0));
    }

    private void Anular()
    {
        if (SelectedItem is not { } factura)
            return;

        var editor = new MotivoEditorViewModel(
            $"Anular factura {factura.NumeroTexto}",
            $"{factura.ClienteNombre} — {factura.RemesasTexto} — total {factura.TotalTexto}",
            "Motivo de la anulación",
            "Indique el motivo de la anulación.");

        if (!_dialogos.MostrarEditor(editor))
            return;

        Aplicar(() => _servicio.Anular(factura, editor.Motivo));
    }

    /// <summary>
    /// Ejecuta una transición. Si el servicio la rechaza se informa en vez de tragarse el error:
    /// el botón habilitado es cortesía, la regla la impone el servicio.
    ///
    /// La lista la repuebla la recarga que dispara la propia escritura del servicio; aquí solo
    /// se apunta qué factura dejar seleccionada.
    /// </summary>
    private FacturaCliente? Aplicar(Func<FacturaCliente> transicion)
    {
        try
        {
            var resultado = transicion();
            SeleccionarTrasRecargar(resultado.Id);
            return resultado;
        }
        catch (InvalidOperationException ex)
        {
            _dialogos.Informar("No se pudo completar la operación", ex.Message);
            return null;
        }
        finally
        {
            OnPropertyChanged(nameof(ResumenCartera));
        }
    }
}
