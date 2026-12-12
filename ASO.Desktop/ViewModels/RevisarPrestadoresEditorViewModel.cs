using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class RevisarPrestadoresEditorViewModel(
    int remesaId, IReadOnlyList<PrestadorRemesa> prestadores) : CrudEditorViewModelBase
{
    public sealed record Opcion(string Texto, bool EsPropio);

    public sealed class Fila(PrestadorRemesa prestador)
    {
        public ServicioZafra Servicio => prestador.Servicio;
        public string Nombre => TarifaService.TextoServicio(Servicio);
        public string Codigo => string.IsNullOrWhiteSpace(prestador.Codigo) ? "Sin C.O.D. registrado" : prestador.Codigo;
        public bool Pendiente => prestador.EsPropio is null;
        public bool? EsPropio { get; set; } = prestador.EsPropio;
    }

    public override string Titulo => $"Revisar prestadores · Remesa Nº {remesaId}";
    public override double AnchoEditor => Ancho.Estandar;
    public IReadOnlyList<Opcion> Opciones { get; } = [new("Núcleo propio", true), new("Colaborador", false)];
    public IReadOnlyList<Fila> Filas { get; } = prestadores.Select(p => new Fila(p)).ToArray();
    public string Motivo { get; set; } = string.Empty;
    public IReadOnlyDictionary<ServicioZafra, bool> Decisiones { get; private set; } = new Dictionary<ServicioZafra, bool>();

    protected override bool Validar(out string? error)
    {
        if (Filas.Any(f => f.EsPropio is null) || string.IsNullOrWhiteSpace(Motivo))
        {
            error = "Clasifique cada servicio pendiente e indique la fuente o el motivo de la revisión.";
            return false;
        }

        Decisiones = Filas.Where(f => f.Pendiente).ToDictionary(f => f.Servicio, f => f.EsPropio!.Value);
        error = null;
        return true;
    }
}
