using ASO.Desktop.Models;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace ASO.Desktop.Services;

public sealed record CampoBoletoPesaje(string Nombre, string Valor, bool IniciaBloque = false);

public static class PdfBoletoPesaje
{
    public static IReadOnlyList<CampoBoletoPesaje> Campos(Remesa remesa, BoletoPesaje boleto) =>
    [
        new("N.º de entrada", boleto.NumeroEntrada),
        new("N.º de carga", remesa.NumeroCarga),
        new("Entrada", boleto.Entrada.ToString("dd'/'MM'/'yyyy HH':'mm"), IniciaBloque: true),
        new("Salida", boleto.Salida.ToString("dd'/'MM'/'yyyy HH':'mm")),
        new("Orden de cosecha", remesa.OrdenCosecha, IniciaBloque: true),
        new("Vehículo", boleto.Vehiculo),
        new("Motorista", boleto.Motorista),
        new("Placa", boleto.Placa),
        new("Transportadora", boleto.Transportadora),
        new("Finca", remesa.FincaIdentificacionTexto),
        new("Distancia", $"{remesa.DistanciaBoletoKm:0.##} km"),
        new("Operador de báscula", boleto.OperadorBascula),
        new("Bruto", $"{boleto.BrutoToneladas:N3} t", IniciaBloque: true),
        new("Tara", $"{boleto.TaraToneladas:N3} t"),
        new("Neto", $"{boleto.NetoToneladas:N3} t"),
        new("Observaciones", boleto.Observaciones, IniciaBloque: true)
    ];

    public static void Exportar(string ruta, Remesa remesa, IEnumerable<BoletoPesaje> boletos)
    {
        using var documento = new PdfDocument();
        documento.Info.Title = $"Boletos de pesaje · Remesa {remesa.Id}";
        var titulo = new XFont("Arial", 20, XFontStyleEx.Bold);
        var etiqueta = new XFont("Arial", 10, XFontStyleEx.Bold);
        var texto = new XFont("Arial", 10);

        foreach (var boleto in boletos.OrderBy(b => b.Posicion).ThenBy(b => b.Unidad))
        {
            var pagina = documento.AddPage();
            pagina.Size = PageSize.A4;
            using var lienzo = XGraphics.FromPdfPage(pagina);
            lienzo.DrawString(boleto.Etiqueta, titulo, XBrushes.Black, 48, 65);
            lienzo.DrawString($"Remesa Nº {remesa.Id}", texto, XBrushes.Black, 48, 91);
            lienzo.DrawLine(XPens.Black, 48, 108, pagina.Width.Point - 48, 108);
            var y = 134d;
            foreach (var campo in Campos(remesa, boleto))
            {
                if (campo.IniciaBloque)
                {
                    lienzo.DrawLine(XPens.Gray, 48, y - 7, pagina.Width.Point - 48, y - 7);
                    y += 9;
                }
                lienzo.DrawString(campo.Nombre, etiqueta, XBrushes.Black, 48, y);
                foreach (var linea in PartirLineas(campo.Valor, lienzo, texto, pagina.Width.Point - 228))
                {
                    lienzo.DrawString(linea, texto, XBrushes.Black, 180, y);
                    y += 13;
                }
                y += 6;
            }
        }

        documento.Save(ruta);
    }

    private static IEnumerable<string> PartirLineas(string texto, XGraphics lienzo, XFont fuente, double ancho)
    {
        var restante = string.IsNullOrWhiteSpace(texto)
            ? "—"
            : string.Join(" ", texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        while (lienzo.MeasureString(restante, fuente).Width > ancho)
        {
            var corte = restante.Length;
            while (lienzo.MeasureString(restante[..corte], fuente).Width > ancho)
                corte--;
            var espacio = restante[..corte].LastIndexOf(' ');
            corte = espacio > 0 ? espacio : corte;
            yield return restante[..corte];
            restante = restante[corte..].TrimStart();
        }
        yield return restante;
    }
}
