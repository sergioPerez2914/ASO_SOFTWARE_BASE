using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlRemesaDataSource : SqlCrudDataSource<Remesa, int>, IRemesaDataSource
{
    public override Remesa Add(Remesa item)
    {
        try
        {
            return base.Add(item);
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            throw new InvalidOperationException("No se pudo guardar el borrador de la remesa. Vuelva a intentarlo.", ex);
        }
    }

    public IEnumerable<Remesa> ObtenerPorVehiculo(int activoId) =>
        Consultar(q => q.Where(r => r.VehiculoId == activoId &&
            (r.Estado == EstadoRemesa.Confirmada || r.Estado == EstadoRemesa.Recibida)));

    public void GuardarOperacion(Remesa original, Remesa actualizada, decimal? odometro = null,
        EventoOperacion? evento = null)
    {
        try
        {
            using var db = new AsoDbContext();
            using var transaccion = db.Database.BeginTransaction();
            // El UPDATE toma el bloqueo de escritura y comprueba la versión operativa del documento
            // antes de tocar el instrumento o el boleto en la misma transacción.
            var filas = db.Remesas.Where(r => r.Id == original.Id && r.Estado == original.Estado
                && r.FacturaClienteId == original.FacturaClienteId && r.VehiculoId == original.VehiculoId
                && r.InicioCarga == original.InicioCarga && r.FinCarga == original.FinCarga
                && r.OdometroInicioKm == original.OdometroInicioKm && r.OdometroLlegadaKm == original.OdometroLlegadaKm)
                .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado));
            if (filas == 0)
                throw new InvalidOperationException("La remesa cambió mientras estaba abierta. Actualice el listado y vuelva a intentarlo.");

            if (odometro is { } lectura &&
                !SqlActivoFlotaDataSource.AvanzarLectura(db, actualizada.VehiculoId, true, lectura) &&
                !db.ActivosFlota.Any(a => a.Id == actualizada.VehiculoId &&
                    (a.Tipo == TipoActivo.Camion || a.Tipo == TipoActivo.Chuto)))
                throw new InvalidOperationException("La gandola de la remesa no está disponible como unidad de transporte.");

            db.Remesas.Update(actualizada);
            if (evento is not null)
                db.EventosOperacion.Add(evento);
            db.SaveChanges();
            transaccion.Commit();
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            throw new InvalidOperationException(
                $"No se pudo guardar la remesa N.º {original.Id}. Actualice el listado y vuelva a intentarlo.", ex);
        }
        CambiosDeDatos.Publicar();
    }

    public bool LiberarFactura(int remesaId, int facturaId)
    {
        using var db = new AsoDbContext();
        var filas = db.Remesas.Where(r => r.Id == remesaId && r.FacturaClienteId == facturaId)
            .ExecuteUpdate(c => c.SetProperty(r => r.FacturaClienteId, (int?)null));
        if (filas > 0)
            CambiosDeDatos.Publicar();
        return filas > 0;
    }
}
