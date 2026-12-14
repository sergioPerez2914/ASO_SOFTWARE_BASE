using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public sealed class SqlTasaBcvDataSource : ITasaBcvDataSource
{
    public TasaBcvDia? ObtenerDia(int organizacionId, DateOnly fecha)
    {
        using var db = new AsoDbContext(organizacionId);
        return db.TasasBcvPorDia.AsNoTracking().SingleOrDefault(t => t.Fecha == fecha);
    }

    public async Task<TasaBcvDia> GuardarDiaAsync(TasaBcvDia tasa)
    {
        using var db = new AsoDbContext(tasa.OrganizacionId);
        await using var transaccion = await db.Database.BeginTransactionAsync();
        var actual = await db.TasasBcvPorDia.FromSqlInterpolated($"""
            SELECT * FROM [TasasBcvPorDia] WITH (UPDLOCK, HOLDLOCK)
            WHERE [OrganizacionId] = {tasa.OrganizacionId} AND [Fecha] = {tasa.Fecha}
            """).SingleOrDefaultAsync();

        if (actual is null)
            db.TasasBcvPorDia.Add(tasa);
        else if (tasa.RegistradaPorId.HasValue ||
                 (!actual.RegistradaPorId.HasValue && tasa.RegistradaUtc >= actual.RegistradaUtc))
            db.Entry(actual).CurrentValues.SetValues(new
            {
                tasa.FechaFuente, tasa.Valor, tasa.Respaldo, tasa.RegistradaPorId, tasa.RegistradaUtc
            });

        await db.SaveChangesAsync();
        await transaccion.CommitAsync();
        return actual ?? tasa;
    }

    public async Task<TasaBcv?> ObtenerUltimaAsync(int organizacionId)
    {
        using var db = new AsoDbContext(organizacionId);
        return await db.TasasBcv.AsNoTracking().OrderByDescending(t => t.Fecha).FirstOrDefaultAsync();
    }

    public async Task<TasaBcv> GuardarAsync(TasaBcv tasa)
    {
        using var db = new AsoDbContext(tasa.OrganizacionId);
        await using var transaccion = await db.Database.BeginTransactionAsync();

        // El bloqueo de rango también cubre una fecha que todavía no tiene fila.
        var actual = await db.TasasBcv.FromSqlInterpolated($"""
            SELECT [Id], [OrganizacionId], [Fecha], [Valor], [ConsultadaUtc]
            FROM [TasasBcv] WITH (UPDLOCK, HOLDLOCK)
            WHERE [OrganizacionId] = {tasa.OrganizacionId} AND [Fecha] = {tasa.Fecha}
            """).SingleOrDefaultAsync();

        if (actual is null)
            db.TasasBcv.Add(tasa);
        else if (tasa.ConsultadaUtc >= actual.ConsultadaUtc)
        {
            actual.Valor = tasa.Valor;
            actual.ConsultadaUtc = tasa.ConsultadaUtc;
        }

        await db.SaveChangesAsync();
        await transaccion.CommitAsync();
        return actual ?? tasa;
    }
}
