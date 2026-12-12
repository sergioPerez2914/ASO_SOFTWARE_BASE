using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class ConfirmarRemesaEditorViewModel(Remesa remesa, ServiciosPropios servicios) : CrudEditorViewModelBase
{
    public override string Titulo => $"Confirmar remesa Nº {remesa.Id}";
    public override string TextoAccion => "Confirmar";
    public string Placa => remesa.VehiculoPlaca;
    public string ServiciosTexto => CobroRemesa.Describir(remesa, servicios);
    protected override bool Validar(out string? error)
    {
        error = null;
        return true;
    }
}
