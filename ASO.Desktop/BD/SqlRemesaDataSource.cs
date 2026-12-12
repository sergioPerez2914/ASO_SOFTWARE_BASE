using System.Data;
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
            using var db = new AsoDbContext();
            using var transaccion = db.Database.BeginTransaction(IsolationLevel.RepeatableRead);
            if (item.Estado == EstadoRemesa.Borrador)
                ProcesarLecturas(db, item, LecturasRemesa.InicialesDe(item), finales: false, avanzar: false);
            db.Remesas.Add(item);
            db.SaveChanges();
            transaccion.Commit();
            return item;
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            throw new InvalidOperationException("No se pudo guardar el borrador de la remesa. Vuelva a intentarlo.", ex);
        }
    }

    public IEnumerable<Remesa> ObtenerPorVehiculo(int activoId) =>
        Consultar(q => q.Where(r => r.VehiculoId == activoId &&
            (r.Estado == EstadoRemesa.Confirmada || r.Estado == EstadoRemesa.Recibida)));

    public IEnumerable<Remesa> ObtenerPorMaquina(int activoId) =>
        Consultar(q => q.Where(r => (r.CosechadoraId == activoId || r.TractorId == activoId || r.AlzadoraId == activoId) &&
            (r.Estado == EstadoRemesa.Confirmada || r.Estado == EstadoRemesa.Recibida)));

    public IEnumerable<Remesa> ObtenerRecorridosPorRemolque(int remolqueId) =>
        Consultar(q => q.Where(r => r.RemolqueId == remolqueId && r.Estado == EstadoRemesa.Recibida &&
            r.LlegadaCentral != null && (r.DistanciaBoletoKm > 0 ||
                (r.OdometroInicioKm >= 0 && r.OdometroLlegadaKm > r.OdometroInicioKm))));

    public IReadOnlyList<BoletoPesaje> ObtenerBoletosPesaje(int remesaId)
    {
        using var db = new AsoDbContext();
        return db.BoletosPesaje.AsNoTracking().Where(b => b.RemesaId == remesaId)
            .OrderBy(b => b.Unidad).ToList();
    }

    public byte[]? ObtenerFotoBoleto(int remesaId, UnidadBoletoPesaje unidad)
    {
        using var db = new AsoDbContext();
        return db.FotosBoletosPesaje.Where(f => f.RemesaId == remesaId && f.Unidad == unidad)
            .Select(f => f.Contenido).SingleOrDefault();
    }

    public void GuardarFotoBoleto(int remesaId, UnidadBoletoPesaje unidad, byte[] contenido)
    {
        try
        {
            using var db = new AsoDbContext();
            using var transaccion = db.Database.BeginTransaction();
            var filas = db.Remesas.Where(r => r.Id == remesaId && r.Estado == EstadoRemesa.Recibida)
                .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado));
            if (filas == 0 || !db.BoletosPesaje.Any(b => b.RemesaId == remesaId && b.Unidad == unidad))
                throw new InvalidOperationException("El boleto debe estar registrado en una remesa recibida.");

            var foto = db.FotosBoletosPesaje.SingleOrDefault(f => f.RemesaId == remesaId && f.Unidad == unidad);
            if (foto is null)
                db.FotosBoletosPesaje.Add(new FotoBoletoPesaje { RemesaId = remesaId, Unidad = unidad, Contenido = contenido });
            else
                foto.Contenido = contenido;

            db.SaveChanges();
            transaccion.Commit();
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            throw new InvalidOperationException("No se pudo guardar la foto del boleto.", ex);
        }
    }

    public void GuardarOperacion(Remesa original, Remesa actualizada, decimal? odometro = null,
        EventoOperacion? evento = null, BoletoPesaje? boletoPesaje = null)
    {
        try
        {
            using var db = new AsoDbContext();
            var esBorrador = actualizada.Estado == EstadoRemesa.Borrador;
            using var transaccion = db.Database.BeginTransaction(esBorrador
                ? IsolationLevel.RepeatableRead : IsolationLevel.ReadCommitted);
            // El UPDATE toma el bloqueo de escritura y comprueba la versión operativa del documento
            // antes de tocar el instrumento o el boleto en la misma transacción.
            var filas = db.Remesas.Where(r => r.Id == original.Id && r.Estado == original.Estado
                && r.FacturaClienteId == original.FacturaClienteId && r.VehiculoId == original.VehiculoId
                && r.RemolqueId == original.RemolqueId && r.RemolquePlaca == original.RemolquePlaca
                && r.TipoCosecha == original.TipoCosecha
                && r.CosechadoraId == original.CosechadoraId && r.TractorId == original.TractorId
                && r.CosechadoraCodigo == original.CosechadoraCodigo && r.TractorCodigo == original.TractorCodigo
                && r.HorometroInicioCosechadora == original.HorometroInicioCosechadora
                && r.HorometroInicioTractor == original.HorometroInicioTractor
                && r.HorometroFinCosechadora == original.HorometroFinCosechadora
                && r.HorometroFinTractor == original.HorometroFinTractor
                && r.AlzadoraId == original.AlzadoraId && r.AlzadoraCodigo == original.AlzadoraCodigo
                && r.HorometroInicioAlzadora == original.HorometroInicioAlzadora
                && r.HorometroFinAlzadora == original.HorometroFinAlzadora
                && r.VersionPesaje == original.VersionPesaje
                && r.ServiciosConfirmadosParaCobro == original.ServiciosConfirmadosParaCobro
                && r.NucleoCorteCodigo == original.NucleoCorteCodigo
                && r.NucleoAlzaEmpujeCodigo == original.NucleoAlzaEmpujeCodigo
                && r.NucleoTransporteCodigo == original.NucleoTransporteCodigo
                && r.InicioCarga == original.InicioCarga && r.FinCarga == original.FinCarga
                && r.OdometroInicioKm == original.OdometroInicioKm && r.OdometroLlegadaKm == original.OdometroLlegadaKm)
                .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado));
            if (filas == 0)
                throw new InvalidOperationException("La remesa cambió mientras estaba abierta. Actualice el listado y vuelva a intentarlo.");

            if (esBorrador)
            {
                ProcesarLecturas(db, actualizada, LecturasRemesa.InicialesDe(actualizada), finales: false, avanzar: false);
            }
            else if (original.Estado == EstadoRemesa.Borrador && actualizada.Estado == EstadoRemesa.Confirmada)
            {
                var iniciales = LecturasRemesa.InicialesDe(actualizada) with { Chuto = odometro };
                ProcesarLecturas(db, actualizada, iniciales, finales: false, avanzar: true);
            }
            else if (original.Estado == EstadoRemesa.Confirmada && actualizada.Estado == EstadoRemesa.Recibida)
            {
                var inicialHistorica = original.OdometroInicioKm is null ? actualizada.OdometroInicioKm : null;
                var finales = new LecturasRemesa(odometro, actualizada.HorometroFinCosechadora,
                    actualizada.HorometroFinTractor, actualizada.HorometroFinAlzadora, inicialHistorica);
                ProcesarLecturas(db, actualizada, finales, finales: true, avanzar: true);
            }

            db.Remesas.Update(actualizada);
            if (boletoPesaje is not null)
            {
                boletoPesaje.RemesaId = actualizada.Id;
                boletoPesaje.OrganizacionId = actualizada.OrganizacionId;
                db.BoletosPesaje.Add(boletoPesaje);
            }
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

    private static void ProcesarLecturas(AsoDbContext db, Remesa remesa, LecturasRemesa lecturas, bool finales,
        bool avanzar)
    {
        foreach (var tipo in LecturasRemesa.Tipos)
        {
            if (LecturasRemesa.ActivoAsignado(remesa, tipo) is not { } id || lecturas.De(tipo) is not { } valor)
                continue;

            if (tipo == TipoActivo.Chuto && lecturas.OdometroInicialHistorico is { } inicial)
                ProcesarLectura(db, id, tipo, inicial, finales: false, avanzar: avanzar);

            ProcesarLectura(db, id, tipo, valor, finales, avanzar);
        }
    }

    private static void ProcesarLectura(AsoDbContext db, int id, TipoActivo tipo, decimal valor, bool finales,
        bool avanzar)
    {
        if (avanzar && SqlActivoFlotaDataSource.AvanzarLectura(db, id, tipo == TipoActivo.Chuto, valor))
            return;

        var unidad = db.ActivosFlota.AsNoTracking().SingleOrDefault(a => a.Id == id && a.Tipo == tipo)
            ?? throw new InvalidOperationException($"La unidad de {tipo.ToString().ToLowerInvariant()} ya no está disponible.");
        if (LecturasRemesa.ErrorUltimaRegistrada(unidad, valor, finales) is { } error)
            throw new InvalidOperationException(error);

        if (avanzar)
            throw new InvalidOperationException($"La lectura de {unidad.Etiqueta} cambió durante el guardado. Vuelva a intentarlo.");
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
