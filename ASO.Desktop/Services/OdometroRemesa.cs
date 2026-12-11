using System.Globalization;

namespace ASO.Desktop.Services;

public static class OdometroRemesa
{
    public const string FormatoEsperado = "Indique una lectura de odómetro no negativa y con hasta dos decimales.";
    public const int MaximoMotivo = 380;

    public static bool EsValido(decimal valor) =>
        valor is >= 0 and <= 9999999999999999.99m && decimal.Round(valor, 2) == valor;

    public static bool TryLeer(string texto, out decimal valor) =>
        decimal.TryParse(texto.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.CurrentCulture, out valor) && EsValido(valor);

    public static string? ErrorRecorrido(decimal inicio, decimal llegada)
    {
        if (!EsValido(inicio) || !EsValido(llegada))
            return FormatoEsperado;

        return llegada > inicio ? null : "El odómetro de llegada debe ser mayor que el odómetro inicial.";
    }
}
