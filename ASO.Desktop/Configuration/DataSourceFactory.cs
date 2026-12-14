using ASO.Desktop.BD;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using System.Net.Http;

namespace ASO.Desktop.Configuration;

/// <summary>
/// Punto UNICO de composicion de las fuentes de datos.
///
/// Desde que se eliminaron los mocks solo hay un camino: SQL Server via EF Core.
/// La fabrica se mantiene porque sigue siendo el sitio donde los ViewModels resuelven
/// sus dependencias sin conocer la implementacion, y donde se da de alta una entidad nueva.
///
/// Las fuentes Sql son sin estado (abren un <see cref="AsoDbContext"/> por metodo), asi que
/// se cachean con <c>??=</c> por ahorro, no por correccion: el ambito lo lee el contexto al
/// construirse, no la fuente.
/// </summary>
public static class DataSourceFactory
{
    private static IEmpleadoDataSource? _empleados;
    private static IInventoryDataSource? _inventario;
    private static IRemesaDataSource? _remesas;
    private static IFincaDataSource? _fincas;
    private static IPersonalCampoDataSource? _personalCampo;
    private static IEventoOperacionDataSource? _eventosOperacion;
    private static IActivoFlotaDataSource? _activosFlota;
    private static ILecturaTelemetriaDataSource? _lecturasTelemetria;
    private static IMantenimientoRegistroDataSource? _mantenimientos;
    private static IReglaMantenimientoDataSource? _reglasMantenimiento;
    private static ITarifaDataSource? _tarifas;
    private static ISalidaInventarioDataSource? _salidasInventario;
    private static IJornadaDataSource? _jornadas;
    private static ILiquidacionDataSource? _liquidaciones;
    private static IFacturaClienteDataSource? _facturasCliente;
    private static IProveedorDataSource? _proveedores;
    private static IFacturaProveedorDataSource? _facturasProveedor;
    private static IStockCombustibleDataSource? _stockCombustible;
    private static IValeCombustibleDataSource? _valesCombustible;
    private static IRecargaCombustibleDataSource? _recargasCombustible;
    private static IConceptoNominaDataSource? _conceptosNomina;
    private static IOrganizacionDataSource? _organizaciones;
    private static IUsuarioDataSource? _usuarios;
    private static IPermisoUsuarioDataSource? _permisosUsuario;
    private static IPeticionCambioDataSource? _peticiones;
    private static IRequisicionDataSource? _requisiciones;
    private static ICotizacionProveedorDataSource? _cotizacionesProveedor;
    private static IOrdenCompraDataSource? _ordenesCompra;
    private static IRecepcionMercanciaDataSource? _recepcionesMercancia;
    private static ICuentaBancariaDataSource? _cuentasBancarias;
    private static IMovimientoBancoDataSource? _movimientosBanco;
    private static IZafraDataSource? _zafras;
    private static IAuthService? _auth;
    private static IAjustesStore? _ajustesStore;

    public static TasaBcvService TasaBcv { get; } = new(
        new SqlTasaBcvDataSource(),
        new DolarApiTasaBcvProveedor(new HttpClient { Timeout = TimeSpan.FromSeconds(10) }),
        TimeProvider.System);

    public static IEmpleadoDataSource CrearEmpleados() =>
        _empleados ??= new SqlEmpleadoDataSource();

    public static IInventoryDataSource CrearInventario() =>
        _inventario ??= new SqlInventoryDataSource();

    public static IRemesaDataSource CrearRemesas() =>
        _remesas ??= new SqlRemesaDataSource();

    public static IFincaDataSource CrearFincas() =>
        _fincas ??= new SqlFincaDataSource();

    public static IPersonalCampoDataSource CrearPersonalCampo() =>
        _personalCampo ??= new SqlPersonalCampoDataSource();

    public static IEventoOperacionDataSource CrearEventosOperacion() =>
        _eventosOperacion ??= new SqlEventoOperacionDataSource();

    public static IActivoFlotaDataSource CrearActivosFlota() =>
        _activosFlota ??= new SqlActivoFlotaDataSource();

    public static ICrudDataSource<NucleoColaborador, int> CrearNucleosColaboradores() =>
        new SqlNucleoColaboradorDataSource();

    public static ILecturaTelemetriaDataSource CrearLecturasTelemetria() =>
        _lecturasTelemetria ??= new SqlLecturaTelemetriaDataSource();

    public static MantenimientoService CrearServicioMantenimiento(ISesionActual sesion, BancoService banco) =>
        new(CrearMantenimientos(), CrearActivosFlota(), CrearReglasMantenimiento(), CrearEmpleados(),
            banco, CrearRemesas(), sesion);

    public static IMantenimientoRegistroDataSource CrearMantenimientos() =>
        _mantenimientos ??= new SqlMantenimientoRegistroDataSource();

    public static IReglaMantenimientoDataSource CrearReglasMantenimiento() =>
        _reglasMantenimiento ??= new SqlReglaMantenimientoDataSource();

    public static ITarifaDataSource CrearTarifas() =>
        _tarifas ??= new SqlTarifaDataSource();

    public static ISalidaInventarioDataSource CrearSalidasInventario() =>
        _salidasInventario ??= new SqlSalidaInventarioDataSource();

    public static IJornadaDataSource CrearJornadas() =>
        _jornadas ??= new SqlJornadaDataSource();

    public static ILiquidacionDataSource CrearLiquidaciones() =>
        _liquidaciones ??= new SqlLiquidacionDataSource();

    public static IFacturaClienteDataSource CrearFacturasCliente() =>
        _facturasCliente ??= new SqlFacturaClienteDataSource();

    public static IProveedorDataSource CrearProveedores() =>
        _proveedores ??= new SqlProveedorDataSource();

    public static IFacturaProveedorDataSource CrearFacturasProveedor() =>
        _facturasProveedor ??= new SqlFacturaProveedorDataSource();

    public static IStockCombustibleDataSource CrearStockCombustible() =>
        _stockCombustible ??= new SqlStockCombustibleDataSource();

    public static IValeCombustibleDataSource CrearValesCombustible() =>
        _valesCombustible ??= new SqlValeCombustibleDataSource();

    public static IRecargaCombustibleDataSource CrearRecargasCombustible() =>
        _recargasCombustible ??= new SqlRecargaCombustibleDataSource();

    public static IConceptoNominaDataSource CrearConceptosNomina() =>
        _conceptosNomina ??= new SqlConceptoNominaDataSource();

    public static IOrganizacionDataSource CrearOrganizaciones() =>
        _organizaciones ??= new SqlOrganizacionDataSource();

    public static IUsuarioDataSource CrearUsuarios() =>
        _usuarios ??= new SqlUsuarioDataSource();

    public static IPermisoUsuarioDataSource CrearPermisosUsuario() =>
        _permisosUsuario ??= new SqlPermisoUsuarioDataSource();

    public static IPeticionCambioDataSource CrearPeticiones() =>
        _peticiones ??= new SqlPeticionCambioDataSource();

    public static IRequisicionDataSource CrearRequisiciones() =>
        _requisiciones ??= new SqlRequisicionDataSource();

    public static ICotizacionProveedorDataSource CrearCotizacionesProveedor() =>
        _cotizacionesProveedor ??= new SqlCotizacionProveedorDataSource();

    public static IOrdenCompraDataSource CrearOrdenesCompra() =>
        _ordenesCompra ??= new SqlOrdenCompraDataSource();

    public static IRecepcionMercanciaDataSource CrearRecepcionesMercancia() =>
        _recepcionesMercancia ??= new SqlRecepcionMercanciaDataSource();

    public static ICuentaBancariaDataSource CrearCuentasBancarias() =>
        _cuentasBancarias ??= new SqlCuentaBancariaDataSource();

    public static IMovimientoBancoDataSource CrearMovimientosBanco() =>
        _movimientosBanco ??= new SqlMovimientoBancoDataSource();

    public static IZafraDataSource CrearZafras() =>
        _zafras ??= new SqlZafraDataSource();

    public static IAuthService CrearAuth() =>
        _auth ??= new AuthService(CrearUsuarios());

    /// <summary>
    /// Preferencias de la maquina. No es una fuente de datos del negocio, pero se compone aqui
    /// por el mismo motivo que las demas: es el unico sitio donde se decide la implementacion.
    /// </summary>
    public static IAjustesStore CrearAjustesStore() =>
        _ajustesStore ??= new AjustesStoreJson();
}
