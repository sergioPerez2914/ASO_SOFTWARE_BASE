using System;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Reglas de la salida de inventario. Mismo contrato que <see cref="RemesaService"/>: los
/// métodos <c>PuedeX</c> alimentan el <c>CanExecute</c> de los botones y las transiciones
/// vuelven a validar antes de aplicar efectos, porque el botón deshabilitado es cortesía
/// visual y la regla la impone el servicio.
///
/// Al confirmar se aplican tres efectos en la misma operación: se descuenta el stock, se fija
/// el costo del artículo como copia dentro del documento, y —si la salida se imputó a un
/// mantenimiento— se recalcula el costo de repuestos de ese mantenimiento. Con eso el registro
/// de taller deja de depender de una cifra escrita a mano.
/// </summary>
public sealed class InventarioService
{
    private readonly ISalidaInventarioDataSource _salidas;
    private readonly IInventoryDataSource _articulos;
    private readonly ISesionActual _sesion;

    public InventarioService(ISalidaInventarioDataSource salidas,
                             IInventoryDataSource articulos,
                             ISesionActual sesion)
    {
        _salidas = salidas;
        _articulos = articulos;
        _sesion = sesion;
    }

    // --- Reglas de transición (alimentan el CanExecute) ---

    public bool PuedeEditar(SalidaInventario s) => s.Estado == EstadoSalida.Borrador;

    public bool PuedeEliminar(SalidaInventario s) => s.Estado == EstadoSalida.Borrador;

    public bool PuedeConfirmar(SalidaInventario s) => s.Estado == EstadoSalida.Borrador;

    public bool PuedeAnular(SalidaInventario s) =>
        s.Estado is EstadoSalida.Borrador or EstadoSalida.Confirmada;

    /// <summary>
    /// ¿Faltan datos para confirmar? Se usa antes de la transición y también desde el editor,
    /// para que el usuario vea qué le falta sin tener que intentar confirmar.
    /// </summary>
    public static bool EstaCompleta(SalidaInventario s, out string? faltantes)
    {
        var falta = new System.Collections.Generic.List<string>();

        if (string.IsNullOrWhiteSpace(s.ArticuloCodigo))
            falta.Add("el artículo");

        if (s.Cantidad <= 0)
            falta.Add("la cantidad");

        if (string.IsNullOrWhiteSpace(s.Motivo) && s.ActivoId is null)
            falta.Add("el motivo o el activo de destino");

        faltantes = falta.Count == 0 ? null : string.Join(", ", falta);
        return falta.Count == 0;
    }

    // --- Transiciones ---

    public bool PuedeRegistrarAjuste => _sesion.Puede(Permisos.Inventario.RegistrarAjuste);

    public static bool ValidarAjuste(decimal cantidad, string motivo, decimal? costo, out string? error)
    {
        if (cantidad <= 0 || cantidad >= 10_000_000_000_000_000m || cantidad != Dinero.Redondear(cantidad))
            error = "Indica una cantidad positiva con hasta dos decimales.";
        else if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length > 500)
            error = "Indica el motivo del ingreso, hasta 500 caracteres.";
        else if (costo is { } valor && (valor < 0 || valor >= 10_000_000_000_000_000m ||
                 valor != Dinero.Redondear(valor)))
            error = "Indica un costo en USD no negativo con hasta dos decimales.";
        else
            error = null;
        return error is null;
    }

    public EntradaAlmacen RegistrarAjuste(string codigo, decimal cantidad, string motivo, decimal? costo)
    {
        if (!PuedeRegistrarAjuste || _sesion.UsuarioActual is not { } usuario)
            throw new InvalidOperationException("No tienes permiso para registrar ingresos por ajuste.");
        if (!ValidarAjuste(cantidad, motivo, costo, out var error))
            throw new InvalidOperationException(error);

        return _articulos.RegistrarAjuste(new EntradaAlmacen
        {
            Origen = OrigenEntradaAlmacen.Ajuste,
            ArticuloCodigo = codigo,
            Cantidad = cantidad,
            Motivo = motivo.Trim(),
            CostoUnitario = costo,
            MonedaCosto = costo.HasValue ? Moneda.USD : null,
            RegistradoPorId = usuario.Id,
            RegistradoPor = usuario.NombreCompleto
        });
    }

    /// <summary>
    /// Confirma la salida: a partir de aquí es inmutable y el stock ya está descontado.
    /// </summary>
    /// <param name="forzarStock">
    /// Autorización de excepción (solo Admin) para sacar más de lo que hay en existencia.
    /// Queda registrada en el documento, no es un permiso silencioso.
    /// </param>
    public SalidaInventario Confirmar(SalidaInventario salida, bool forzarStock = false)
    {
        if (!PuedeConfirmar(salida))
            throw new InvalidOperationException("Solo se puede confirmar una salida en borrador.");

        if (!_sesion.Puede(Permisos.Inventario.ConfirmarSalida))
            throw new InvalidOperationException("No tienes permiso para confirmar salidas de inventario.");

        if (!EstaCompleta(salida, out var faltantes))
            throw new InvalidOperationException($"Faltan datos para confirmar la salida: {faltantes}.");

        // Autorización de excepción: forzar la salida bajo stock insuficiente es un permiso
        // aparte, no algo que cualquiera con permiso de confirmar salidas pueda decidir solo.
        if (forzarStock && !_sesion.Puede(Permisos.Inventario.OverrideStock))
            throw new InvalidOperationException(
                "No tienes permiso para forzar una salida por debajo del stock disponible.");

        return _salidas.Confirmar(salida.Id, forzarStock);
    }

    /// <summary>
    /// Anula la salida. Si ya estaba confirmada, repone la existencia y vuelve a valorizar el
    /// mantenimiento: el almacén tiene que cuadrar con lo que hay físicamente.
    /// </summary>
    public SalidaInventario Anular(SalidaInventario salida, string motivo)
    {
        if (!PuedeAnular(salida))
            throw new InvalidOperationException("Solo se puede anular una salida en borrador o confirmada.");

        if (!_sesion.Puede(Permisos.Inventario.AnularSalida))
            throw new InvalidOperationException("No tienes permiso para anular salidas de inventario.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Indique el motivo de la anulación.");

        return _salidas.Anular(salida.Id, motivo.Trim());
    }

    /// <summary>Costo de repuestos ya valorizado que carga un activo (para su hoja de vida).</summary>
    public string CostoRepuestosDeActivo(int activoId) =>
        Dinero.Totales(_salidas.GetByActivo(activoId).Where(s => s.Estado == EstadoSalida.Confirmada),
            s => s.CostoTotal, s => s.MonedaCosto);
}
