using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class TrasladoCombustibleEditorViewModel(IReadOnlyList<StockCombustible> saldos) : CrudEditorViewModelBase
{
    private readonly Guid _id = Guid.NewGuid();
    public override string Titulo => "Trasladar gasoil";
    public IReadOnlyList<StockCombustible> Origenes { get; } = saldos.Where(s => s.ExistenciaL > 0).ToList();
    public IReadOnlyList<StockCombustible> Destinos { get; } = saldos.Where(s => s.Clase != ClaseStockCombustible.General).ToList();
    public StockCombustible? Origen { get; set; }
    public StockCombustible? Destino { get; set; }
    public string LitrosTexto { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;
    private decimal Litros => decimal.TryParse(LitrosTexto, out var litros) ? litros : 0m;

    protected override bool Validar(out string? error)
    {
        error = Origen is null || Destino is null || Origen.Id == Destino.Id
            ? "Selecciona un origen y un destino distintos."
            : !CombustibleService.LitrosValidos(Litros) ? "Indica una cantidad positiva de litros con hasta dos decimales."
            : Litros > Origen.ExistenciaL ? "El origen no dispone de esos litros."
            : Destino.TieneCapacidadFija && Litros + Destino.ExistenciaL > Destino.CapacidadL ? "El destino no tiene espacio suficiente."
            : string.IsNullOrWhiteSpace(Motivo) ? "Indica el motivo del traslado."
            : null;
        return error is null;
    }

    public TrasladoCombustible ObtenerTraslado() => new()
    {
        Id = _id, OrigenId = Origen!.Id, DestinoId = Destino!.Id, Litros = Litros, Motivo = Motivo.Trim()
    };
}
