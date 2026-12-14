using System.Globalization;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public static class LecturaInstrumento
{
    public const string FormatoEsperado = "Indique una lectura no negativa, con hasta 16 cifras enteras y dos decimales.";

    public static bool EsValida(decimal valor) =>
        valor is >= 0 and <= 9999999999999999.99m && decimal.Round(valor, 2) == valor;

    public static bool IntentarLeer(string texto, out decimal valor) =>
        decimal.TryParse(texto.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.CurrentCulture, out valor) && EsValida(valor);

    public static decimal? UltimaRegistrada(ActivoFlota activo) =>
        activo.EsTransporte ? activo.OdometroKm : activo.HorometroHoras;

    public static string Formatear(decimal valor, bool odometro) =>
        $"{valor:0.##} {(odometro ? "km" : "h")}";

    public static string Referencia(ActivoFlota activo) =>
        UltimaRegistrada(activo) is { } ultima
            ? $"Última lectura registrada: {Formatear(ultima, activo.EsTransporte)}."
            : "Sin lecturas registradas.";

    public static string? ErrorRegistro(ActivoFlota activo, decimal? lectura)
    {
        if (lectura is not { } valor)
            return null;
        if (!activo.TieneInstrumento)
            return "El uso del remolque se estima a partir de sus remesas.";
        if (!EsValida(valor))
            return FormatoEsperado;

        return UltimaRegistrada(activo) is { } ultima && valor < ultima
            ? $"La lectura de {activo.Etiqueta} debe ser igual o mayor que la última registrada ({Formatear(ultima, activo.EsTransporte)})."
            : null;
    }

    public static string? ErrorFinal(decimal? inicial, decimal final, bool odometro, string unidad)
    {
        var instrumento = odometro ? "odómetro" : "horómetro";
        if (inicial is not { } inicio)
            return $"Indique el {instrumento} inicial de {unidad}.";
        if (!EsValida(inicio) || !EsValida(final))
            return FormatoEsperado;

        return final <= inicio
            ? $"El {instrumento} final de {unidad} debe ser mayor que el inicial ({Formatear(inicio, odometro)})."
            : null;
    }
}
