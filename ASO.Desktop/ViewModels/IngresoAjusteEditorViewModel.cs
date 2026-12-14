using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class IngresoAjusteEditorViewModel : CrudEditorViewModelBase
{
    public IngresoAjusteEditorViewModel(IReadOnlyList<InventoryItem> articulos, InventoryItem? seleccionado)
    {
        Articulos = articulos;
        Articulo = seleccionado;
    }

    public override string Titulo => "Ingreso por ajuste";
    public override string TextoAccion => "Registrar ingreso";
    public IReadOnlyList<InventoryItem> Articulos { get; }

    private InventoryItem? _articulo;
    public InventoryItem? Articulo
    {
        get => _articulo;
        set
        {
            if (!SetProperty(ref _articulo, value))
                return;
            OnPropertyChanged(nameof(ExistenciaTexto));
        }
    }

    private string _cantidad = string.Empty;
    public string CantidadTexto
    {
        get => _cantidad;
        set { if (SetProperty(ref _cantidad, value)) OnPropertyChanged(nameof(ExistenciaTexto)); }
    }

    public string CostoTexto { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;
    public decimal Cantidad => decimal.TryParse(CantidadTexto, out var cantidad) ? cantidad : 0m;
    public decimal? Costo => decimal.TryParse(CostoTexto, out var monto) ? monto : null;
    public string ExistenciaTexto => Articulo is not { } articulo ? string.Empty : Cantidad is > 0 and < 10_000_000_000_000_000m
        ? $"Existencia {articulo.StockTexto} → {articulo.StockActual + Cantidad:N2} {articulo.Unidad}"
        : $"Existencia {articulo.StockTexto}";

    protected override bool Validar(out string? error)
    {
        if (Articulo is null)
        {
            error = "Selecciona el artículo.";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(CostoTexto) && Costo is null)
        {
            error = "Escribe un costo unitario válido o deja el campo vacío.";
            return false;
        }
        return InventarioService.ValidarAjuste(Cantidad, Motivo, Costo, out error);
    }
}
