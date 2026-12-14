using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class CompraDirectaEditorViewModel : ViewModelBase
{
    public const string SoloCosto = "Solo registrar costo";
    public const string NuevaCuenta = "Crear cuenta por pagar";
    public const string CuentaExistente = "Vincular cuenta existente";
    public IReadOnlyList<string> Opciones { get; }
    public bool PermiteImporteParcial { get; }

    public CompraDirectaEditorViewModel(bool soloCuentas = false)
    {
        Opciones = soloCuentas ? [NuevaCuenta, CuentaExistente] : [SoloCosto, NuevaCuenta, CuentaExistente];
        _opcion = soloCuentas ? NuevaCuenta : SoloCosto;
        PermiteImporteParcial = !soloCuentas;
    }
    public IReadOnlyList<Proveedor> Proveedores => _proveedores.Value;
    public IReadOnlyList<FacturaProveedor> Facturas => PermiteImporteParcial ? _facturas.Value : _facturas.Value
        .Where(f => f.Estado != EstadoFacturaProveedor.Pagada && !f.MantenimientoRegistroId.HasValue &&
            !f.RecargaCombustibleId.HasValue && !f.OrdenCompraId.HasValue).ToArray();

    private readonly Lazy<IReadOnlyList<Proveedor>> _proveedores = new(() =>
        DataSourceFactory.CrearProveedores().GetAll().Where(p => p.Activo).OrderBy(p => p.Nombre).ToArray());
    private readonly Lazy<IReadOnlyList<FacturaProveedor>> _facturas = new(() =>
        DataSourceFactory.CrearFacturasProveedor().GetAll().Where(f =>
            f.Estado != EstadoFacturaProveedor.Anulada && f.MonedaImporte == Moneda.USD)
            .OrderByDescending(f => f.FechaEmision).ToArray());

    private string _opcion;
    public string Opcion
    {
        get => _opcion;
        set
        {
            if (!SetProperty(ref _opcion, value))
                return;
            OnPropertyChanged(nameof(CreaCuenta));
            OnPropertyChanged(nameof(VinculaCuenta));
        }
    }
    public bool CreaCuenta => Opcion == NuevaCuenta;
    public bool VinculaCuenta => Opcion == CuentaExistente;

    public Proveedor? ProveedorSeleccionado { get; set; }
    public FacturaProveedor? FacturaSeleccionada { get; set; }
    public string ImporteTexto { get; set; } = string.Empty;

    public bool Validar(decimal costo, out string? error)
    {
        error = null;
        if (VinculaCuenta && FacturaSeleccionada is null)
            error = "Selecciona la cuenta por pagar que respalda el costo.";
        else if (VinculaCuenta && FacturaSeleccionada?.MonedaImporte != Moneda.USD)
            error = "Selecciona una cuenta por pagar con importe confirmado en USD.";
        else if (CreaCuenta && (ProveedorSeleccionado is null || !LeerImporte(costo, out var importe)
                 || importe <= 0 || importe > Dinero.Redondear(costo) || importe != Dinero.Redondear(importe)))
            error = "Selecciona el proveedor e indica un importe externo positivo, hasta el costo registrado.";
        return error is null;
    }

    public CompraDirecta? Obtener(decimal costo)
    {
        if (VinculaCuenta)
            return new CompraDirecta(null, FacturaSeleccionada!.Id, 0m);
        if (!CreaCuenta)
            return null;
        LeerImporte(costo, out var importe);
        return new CompraDirecta(ProveedorSeleccionado!.Id, null, importe);
    }

    private bool LeerImporte(decimal costo, out decimal importe)
    {
        if (!string.IsNullOrWhiteSpace(ImporteTexto))
            return decimal.TryParse(ImporteTexto, out importe);
        importe = Dinero.Redondear(costo);
        return true;
    }
}
