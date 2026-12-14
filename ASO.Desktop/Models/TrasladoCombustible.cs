namespace ASO.Desktop.Models;

public sealed class TrasladoCombustible : IDeOrganizacion
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int OrganizacionId { get; set; }
    public int OrigenId { get; init; }
    public int DestinoId { get; init; }
    public string OrigenNombre { get; set; } = string.Empty;
    public string DestinoNombre { get; set; } = string.Empty;
    public ProductoCombustible Producto { get; set; }
    public decimal Litros { get; init; }
    public DateTime FechaUtc { get; set; }
    public int UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string Motivo { get; init; } = string.Empty;
    public string FechaTexto => DateTime.SpecifyKind(FechaUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");
}
