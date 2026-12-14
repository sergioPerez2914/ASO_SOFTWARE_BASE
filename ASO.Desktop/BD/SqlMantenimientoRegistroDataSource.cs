using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlMantenimientoRegistroDataSource : SqlCrudDataSource<MantenimientoRegistro, int>, IMantenimientoRegistroDataSource
{
    public IEnumerable<MantenimientoRegistro> GetByActivo(int activoId)
        => Consultar(q => q.Where(e => e.ActivoId == activoId));

    public IEnumerable<MantenimientoRegistro> ObtenerExtras(int empleadoId, DateTime hasta) =>
        Consultar(q => q.Where(e => e.EmpleadoId == empleadoId && !e.EsExterno && e.MonedaImporte == Moneda.USD &&
            e.CostoManoObra > 0 && e.Fecha < hasta.Date.AddDays(1)).OrderBy(e => e.Fecha).ThenBy(e => e.Id));

    public MantenimientoRegistro RegistrarTrabajo(MantenimientoRegistro registro, FacturaProveedor? factura, int? existenteId,
        IReadOnlyList<SalidaInventario> salidas, MovimientoBanco? pago, EventoOperacion? evento, bool usaOdometro)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        if (registro.EmpleadoId is { } empleadoId)
        {
            var filas = db.Empleados.Where(e => e.Id == empleadoId && e.Activo)
                .ExecuteUpdate(u => u.SetProperty(e => e.Activo, e => e.Activo));
            if (filas != 1)
                throw new InvalidOperationException("El empleado ya no está disponible.");
        }

        var activo = SqlActivoFlotaDataSource.BloquearActivo(db, registro.ActivoId);
        if (activo is null || activo.EsDeTerceros || activo.EsTransporte != usaOdometro)
            throw new InvalidOperationException("El activo propio ya no está disponible con ese instrumento.");

        if (registro.LecturaUso is { } lectura)
        {
            if (LecturaInstrumento.ErrorRegistro(activo, lectura) is { } error)
                throw new InvalidOperationException(error);
            SqlActivoFlotaDataSource.FijarLectura(activo, lectura);
        }

        db.MantenimientoRegistros.Add(registro);
        db.SaveChanges();

        foreach (var salida in salidas.OrderBy(s => s.ArticuloCodigo, StringComparer.OrdinalIgnoreCase))
        {
            salida.MantenimientoId = registro.Id;
            SqlSalidaInventarioDataSource.ConfirmarEnTransaccion(db, salida, forzarStock: false);
            db.SalidasInventario.Add(salida);
        }
        if (salidas.Count > 0)
        {
            db.SaveChanges();
            SqlSalidaInventarioDataSource.RecalcularMantenimiento(db, registro.Id);
        }

        if (factura is not null)
            factura.MantenimientoRegistroId = registro.Id;
        registro.FacturaProveedorId = SqlCompraDirecta.VincularFactura(db, factura, existenteId);
        if (existenteId is { } facturaId)
        {
            var cuenta = db.FacturasProveedor.Single(f => f.Id == facturaId);
            if (cuenta.Estado is EstadoFacturaProveedor.Pagada or EstadoFacturaProveedor.Anulada ||
                cuenta.Monto != registro.CostoTotal || cuenta.MantenimientoRegistroId.HasValue ||
                cuenta.RecargaCombustibleId.HasValue || cuenta.OrdenCompraId.HasValue)
                throw new InvalidOperationException("Selecciona una cuenta pendiente por el costo de este servicio, sin otro origen.");
            cuenta.MantenimientoRegistroId = registro.Id;
        }

        if (pago is not null)
        {
            SqlMovimientoBancoDataSource.ValidarCuenta(db, pago);
            pago.OrigenId = registro.Id;
            db.MovimientosBanco.Add(pago);
        }
        if (evento is not null)
        {
            evento.OrigenId = registro.Id;
            db.EventosOperacion.Add(evento);
        }

        db.SaveChanges();
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return registro;
    }
}
