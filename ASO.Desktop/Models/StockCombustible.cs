namespace ASO.Desktop.Models;

public enum ProductoCombustible
{
    Gasoil = 1,
    Gasolina = 2
}

public enum ClaseStockCombustible
{
    General,
    Deposito,
    Galoneras,
    TamboresBarriles
}

/// <summary>Saldo en litros de un depósito, una presentación o la existencia general.</summary>
public class StockCombustible : IEntidad<int>, IDeOrganizacion
{
    /// <summary>Nucleo (organizacion) duenno de la fila; lo estampa AsoDbContext.SaveChanges.</summary>
    public int OrganizacionId { get; set; }

    public int Id { get; set; }

    public string Nombre { get; set; } = string.Empty;
    public ProductoCombustible? Producto { get; set; }
    public ClaseStockCombustible Clase { get; set; }

    public decimal CapacidadL { get; set; }
    public decimal ExistenciaL { get; set; }
    public bool Activo { get; set; } = true;

    public bool TieneCapacidadFija => CapacidadL > 0;
    public bool EsDeposito => Clase == ClaseStockCombustible.Deposito;

    public decimal PorcentajeLleno => CapacidadL <= 0 ? 0 : ExistenciaL * 100m / CapacidadL;

    public string ExistenciaTexto => TieneCapacidadFija
        ? $"{ExistenciaL:N2} / {CapacidadL:N2} L"
        : $"{ExistenciaL:N2} L";

    public string PorcentajeTexto => $"{PorcentajeLleno:N0} %";
    public string NombreVisible => Clase == ClaseStockCombustible.General && Producto == ProductoCombustible.Gasoil
        ? "Saldo general" : Nombre;
    public string Etiqueta => $"{NombreVisible} · {ExistenciaTexto}";
    public string EspacioTexto => TieneCapacidadFija ? $"{CapacidadL - ExistenciaL:N2} L libres" : string.Empty;
    public string EtiquetaDestino => TieneCapacidadFija ? $"{NombreVisible} · {EspacioTexto}" : Etiqueta;

    /// <summary>Copia superficial (solo hay tipos de valor y cadenas) para no mutar el original en la lista.</summary>
    public StockCombustible Clonar() => (StockCombustible)MemberwiseClone();
}
