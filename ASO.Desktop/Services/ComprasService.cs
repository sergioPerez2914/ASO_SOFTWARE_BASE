using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Reglas de negocio del flujo de compras: <c>Requisicion</c> (Borrador → Enviada → Atendida,
/// rama Anulada), <c>OrdenCompra</c> (Borrador → Aprobada → Cerrada, rama Anulada) y
/// <c>RecepcionMercancia</c> (Borrador → Confirmada, rama Anulada). Mismo contrato que
/// <see cref="RemesaService"/>: los <c>PuedeX</c> alimentan el <c>CanExecute</c> (cortesía
/// visual) y las transiciones vuelven a validar y lanzan si el estado no lo permite (defensa en
/// profundidad).
///
/// Confirmar una recepción es lo que de verdad mueve inventario: suma cada línea al
/// <see cref="StockCombustible"/> (gasoil) o al <see cref="InventoryItem"/> correspondiente.
/// El cotejo a tres vías con Cuentas por Pagar (el que cierra la orden a <c>Cerrada</c>) sigue
/// pendiente, en una fase posterior.
/// </summary>
public sealed class ComprasService
{
    private readonly IRequisicionDataSource _requisiciones;
    private readonly ICotizacionProveedorDataSource _cotizaciones;
    private readonly IOrdenCompraDataSource _ordenesCompra;
    private readonly IRecepcionMercanciaDataSource _recepciones;
    private readonly IInventoryDataSource _articulos;
    private readonly ISesionActual _sesion;

    public ComprasService(IRequisicionDataSource requisiciones,
                          ICotizacionProveedorDataSource cotizaciones,
                          IOrdenCompraDataSource ordenesCompra,
                          IRecepcionMercanciaDataSource recepciones,
                          IInventoryDataSource articulos,
                          ISesionActual sesion)
    {
        _requisiciones = requisiciones;
        _cotizaciones = cotizaciones;
        _ordenesCompra = ordenesCompra;
        _recepciones = recepciones;
        _articulos = articulos;
        _sesion = sesion;
    }

    internal const string CompraLubricanteAnterior =
        "El catálogo de lubricantes se retiró. Anula el documento pendiente y créalo con artículos de Almacén en litros.";

    internal static bool CantidadValida(decimal cantidad) =>
        cantidad > 0 && cantidad < 10_000_000_000_000_000m && cantidad == decimal.Round(cantidad, 2);

    // --- Requisición: reglas de transición ---

    public bool PuedeEditarRequisicion(Requisicion r) => r.Estado == EstadoRequisicion.Borrador;

    public bool PuedeEliminarRequisicion(Requisicion r) => r.Estado == EstadoRequisicion.Borrador;

    public bool PuedeEnviarRequisicion(Requisicion r) => r.Estado == EstadoRequisicion.Borrador;

    public bool PuedeAnularRequisicion(Requisicion r)
        => r.Estado is EstadoRequisicion.Borrador or EstadoRequisicion.Enviada;

    /// <summary>Solo una requisición Enviada puede alimentar una orden de compra.</summary>
    public bool PuedeArmarOrdenCompra(Requisicion r) => r.Estado == EstadoRequisicion.Enviada;

    public static bool RequisicionEstaCompleta(Requisicion requisicion, out string? faltantes)
    {
        var pendientes = new List<string>();

        if (requisicion.Lineas.Count == 0)
            pendientes.Add("al menos una línea");

        if (requisicion.Lineas.Any(l => !CantidadValida(l.Cantidad)))
            pendientes.Add("una cantidad positiva con hasta dos decimales en cada línea");

        if (requisicion.Lineas.Any(l => l.TipoInsumo == TipoInsumo.Combustible && l.TipoCombustibleSolicitado is null))
            pendientes.Add("el tipo de combustible de cada línea de combustible");


        if (requisicion.Lineas.Any(l => l.TipoInsumo == TipoInsumo.Repuesto && string.IsNullOrWhiteSpace(l.ArticuloNombre)))
            pendientes.Add("el artículo de cada línea de repuesto");

        faltantes = pendientes.Count == 0 ? null : string.Join(", ", pendientes);
        return pendientes.Count == 0;
    }

    // --- Requisición: transiciones ---

    /// <summary>Envía la requisición: a partir de aquí es inmutable y puede armar una orden de compra.</summary>
    public Requisicion EnviarRequisicion(Requisicion requisicion)
    {
        if (!PuedeEnviarRequisicion(requisicion))
            throw new InvalidOperationException(
                $"No se puede enviar una requisición en estado {requisicion.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Requisicion.Enviar))
            throw new InvalidOperationException("No tienes permiso para enviar requisiciones.");

        if (requisicion.Lineas.Any(l => l.TipoCombustibleSolicitado == TipoCombustible.Lubricante))
            throw new InvalidOperationException(CompraLubricanteAnterior);

        if (!RequisicionEstaCompleta(requisicion, out var faltantes))
            throw new InvalidOperationException($"La requisición está incompleta. Faltan: {faltantes}.");

        var actualizada = requisicion.Clonar();
        actualizada.Estado = EstadoRequisicion.Enviada;
        actualizada.FechaEnvio = DateTime.Now;
        _requisiciones.Update(actualizada);
        return actualizada;
    }

    public Requisicion AnularRequisicion(Requisicion requisicion, string motivo)
    {
        if (!PuedeAnularRequisicion(requisicion))
            throw new InvalidOperationException(
                $"No se puede anular una requisición en estado {requisicion.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Requisicion.Anular))
            throw new InvalidOperationException("No tienes permiso para anular requisiciones.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Debe indicar el motivo de la anulación.");

        var actualizada = requisicion.Clonar();
        actualizada.Estado = EstadoRequisicion.Anulada;
        actualizada.MotivoAnulacion = motivo.Trim();
        actualizada.FechaAnulacion = DateTime.Now;
        _requisiciones.Update(actualizada);
        return actualizada;
    }

    // --- Cotización ---

    /// <summary>Cotizaciones capturadas para comparar precios antes de armar la orden de compra.</summary>
    public IEnumerable<CotizacionProveedor> CotizacionesDe(int requisicionId) =>
        _cotizaciones.GetByRequisicion(requisicionId);

    /// <summary>Reutiliza el artículo de Almacén que coincide con la descripción de la requisición o crea uno.</summary>
    public InventoryItem ResolverOCrearArticulo(string nombreSolicitado)
    {
        var nombre = nombreSolicitado.Trim();

        var existente = _articulos.GetAll()
            .FirstOrDefault(a => string.Equals(a.Nombre, nombre, StringComparison.OrdinalIgnoreCase));
        if (existente is not null)
            return existente;

        return _articulos.Add(new InventoryItem
        {
            Codigo = GenerarCodigoArticulo(),
            Nombre = nombre,
            Categoria = CategoriaArticuloAlmacen.Variado,
            Unidad = "und"
        });
    }

    /// <summary>Código genérico y correlativo (REPUESTO-1, REPUESTO-2…), deliberadamente SIN el
    /// nombre del artículo: quien cotiza no eligió un código de catálogo real, y uno derivado del
    /// nombre se ve como si lo fuera. El código sigue siendo la clave primaria de
    /// <c>InventoryItem</c> y, como cualquier otro, queda fijo tras crearlo — corregirlo por el
    /// código definitivo es tarea de Inventario · Almacén dando de alta el artículo correcto y
    /// migrando el stock a mano, no editando este.</summary>
    private string GenerarCodigoArticulo()
    {
        var codigo = "REPUESTO-1";
        for (var sufijo = 2; _articulos.GetById(codigo) is not null; sufijo++)
            codigo = $"REPUESTO-{sufijo}";

        return codigo;
    }

    /// <summary>Mismo criterio que <see cref="OrdenCompraEstaCompleta"/>: lo usa la pantalla antes
    /// de dejar guardar la cotización de un proveedor. <paramref name="requisicion"/> es lo que
    /// permite exigir cobertura: cada línea de la requisición (una "necesidad") debe tener al
    /// menos una línea de compra que la cubra — una requisición con una línea sin ninguna compra
    /// asociada quedaría comprada a medias sin que nadie lo note.</summary>
    public static bool CotizacionEstaCompleta(Requisicion requisicion, List<CotizacionProveedorLinea> lineas, out string? faltantes)
    {
        var pendientes = new List<string>();

        if (lineas.Count == 0)
            pendientes.Add("al menos una línea");

        if (lineas.Any(l => l.PrecioUnitario <= 0))
            pendientes.Add("el precio unitario de cada línea");

        if (requisicion.Lineas.Any(l => l.TipoCombustibleSolicitado == TipoCombustible.Lubricante) ||
            lineas.Any(l => l.EsLubricante))
        {
            faltantes = CompraLubricanteAnterior;
            return false;
        }

        if (lineas.Any(l => !CantidadValida(l.Cantidad)))
            pendientes.Add("una cantidad positiva con hasta dos decimales en cada línea");

        if (lineas.Any(l => l.TipoInsumo == TipoInsumo.Repuesto && string.IsNullOrWhiteSpace(l.ArticuloCodigo)))
            pendientes.Add("el artículo de cada línea de repuesto (elegido o creado)");

        var indicesCubiertos = lineas.Select(l => l.RequisicionLineaIndex).ToHashSet();
        if (Enumerable.Range(0, requisicion.Lineas.Count).Any(i => !indicesCubiertos.Contains(i)))
            pendientes.Add("al menos una línea de compra por cada necesidad de la requisición");

        faltantes = pendientes.Count == 0 ? null : string.Join(", ", pendientes);
        return pendientes.Count == 0;
    }

    // --- Orden de compra: reglas de transición ---

    public bool PuedeEliminarOrdenCompra(OrdenCompra oc) => oc.Estado == EstadoOrdenCompra.Borrador;

    public bool PuedeAprobarOrdenCompra(OrdenCompra oc) => oc.Estado == EstadoOrdenCompra.Borrador;

    public bool PuedeAnularOrdenCompra(OrdenCompra oc)
        => oc.Estado is EstadoOrdenCompra.Borrador or EstadoOrdenCompra.Aprobada;

    /// <summary>Solo una orden aprobada y sin recepción activa admite registrar una.</summary>
    public bool PuedeRegistrarRecepcion(OrdenCompra oc) =>
        oc.Estado == EstadoOrdenCompra.Aprobada && oc.RecepcionMercanciaId is null;

    public static bool OrdenCompraEstaCompleta(OrdenCompra orden, out string? faltantes)
    {
        var pendientes = new List<string>();

        if (orden.ProveedorId == 0)
            pendientes.Add("el proveedor");

        if (orden.Lineas.Count == 0)
            pendientes.Add("al menos una línea");

        if (orden.Lineas.Any(l => l.PrecioUnitario <= 0))
            pendientes.Add("el precio unitario de cada línea");

        if (orden.Lineas.Any(l => l.EsLubricante))
        {
            faltantes = CompraLubricanteAnterior;
            return false;
        }

        faltantes = pendientes.Count == 0 ? null : string.Join(", ", pendientes);
        return pendientes.Count == 0;
    }

    // --- Orden de compra: transiciones ---

    /// <summary>
    /// Copia las líneas de la cotización ganadora y marca la requisición como atendida.
    /// </summary>
    public OrdenCompra CrearDesdeRequisicion(Requisicion requisicion, CotizacionProveedor cotizacionGanadora, int creadoPorId)
    {
        if (!PuedeArmarOrdenCompra(requisicion))
            throw new InvalidOperationException(
                $"Solo se arma una orden de compra a partir de una requisición enviada; esta está {requisicion.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.OrdenCompra.Crear))
            throw new InvalidOperationException("No tienes permiso para armar órdenes de compra.");

        if (requisicion.Lineas.Any(l => l.TipoCombustibleSolicitado == TipoCombustible.Lubricante) ||
            cotizacionGanadora.Lineas.Any(l => l.EsLubricante))
            throw new InvalidOperationException(CompraLubricanteAnterior);

        if (cotizacionGanadora.RequisicionId != requisicion.Id)
            throw new InvalidOperationException("La cotización elegida no pertenece a esta requisición.");

        if (cotizacionGanadora.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("Selecciona una cotización con precios en USD.");

        var lineas = cotizacionGanadora.Lineas.Select(l => new OrdenCompraLinea
        {
            TipoInsumo = l.TipoInsumo,
            TipoCombustibleSolicitado = l.TipoCombustibleSolicitado,
            Presentacion = l.Presentacion,
            ArticuloCodigo = l.ArticuloCodigo,
            ArticuloNombre = l.ArticuloNombre,
            ActivoId = l.ActivoId,
            ActivoEtiqueta = l.ActivoEtiqueta,
            Cantidad = l.Cantidad,
            UnidadTexto = l.UnidadTexto,
            PrecioUnitario = l.PrecioUnitario
        }).ToList();

        var orden = new OrdenCompra
        {
            MonedaImporte = cotizacionGanadora.MonedaImporte,
            TasaBcvReferencia = cotizacionGanadora.TasaBcvReferencia,
            FechaBcvReferencia = cotizacionGanadora.FechaBcvReferencia,
            Fecha = DateTime.Today,
            RequisicionId = requisicion.Id,
            ProveedorId = cotizacionGanadora.ProveedorId,
            ProveedorNombre = cotizacionGanadora.ProveedorNombre,
            CotizacionSeleccionadaId = cotizacionGanadora.Id,
            MontoCotizado = cotizacionGanadora.MontoTotal,
            Estado = EstadoOrdenCompra.Borrador,
            CreadoPorId = creadoPorId,
            FechaCreacion = DateTime.Now,
            Lineas = lineas
        };

        if (!OrdenCompraEstaCompleta(orden, out var faltantes))
            throw new InvalidOperationException($"La orden de compra está incompleta. Faltan: {faltantes}.");

        var agregada = _ordenesCompra.Add(orden);

        var requisicionAtendida = requisicion.Clonar();
        requisicionAtendida.Estado = EstadoRequisicion.Atendida;
        _requisiciones.Update(requisicionAtendida);

        return agregada;
    }

    /// <summary>Aprueba el gasto. Es también el momento en que la orden queda emitida al proveedor.</summary>
    public OrdenCompra Aprobar(OrdenCompra orden, int aprobadoPorId)
    {
        if (!PuedeAprobarOrdenCompra(orden))
            throw new InvalidOperationException(
                $"No se puede aprobar una orden de compra en estado {orden.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.OrdenCompra.Aprobar))
            throw new InvalidOperationException("No tienes permiso para aprobar órdenes de compra.");

        if (orden.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("La orden de compra debe tener precios en USD antes de aprobarla.");

        if (!OrdenCompraEstaCompleta(orden, out var faltantes))
            throw new InvalidOperationException($"La orden de compra está incompleta. Faltan: {faltantes}.");

        var actualizada = orden.Clonar();
        actualizada.Estado = EstadoOrdenCompra.Aprobada;
        actualizada.AprobadoPorId = aprobadoPorId;
        actualizada.FechaAprobacion = DateTime.Now;
        _ordenesCompra.Update(actualizada);
        return actualizada;
    }

    public OrdenCompra AnularOrdenCompra(OrdenCompra orden, string motivo)
    {
        if (!PuedeAnularOrdenCompra(orden))
            throw new InvalidOperationException(
                $"No se puede anular una orden de compra en estado {orden.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.OrdenCompra.Anular))
            throw new InvalidOperationException("No tienes permiso para anular órdenes de compra.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Debe indicar el motivo de la anulación.");

        var actualizada = orden.Clonar();
        actualizada.Estado = EstadoOrdenCompra.Anulada;
        actualizada.MotivoAnulacion = motivo.Trim();
        actualizada.FechaAnulacion = DateTime.Now;
        _ordenesCompra.Update(actualizada);
        return actualizada;
    }

    // --- Recepción de mercancía: reglas de transición ---

    public bool PuedeEditarRecepcion(RecepcionMercancia r) => r.Estado == EstadoRecepcionMercancia.Borrador;

    public bool PuedeEliminarRecepcion(RecepcionMercancia r) => r.Estado == EstadoRecepcionMercancia.Borrador;

    public bool PuedeConfirmarRecepcion(RecepcionMercancia r) => r.Estado == EstadoRecepcionMercancia.Borrador;

    public bool PuedeAnularRecepcion(RecepcionMercancia r) =>
        r.Estado is EstadoRecepcionMercancia.Borrador or EstadoRecepcionMercancia.Confirmada;

    public static bool RecepcionEstaCompleta(RecepcionMercancia r, out string? faltantes)
    {
        var pendientes = new List<string>();

        if (r.Lineas.Count == 0)
            pendientes.Add("al menos una línea");

        if (r.Lineas.Any(l => l.EsLubricante))
        {
            faltantes = CompraLubricanteAnterior;
            return false;
        }

        if (r.Lineas.Any(l => l.CantidadRecibida != 0 && !CantidadValida(l.CantidadRecibida)))
            pendientes.Add("una cantidad recibida no negativa con hasta dos decimales en cada línea");

        if (r.Lineas.All(l => l.CantidadRecibida <= 0))
            pendientes.Add("al menos una cantidad recibida mayor que cero");

        if (r.Lineas.Any(l => l.EsDiesel && l.CantidadRecibida > 0 && l.ClaseDestinoGasoil is null))
            pendientes.Add("una presentación válida para cada línea de gasoil recibida");

        faltantes = pendientes.Count == 0 ? null : string.Join(", ", pendientes);
        return pendientes.Count == 0;
    }

    // --- Recepción de mercancía: transiciones ---

    /// <summary>
    /// Arma la recepción copiando las líneas de la orden de compra (cantidad recibida =
    /// cantidad pedida, a corregir antes de confirmar si hubo faltante o sobrante) y marca la
    /// orden con la recepción activa: una orden aprobada no admite dos recepciones a la vez.
    /// </summary>
    public RecepcionMercancia CrearRecepcionDesdeOrdenCompra(OrdenCompra orden, int creadoPorId)
    {
        if (!PuedeRegistrarRecepcion(orden))
            throw new InvalidOperationException(orden.RecepcionMercanciaId is not null
                ? $"La orden de compra Nº {orden.Id} ya tiene una recepción registrada."
                : $"Solo se registra una recepción para una orden aprobada; esta está {orden.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.RecepcionMercancia.Crear))
            throw new InvalidOperationException("No tienes permiso para registrar una recepción de mercancía.");

        if (orden.Lineas.Any(l => l.EsLubricante))
            throw new InvalidOperationException(CompraLubricanteAnterior);

        if (orden.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("La orden de compra debe tener precios en USD para registrar la recepción.");

        var lineas = orden.Lineas.Select(l => new RecepcionMercanciaLinea
        {
            TipoInsumo = l.TipoInsumo,
            TipoCombustibleSolicitado = l.TipoCombustibleSolicitado,
            Presentacion = l.Presentacion,
            PrecioUnitario = l.PrecioUnitario,
            ArticuloCodigo = l.ArticuloCodigo,
            ArticuloNombre = l.ArticuloNombre,
            // La ubicación se decide al recibir, no antes: quien arma la orden no tiene el
            // repuesto físico enfrente. Nace con la que ya tuviera el artículo en el catálogo (en
            // blanco si es uno recién creado), a confirmar o corregir en "Editar".
            UbicacionArticulo = l.TipoInsumo == TipoInsumo.Repuesto
                ? _articulos.GetById(l.ArticuloCodigo!)?.Ubicacion
                : null,
            ActivoId = l.ActivoId,
            ActivoEtiqueta = l.ActivoEtiqueta,
            CantidadPedida = l.Cantidad,
            CantidadRecibida = l.Cantidad,      // se asume completa por defecto; se corrige en el editor
            UnidadTexto = l.UnidadTexto
        }).ToList();

        var recepcion = new RecepcionMercancia
        {
            MonedaImporte = orden.MonedaImporte,
            TasaBcvReferencia = orden.TasaBcvReferencia,
            FechaBcvReferencia = orden.FechaBcvReferencia,
            Fecha = DateTime.Today,
            OrdenCompraId = orden.Id,
            ProveedorId = orden.ProveedorId,
            ProveedorNombre = orden.ProveedorNombre,
            Estado = EstadoRecepcionMercancia.Borrador,
            CreadoPorId = creadoPorId,
            FechaCreacion = DateTime.Now,
            Lineas = lineas
        };

        var agregada = _recepciones.Add(recepcion);

        var ordenActualizada = orden.Clonar();
        ordenActualizada.RecepcionMercanciaId = agregada.Id;
        _ordenesCompra.Update(ordenActualizada);

        return agregada;
    }

    /// <summary>
    /// Confirma la recepción: suma cada línea al stock que le corresponde (StockCombustible o
    /// InventoryItem) según lo REALMENTE recibido, no lo pedido. A partir de aquí es inmutable.
    /// Valida todas las líneas ANTES de tocar cualquier stock, para no dejar el movimiento a
    /// medias si una línea falla (mismo criterio que CombustibleService.Confirmar).
    ///
    /// <paramref name="recibidoPor"/> se pide en este mismo paso (ver
    /// <c>ConfirmarRecepcionEditorViewModel</c>), no al editar el borrador aparte: es la firma de
    /// quien tuvo la carga enfrente al momento de confirmar, no un dato de las líneas. Confirmar ya
    /// no corrige líneas — eso es lo único que hace "Editar" (<see cref="CrearRecepcionDesdeOrdenCompra"/>
    /// prellena todo lo necesario); si algo queda incompleto, este método lo rechaza señalando que
    /// se corrija ahí.
    /// </summary>
    public RecepcionMercancia ConfirmarRecepcion(RecepcionMercancia recepcion, string recibidoPor, int usuarioId)
    {
        if (!PuedeConfirmarRecepcion(recepcion))
            throw new InvalidOperationException(
                $"Solo se puede confirmar una recepción en borrador; esta está {recepcion.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.RecepcionMercancia.Confirmar))
            throw new InvalidOperationException("No tienes permiso para confirmar recepciones de mercancía.");

        if (string.IsNullOrWhiteSpace(recibidoPor))
            throw new InvalidOperationException("Debe indicar quién recibió la mercancía.");

        if (!RecepcionEstaCompleta(recepcion, out var faltantes))
            throw new InvalidOperationException(
                $"Faltan datos para confirmar la recepción: {faltantes}. Corríjalo con \"Editar\" antes de confirmar.");

        return _recepciones.Confirmar(recepcion, recibidoPor.Trim(), usuarioId,
            _sesion.UsuarioActual?.NombreCompleto ?? recibidoPor.Trim());
    }

    /// <summary>Anula la recepción, revierte las existencias y actualiza el costo vigente.</summary>
    public RecepcionMercancia AnularRecepcion(RecepcionMercancia recepcion, string motivo)
    {
        if (!PuedeAnularRecepcion(recepcion))
            throw new InvalidOperationException(
                $"No se puede anular una recepción en estado {recepcion.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.RecepcionMercancia.Anular))
            throw new InvalidOperationException("No tienes permiso para anular recepciones de mercancía.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Debe indicar el motivo de la anulación.");

        return _recepciones.Anular(recepcion.Id, motivo.Trim());
    }
}
