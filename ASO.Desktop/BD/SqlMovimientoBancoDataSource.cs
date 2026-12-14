using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlMovimientoBancoDataSource : SqlCrudDataSource<MovimientoBanco, int>, IMovimientoBancoDataSource
{
    /// <summary>
    /// Del más reciente al más viejo, que es como se lee un extracto. El saldo corrido lo calcula
    /// la pantalla; aquí solo importa que el orden sea estable.
    /// </summary>
    protected override IQueryable<MovimientoBanco> Ordenar(IQueryable<MovimientoBanco> consulta)
        => consulta.OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id);

    public IEnumerable<MovimientoBanco> GetByCuenta(int cuentaId)
        => Consultar(q => q.Where(m => m.CuentaId == cuentaId)
                           .OrderByDescending(m => m.Fecha)
                           .ThenByDescending(m => m.Id));

    public IEnumerable<MovimientoBanco> GetByOrigen(OrigenMovimiento origen, int origenId)
        => Consultar(q => q.Where(m => m.Origen == origen && m.OrigenId == origenId));

    public override void Update(MovimientoBanco item)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var original = BuscarParaEditar(db, item.Id);
        if (original.Estado != EstadoMovimientoBanco.Registrado || original.EsDerivado ||
            original.PendienteRevision || original.RevisadoPorId.HasValue)
            throw new InvalidOperationException("El movimiento cambió de estado o requiere revisión.");

        ValidarCuenta(db, item);
        db.Entry(original).CurrentValues.SetValues(item);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public override void Delete(int id)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var original = BuscarParaEditar(db, id);
        if (original.Estado != EstadoMovimientoBanco.Registrado || original.EsDerivado ||
            original.PendienteRevision || original.RevisadoPorId.HasValue)
            throw new InvalidOperationException("El movimiento cambió de estado o requiere revisión.");

        db.Remove(original);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public MovimientoBanco CambiarConciliacion(int id, int? usuarioId)
    {
        using var db = new AsoDbContext();
        var conciliar = usuarioId.HasValue;
        DateTime? fecha = conciliar ? DateTime.Now : null;
        var filas = db.MovimientosBanco.Where(m => m.Id == id &&
                m.Estado == (conciliar ? EstadoMovimientoBanco.Registrado : EstadoMovimientoBanco.Conciliado))
            .ExecuteUpdate(c => c.SetProperty(m => m.Estado,
                        conciliar ? EstadoMovimientoBanco.Conciliado : EstadoMovimientoBanco.Registrado)
                .SetProperty(m => m.ConciliadoPorId, usuarioId).SetProperty(m => m.FechaConciliacion, fecha));
        if (filas != 1)
            throw new InvalidOperationException("El movimiento cambió de estado. Vuelve a abrirlo.");

        CambiosDeDatos.Publicar();
        return db.MovimientosBanco.Single(m => m.Id == id);
    }

    public MovimientoBanco AsentarDocumento(MovimientoBanco movimiento)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        ValidarCuenta(db, movimiento);
        if (movimiento.OrigenId is not { } id)
            throw new InvalidOperationException("Selecciona un documento para liquidar.");

        // La transición condicional bloquea el documento antes de comprobar o escribir su asiento.
        var cambio = CambiarEstadoDocumento(db, movimiento.Origen, id, movimiento.Fecha, liquidar: true);
        if (cambio != 1 || db.MovimientosBanco.Any(m => m.Origen == movimiento.Origen && m.OrigenId == id
                && m.Estado != EstadoMovimientoBanco.Anulado))
            throw new InvalidOperationException("El documento ya fue liquidado o cambió de estado.");

        (decimal importe, Moneda? moneda) = movimiento.Origen switch
        {
            OrigenMovimiento.FacturaCliente => (db.FacturasCliente.Include(f => f.Lineas).Single(f => f.Id == id).Total, Moneda.USD),
            OrigenMovimiento.FacturaProveedor => ImporteProveedor(db.FacturasProveedor.Single(f => f.Id == id)),
            OrigenMovimiento.Mantenimiento => (db.MantenimientoRegistros.Single(m => m.Id == id).CostoTotal, Moneda.USD),
            OrigenMovimiento.Liquidacion => ImporteLiquidacion(db.Liquidaciones.Include(l => l.Lineas).Single(l => l.Id == id)),
            _ => throw new InvalidOperationException("El origen del movimiento no admite liquidación.")
        };
        if (movimiento.MonedaDocumento != Moneda.USD)
            throw new InvalidOperationException("El importe del documento debe estar en USD.");
        if (moneda is null && !string.IsNullOrWhiteSpace(movimiento.RespaldoMonedaDocumento))
        {
            moneda = movimiento.MonedaDocumento;
            if (movimiento.Origen == OrigenMovimiento.FacturaProveedor)
                db.FacturasProveedor.Where(f => f.Id == id)
                    .ExecuteUpdate(c => c.SetProperty(f => f.MonedaImporte, moneda));
            else if (movimiento.Origen == OrigenMovimiento.Liquidacion)
                db.Liquidaciones.Where(l => l.Id == id)
                    .ExecuteUpdate(c => c.SetProperty(l => l.MonedaImporte, moneda));
        }
        if (movimiento.ImporteDocumento != importe || movimiento.MonedaDocumento != moneda)
            throw new InvalidOperationException("Cambió el importe o la moneda del documento. Revisa la liquidación e inténtalo de nuevo.");

        db.MovimientosBanco.Add(movimiento);
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return movimiento;
    }

    public MovimientoBanco AnularConOrigen(int id, string motivo)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var movimiento = BuscarParaEditar(db, id);
        if (movimiento.Origen == OrigenMovimiento.ValeCompraCombustible)
            throw new InvalidOperationException("Anula este movimiento desde el vale de compra en ruta.");
        if (movimiento.Estado == EstadoMovimientoBanco.Anulado)
            throw new InvalidOperationException("El movimiento ya está anulado.");

        AnotarAnulacion(movimiento, motivo);
        if (movimiento.ContraparteId is { } otro)
        {
            var contraparte = BuscarParaEditar(db, otro);
            if (contraparte.Estado != EstadoMovimientoBanco.Anulado)
                AnotarAnulacion(contraparte, motivo);
        }
        else if (movimiento.OrigenId is { } origenId)
        {
            if (db.MovimientosBanco.Any(m => m.Id != id && m.Origen == movimiento.Origen &&
                    m.OrigenId == origenId && m.Estado != EstadoMovimientoBanco.Anulado) ||
                CambiarEstadoDocumento(db, movimiento.Origen, origenId, null, liquidar: false) != 1)
                throw new InvalidOperationException("El asiento está ligado a un documento inconsistente. Revisa el historial antes de anular.");
        }

        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return movimiento;
    }

    public void AsentarTransferencia(MovimientoBanco salida, MovimientoBanco entrada)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        ValidarCuenta(db, salida);
        ValidarCuenta(db, entrada);
        db.AddRange(salida, entrada);
        db.SaveChanges();
        salida.ContraparteId = entrada.Id;
        entrada.ContraparteId = salida.Id;
        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
    }

    public MovimientoBanco RevisarHistorico(MovimientoBanco revisado)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var original = BuscarParaEditar(db, revisado.Id);
        if (!original.PendienteRevision || original.Estado == EstadoMovimientoBanco.Anulado)
            throw new InvalidOperationException("El movimiento ya fue revisado o anulado.");

        ValidarCuenta(db, revisado);
        var corrigeAsiento = original.Monto != revisado.Monto || original.CuentaId != revisado.CuentaId ||
            original.Fecha.Date != revisado.Fecha.Date;
        if (original.ContraparteId.HasValue && corrigeAsiento)
            throw new InvalidOperationException("Para corregir el importe de una transferencia, anula ambas partidas y registra la transferencia real.");

        if (!corrigeAsiento)
        {
            original.MonedaReal = revisado.MonedaReal;
            original.TasaBcvAplicada = revisado.TasaBcvAplicada;
            original.FechaTasaBcv = revisado.FechaTasaBcv;
            original.FechaFuenteBcv = revisado.FechaFuenteBcv;
            original.Comprobante = revisado.Comprobante;
            original.RevisadoPorId = revisado.RevisadoPorId;
            original.FechaRevision = revisado.FechaRevision;
            revisado = original;
        }
        else
        {
            AnotarAnulacion(original, revisado.MotivoDiferencia);
            revisado.CorrigeMovimientoId = original.Id;
            revisado.Id = 0;
            revisado.CreadoPorId = revisado.RevisadoPorId!.Value;
            revisado.FechaCreacion = DateTime.Now;
            if (revisado.MonedaReal == original.MonedaReal && revisado.ImporteEsperado is null)
                revisado.ImporteEsperado = original.Monto;
            revisado.Estado = EstadoMovimientoBanco.Registrado;
            revisado.FechaConciliacion = null;
            revisado.ConciliadoPorId = null;
            if (original.Fecha.Date != revisado.Fecha.Date && original.OrigenId is { } origenId &&
                !CorregirFechaDocumento(db, original.Origen, origenId, revisado.Fecha))
                throw new InvalidOperationException("El documento vinculado cambió de estado.");
            db.MovimientosBanco.Add(revisado);
        }

        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return revisado;
    }

    private static MovimientoBanco BuscarParaEditar(AsoDbContext db, int id) =>
        db.MovimientosBanco.FromSqlInterpolated($"""
            SELECT * FROM [MovimientosBanco] WITH (UPDLOCK) WHERE [Id] = {id}
            """).SingleOrDefault() ?? throw new InvalidOperationException("El movimiento ya no está disponible.");

    internal static void ValidarCuenta(AsoDbContext db, MovimientoBanco movimiento)
    {
        var cuenta = db.CuentasBancarias.SingleOrDefault(c => c.Id == movimiento.CuentaId)
            ?? throw new InvalidOperationException("No se encontró la cuenta.");
        if ((!cuenta.Activa && movimiento.RevisadoPorId is null) ||
            Dinero.MonedaCuenta(cuenta.Moneda) != movimiento.MonedaReal ||
            movimiento.Fecha.Date < cuenta.FechaApertura.Date)
            throw new InvalidOperationException("La cuenta no corresponde a la moneda o fecha del movimiento.");
    }

    internal static void AnotarAnulacion(MovimientoBanco movimiento, string motivo)
    {
        movimiento.Estado = EstadoMovimientoBanco.Anulado;
        movimiento.FechaAnulacion = DateTime.Now;
        movimiento.MotivoAnulacion = motivo;
    }

    private static (decimal, Moneda?) ImporteProveedor(FacturaProveedor factura) => (factura.Monto, factura.MonedaImporte);
    private static (decimal, Moneda?) ImporteLiquidacion(Liquidacion liquidacion) => (liquidacion.Neto, liquidacion.MonedaImporte);

    private static bool CorregirFechaDocumento(AsoDbContext db, OrigenMovimiento origen, int id, DateTime fecha)
    {
        var filas = origen switch
        {
            OrigenMovimiento.FacturaCliente => db.FacturasCliente.Where(f => f.Id == id && f.Estado == EstadoFacturaCliente.Cobrada)
                .ExecuteUpdate(c => c.SetProperty(f => f.FechaCobro, fecha)),
            OrigenMovimiento.FacturaProveedor => db.FacturasProveedor.Where(f => f.Id == id && f.Estado == EstadoFacturaProveedor.Pagada)
                .ExecuteUpdate(c => c.SetProperty(f => f.FechaPago, fecha)),
            OrigenMovimiento.Liquidacion => db.Liquidaciones.Where(l => l.Id == id && l.Estado == EstadoLiquidacion.Pagada)
                .ExecuteUpdate(c => c.SetProperty(l => l.FechaPago, fecha)),
            OrigenMovimiento.Mantenimiento => BloquearMantenimientoPago(db, id),
            _ => 0
        };
        return filas == 1;
    }

    private static int CambiarEstadoDocumento(AsoDbContext db, OrigenMovimiento origen, int id,
        DateTime? fecha, bool liquidar) => origen switch
    {
        OrigenMovimiento.FacturaCliente => db.FacturasCliente.Where(f => f.Id == id &&
            f.Estado == (liquidar ? EstadoFacturaCliente.Emitida : EstadoFacturaCliente.Cobrada))
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, liquidar ? EstadoFacturaCliente.Cobrada : EstadoFacturaCliente.Emitida)
                .SetProperty(f => f.FechaCobro, fecha)),
        OrigenMovimiento.FacturaProveedor => db.FacturasProveedor.Where(f => f.Id == id &&
            f.Estado == (liquidar ? EstadoFacturaProveedor.Pendiente : EstadoFacturaProveedor.Pagada))
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, liquidar ? EstadoFacturaProveedor.Pagada : EstadoFacturaProveedor.Pendiente)
                .SetProperty(f => f.FechaPago, fecha)),
        OrigenMovimiento.Liquidacion => db.Liquidaciones.Where(l => l.Id == id &&
            l.Estado == (liquidar ? EstadoLiquidacion.Cerrada : EstadoLiquidacion.Pagada))
            .ExecuteUpdate(c => c.SetProperty(l => l.Estado, liquidar ? EstadoLiquidacion.Pagada : EstadoLiquidacion.Cerrada)
                .SetProperty(l => l.FechaPago, fecha)),
        OrigenMovimiento.Mantenimiento => BloquearMantenimientoPago(db, id),
        _ => 0
    };

    private static int BloquearMantenimientoPago(AsoDbContext db, int id) =>
        db.MantenimientoRegistros.Where(m => m.Id == id && m.EsExterno && m.PagoDirecto && m.FacturaProveedorId == null)
            .ExecuteUpdate(u => u.SetProperty(m => m.PagoDirecto, m => m.PagoDirecto));
}
