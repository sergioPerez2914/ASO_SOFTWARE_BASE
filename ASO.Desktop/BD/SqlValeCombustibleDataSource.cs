using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlValeCombustibleDataSource : SqlCrudDataSource<ValeCombustible, int>, IValeCombustibleDataSource
{
    public IEnumerable<ValeCombustible> GetByActivo(int activoId)
        => Consultar(q => q.Where(e => e.ActivoId == activoId));

    public override ValeCombustible Add(ValeCombustible item)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        ValidarLecturaBorrador(db, item);
        db.ValesCombustible.Add(item);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return item;
    }

    public override void Update(ValeCombustible item)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        ValidarLecturaBorrador(db, item);
        var actual = BloquearVale(db, item.Id);
        if (actual.Estado != EstadoVale.Borrador || item.Estado != EstadoVale.Borrador)
            throw new InvalidOperationException("Solo se puede editar un vale en borrador.");
        db.Entry(actual).CurrentValues.SetValues(item);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public override void Delete(int id)
    {
        using var db = new AsoDbContext();
        if (db.ValesCombustible.Where(v => v.Id == id && v.Estado == EstadoVale.Borrador).ExecuteDelete() != 1)
            throw new InvalidOperationException("Solo se puede eliminar un vale en borrador.");
        CambiosDeDatos.Publicar();
    }

    public ValeCombustible Confirmar(ValeCombustible original, MovimientoBanco? pago = null)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction(pago is null
            ? System.Data.IsolationLevel.ReadCommitted : System.Data.IsolationLevel.RepeatableRead);
        var activo = SqlActivoFlotaDataSource.BloquearActivo(db, original.ActivoId)
            ?? throw new InvalidOperationException("El activo indicado ya no existe en la flota.");
        var vale = BloquearVale(db, original.Id);
        if (vale.Estado != EstadoVale.Borrador)
            throw new InvalidOperationException("Solo se puede confirmar un vale en borrador.");
        if (vale.ActivoId != original.ActivoId || vale.StockCombustibleId != original.StockCombustibleId ||
            vale.Litros != original.Litros || vale.Lectura != original.Lectura || vale.Fecha != original.Fecha ||
            vale.EsCompraEnRuta != original.EsCompraEnRuta || vale.PrecioLitroUsd != original.PrecioLitroUsd ||
            vale.EstacionServicio != original.EstacionServicio || vale.ComprobanteCompra != original.ComprobanteCompra)
            throw new InvalidOperationException("El vale cambió. Actualiza el listado antes de confirmar.");

        var historial = db.ValesCombustible.AsNoTracking()
            .Where(v => v.ActivoId == activo.Id && v.Estado == EstadoVale.Confirmado).ToList();
        CombustibleService.PrepararConfirmacion(vale, activo, historial);

        if (vale.EsCompraEnRuta)
            RegistrarPago(db, vale, pago);
        else
        {
            if (pago is not null)
                throw new InvalidOperationException("El pago solo corresponde a un vale de compra en ruta.");
            var stock = SqlStockCombustibleDataSource.Bloquear(db, vale.StockCombustibleId);
            if (!stock.Activo || stock.Producto != ProductoCombustible.Gasoil)
                throw new InvalidOperationException("Elige un origen activo de gasoil.");
            SqlStockCombustibleDataSource.AjustarExistencia(stock, -vale.Litros);
            vale.StockCombustibleNombre = stock.NombreVisible;
        }
        vale.Estado = EstadoVale.Confirmado;
        vale.FechaConfirmacion = DateTime.Now;
        SqlActivoFlotaDataSource.FijarLectura(activo, vale.Lectura!.Value);

        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return vale;
    }

    private static void RegistrarPago(AsoDbContext db, ValeCombustible vale, MovimientoBanco? pago)
    {
        if (pago is null || pago.Origen != OrigenMovimiento.ValeCompraCombustible || pago.OrigenId != vale.Id ||
            pago.Tipo != TipoMovimientoBanco.Salida || pago.MonedaDocumento != Moneda.USD ||
            pago.ImporteDocumento != vale.TotalCompraUsd || pago.Estado != EstadoMovimientoBanco.Registrado)
            throw new InvalidOperationException("El pago no corresponde al importe USD del vale.");
        SqlMovimientoBancoDataSource.ValidarCuenta(db, pago);
        var fecha = DateOnly.FromDateTime(pago.Fecha);
        var tasa = db.TasasBcvPorDia.AsNoTracking().SingleOrDefault(t => t.Fecha == fecha);
        if (tasa is null || tasa.Fecha != pago.FechaTasaBcv || tasa.Valor != pago.TasaBcvAplicada ||
            tasa.FechaFuente != pago.FechaFuenteBcv)
            throw new InvalidOperationException("Cambió la tasa BCV. Vuelve a revisar el importe antes de confirmar.");

        db.MovimientosBanco.Add(pago);
    }

    public ValeCombustible Anular(ValeCombustible original, string motivo)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        if (original.ActivoId > 0)
            SqlActivoFlotaDataSource.BloquearActivo(db, original.ActivoId);
        var vale = BloquearVale(db, original.Id);
        if (vale.Estado is not (EstadoVale.Borrador or EstadoVale.Confirmado) || vale.ActivoId != original.ActivoId ||
            vale.Estado != original.Estado || vale.EsCompraEnRuta != original.EsCompraEnRuta)
            throw new InvalidOperationException("El vale cambió. Actualiza el listado antes de anular.");
        if (vale.Estado == EstadoVale.Confirmado)
        {
            if (vale.EsCompraEnRuta)
                AnularPago(db, vale.Id, motivo);
            else
            {
                var stock = SqlStockCombustibleDataSource.Bloquear(db, vale.StockCombustibleId);
                SqlStockCombustibleDataSource.AjustarExistencia(stock, vale.Litros);
            }
        }
        vale.Estado = EstadoVale.Anulado;
        vale.MotivoAnulacion = motivo;
        vale.FechaAnulacion = DateTime.Now;
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return vale;
    }

    private static void AnularPago(AsoDbContext db, int valeId, string motivo)
    {
        var pago = db.MovimientosBanco.FromSqlInterpolated($"""
            SELECT * FROM [MovimientosBanco] WITH (UPDLOCK, HOLDLOCK)
            WHERE [Origen] = {(int)OrigenMovimiento.ValeCompraCombustible} AND [OrigenId] = {valeId}
            """).SingleOrDefault() ?? throw new InvalidOperationException("No se encontró el asiento de Banco del vale.");
        if (pago.Estado == EstadoMovimientoBanco.Conciliado)
            throw new InvalidOperationException("El asiento está conciliado. Revísalo y desconcilia el movimiento en Banco antes de anular el vale.");
        if (pago.Estado != EstadoMovimientoBanco.Registrado)
            throw new InvalidOperationException("El asiento de Banco cambió de estado. Revisa el vale antes de anularlo.");
        SqlMovimientoBancoDataSource.AnotarAnulacion(pago, motivo);
    }

    private static ValeCombustible BloquearVale(AsoDbContext db, int id) =>
        db.ValesCombustible.FromSqlInterpolated($"""
            SELECT * FROM [ValesCombustible] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}
            """).SingleOrDefault() ?? throw new InvalidOperationException("El vale ya no está disponible.");

    private static void ValidarLecturaBorrador(AsoDbContext db, ValeCombustible vale)
    {
        var activo = SqlActivoFlotaDataSource.BloquearActivo(db, vale.ActivoId)
            ?? throw new InvalidOperationException("El activo indicado ya no existe en la flota.");
        if (!activo.TieneInstrumento)
            throw new InvalidOperationException("Los remolques no reciben vales de combustible.");
        if (vale.Lectura is null)
            throw new InvalidOperationException($"Indique la lectura del instrumento. {LecturaInstrumento.Referencia(activo)}");
        if (LecturaInstrumento.ErrorRegistro(activo, vale.Lectura) is { } error)
            throw new InvalidOperationException(error);
    }
}
