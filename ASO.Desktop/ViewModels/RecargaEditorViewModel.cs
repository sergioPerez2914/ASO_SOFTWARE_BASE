using System;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Captura una entrada directa de gasoil y su destino.
/// </summary>
public sealed class RecargaEditorViewModel : CrudEditorViewModelBase
{
    public RecargaEditorViewModel(IStockCombustibleDataSource stockCombustible)
    {
        _tasaCosto = ReferenciaMonetaria.DeFecha(Fecha);
        CuentaPorPagar.PropertyChanged += (_, _) => OnPropertyChanged(nameof(ReferenciaCostoTexto));
        Destinos = stockCombustible.GetAll().Where(s => s.Activo && s.Producto == ProductoCombustible.Gasoil &&
            s.Clase != ClaseStockCombustible.General).OrderBy(s => s.NombreVisible).ToList();
    }

    public override string Titulo => "Registrar recarga de diésel";
    public override double AnchoEditor => Ancho.Estandar;
    public CompraDirectaEditorViewModel CuentaPorPagar { get; } = new();
    private TasaBcvDia? _tasaCosto;
    private decimal? Costo => decimal.TryParse(CostoTexto, out var costo) ? costo : null;
    public CompraDirecta? Compra => CuentaPorPagar.Obtener(Costo ?? 0m);
    public string ReferenciaCostoTexto => Costo is { } costo
        ? Dinero.ConReferencia(costo, Moneda.USD, _tasaCosto?.Valor, _tasaCosto?.Fecha)
        : string.Empty;

    public IReadOnlyList<StockCombustible> Destinos { get; }
    private StockCombustible? _stock;
    public StockCombustible? Stock
    {
        get => _stock;
        set { if (SetProperty(ref _stock, value)) OnPropertyChanged(nameof(EspacioTexto)); }
    }

    private DateTime _fecha = DateTime.Today;
    public DateTime Fecha
    {
        get => _fecha;
        set
        {
            if (!SetProperty(ref _fecha, value))
                return;
            _tasaCosto = ReferenciaMonetaria.DeFecha(value);
            OnPropertyChanged(nameof(ReferenciaCostoTexto));
        }
    }

    private string _litros = string.Empty;
    public string LitrosTexto
    {
        get => _litros;
        set => SetProperty(ref _litros, value);
    }

    private string _costo = string.Empty;
    public string CostoTexto
    {
        get => _costo;
        set { if (SetProperty(ref _costo, value)) OnPropertyChanged(nameof(ReferenciaCostoTexto)); }
    }

    private string _proveedorNombre = string.Empty;
    public string ProveedorNombre
    {
        get => _proveedorNombre;
        set => SetProperty(ref _proveedorNombre, value);
    }

    private string _notas = string.Empty;
    public string Notas
    {
        get => _notas;
        set => SetProperty(ref _notas, value);
    }

    public string EspacioTexto => Stock is { TieneCapacidadFija: true } deposito
        ? $"{deposito.ExistenciaTexto} · {deposito.EspacioTexto}"
        : Stock?.ExistenciaTexto ?? string.Empty;

    protected override bool Validar(out string? error)
    {
        if (Stock is null)
        {
            error = "Selecciona el depósito o la presentación que recibe el gasoil.";
            return false;
        }
        if (!decimal.TryParse(LitrosTexto, out var litros) || !CombustibleService.LitrosValidos(litros))
        {
            error = "Indica una cantidad positiva de litros con hasta dos decimales.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(CostoTexto) && !decimal.TryParse(CostoTexto, out _))
        {
            error = "El costo total debe ser un número.";
            return false;
        }

        return CuentaPorPagar.Validar(Costo ?? 0m, out error);
    }

    /// <summary>Recarga lista para pasársela a <see cref="CombustibleService.RegistrarRecarga"/>.</summary>
    public RecargaCombustible ObtenerRecarga(int creadoPorId) => new()
    {
        Fecha = Fecha,
        StockCombustibleId = Stock!.Id,
        StockCombustibleNombre = Stock.NombreVisible,
        Litros = decimal.TryParse(LitrosTexto, out var litros) ? litros : 0m,
        CostoTotal = Costo,
        MonedaImporte = Costo is null ? null : Moneda.USD,
        ProveedorNombre = CuentaPorPagar.CreaCuenta ? CuentaPorPagar.ProveedorSeleccionado!.Nombre :
            CuentaPorPagar.VinculaCuenta ? CuentaPorPagar.FacturaSeleccionada!.ProveedorNombre : ProveedorNombre.Trim(),
        Notas = Notas.Trim(),
        CreadoPorId = creadoPorId,
        FechaCreacion = DateTime.Now
    };
}
