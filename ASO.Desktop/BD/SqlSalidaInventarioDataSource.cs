using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlSalidaInventarioDataSource : SqlCrudDataSource<SalidaInventario, int>, ISalidaInventarioDataSource
{
    public IEnumerable<SalidaInventario> GetByMantenimiento(int mantenimientoId)
        => Consultar(q => q.Where(s => s.MantenimientoId == mantenimientoId));

    public IEnumerable<SalidaInventario> GetByActivo(int activoId)
        => Consultar(q => q.Where(s => s.ActivoId == activoId));

    public override SalidaInventario Add(SalidaInventario item)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        ValidarDestinoBorrador(db, item);
        db.SalidasInventario.Add(item);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return item;
    }

    public override void Update(SalidaInventario item)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var original = BloquearSalida(db, item.Id);
        if (original.Estado != EstadoSalida.Borrador || item.Estado != EstadoSalida.Borrador)
            throw new InvalidOperationException("Solo se puede editar una salida en borrador.");

        ValidarDestinoBorrador(db, item);
        db.Entry(original).CurrentValues.SetValues(item);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public override void Delete(int id)
    {
        using var db = new AsoDbContext();
        var eliminadas = db.SalidasInventario.Where(s => s.Id == id && s.Estado == EstadoSalida.Borrador)
            .ExecuteDelete();
        if (eliminadas != 1)
            throw new InvalidOperationException("Solo se puede eliminar una salida en borrador.");
        CambiosDeDatos.Publicar();
    }

    public SalidaInventario Confirmar(int id, bool forzarStock)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var salida = BloquearSalida(db, id);
        if (salida.Estado != EstadoSalida.Borrador)
            throw new InvalidOperationException("Solo se puede confirmar una salida en borrador.");
        if (!InventarioService.EstaCompleta(salida, out var faltantes))
            throw new InvalidOperationException($"Faltan datos para confirmar la salida: {faltantes}.");

        BloquearDestino(db, salida);
        ConfirmarEnTransaccion(db, salida, forzarStock);
        db.SaveChanges();
        RecalcularMantenimiento(db, salida.MantenimientoId);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return salida;
    }

    internal static void ConfirmarEnTransaccion(AsoDbContext db, SalidaInventario salida, bool forzarStock)
    {
        var articulo = SqlInventoryDataSource.BloquearArticulo(db, salida.ArticuloCodigo);
        ValidarDestino(articulo, salida);
        var faltaStock = articulo.StockActual < salida.Cantidad;
        if (faltaStock && !forzarStock)
            throw new InvalidOperationException(
                $"Existencia insuficiente de {articulo.Nombre}: quedan {articulo.StockTexto} y se piden {salida.Cantidad:N2}.");

        articulo.StockActual -= salida.Cantidad;
        salida.CostoUnitario = articulo.CostoUnitario;
        salida.MonedaCosto = articulo.MonedaCosto;
        salida.CategoriaArticulo = articulo.Categoria.ToString();
        salida.Unidad = articulo.Unidad;
        salida.ArticuloNombre = articulo.Nombre;
        salida.Estado = EstadoSalida.Confirmada;
        salida.FechaConfirmacion = DateTime.Now;
        salida.StockForzado = faltaStock;
    }

    internal static void RecalcularMantenimiento(AsoDbContext db, int? mantenimientoId)
    {
        if (mantenimientoId is not { } id)
            return;
        var registro = db.MantenimientoRegistros.SingleOrDefault(r => r.Id == id)
            ?? throw new InvalidOperationException("El mantenimiento vinculado ya no está disponible.");
        var confirmadas = db.SalidasInventario.Where(s => s.MantenimientoId == id &&
            s.Estado == EstadoSalida.Confirmada).ToList();
        registro.CostoRepuestos = confirmadas.Count > 0 && registro.MonedaImporte is { } moneda &&
            confirmadas.All(s => s.MonedaCosto == moneda) ? Dinero.Redondear(confirmadas.Sum(s => s.CostoTotal)) : null;
        if (registro.CostoRepuestos >= 10_000_000_000_000_000m)
            throw new InvalidOperationException("El costo total de repuestos supera el máximo admitido.");
        registro.RepuestosUsados = string.Join(Environment.NewLine,
            confirmadas.Select(s => $"{s.ArticuloNombre} × {s.Cantidad:N2} {s.Unidad} · {s.CostoTotalTexto}"));
        if (registro.RepuestosUsados.Length > 1000)
            registro.RepuestosUsados = registro.RepuestosUsados[..999] + "…";
    }

    private static void BloquearDestino(AsoDbContext db, SalidaInventario salida, bool anulando = false)
    {
        if (salida.MantenimientoId is { } id &&
            db.MantenimientoRegistros.Where(m => m.Id == id && (anulando || !m.EsExterno))
                .ExecuteUpdate(u => u.SetProperty(m => m.Tipo, m => m.Tipo)) != 1)
            throw new InvalidOperationException("Selecciona un mantenimiento interno para cargar el artículo.");
    }

    public SalidaInventario Anular(int id, string motivo)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var salida = BloquearSalida(db, id);
        if (salida.Estado == EstadoSalida.Anulada)
            throw new InvalidOperationException("La salida ya está anulada.");

        var confirmada = salida.Estado == EstadoSalida.Confirmada;
        if (confirmada)
        {
            BloquearDestino(db, salida, anulando: true);
            SqlInventoryDataSource.BloquearArticulo(db, salida.ArticuloCodigo).StockActual += salida.Cantidad;
        }

        salida.Estado = EstadoSalida.Anulada;
        salida.MotivoAnulacion = motivo;
        salida.FechaAnulacion = DateTime.Now;
        db.SaveChanges();
        if (confirmada)
        {
            RecalcularMantenimiento(db, salida.MantenimientoId);
            db.SaveChanges();
        }
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return salida;
    }

    private static bool TieneDestinoFlota(SalidaInventario salida) =>
        salida.ActivoId.HasValue || salida.MantenimientoId.HasValue;

    private static void ValidarDestinoBorrador(AsoDbContext db, SalidaInventario salida)
    {
        if (TieneDestinoFlota(salida))
            ValidarDestino(SqlInventoryDataSource.BloquearArticulo(db, salida.ArticuloCodigo), salida);
    }

    private static void ValidarDestino(InventoryItem articulo, SalidaInventario salida)
    {
        if (!articulo.AdmiteDestinoFlota && TieneDestinoFlota(salida))
            throw new InvalidOperationException("Solo los artículos de la categoría Repuestos se pueden cargar a flota o mantenimiento.");
    }

    private static SalidaInventario BloquearSalida(AsoDbContext db, int id) =>
        db.SalidasInventario.FromSqlInterpolated($"""
            SELECT * FROM [SalidasInventario] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}
            """).SingleOrDefault() ?? throw new InvalidOperationException("La salida ya no está disponible.");
}
