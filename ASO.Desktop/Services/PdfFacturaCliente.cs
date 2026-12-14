using System.Globalization;
using System.IO;
using ASO.Desktop.Models;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace ASO.Desktop.Services;

public static class PdfFacturaCliente
{
    private const string Banda = "DOCUMENTO NO FISCAL";
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-VE");

    public static void Guardar(string ruta, FacturaCliente factura, Organizacion? emisorActual, MovimientoBanco? cobro = null)
    {
        var carpeta = Path.GetDirectoryName(Path.GetFullPath(ruta))!;
        var temporal = Path.Combine(carpeta, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var archivo = new FileStream(temporal, FileMode.CreateNew, FileAccess.Write))
                Escribir(archivo, factura, emisorActual, cobro);

            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporal))
                File.Delete(temporal);
        }
    }

    private static void Escribir(Stream destino, FacturaCliente factura, Organizacion? emisorActual, MovimientoBanco? cobro)
    {
        if (factura.FechaEmision is null)
            throw new InvalidOperationException("Solo se pueden exportar facturas que llegaron a emitirse.");

        var historica = factura.EmisorRazonSocial is null;
        if (historica && emisorActual?.Id != factura.OrganizacionId)
            throw new InvalidOperationException("No se encontró el núcleo de esta factura histórica.");

        var nombre = factura.EmisorRazonSocial ??
            (string.IsNullOrWhiteSpace(emisorActual!.RazonSocial) ? emisorActual.Nombre : emisorActual.RazonSocial);
        var rif = historica ? emisorActual!.Rif : factura.EmisorRif;
        var direccion = historica ? emisorActual!.DireccionFiscal : factura.EmisorDireccionFiscal;
        var telefono = historica ? emisorActual!.Telefono : factura.EmisorTelefono;
        var codigoCam = historica ? emisorActual!.CodigoCam : factura.EmisorCodigoCam;

        var titulo = $"Factura {factura.NumeroTexto}";
        var anulada = factura.Estado == EstadoFacturaCliente.Anulada;
        var documento = new Document();
        documento.Info.Title = titulo;
        documento.Info.Subject = Banda;
        documento.Info.Author = nombre;
        documento.Styles[StyleNames.Normal]!.Font.Name = "Arial";
        documento.Styles[StyleNames.Normal]!.Font.Size = 9;

        var seccion = documento.AddSection();
        seccion.PageSetup = documento.DefaultPageSetup.Clone();
        seccion.PageSetup.PageFormat = PageFormat.Letter;
        seccion.PageSetup.TopMargin = Unit.FromCentimeter(2);
        seccion.PageSetup.BottomMargin = Unit.FromCentimeter(2);
        seccion.PageSetup.LeftMargin = Unit.FromCentimeter(2);
        seccion.PageSetup.RightMargin = Unit.FromCentimeter(2);

        var pie = seccion.Footers.Primary.AddParagraph();
        pie.Format.Alignment = ParagraphAlignment.Right;
        pie.Format.Font.Size = 8;
        pie.AddText($"{titulo} · {Banda}{(anulada ? " · ANULADA" : "")} · Página ");
        pie.AddPageField();
        pie.AddText(" de ");
        pie.AddNumPagesField();

        var emisor = seccion.AddParagraph(nombre);
        emisor.Format.Font.Size = 13;
        emisor.Format.Font.Bold = true;
        if (historica)
            seccion.AddParagraph("Datos actuales del emisor (factura histórica)");
        if (!string.IsNullOrWhiteSpace(rif))
            seccion.AddParagraph($"RIF {rif}");
        if (!string.IsNullOrWhiteSpace(direccion))
            seccion.AddParagraph(direccion);
        if (!string.IsNullOrWhiteSpace(telefono))
            seccion.AddParagraph($"Teléfono {telefono}");
        if (!string.IsNullOrWhiteSpace(codigoCam))
            seccion.AddParagraph($"C.O.D. {codigoCam}");

        var encabezado = seccion.AddParagraph(titulo);
        encabezado.Format.Font.Size = 15;
        encabezado.Format.Font.Bold = true;
        encabezado.Format.SpaceBefore = Unit.FromPoint(12);

        var banda = seccion.AddParagraph(anulada ? $"{Banda} · ANULADA" : Banda);
        banda.Format.Alignment = ParagraphAlignment.Center;
        banda.Format.Font.Size = 11;
        banda.Format.Font.Bold = true;
        banda.Format.Shading.Color = Colors.LightGray;
        banda.Format.Borders.Width = Unit.FromPoint(0.75);
        banda.Format.SpaceBefore = Unit.FromPoint(6);
        banda.Format.SpaceAfter = Unit.FromPoint(10);

        var datos = seccion.AddTable();
        datos.AddColumn(Unit.FromCentimeter(8.6));
        datos.AddColumn(Unit.FromCentimeter(0.4));
        datos.AddColumn(Unit.FromCentimeter(8.6));
        var filaDatos = datos.AddRow();
        AgregarDato(filaDatos.Cells[0], "Emisión", factura.EmisionTexto);
        AgregarDato(filaDatos.Cells[0], "Vencimiento", factura.VencimientoTexto);
        AgregarDato(filaDatos.Cells[2], "Cliente", factura.ClienteNombre);
        if (factura.TasaBcvEmision is { } valorBcv && factura.FechaTasaBcvEmision is { } fechaBcv)
        {
            AgregarDato(filaDatos.Cells[2], "Tasa BCV",
                $"Bs. {valorBcv.ToString("N4", Cultura)} por USD ({fechaBcv:dd/MM/yyyy})");
            if (factura.TasaBcvUltimaDisponible)
                filaDatos.Cells[2].AddParagraph("Última tasa disponible al emitir");
        }
        else
        {
            filaDatos.Cells[2].AddParagraph("Sin tasa BCV registrada");
        }

        seccion.AddParagraph().Format.SpaceAfter = Unit.FromPoint(4);
        var tabla = seccion.AddTable();
        tabla.Format.Font.Size = 8.5;
        tabla.Borders.Width = Unit.FromPoint(0.5);
        tabla.Borders.Color = Colors.LightGray;
        tabla.AddColumn(Unit.FromCentimeter(1.6));
        tabla.AddColumn(Unit.FromCentimeter(4.1));
        tabla.AddColumn(Unit.FromCentimeter(3.0));
        AgregarColumnaNumerica(tabla, 2.5);
        AgregarColumnaNumerica(tabla, 3.2);
        AgregarColumnaNumerica(tabla, 3.2);

        var cabecera = AgregarFila(tabla, "Remesa", "Finca", "Servicio", "Cantidad", "Tarifa USD", "Importe USD");
        cabecera.HeadingFormat = true;
        cabecera.Format.Font.Bold = true;
        cabecera.Shading.Color = Colors.LightGray;

        foreach (var linea in factura.Lineas.OrderBy(l => l.RemesaId).ThenBy(l => l.Servicio))
        {
            AgregarFila(tabla, linea.RemesaTexto, linea.FincaNombre, linea.ServicioTexto,
                linea.CantidadConUnidad(Cultura), linea.TarifaPorUnidad(Cultura), linea.Monto.ToString("N2", Cultura));
        }

        var total = seccion.AddParagraph($"Total USD   {factura.Total.ToString("N2", Cultura)}");
        total.Format.Alignment = ParagraphAlignment.Right;
        total.Format.Font.Bold = true;
        total.Format.SpaceBefore = Unit.FromPoint(8);
        if (factura.TasaBcvEmision is { } tasa)
        {
            total.Format.KeepWithNext = true;
            var referencia = seccion.AddParagraph(
                $"Equivalente referencial al emitir Bs.   {factura.TotalReferencialBs(tasa).ToString("N2", Cultura)}");
            referencia.Format.Alignment = ParagraphAlignment.Right;
        }

        if (cobro is not null)
        {
            var pago = seccion.AddParagraph($"Cobrado el {cobro.Fecha:dd/MM/yyyy}: " +
                $"{cobro.Monto.ToString("N2", Cultura)} {cobro.MonedaReal?.ToString() ?? "(moneda por revisar)"}");
            pago.Format.SpaceBefore = Unit.FromPoint(10);
            pago.Format.KeepWithNext = true;
            seccion.AddParagraph(cobro.TasaBcvAplicada is { } tasaCobro && cobro.FechaTasaBcv is { } dia
                ? $"BCV del cobro: {tasaCobro.ToString("N4", Cultura)} Bs. por USD ({dia:dd/MM/yyyy})"
                : "BCV del cobro pendiente de revisión");
        }

        var renderer = new PdfDocumentRenderer { Document = documento };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        pdf.Save(destino, closeStream: false);
    }

    private static void AgregarDato(Cell celda, string etiqueta, string valor)
    {
        var parrafo = celda.AddParagraph();
        parrafo.AddFormattedText($"{etiqueta}: ", TextFormat.Bold);
        parrafo.AddText(valor);
    }

    private static void AgregarColumnaNumerica(Table tabla, double ancho)
    {
        tabla.AddColumn(Unit.FromCentimeter(ancho)).Format.Alignment = ParagraphAlignment.Right;
    }

    private static Row AgregarFila(Table tabla, params string[] valores)
    {
        var fila = tabla.AddRow();
        for (var i = 0; i < valores.Length; i++)
            fila.Cells[i].AddParagraph(valores[i]);
        return fila;
    }
}
