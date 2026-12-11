using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class CompletarOdometrosEditorViewModel(Remesa remesa) : CrudEditorViewModelBase
{
    public override string Titulo => $"Completar odómetros · Remesa N.º {remesa.Id}";
    public string Placa => remesa.VehiculoPlaca;
    public bool InicioRegistrado => remesa.OdometroInicioKm is not null;
    public bool LlegadaRegistrada => remesa.OdometroLlegadaKm is not null;
    public string InicioTexto { get; set; } = remesa.OdometroInicioKm?.ToString("0.##") ?? string.Empty;
    public string LlegadaTexto { get; set; } = remesa.OdometroLlegadaKm?.ToString("0.##") ?? string.Empty;
    public string Motivo { get; set; } = string.Empty;
    public decimal Inicio { get; private set; }
    public decimal Llegada { get; private set; }

    protected override bool Validar(out string? error)
    {
        if (!OdometroRemesa.TryLeer(InicioTexto, out var inicio) || !OdometroRemesa.TryLeer(LlegadaTexto, out var llegada))
        {
            error = OdometroRemesa.FormatoEsperado;
            return false;
        }

        error = OdometroRemesa.ErrorRecorrido(inicio, llegada);
        if (error is not null)
            return false;

        if (string.IsNullOrWhiteSpace(Motivo))
        {
            error = "Indique el motivo y de dónde obtuvo las lecturas.";
            return false;
        }

        Inicio = inicio;
        Llegada = llegada;
        return true;
    }
}
