using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlActivoFlotaDataSource : SqlCrudDataSource<ActivoFlota, int>, IActivoFlotaDataSource
{
    public ActivoFlota ActualizarFicha(ActivoFlota activo, ActivoFlota original)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var actual = BloquearActivo(db, activo.Id)
            ?? throw new InvalidOperationException("El activo indicado ya no existe.");

        var modificaInstrumento = activo.EsTransporte != original.EsTransporte ||
            activo.HorometroHoras != original.HorometroHoras || activo.OdometroKm != original.OdometroKm;
        const string conflicto = "El instrumento del activo cambió mientras se editaba la ficha. Abra la ficha de nuevo.";
        if (actual.Tipo != original.Tipo || activo.Tipo != actual.Tipo)
            throw new InvalidOperationException(conflicto);

        if (modificaInstrumento)
        {
            var lectura = LecturaInstrumento.UltimaRegistrada(activo);
            if (LecturaInstrumento.ErrorRegistro(actual, lectura) is { } error)
                throw new InvalidOperationException(error);
            if (lectura is null && LecturaInstrumento.UltimaRegistrada(actual).HasValue)
                throw new InvalidOperationException($"La lectura registrada no se puede borrar. {LecturaInstrumento.Referencia(actual)}");
        }

        // Los campos ajenos a la edición conservan lo que se guardó durante el diálogo.
        var ficha = activo.Clonar();
        ficha.Estado = actual.Estado;
        ficha.OrganizacionId = actual.OrganizacionId;
        if (!modificaInstrumento)
        {
            ficha.HorometroHoras = actual.HorometroHoras;
            ficha.OdometroKm = actual.OdometroKm;
        }

        db.Entry(actual).CurrentValues.SetValues(ficha);
        try
        {
            db.SaveChanges();
            transaccion.Commit();
            CambiosDeDatos.Publicar();
            return actual;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new InvalidOperationException(conflicto, ex);
        }
    }

    internal static ActivoFlota? BloquearActivo(AsoDbContext db, int id) =>
        db.ActivosFlota.FromSqlInterpolated($"""
            SELECT * FROM [ActivosFlota] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}
            """).SingleOrDefault();

    internal static void FijarLectura(ActivoFlota activo, decimal valor)
    {
        if (activo.EsTransporte)
            activo.OdometroKm = valor;
        else
            activo.HorometroHoras = valor;
    }

    public void CambiarEstado(int activoId, EstadoActivo estado)
    {
        using var db = new AsoDbContext();
        var filas = db.ActivosFlota.Where(a => a.Id == activoId)
            .ExecuteUpdate(c => c.SetProperty(a => a.Estado, estado));
        if (filas == 0)
            throw new InvalidOperationException("El activo indicado ya no existe.");

        CambiosDeDatos.Publicar();
    }

    public void AvanzarLectura(int activoId, bool esTransporte, decimal valor)
    {
        using var db = new AsoDbContext();
        if (AvanzarLectura(db, activoId, esTransporte, valor))
            CambiosDeDatos.Publicar();
    }

    internal static bool AvanzarLectura(AsoDbContext db, int activoId, bool esTransporte, decimal valor)
    {
        if (!LecturaInstrumento.EsValida(valor))
            return false;

        // El predicado se comprueba en el UPDATE, incluso si otro usuario acaba de guardar.
        var activo = db.ActivosFlota.Where(a => a.Id == activoId &&
            a.Tipo != TipoActivo.Remolque && (a.Tipo == TipoActivo.Chuto || a.Tipo == TipoActivo.CamionRigido) == esTransporte);
        var filas = esTransporte
            ? activo.Where(a => a.OdometroKm == null || a.OdometroKm <= valor)
                .ExecuteUpdate(c => c.SetProperty(a => a.OdometroKm, valor))
            : activo.Where(a => a.HorometroHoras == null || a.HorometroHoras <= valor)
                .ExecuteUpdate(c => c.SetProperty(a => a.HorometroHoras, valor));

        return filas > 0;
    }
}
