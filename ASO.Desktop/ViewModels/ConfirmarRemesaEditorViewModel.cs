using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class ConfirmarRemesaEditorViewModel(Remesa remesa) : CrudEditorViewModelBase
{
    public override string Titulo => $"Confirmar remesa Nº {remesa.Id}";
    public override string TextoAccion => "Confirmar";
    public string Placa => remesa.VehiculoPlaca;
    public string OdometroTexto { get; set; } = string.Empty;
    public decimal OdometroInicial { get; private set; }

    protected override bool Validar(out string? error)
    {
        if (!OdometroRemesa.TryLeer(OdometroTexto, out var lectura))
        {
            error = OdometroRemesa.FormatoEsperado;
            return false;
        }

        OdometroInicial = lectura;
        error = null;
        return true;
    }
}
