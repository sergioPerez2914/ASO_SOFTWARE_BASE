namespace ASO.Desktop.Models;

public sealed class TasaBcv : IEntidad<int>, IDeOrganizacion
{
    public int Id { get; set; }
    public int OrganizacionId { get; set; }
    public DateOnly Fecha { get; set; }
    public decimal Valor { get; set; }
    public DateTimeOffset ConsultadaUtc { get; set; }

    public string Texto => $"Bs. {Valor:N4} por USD · {Fecha:dd/MM/yyyy}";
}
