using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

/// <summary>La recepción de mercancía se guarda entera con sus líneas.</summary>
public class SqlRecepcionMercanciaDataSource : SqlAgregadoDataSource<RecepcionMercancia, int>, IRecepcionMercanciaDataSource
{
    protected override IQueryable<RecepcionMercancia> Incluir(IQueryable<RecepcionMercancia> consulta)
        => consulta.Include(r => r.Lineas);

    protected override Expression<Func<RecepcionMercancia, bool>> PorId(int id) => r => r.Id == id;

    protected override IEnumerable<object> HijosDe(RecepcionMercancia raiz) => raiz.Lineas;

    protected override void CopiarHijos(RecepcionMercancia destino, RecepcionMercancia origen)
        => destino.Lineas = origen.Lineas;

    public IEnumerable<RecepcionMercancia> GetByOrdenCompra(int ordenCompraId)
        => Consultar(q => q.Where(r => r.OrdenCompraId == ordenCompraId));

    public override void Update(RecepcionMercancia item) => ActualizarEnTransaccion(item, db =>
        db.RecepcionesMercancia.Where(r => r.Id == item.Id && r.Estado == EstadoRecepcionMercancia.Borrador &&
            item.Estado == EstadoRecepcionMercancia.Borrador).ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado)));

    public override void Delete(int id) => EliminarEnTransaccion(id, db =>
        db.RecepcionesMercancia.Where(r => r.Id == id && r.Estado == EstadoRecepcionMercancia.Borrador)
            .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado)));

    public RecepcionMercancia Confirmar(RecepcionMercancia recepcion, string recibidoPor, int usuarioId, string registradoPor)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var actual = BloquearRecepcion(db, recepcion.Id);
        if (actual.Estado != EstadoRecepcionMercancia.Borrador)
            throw new InvalidOperationException("Solo se puede confirmar una recepción en borrador.");

        var orden = BloquearOrden(db, actual.OrdenCompraId);
        if (orden is null || orden.RecepcionMercanciaId != actual.Id || orden.Estado != EstadoOrdenCompra.Aprobada)
            throw new InvalidOperationException("La orden ya no está disponible para esta recepción.");
        if (orden.MonedaImporte != Moneda.USD || actual.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("Los precios de la orden y la recepción deben estar en USD.");

        if (orden.Lineas.Any(l => l.EsLubricante) || actual.Lineas.Any(l => l.EsLubricante) ||
            recepcion.Lineas.Any(l => l.EsLubricante))
            throw new InvalidOperationException(ComprasService.CompraLubricanteAnterior);
        if (!ComprasService.RecepcionEstaCompleta(recepcion, out var faltantes))
            throw new InvalidOperationException($"La recepción está incompleta. Faltan: {faltantes}.");

        if (!LineasGasoil(actual).SequenceEqual(LineasGasoil(recepcion)))
            throw new InvalidOperationException("Cambiaron los litros o la presentación del gasoil. Vuelve a abrir la recepción.");

        var lineas = recepcion.Lineas.Select(l => l.Clonar()).ToList();
        var recibidas = lineas.Where(l => l.CantidadRecibida > 0).ToList();
        foreach (var grupo in recibidas.Where(l => l.TipoInsumo == TipoInsumo.Repuesto)
                     .GroupBy(l => l.ArticuloCodigo, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var articulo = SqlInventoryDataSource.BloquearArticulo(db, grupo.Key ?? string.Empty);
            foreach (var linea in grupo)
            {
                SqlInventoryDataSource.RegistrarEntrada(db, articulo, new EntradaAlmacen
                {
                    Origen = OrigenEntradaAlmacen.Recepcion,
                    RecepcionId = actual.Id,
                    Cantidad = linea.CantidadRecibida,
                    CostoUnitario = linea.PrecioUnitario > 0 ? linea.PrecioUnitario : null,
                    MonedaCosto = linea.PrecioUnitario > 0 ? Moneda.USD : null,
                    RegistradoPorId = usuarioId,
                    RegistradoPor = registradoPor
                });
                if (!string.IsNullOrWhiteSpace(linea.UbicacionArticulo))
                    articulo.Ubicacion = linea.UbicacionArticulo.Trim();
            }
        }
        RegistrarCombustible(db, recibidas);

        if (orden.FacturaProveedorId is null)
        {
            var factura = CrearFactura(orden, actual.Id, usuarioId);
            db.FacturasProveedor.Add(factura);
            db.SaveChanges();
            orden.FacturaProveedorId = factura.Id;
        }

        db.RemoveRange(actual.Lineas);
        db.SaveChanges();
        actual.Lineas = lineas;
        actual.RecibidoPor = recibidoPor;
        actual.Estado = EstadoRecepcionMercancia.Confirmada;
        actual.FechaConfirmacion = DateTime.Now;
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return actual;
    }

    private static IEnumerable<(int Indice, string? Presentacion, decimal Cantidad)> LineasGasoil(RecepcionMercancia recepcion) =>
        recepcion.Lineas.Select((linea, indice) => (linea, indice)).Where(x => x.linea.EsDiesel)
            .Select(x => (x.indice, x.linea.Presentacion, x.linea.CantidadRecibida));

    public RecepcionMercancia Anular(int id, string motivo)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var actual = BloquearRecepcion(db, id);
        if (actual.Estado == EstadoRecepcionMercancia.Anulada)
            throw new InvalidOperationException("La recepción ya está anulada.");

        var orden = BloquearOrden(db, actual.OrdenCompraId);
        if (actual.Estado == EstadoRecepcionMercancia.Confirmada)
        {
            if (actual.Lineas.Any(l => l.EsLubricante && l.CantidadRecibida > 0))
                throw new InvalidOperationException("La recepción histórica registró existencias en el catálogo de lubricantes retirado. Disponible para consulta.");
            RevertirExistencias(db, actual);
        }

        actual.Estado = EstadoRecepcionMercancia.Anulada;
        actual.MotivoAnulacion = motivo;
        actual.FechaAnulacion = DateTime.Now;
        if (orden?.RecepcionMercanciaId == actual.Id)
        {
            orden.RecepcionMercanciaId = null;
            if (orden.FacturaProveedorId is { } facturaId)
            {
                var anuladas = db.FacturasProveedor.Where(f => f.Id == facturaId && f.Estado == EstadoFacturaProveedor.Borrador)
                    .ExecuteUpdate(c => c.SetProperty(f => f.Estado, EstadoFacturaProveedor.Anulada)
                        .SetProperty(f => f.MotivoAnulacion, $"Recepción Nº {actual.Id} anulada: {motivo}")
                        .SetProperty(f => f.FechaAnulacion, actual.FechaAnulacion));
                if (anuladas == 1)
                    orden.FacturaProveedorId = null;
            }
        }

        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return actual;
    }

    private static void RevertirExistencias(AsoDbContext db, RecepcionMercancia recepcion)
    {
        var lineas = recepcion.Lineas.Where(l => l.CantidadRecibida > 0).ToList();
        var articulos = new List<InventoryItem>();
        foreach (var grupo in lineas.Where(l => l.TipoInsumo == TipoInsumo.Repuesto)
                     .GroupBy(l => l.ArticuloCodigo, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            var articulo = SqlInventoryDataSource.BloquearArticulo(db, grupo.Key ?? string.Empty);
            articulo.StockActual -= grupo.Sum(l => l.CantidadRecibida);
            articulos.Add(articulo);
        }

        db.EntradasAlmacen.Where(e => e.RecepcionId == recepcion.Id && e.Origen == OrigenEntradaAlmacen.Recepcion)
            .ExecuteUpdate(c => c.SetProperty(e => e.Anulada, true));

        foreach (var articulo in articulos)
            SqlInventoryDataSource.RestaurarCostoVigente(db, articulo);

        var destinos = lineas.Where(l => l.EsDiesel).SelectMany(DestinosGuardados);
        foreach (var grupo in destinos.GroupBy(d => d.StockId).OrderBy(g => g.Key))
            SqlStockCombustibleDataSource.AjustarExistencia(
                SqlStockCombustibleDataSource.Bloquear(db, grupo.Key), -grupo.Sum(d => d.Litros));
    }

    private static void RegistrarCombustible(AsoDbContext db, List<RecepcionMercanciaLinea> lineas)
    {
        var asignaciones = new List<(DestinoRecepcionCombustible Destino, ClaseStockCombustible Clase)>();
        foreach (var linea in lineas.Where(l => l.EsDiesel))
        {
            var clase = linea.ClaseDestinoGasoil
                ?? throw new InvalidOperationException("Selecciona una presentación válida para cada línea de gasoil.");
            if (clase != ClaseStockCombustible.Deposito)
            {
                var saldo = db.StockCombustible.AsNoTracking()
                    .SingleOrDefault(s => s.Producto == ProductoCombustible.Gasoil && s.Clase == clase)
                    ?? throw new InvalidOperationException("No está disponible el saldo para esta presentación de gasoil.");
                linea.DestinosCombustible = [new(saldo.Id, linea.CantidadRecibida)];
            }
            if (!CombustibleService.DistribucionValida(linea.CantidadRecibida, linea.DestinosCombustible))
                throw new InvalidOperationException("Distribuye todos los litros recibidos entre destinos distintos, con hasta dos decimales.");
            asignaciones.AddRange(linea.DestinosCombustible.Select(d => (d, clase)));
            linea.StockCombustibleId = null;
            linea.StockCombustibleNombre = string.Empty;
        }

        foreach (var grupo in asignaciones.GroupBy(a => a.Destino.StockId).OrderBy(g => g.Key))
        {
            var saldo = SqlStockCombustibleDataSource.Bloquear(db, grupo.Key);
            if (!saldo.Activo || saldo.Producto != ProductoCombustible.Gasoil || grupo.Any(a => a.Clase != saldo.Clase))
                throw new InvalidOperationException("Alguno de los destinos ya no corresponde al gasoil recibido.");

            SqlStockCombustibleDataSource.AjustarExistencia(saldo, grupo.Sum(a => a.Destino.Litros));
            foreach (var asignacion in grupo)
                asignacion.Destino.Nombre = saldo.NombreVisible;
        }
    }

    private static IEnumerable<DestinoRecepcionCombustible> DestinosGuardados(RecepcionMercanciaLinea linea)
    {
        if (linea.DestinosCombustible.Count > 0)
            return linea.DestinosCombustible;
        if (linea.StockCombustibleId is { } historico)
            return [new(historico, linea.CantidadRecibida)];
        throw new InvalidOperationException("La línea de gasoil no tiene un destino registrado para revertir la recepción.");
    }

    private RecepcionMercancia BloquearRecepcion(AsoDbContext db, int id)
    {
        var filas = db.RecepcionesMercancia.Where(r => r.Id == id)
            .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado));
        return filas == 1 ? Incluir(db.RecepcionesMercancia).Single(r => r.Id == id)
            : throw new InvalidOperationException("La recepción ya no está disponible.");
    }

    private static OrdenCompra? BloquearOrden(AsoDbContext db, int id)
    {
        var filas = db.OrdenesCompra.Where(o => o.Id == id)
            .ExecuteUpdate(c => c.SetProperty(o => o.Estado, o => o.Estado));
        return filas == 1 ? db.OrdenesCompra.Include(o => o.Lineas).Single(o => o.Id == id) : null;
    }

    private static FacturaProveedor CrearFactura(OrdenCompra orden, int recepcionId, int usuarioId) => new()
    {
        MonedaImporte = orden.MonedaImporte,
        TasaBcvReferencia = orden.TasaBcvReferencia,
        FechaBcvReferencia = orden.FechaBcvReferencia,
        ProveedorId = orden.ProveedorId,
        ProveedorNombre = orden.ProveedorNombre,
        OrdenCompraId = orden.Id,
        Descripcion = $"Orden de compra Nº {orden.Id} — recepción Nº {recepcionId}",
        FechaEmision = DateTime.Today,
        Monto = orden.MontoTotal,
        Estado = EstadoFacturaProveedor.Borrador,
        CreadoPorId = usuarioId,
        FechaCreacion = DateTime.Now,
        Lineas = orden.Lineas.Select(l => new FacturaProveedorLinea
        {
            DestinoTexto = l.DestinoTexto,
            CantidadTexto = l.CantidadTexto,
            PrecioUnitario = l.PrecioUnitario,
            Subtotal = l.Subtotal
        }).ToList()
    };
}
