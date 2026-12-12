namespace ASO.Desktop.Models;

public sealed class NucleoColaborador : IEntidad<int>, IDeOrganizacion
{
    public int Id { get; set; }
    public int OrganizacionId { get; set; }
    public string CodigoCam { get; init; } = string.Empty;
    public string Nombre { get; init; } = string.Empty;
    public string Etiqueta => $"{CodigoCam} · {Nombre}";
}
