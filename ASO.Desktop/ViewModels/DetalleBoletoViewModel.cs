using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.ViewModels;

/// <summary>Un renglón de la ficha: el concepto y su monto ya formateado.</summary>
public sealed record ConceptoBoleto(string Concepto, decimal Monto)
{
    public string MontoTexto => Monto.ToString("N2", CultureInfo.CurrentCulture);
}

/// <summary>
/// Ficha del boleto ya cargado, con estructura de factura: qué reconoce el central, qué descuenta
/// y cuánto queda por cobrar. Es de SOLO LECTURA, mismo patrón que <see cref="DetalleEventoViewModel"/>:
/// no valida, oculta Cancelar y su botón solo cierra.
///
/// Se abre con doble clic sobre la fila de la remesa en Operaciones · Registro de Operación; hasta
/// ahora el boleto solo se veía entrando al seguimiento de la remesa, que es más incómodo.
/// </summary>
public sealed class DetalleBoletoViewModel : CrudEditorViewModelBase
{
    private readonly Remesa _remesa;
    private readonly BoletoCentral _boleto;

    public DetalleBoletoViewModel(Remesa remesa)
    {
        _remesa = remesa;
        _boleto = remesa.Boleto ?? new BoletoCentral();

        // Solo los descuentos que el papel trae: un renglón en 0,00 es ruido en una factura.
        Conceptos = [.. new (string Concepto, decimal Monto)[]
        {
            ("Corte", _boleto.DescuentoCorte),
            ("Alza y empuje", _boleto.DescuentoAlzaEmpuje),
            ("Transporte", _boleto.DescuentoTransporte),
            ("Administración", _boleto.DescuentoAdministracion),
            ("Rural", _boleto.DescuentoRural),
            ("Investigación", _boleto.DescuentoInvestigacion)
        }
        .Where(d => d.Monto != 0m)
        .Select(d => new ConceptoBoleto(d.Concepto, d.Monto))];
    }

    public override string Titulo => _boleto.Numero.Length == 0
        ? $"Boleto · Remesa Nº {_remesa.Id}"
        : $"Boleto Nº {_boleto.Numero} · Remesa Nº {_remesa.Id}";

    public override string TextoAccion => "Cerrar";

    public override bool MuestraCancelar => false;

    public override double AnchoEditor => Ancho.Estandar;

    // --- Encabezado ---

    public string ResumenFinca =>
        $"{_remesa.FincaCodigoCam} · {_remesa.FincaNombre} — {_remesa.UbicacionTexto} — Placa {_remesa.VehiculoPlaca}";

    public string LlegadaTexto =>
        _remesa.LlegadaCentral is { } llegada
            ? $"Llegada al central: {llegada:dd/MM/yyyy HH:mm}"
            : "Sin fecha de llegada registrada";

    // --- Pesaje ---

    public string PesoBrutoTexto => Toneladas(_remesa.PesoBrutoT);
    public string TaraTexto => Toneladas(_remesa.TaraT);
    public string PesoNetoTexto => Toneladas(_remesa.PesoNetoT);

    // --- Calidad ---

    public string CalidadTexto => _boleto.CalidadTexto;

    // --- Montos, como en la factura ---

    public string CanaEntregadaTexto => Monto(_boleto.MontoCanaEntregada);

    public IReadOnlyList<ConceptoBoleto> Conceptos { get; }

    public bool HayDescuentos => Conceptos.Count > 0;

    public string TotalDescuentosTexto => Monto(_boleto.TotalDescuentos);

    public string ValorLiquidoTexto => Monto(_boleto.ValorLiquido);

    private static string Monto(decimal valor) => valor.ToString("N2", CultureInfo.CurrentCulture);

    private static string Toneladas(decimal? valor) =>
        valor is { } v ? v.ToString("N2", CultureInfo.CurrentCulture) : "—";

    protected override bool Validar(out string? error)
    {
        // No hay nada que validar: la ficha no escribe.
        error = null;
        return true;
    }
}
