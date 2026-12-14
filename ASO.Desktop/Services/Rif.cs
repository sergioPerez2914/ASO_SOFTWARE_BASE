using System.Text.RegularExpressions;

namespace ASO.Desktop.Services;

public static partial class Rif
{
    private const string Prefijos = "VEJPG";
    private static readonly int[] Pesos = [3, 2, 7, 6, 5, 4, 3, 2];

    [GeneratedRegex(@"^([VEJPG])([0-9]{8})([0-9])$")]
    private static partial Regex Patron();

    public static string? Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var limpio = new string(texto.ToUpperInvariant()
            .Where(c => c != '-' && c != '.' && !char.IsWhiteSpace(c)).ToArray());
        var partes = Patron().Match(limpio);
        return partes.Success ? $"{partes.Groups[1]}-{partes.Groups[2]}-{partes.Groups[3]}" : null;
    }

    public static string? Error(string? texto)
    {
        if (Normalizar(texto) is not { } normal)
            return "Escribe un RIF completo con dígito verificador, con el formato J-12345678-9.";

        var suma = (Prefijos.IndexOf(normal[0]) + 1) * 4;
        for (var i = 0; i < Pesos.Length; i++)
            suma += (normal[i + 2] - '0') * Pesos[i];

        var verificador = 11 - suma % 11;
        if (verificador >= 10)
            verificador = 0;

        return verificador == normal[^1] - '0' ? null : $"El dígito verificador del RIF {normal} no coincide.";
    }
}
