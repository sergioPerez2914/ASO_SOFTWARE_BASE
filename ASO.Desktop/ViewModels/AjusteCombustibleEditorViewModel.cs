using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class AjusteCombustibleEditorViewModel(IReadOnlyList<StockCombustible> saldos, CombustibleService servicio)
    : CrudEditorViewModelBase
{
    private readonly Guid _id = Guid.NewGuid();

    public override string Titulo => "Registrar ajuste de combustible";
    public override string TextoAccion => "Registrar ajuste";
    public IReadOnlyList<StockCombustible> Saldos { get; } = saldos;
    public IReadOnlyList<TipoAjusteCombustible> Tipos { get; } = Enum.GetValues<TipoAjusteCombustible>();

    public StockCombustible? Saldo { get; set; }
    public TipoAjusteCombustible Tipo { get; set; } = TipoAjusteCombustible.Salida;
    public string LitrosTexto { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;

    protected override bool Validar(out string? error)
    {
        if (!decimal.TryParse(LitrosTexto, out var litros))
        {
            error = "Indica una cantidad positiva de litros con hasta dos decimales.";
            return false;
        }

        try
        {
            servicio.RegistrarAjuste(new AjusteCombustible
            {
                Id = _id,
                StockId = Saldo?.Id ?? 0,
                Tipo = Tipo,
                Litros = litros,
                Motivo = Motivo
            });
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
