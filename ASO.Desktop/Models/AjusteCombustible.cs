namespace ASO.Desktop.Models;

public enum TipoAjusteCombustible
{
    Entrada,
    Salida
}

public sealed class AjusteCombustible : IDeOrganizacion
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int OrganizacionId { get; set; }
    public int StockId { get; init; }
    public string StockNombre { get; set; } = string.Empty;
    public ProductoCombustible Producto { get; set; }
    public TipoAjusteCombustible Tipo { get; init; }
    public decimal Litros { get; init; }
    public decimal ExistenciaAnterior { get; set; }
    public decimal ExistenciaResultante { get; set; }
    public DateTime FechaUtc { get; set; }
    public int UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;

    public DateTime? FechaAnulacionUtc { get; set; }
    public int? AnuladoPorId { get; set; }
    public string? AnuladoPorNombre { get; set; }
    public string? MotivoAnulacion { get; set; }

    public decimal VariacionL => Tipo == TipoAjusteCombustible.Entrada ? Litros : -Litros;
    public string FechaTexto => HoraLocal(FechaUtc).ToString("dd/MM/yyyy HH:mm");
    public string EstadoTexto => FechaAnulacionUtc.HasValue ? "Anulado" : "Registrado";
    public string VariacionTexto => $"{(Tipo == TipoAjusteCombustible.Entrada ? "+" : "−")}{Litros:N2} L";
    public string? AnulacionTexto => FechaAnulacionUtc is { } fecha
        ? $"{HoraLocal(fecha):dd/MM/yyyy HH:mm} · {AnuladoPorNombre} · {MotivoAnulacion}"
        : null;

    private static DateTime HoraLocal(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
}
