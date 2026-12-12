namespace ASO.Desktop.Models;

public enum UnidadBoletoPesaje
{
    Chuto,
    Remolque
}

public sealed class BoletoPesaje : IDeOrganizacion
{
    public int OrganizacionId { get; set; }
    public int RemesaId { get; set; }
    public UnidadBoletoPesaje Unidad { get; init; }
    public string NumeroEntrada { get; init; } = string.Empty;
    public DateTime Entrada { get; init; }
    public DateTime Salida { get; init; }
    public string Vehiculo { get; init; } = string.Empty;
    public string Motorista { get; set; } = string.Empty;
    public string Placa { get; init; } = string.Empty;
    public string Transportadora { get; init; } = string.Empty;
    public string OperadorBascula { get; init; } = string.Empty;
    public int BrutoKg { get; init; }
    public int TaraKg { get; init; }
    public int NetoKg => BrutoKg - TaraKg;
    public decimal BrutoToneladas => BrutoKg / 1000m;
    public decimal TaraToneladas => TaraKg / 1000m;
    public decimal NetoToneladas => NetoKg / 1000m;
    public string Observaciones { get; init; } = string.Empty;
}

public sealed class FotoBoletoPesaje : IDeOrganizacion
{
    public int OrganizacionId { get; set; }
    public int RemesaId { get; init; }
    public UnidadBoletoPesaje Unidad { get; init; }
    public byte[] Contenido { get; set; } = [];
}

public sealed record DatosComunesPesaje(string OrdenCosecha, string NumeroCarga, decimal DistanciaKm);
