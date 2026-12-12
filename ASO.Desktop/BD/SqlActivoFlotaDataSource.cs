using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlActivoFlotaDataSource : SqlCrudDataSource<ActivoFlota, int>, IActivoFlotaDataSource
{
    public ActivoFlota ActualizarFicha(ActivoFlota activo, ActivoFlota original)
    {
        using var db = new AsoDbContext();
        var actual = db.ActivosFlota.SingleOrDefault(a => a.Id == activo.Id)
            ?? throw new InvalidOperationException("El activo indicado ya no existe.");

        var modificaInstrumento = activo.EsTransporte != original.EsTransporte ||
            activo.HorometroHoras != original.HorometroHoras || activo.OdometroKm != original.OdometroKm;
        const string conflicto = "El instrumento del activo cambió mientras se editaba la ficha. Abra la ficha de nuevo.";
        if (actual.Tipo != original.Tipo || (modificaInstrumento &&
            (actual.HorometroHoras != original.HorometroHoras || actual.OdometroKm != original.OdometroKm)))
            throw new InvalidOperationException(conflicto);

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
            return actual;
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new InvalidOperationException(conflicto, ex);
        }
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
        // El predicado se comprueba en el UPDATE, incluso si otro usuario acaba de guardar.
        var activo = db.ActivosFlota.Where(a => a.Id == activoId &&
            a.Tipo != TipoActivo.Remolque && (a.Tipo == TipoActivo.Chuto) == esTransporte);
        var filas = esTransporte
            ? activo.Where(a => a.OdometroKm == null || a.OdometroKm <= valor)
                .ExecuteUpdate(c => c.SetProperty(a => a.OdometroKm, valor))
            : activo.Where(a => a.HorometroHoras == null || a.HorometroHoras <= valor)
                .ExecuteUpdate(c => c.SetProperty(a => a.HorometroHoras, valor));

        return filas > 0;
    }
}
