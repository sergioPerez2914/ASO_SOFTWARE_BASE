using ASO.Desktop.Models;

namespace ASO.Desktop.ViewModels;

public sealed record FilaSalidaCombustible(
    DateTime Fecha,
    string Tipo,
    string Origen,
    string Destino,
    decimal Litros,
    string Referencia,
    string Estado,
    string Motivo,
    AjusteCombustible? Ajuste = null)
{
    public string FechaTexto => $"{Fecha:dd/MM/yyyy HH:mm}";
    public string LitrosTexto => $"{Litros:N2} L";

    public string Detalle => Ajuste is { } ajuste
        ? $"Saldo anterior: {ajuste.ExistenciaAnterior:N2} L · Saldo resultante: {ajuste.ExistenciaResultante:N2} L · {ajuste.UsuarioNombre}{DetalleAnulacion(ajuste)}"
        : string.Empty;

    internal static IEnumerable<FilaSalidaCombustible> CrearHistorial(IEnumerable<ValeCombustible> vales,
        IEnumerable<TrasladoCombustible> traslados, IEnumerable<AjusteCombustible> ajustes,
        IEnumerable<RecepcionMercancia> recepciones)
    {
        foreach (var vale in vales)
        {
            if (vale.Litros <= 0 ||
                (vale.Estado != EstadoVale.Confirmado && (vale.Estado != EstadoVale.Anulado || !vale.FechaConfirmacion.HasValue)))
                continue;

            var tipo = vale.EsCompraEnRuta ? "Compra en ruta" : "Despacho por vale";
            var origen = vale.EsCompraEnRuta ? vale.EstacionServicio : vale.StockCombustibleNombre;
            yield return new(vale.FechaConfirmacion ?? vale.Fecha, tipo, origen, vale.ActivoEtiqueta,
                vale.Litros, $"Vale Nº {vale.Id}", vale.EstadoTexto, vale.MotivoAnulacion ?? vale.Notas);
        }

        foreach (var traslado in traslados)
            yield return new(HoraLocal(traslado.FechaUtc), "Traslado interno", traslado.OrigenNombre, traslado.DestinoNombre,
                traslado.Litros, string.Empty, "Registrado", traslado.Motivo);

        foreach (var ajuste in ajustes)
        {
            if (ajuste.Tipo == TipoAjusteCombustible.Salida)
            {
                yield return new(HoraLocal(ajuste.FechaUtc), "Ajuste de salida", ajuste.StockNombre, string.Empty,
                    ajuste.Litros, string.Empty, ajuste.EstadoTexto, ajuste.Motivo, ajuste);
            }
            else if (ajuste.FechaAnulacionUtc is { } anulacion)
            {
                yield return new(HoraLocal(anulacion), "Anulación de ajuste de entrada", ajuste.StockNombre, string.Empty,
                    ajuste.Litros, "Ajuste de combustible", "Registrado", ajuste.MotivoAnulacion ?? string.Empty);
            }
        }

        foreach (var recepcion in recepciones)
        {
            if (recepcion.Estado != EstadoRecepcionMercancia.Anulada || !recepcion.FechaConfirmacion.HasValue ||
                recepcion.FechaAnulacion is not { } anulacion)
                continue;

            var destinos = recepcion.Lineas.Where(l => l.EsDiesel && l.CantidadRecibida > 0)
                .SelectMany(DestinosDeRecepcion).GroupBy(d => d.StockId);
            foreach (var destino in destinos)
            {
                var nombre = destino.Select(d => d.Nombre).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                    ?? $"Saldo Nº {destino.Key}";
                yield return new(anulacion, "Anulación de recepción", nombre, string.Empty,
                    destino.Sum(d => d.Litros), $"Recepción Nº {recepcion.Id}", "Registrado", recepcion.MotivoAnulacion ?? string.Empty);
            }
        }
    }

    private static IEnumerable<DestinoRecepcionCombustible> DestinosDeRecepcion(RecepcionMercanciaLinea linea)
    {
        if (linea.DestinosCombustible.Count > 0)
            return linea.DestinosCombustible;
        return linea.StockCombustibleId is { } saldo
            ? [new(saldo, linea.CantidadRecibida) { Nombre = linea.StockCombustibleNombre }]
            : [];
    }

    private static DateTime HoraLocal(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    private static string DetalleAnulacion(AjusteCombustible ajuste) =>
        ajuste.AnulacionTexto is { } anulacion ? $" · Anulación: {anulacion}" : string.Empty;
}
