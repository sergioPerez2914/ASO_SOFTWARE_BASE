using System.Windows.Media.Imaging;
using ASO.Desktop.Models;

namespace ASO.Desktop.ViewModels;

public sealed class ArticuloAlmacenDetalleViewModel(InventoryItem articulo, byte[]? foto) : CrudEditorViewModelBase
{
    public InventoryItem Articulo { get; } = articulo;
    public BitmapSource? Foto { get; } = FotoArticuloAlmacenEditor.Cargar(foto);
    public bool TieneFoto => Foto is not null;
    public override string Titulo => Articulo.Nombre;
    public override string TextoAccion => "Cerrar";
    public override bool MuestraCancelar => false;

    protected override bool Validar(out string? error)
    {
        error = null;
        return true;
    }
}
