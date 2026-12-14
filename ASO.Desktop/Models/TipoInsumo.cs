namespace ASO.Desktop.Models;

/// <summary>
/// Origen del movimiento de inventario de una línea de compra.
/// </summary>
public enum TipoInsumo
{
    Combustible,
    Repuesto
}

/// <summary>
/// El valor Lubricante se conserva para leer los documentos anteriores al catálogo único de Almacén.
/// </summary>
public enum TipoCombustible
{
    Diesel,
    Lubricante
}
