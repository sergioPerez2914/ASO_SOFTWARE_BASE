using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlStockCombustibleDataSource : SqlCrudDataSource<StockCombustible, int>, IStockCombustibleDataSource
{
    public override StockCombustible Add(StockCombustible item)
    {
        try { return base.Add(item); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new InvalidOperationException("Ya existe un depósito con ese nombre.", ex);
        }
    }

    public IReadOnlyList<TrasladoCombustible> ObtenerTraslados()
    {
        using var db = new AsoDbContext();
        return db.TrasladosCombustible.AsNoTracking().OrderByDescending(t => t.FechaUtc).ToList();
    }

    public void RegistrarTraslado(TrasladoCombustible traslado)
    {
        if (traslado.OrigenId == traslado.DestinoId || !CombustibleService.LitrosValidos(traslado.Litros))
            throw new InvalidOperationException("Indica dos saldos distintos y una cantidad válida de litros.");
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var ids = new[] { traslado.OrigenId, traslado.DestinoId };
        var saldos = ids.Order().ToDictionary(id => id, id => Bloquear(db, id));
        var origen = saldos[traslado.OrigenId];
        var destino = saldos[traslado.DestinoId];
        if (!origen.Activo || !destino.Activo || origen.Producto != ProductoCombustible.Gasoil ||
            destino.Producto != origen.Producto || destino.Clase == ClaseStockCombustible.General)
            throw new InvalidOperationException("Selecciona saldos activos de gasoil y un depósito o presentación como destino.");
        AjustarExistencia(origen, -traslado.Litros);
        AjustarExistencia(destino, traslado.Litros);
        traslado.Producto = ProductoCombustible.Gasoil;
        traslado.OrigenNombre = origen.NombreVisible;
        traslado.DestinoNombre = destino.NombreVisible;
        db.TrasladosCombustible.Add(traslado);
        try { db.SaveChanges(); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new InvalidOperationException("El traslado ya está registrado.", ex);
        }
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public IReadOnlyList<AjusteCombustible> ObtenerAjustes()
    {
        using var db = new AsoDbContext();
        return db.AjustesCombustible.AsNoTracking().OrderByDescending(a => a.FechaUtc).ToList();
    }

    public void RegistrarAjuste(AjusteCombustible ajuste)
    {
        if (CombustibleService.ErrorAjuste(ajuste) is { } error)
            throw new InvalidOperationException(error);

        GuardarAjuste(db =>
        {
            var motivo = ajuste.Motivo.Trim();
            if (BloquearAjuste(db, ajuste.Id) is { } anterior)
            {
                if (anterior.StockId != ajuste.StockId || anterior.Tipo != ajuste.Tipo || anterior.Litros != ajuste.Litros ||
                    anterior.UsuarioId != ajuste.UsuarioId || anterior.Motivo != motivo)
                    throw new InvalidOperationException("El ajuste ya se registró con otros datos.");

                return;
            }

            var stock = Bloquear(db, ajuste.StockId);
            if (!stock.Activo || stock.Producto is not { } producto || !Enum.IsDefined(producto))
                throw new InvalidOperationException("Selecciona un saldo activo de combustible.");

            var existenciaAnterior = stock.ExistenciaL;
            AjustarExistencia(stock, ajuste.VariacionL);
            db.AjustesCombustible.Add(new AjusteCombustible
            {
                Id = ajuste.Id,
                StockId = stock.Id,
                StockNombre = stock.NombreVisible,
                Producto = producto,
                Tipo = ajuste.Tipo,
                Litros = ajuste.Litros,
                ExistenciaAnterior = existenciaAnterior,
                ExistenciaResultante = stock.ExistenciaL,
                FechaUtc = DateTime.UtcNow,
                UsuarioId = ajuste.UsuarioId,
                UsuarioNombre = ajuste.UsuarioNombre,
                Motivo = motivo
            });
        });
    }

    public void AnularAjuste(Guid id, string motivo, int usuarioId, string usuarioNombre)
    {
        motivo = motivo.Trim();
        if (motivo.Length is 0 or > 500)
            throw new InvalidOperationException("Indica el motivo de la anulación, hasta 500 caracteres.");

        GuardarAjuste(db =>
        {
            var ajuste = BloquearAjuste(db, id)
                ?? throw new InvalidOperationException("El ajuste ya no está disponible.");
            if (ajuste.FechaAnulacionUtc.HasValue)
                throw new InvalidOperationException("El ajuste ya fue anulado.");

            var stock = Bloquear(db, ajuste.StockId);
            if (stock.Producto != ajuste.Producto)
                throw new InvalidOperationException("El producto del saldo cambió. Revisa el origen del ajuste.");

            AjustarExistencia(stock, -ajuste.VariacionL);
            ajuste.FechaAnulacionUtc = DateTime.UtcNow;
            ajuste.AnuladoPorId = usuarioId;
            ajuste.AnuladoPorNombre = usuarioNombre;
            ajuste.MotivoAnulacion = motivo;
        });
    }

    private static void GuardarAjuste(Action<AsoDbContext> aplicar)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        int filas;
        try
        {
            aplicar(db);
            filas = db.SaveChanges();
            transaccion.Commit();
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            throw new InvalidOperationException("No se pudo guardar el ajuste de combustible. Actualiza el listado e inténtalo de nuevo.", ex);
        }
        if (filas > 0)
            CambiosDeDatos.Publicar();
    }

    private static AjusteCombustible? BloquearAjuste(AsoDbContext db, Guid id) =>
        db.AjustesCombustible.FromSqlInterpolated($"""
            SELECT * FROM [AjustesCombustible] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}
            """).SingleOrDefault();

    internal static StockCombustible Bloquear(AsoDbContext db, int id) => db.StockCombustible.FromSqlInterpolated($"""
        SELECT * FROM [StockCombustible] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}
        """).SingleOrDefault() ?? throw new InvalidOperationException("El saldo de combustible ya no está disponible.");

    internal static void AjustarExistencia(StockCombustible stock, decimal variacion)
    {
        var saldo = stock.ExistenciaL + variacion;
        if (saldo < 0)
            throw new InvalidOperationException($"{stock.NombreVisible} tiene {stock.ExistenciaL:N2} L. No hay suficiente combustible.");
        if ((variacion > 0 && stock.TieneCapacidadFija && saldo > stock.CapacidadL) || saldo >= 10_000_000_000_000_000m)
            throw new InvalidOperationException($"{stock.NombreVisible} no tiene espacio para {variacion:N2} L.");
        stock.ExistenciaL = saldo;
    }

    internal static IEnumerable<StockCombustible> SaldosIniciales(int organizacionId)
    {
        yield return Crear("Diesel", ClaseStockCombustible.General);
        yield return Crear("Galoneras", ClaseStockCombustible.Galoneras);
        yield return Crear("Tambores/Barriles", ClaseStockCombustible.TamboresBarriles);

        StockCombustible Crear(string nombre, ClaseStockCombustible clase) =>
            new() { OrganizacionId = organizacionId, Nombre = nombre, Producto = ProductoCombustible.Gasoil, Clase = clase };
    }
}
