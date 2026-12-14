namespace ASO.Desktop.Models;

public enum Moneda
{
    USD = 1,
    Bs = 2
}

public static class Dinero
{
    public static IReadOnlyList<Moneda> Monedas { get; } = [Moneda.USD, Moneda.Bs];

    public static Moneda? MonedaCuenta(string? texto) => texto?.Trim().ToUpperInvariant() switch
    {
        "USD" or "US$" => Moneda.USD,
        "BS" or "BS." or "VES" => Moneda.Bs,
        _ => null
    };

    public static string Texto(decimal importe, Moneda? moneda) =>
        $"{importe:N2} {moneda?.ToString() ?? "(moneda por revisar)"}";

    public static string ConReferencia(decimal importe, Moneda? moneda, decimal? tasa, DateOnly? fecha) =>
        moneda == Moneda.USD && tasa is > 0 && fecha is { } dia
            ? $"{Texto(importe, moneda)} · {Convertir(importe, Moneda.USD, Moneda.Bs, tasa.Value):N2} Bs. (BCV {dia:dd/MM/yyyy})"
            : moneda == Moneda.USD ? $"{Texto(importe, moneda)} · BCV sin confirmar" : Texto(importe, moneda);

    public static decimal Redondear(decimal importe) => Math.Round(importe, 2, MidpointRounding.AwayFromZero);

    public static decimal Convertir(decimal importe, Moneda origen, Moneda destino, decimal tasaBcv) =>
        Redondear(origen == destino ? importe : destino == Moneda.Bs ? importe * tasaBcv : importe / tasaBcv);

    public static string Totales<T>(IEnumerable<T> items, Func<T, decimal> importe, Func<T, Moneda?> moneda) =>
        string.Join(" · ", items.GroupBy(moneda).OrderBy(g => g.Key).Select(g => Texto(g.Sum(importe), g.Key)).DefaultIfEmpty("—"));
}
