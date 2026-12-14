namespace ASO.Desktop.Models;

public sealed class FotoArticuloAlmacen : IDeOrganizacion
{
    public string ArticuloCodigo { get; set; } = string.Empty;
    public int OrganizacionId { get; set; }
    public byte[] Datos { get; set; } = [];
}
