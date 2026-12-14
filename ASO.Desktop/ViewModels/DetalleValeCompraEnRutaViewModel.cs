using ASO.Desktop.Models;

namespace ASO.Desktop.ViewModels;

public sealed record DatoValeCompraEnRuta(string Nombre, string Valor);

public sealed class DetalleValeCompraEnRutaViewModel(ValeCombustible vale, MovimientoBanco? pago) : CrudEditorViewModelBase
{
    public override string Titulo => $"Vale de compra en ruta Nº {vale.Id}";
    public override string TextoAccion => "Cerrar";
    public override bool MuestraCancelar => false;

    public IReadOnlyList<DatoValeCompraEnRuta> Compra { get; } =
    [
        new("Estado", vale.EstadoTexto),
        new("Estación", vale.EstacionServicio),
        new("Fecha del repostaje", vale.Fecha.ToString("dd/MM/yyyy")),
        new("Activo", vale.ActivoEtiqueta),
        new("Lectura", vale.LecturaTexto),
        new("Litros de gasoil", vale.LitrosTexto),
        new("Comprobante de compra", vale.ComprobanteCompra),
        new("Precio por litro", vale.PrecioLitroUsd is { } precio ? $"{precio:0.####} USD/L" : "—"),
        new("Total de la compra", vale.TotalCompraUsd is { } total ? Dinero.Texto(total, Moneda.USD) : "—")
    ];

    public IReadOnlyList<DatoValeCompraEnRuta> Pago { get; } = CrearDetallePago(pago);
    public string MotivoAnulacion => vale.MotivoAnulacion ?? string.Empty;

    protected override bool Validar(out string? error)
    {
        error = null;
        return true;
    }

    private static IReadOnlyList<DatoValeCompraEnRuta> CrearDetallePago(MovimientoBanco? pago)
    {
        if (pago is null)
            return [new("Estado", "Sin salida de Banco")];

        var datos = new List<DatoValeCompraEnRuta>
        {
            new("Movimiento", $"Nº {pago.Id} · {pago.EstadoTexto}"),
            new("Cuenta", pago.CuentaNombre),
            new("Fecha efectiva", pago.FechaTexto),
            new("Importe real", pago.MontoTexto),
            new("Tasa BCV", pago.TasaBcvTexto),
            new("Comprobante de pago", pago.Comprobante)
        };
        if (pago.ImporteEsperado is { } esperado && esperado != pago.Monto)
        {
            datos.Add(new("Importe esperado", Dinero.Texto(esperado, pago.MonedaReal)));
            datos.Add(new("Diferencia", pago.DiferenciaTexto));
            datos.Add(new("Motivo de la diferencia", pago.MotivoDiferencia));
        }
        return datos;
    }
}
