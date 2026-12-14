namespace ASO.Desktop.Models;

/// <summary>La tasa confirmada para una fecha efectiva, incluso si el proveedor la publicó antes.</summary>
public sealed class TasaBcvDia : IEntidad<int>, IDeOrganizacion
{
    public int Id { get; set; }
    public int OrganizacionId { get; set; }
    public DateOnly Fecha { get; set; }
    public DateOnly FechaFuente { get; set; }
    public decimal Valor { get; set; }
    public string Respaldo { get; set; } = string.Empty;
    public int? RegistradaPorId { get; set; }
    public DateTimeOffset RegistradaUtc { get; set; }
    public string Texto => $"BCV del {Fecha:dd/MM/yyyy}: {Valor:N4} Bs. por USD";
}
