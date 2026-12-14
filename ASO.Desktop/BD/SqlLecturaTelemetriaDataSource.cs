using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public sealed class SqlLecturaTelemetriaDataSource : ILecturaTelemetriaDataSource
{
    public IReadOnlyList<LecturaTelemetria> ObtenerPorActivo(int activoId)
    {
        using var db = new AsoDbContext();
        return db.LecturasTelemetria.AsNoTracking().Where(l => l.ActivoId == activoId).ToList();
    }

    public void Registrar(LecturaTelemetria lectura)
    {
        using var db = new AsoDbContext();
        try
        {
            using var transaccion = db.Database.BeginTransaction();
            if (YaRegistrada(db, lectura))
                return;

            var actualizada = SqlActivoFlotaDataSource.AvanzarLectura(db, lectura.ActivoId,
                lectura.EsTransporte, lectura.Valor);

            // Si un reintento concurrente guardó la captura, la actualización del activo se
            // habrá serializado detrás de la suya. Hay que consultar la clave otra vez.
            if (YaRegistrada(db, lectura))
                return;

            if (!actualizada)
            {
                var activo = db.ActivosFlota.AsNoTracking().SingleOrDefault(a => a.Id == lectura.ActivoId);
                if (activo is null || !activo.TieneInstrumento || activo.EsTransporte != lectura.EsTransporte)
                    throw new InvalidOperationException("El activo ya no está disponible con esa unidad de lectura.");

                throw new InvalidOperationException(LecturaInstrumento.ErrorRegistro(activo, lectura.Valor)
                    ?? $"La lectura cambió durante el guardado. {LecturaInstrumento.Referencia(activo)}");
            }

            db.LecturasTelemetria.Add(lectura);
            db.SaveChanges();
            transaccion.Commit();
            CambiosDeDatos.Publicar();
        }
        catch (SqlException ex)
        {
            throw new InvalidOperationException("No se pudo confirmar la captura. Puede volver a intentar.", ex);
        }
        catch (DbUpdateException ex)
        {
            throw new InvalidOperationException("No se pudo confirmar la captura. Puede volver a intentar.", ex);
        }
    }

    private static bool YaRegistrada(AsoDbContext db, LecturaTelemetria lectura)
    {
        var existente = db.LecturasTelemetria.AsNoTracking().SingleOrDefault(l => l.Id == lectura.Id);
        if (existente is null)
            return false;

        if (existente.ActivoId != lectura.ActivoId || existente.UsuarioId != lectura.UsuarioId ||
            existente.Valor != lectura.Valor || existente.Nota != lectura.Nota ||
            existente.EsTransporte != lectura.EsTransporte)
            throw new InvalidOperationException("La captura original ya se guardó con otros datos. Cierre el formulario y revise el historial.");

        return true;
    }
}
