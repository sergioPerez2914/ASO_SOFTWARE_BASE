using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlInventoryDataSource : SqlCrudDataSource<InventoryItem, string>, IInventoryDataSource
{
    public override InventoryItem Add(InventoryItem item)
    {
        ValidarCategoria(item.Categoria);
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        item.StockActual = 0;
        item.CostoUnitario = 0;
        item.MonedaCosto = null;
        db.Inventarios.Add(item);
        try
        {
            db.SaveChanges();
            GuardarFoto(db, item);
            db.SaveChanges();
            transaccion.Commit();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new InvalidOperationException($"El código {item.Codigo} ya está en uso. Indica otro código.", ex);
        }
        CambiosDeDatos.Publicar();
        return item;
    }

    public override void Update(InventoryItem item)
    {
        ValidarCategoria(item.Categoria);
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var actual = BloquearArticulo(db, item.Codigo);
        actual.Nombre = item.Nombre;
        actual.Descripcion = item.Descripcion;
        actual.Categoria = item.Categoria;
        actual.Unidad = item.Unidad;
        actual.Ubicacion = item.Ubicacion;
        actual.StockMinimo = item.StockMinimo;
        actual.Notas = item.Notas;
        GuardarFoto(db, item);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public override void Delete(string codigo)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var articulo = BloquearArticulo(db, codigo);
        if (articulo.StockActual != 0 || db.EntradasAlmacen.Any(e => e.ArticuloCodigo == codigo) ||
            db.SalidasInventario.Any(s => s.ArticuloCodigo == codigo) ||
            db.Requisiciones.Any(r => r.Lineas.Any(l => l.ArticuloCodigo == codigo)) ||
            db.CotizacionesProveedor.Any(c => c.Lineas.Any(l => l.ArticuloCodigo == codigo)) ||
            db.OrdenesCompra.Any(o => o.Lineas.Any(l => l.ArticuloCodigo == codigo)) ||
            db.RecepcionesMercancia.Any(r => r.Lineas.Any(l => l.ArticuloCodigo == codigo)))
            throw new InvalidOperationException("Conserva el artículo para consultar sus existencias y documentos vinculados.");

        db.Inventarios.Remove(articulo);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public byte[]? LeerFoto(string codigo)
    {
        using var db = new AsoDbContext();
        return db.FotosArticulosAlmacen.Where(f => f.ArticuloCodigo == codigo)
            .Select(f => f.Datos).SingleOrDefault();
    }

    public IReadOnlyList<EntradaAlmacen> ObtenerAjustes()
    {
        using var db = new AsoDbContext();
        return db.EntradasAlmacen.AsNoTracking().Where(e => e.Origen == OrigenEntradaAlmacen.Ajuste)
            .OrderByDescending(e => e.Id).ToList();
    }

    public EntradaAlmacen RegistrarAjuste(EntradaAlmacen ajuste)
    {
        if (ajuste.MonedaCosto is not null and not Moneda.USD)
            throw new InvalidOperationException("El costo del ajuste debe estar en USD.");
        ajuste.MonedaCosto = ajuste.CostoUnitario.HasValue ? Moneda.USD : null;
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var articulo = BloquearArticulo(db, ajuste.ArticuloCodigo);
        RegistrarEntrada(db, articulo, ajuste);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return ajuste;
    }

    internal static InventoryItem BloquearArticulo(AsoDbContext db, string codigo) =>
        db.Inventarios.FromSqlInterpolated($"""
            SELECT * FROM [Inventarios] WITH (UPDLOCK, HOLDLOCK) WHERE [Codigo] = {codigo}
            """).SingleOrDefault() ?? throw new InvalidOperationException($"El artículo {codigo} ya no existe en Almacén.");

    internal static void RegistrarEntrada(AsoDbContext db, InventoryItem articulo, EntradaAlmacen entrada)
    {
        entrada.ArticuloCodigo = articulo.Codigo;
        entrada.ArticuloNombre = articulo.Nombre;
        entrada.Unidad = articulo.Unidad;
        entrada.Categoria = articulo.Categoria.ToString();
        entrada.ExistenciaAnterior = articulo.StockActual;
        if (articulo.StockActual + entrada.Cantidad >= 10_000_000_000_000_000m)
            throw new InvalidOperationException("La cantidad supera el máximo de existencia que se puede registrar.");
        articulo.StockActual += entrada.Cantidad;
        entrada.ExistenciaResultante = articulo.StockActual;
        if (entrada.CostoUnitario is { } costo)
        {
            articulo.CostoUnitario = costo;
            articulo.MonedaCosto = entrada.MonedaCosto;
        }
        db.EntradasAlmacen.Add(entrada);
    }

    internal static void RestaurarCostoVigente(AsoDbContext db, InventoryItem articulo)
    {
        var anterior = db.EntradasAlmacen.AsNoTracking()
            .Where(e => e.ArticuloCodigo == articulo.Codigo && !e.Anulada && e.CostoUnitario != null)
            .OrderByDescending(e => e.FechaUtc).ThenByDescending(e => e.Id).FirstOrDefault();
        articulo.CostoUnitario = anterior?.CostoUnitario ?? 0m;
        articulo.MonedaCosto = anterior?.MonedaCosto;
    }

    private static void ValidarCategoria(CategoriaArticuloAlmacen categoria)
    {
        if (!Enum.IsDefined(categoria))
            throw new InvalidOperationException("Selecciona la categoría Repuestos o Variado.");
    }

    private static void GuardarFoto(AsoDbContext db, InventoryItem articulo)
    {
        if (!articulo.CambioFoto)
            return;

        var actual = db.FotosArticulosAlmacen.SingleOrDefault(f => f.ArticuloCodigo == articulo.Codigo);
        if (articulo.FotoPendiente is not { Length: > 0 } datos)
        {
            if (actual is not null)
                db.FotosArticulosAlmacen.Remove(actual);
        }
        else if (actual is null)
            db.FotosArticulosAlmacen.Add(new FotoArticuloAlmacen { ArticuloCodigo = articulo.Codigo, Datos = datos });
        else
            actual.Datos = datos;
    }
}
