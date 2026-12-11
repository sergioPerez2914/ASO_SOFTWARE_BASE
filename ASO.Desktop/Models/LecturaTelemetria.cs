namespace ASO.Desktop.Models;

/// <summary>Lectura de campo, con la unidad y el autor tal como eran al registrarla.</summary>
public sealed class LecturaTelemetria : IDeOrganizacion
{
    public Guid Id { get; init; }
    public int OrganizacionId { get; set; }
    public int ActivoId { get; init; }
    public bool EsTransporte { get; init; }
    public decimal Valor { get; init; }
    public DateTime Fecha { get; init; }
    public int UsuarioId { get; init; }
    public string Autor { get; init; } = string.Empty;
    public string Nota { get; init; } = string.Empty;
}
