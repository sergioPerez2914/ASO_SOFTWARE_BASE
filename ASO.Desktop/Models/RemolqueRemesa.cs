namespace ASO.Desktop.Models;

public sealed class RemolqueRemesa : IDeOrganizacion
{
    public int OrganizacionId { get; set; }
    public int RemesaId { get; set; }
    public int? ActivoId { get; init; }
    public int Posicion { get; init; }
    public string Placa { get; init; } = string.Empty;
}
