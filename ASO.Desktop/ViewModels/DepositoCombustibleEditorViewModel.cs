using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class DepositoCombustibleEditorViewModel : CrudEditorViewModelBase
{
    public override string Titulo => "Nuevo depósito de gasoil";
    public string Nombre { get; set; } = string.Empty;
    public string CapacidadTexto { get; set; } = string.Empty;
    public decimal Capacidad => decimal.TryParse(CapacidadTexto, out var litros) ? litros : 0m;

    protected override bool Validar(out string? error)
    {
        error = string.IsNullOrWhiteSpace(Nombre) ? "Indica el nombre del depósito."
            : !CombustibleService.LitrosValidos(Capacidad) ? "Indica una capacidad positiva en litros, con hasta dos decimales."
            : null;
        return error is null;
    }
}
