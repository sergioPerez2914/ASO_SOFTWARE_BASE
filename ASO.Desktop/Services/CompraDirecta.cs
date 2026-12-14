using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public sealed record CompraDirecta(int? ProveedorId, int? FacturaExistenteId, decimal Importe)
{
    internal FacturaProveedor? Preparar(DateTime fecha, decimal costo, string descripcion,
        int usuarioId, TasaBcvDia? tasa)
    {
        if (FacturaExistenteId is not null)
            return null;
        if (ProveedorId is not { } id || Importe <= 0 || Importe != Dinero.Redondear(Importe)
            || Importe > Dinero.Redondear(costo))
            throw new InvalidOperationException("Indica el proveedor y el importe externo en USD, hasta el costo registrado.");

        return new FacturaProveedor
        {
            ProveedorId = id, FechaEmision = fecha.Date, CreadoPorId = usuarioId, FechaCreacion = DateTime.Now,
            Descripcion = descripcion[..Math.Min(descripcion.Length, 500)], Estado = EstadoFacturaProveedor.Borrador,
            MonedaImporte = Moneda.USD, Monto = Importe, TasaBcvReferencia = tasa?.Valor, FechaBcvReferencia = tasa?.Fecha
        };
    }
}
