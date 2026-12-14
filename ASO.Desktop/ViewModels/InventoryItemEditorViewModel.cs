using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class InventoryItemEditorViewModel : CrudEditorViewModelBase<InventoryItem>
{
    private readonly InventoryItem _original;
    private readonly IInventoryDataSource _articulos;

    public InventoryItemEditorViewModel(InventoryItem original, IInventoryDataSource articulos, IServicioDialogo dialogos)
    {
        _original = original;
        _articulos = articulos;
        EsNuevo = string.IsNullOrWhiteSpace(original.Codigo);
        Codigo = original.Codigo;
        Descripcion = original.Nombre;
        Detalle = original.Descripcion;
        Categoria = EsNuevo ? null : original.Categoria;
        Unidad = string.IsNullOrWhiteSpace(original.Unidad) ? "und" : original.Unidad;
        Ubicacion = original.Ubicacion;
        StockMinimo = original.StockMinimo.ToString("0.##");
        Notas = original.Notas;
        Foto = new FotoArticuloAlmacenEditor(EsNuevo ? null : articulos.LeerFoto(original.Codigo), dialogos);
        GenerarCodigoCommand = new RelayCommand(GenerarCodigo, () => EsNuevo);
    }

    public override string Titulo => EsNuevo ? "Nuevo artículo" : $"Editar artículo {_original.Codigo}";
    public override double AnchoEditor => Ancho.Estandar;
    public bool EsNuevo { get; }
    public IReadOnlyList<string> Unidades { get; } = ["und", "caja", "paquete", "rollo", "par", "m", "kg", "L"];
    public bool CodigoBloqueado => !EsNuevo;
    public string ExistenciaTexto => _original.StockTexto;
    public string UltimoCostoTexto => _original.UltimoCostoTexto;
    public FotoArticuloAlmacenEditor Foto { get; }
    public ICommand GenerarCodigoCommand { get; }

    private string _codigo = string.Empty;
    public string Codigo { get => _codigo; set => SetProperty(ref _codigo, value); }

    public string Descripcion { get; set; } = string.Empty;
    public string Detalle { get; set; } = string.Empty;
    public IReadOnlyList<CategoriaArticuloAlmacen> Categorias { get; } = Enum.GetValues<CategoriaArticuloAlmacen>();
    public CategoriaArticuloAlmacen? Categoria { get; set; }
    public string Unidad { get; set; } = string.Empty;
    public string Ubicacion { get; set; } = string.Empty;
    public string StockMinimo { get; set; } = "0";
    public string Notas { get; set; } = string.Empty;

    private void GenerarCodigo() => Codigo = $"ART-{Guid.NewGuid():N}"[..16].ToUpperInvariant();

    protected override bool Validar(out string? error)
    {
        if (EsNuevo && string.IsNullOrWhiteSpace(Codigo))
            GenerarCodigo();

        if (string.IsNullOrWhiteSpace(Descripcion))
            error = "Indica la descripción del artículo.";
        else if (Categoria is null)
            error = "Selecciona la categoría Repuestos o Variado.";
        else if (string.IsNullOrWhiteSpace(Unidad) || Unidad.Trim().Length > 20)
            error = "Indica la unidad de medida (und, m, L, kg…).";
        else if (!decimal.TryParse(StockMinimo, out var minimo) || minimo < 0 ||
                 minimo >= 10_000_000_000_000_000m || minimo != Dinero.Redondear(minimo))
            error = "El mínimo debe ser un número no negativo con hasta dos decimales.";
        else if (EsNuevo && _articulos.GetById(Codigo.Trim()) is not null)
            error = $"Ya existe un artículo con el código {Codigo.Trim()}.";
        else
            error = null;
        return error is null;
    }

    public override InventoryItem ObtenerResultado()
    {
        var articulo = _original.Clonar();
        articulo.Codigo = Codigo.Trim();
        articulo.Nombre = Descripcion.Trim();
        articulo.Descripcion = Detalle.Trim();
        articulo.Categoria = Categoria ?? throw new InvalidOperationException("Selecciona la categoría del artículo.");
        articulo.Unidad = Unidad.Trim();
        articulo.Ubicacion = Ubicacion.Trim();
        articulo.StockMinimo = decimal.Parse(StockMinimo);
        articulo.Notas = Notas.Trim();
        articulo.FotoPendiente = Foto.Datos;
        articulo.CambioFoto = Foto.Cambio;
        return articulo;
    }
}
