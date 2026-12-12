using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class NucleoColaboradorEditorViewModel(NucleoColaboradorService servicio) : CrudEditorViewModelBase
{
    public override string Titulo => "Registrar núcleo colaborador";
    public string CodigoCam { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public NucleoColaborador? Guardado { get; private set; }

    protected override bool Validar(out string? error)
    {
        try
        {
            Guardado = servicio.Registrar(CodigoCam, Nombre);
            error = null;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
