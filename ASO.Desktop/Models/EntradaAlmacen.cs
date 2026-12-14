namespace ASO.Desktop.Models;

public enum OrigenEntradaAlmacen
{
    CostoHistorico,
    Recepcion,
    Ajuste
}

/// <summary>Ingreso de almacén y, cuando se indica, registro del costo unitario.</summary>
public sealed class EntradaAlmacen : IEntidad<int>, IDeOrganizacion
{
    public int Id { get; set; }
    public int OrganizacionId { get; set; }
    public string ArticuloCodigo { get; set; } = string.Empty;
    public string ArticuloNombre { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Unidad { get; set; } = string.Empty;
    public OrigenEntradaAlmacen Origen { get; set; }
    public int? RecepcionId { get; set; }
    public bool Anulada { get; set; }
    public DateTime FechaUtc { get; set; }
    public int RegistradoPorId { get; set; }
    public string RegistradoPor { get; set; } = string.Empty;
    public string Motivo { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal? ExistenciaAnterior { get; set; }
    public decimal? ExistenciaResultante { get; set; }
    public decimal? CostoUnitario { get; set; }
    public Moneda? MonedaCosto { get; set; }

    public string FechaTexto => DateTime.SpecifyKind(FechaUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");
    public string CantidadTexto => $"{Cantidad:N2} {Unidad}";
    public string CostoTexto => CostoUnitario is { } costo ? Dinero.Texto(costo, MonedaCosto) : "—";
}
