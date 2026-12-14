using System.Data;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public class SqlRemesaDataSource : SqlCrudDataSource<Remesa, int>, IRemesaDataSource
{
    public override IEnumerable<Remesa> GetAll()
    {
        using var db = new AsoDbContext();
        return db.Remesas.AsNoTracking().Include(r => r.Remolques).ToList();
    }

    public override Remesa? GetById(int id)
    {
        using var db = new AsoDbContext();
        return db.Remesas.AsNoTracking().Include(r => r.Remolques).SingleOrDefault(r => r.Id == id);
    }

    public override Remesa Add(Remesa item)
    {
        try
        {
            using var db = new AsoDbContext();
            using var transaccion = db.Database.BeginTransaction(IsolationLevel.RepeatableRead);
            if (item.Estado == EstadoRemesa.Borrador)
            {
                ValidarRemolques(db, item);
                ProcesarLecturas(db, item, LecturasRemesa.InicialesDe(item), finales: false, avanzar: false);
            }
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
        Consultar(q => q.Include(r => r.Remolques).Where(r => r.VehiculoId == activoId &&
            (r.Estado == EstadoRemesa.Confirmada || r.Estado == EstadoRemesa.Recibida)));

    public IEnumerable<Remesa> ObtenerPorMaquina(int activoId) =>
        Consultar(q => q.Where(r => (r.CosechadoraId == activoId || r.TractorId == activoId || r.AlzadoraId == activoId) &&
            (r.Estado == EstadoRemesa.Confirmada || r.Estado == EstadoRemesa.Recibida)));

    public IEnumerable<Remesa> ObtenerRecorridosPorRemolque(int remolqueId) =>
        Consultar(q => q.Include(r => r.Remolques).Where(r => r.Remolques.Any(a => a.ActivoId == remolqueId) &&
            r.Estado == EstadoRemesa.Recibida &&
            r.LlegadaCentral != null && (r.DistanciaBoletoKm > 0 ||
                (r.OdometroInicioKm >= 0 && r.OdometroLlegadaKm > r.OdometroInicioKm))));

    public IReadOnlyList<BoletoPesaje> ObtenerBoletosPesaje(int remesaId)
    {
        using var db = new AsoDbContext();
        return db.BoletosPesaje.AsNoTracking().Where(b => b.RemesaId == remesaId)
            .OrderBy(b => b.Posicion).ThenBy(b => b.Unidad).ToList();
    }

    public byte[]? ObtenerFotoBoleto(int remesaId, UnidadPesaje unidad)
    {
        using var db = new AsoDbContext();
        return db.FotosBoletosPesaje.Where(f => f.RemesaId == remesaId && f.Unidad == unidad.Tipo && f.Posicion == unidad.Posicion)
            .Select(f => f.Contenido).SingleOrDefault();
    }

    public void GuardarFotoBoleto(int remesaId, UnidadPesaje unidad, byte[] contenido)
    {
        try
        {
            using var db = new AsoDbContext();
            using var transaccion = db.Database.BeginTransaction();
            var filas = db.Remesas.Where(r => r.Id == remesaId && r.Estado == EstadoRemesa.Recibida)
                .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado));
            if (filas == 0 || !db.BoletosPesaje.Any(b => b.RemesaId == remesaId && b.Unidad == unidad.Tipo && b.Posicion == unidad.Posicion))
                throw new InvalidOperationException("El boleto debe estar registrado en una remesa recibida.");

            var foto = db.FotosBoletosPesaje.SingleOrDefault(f => f.RemesaId == remesaId &&
                f.Unidad == unidad.Tipo && f.Posicion == unidad.Posicion);
            if (foto is null)
                db.FotosBoletosPesaje.Add(new FotoBoletoPesaje
                {
                    RemesaId = remesaId, Unidad = unidad.Tipo, Posicion = unidad.Posicion, Contenido = contenido
                });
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

    public void GuardarOperacion(Remesa original, Remesa actualizada,
        EventoOperacion? evento = null, BoletoPesaje? boletoPesaje = null)
    {
        try
        {
            using var db = new AsoDbContext();
            var esBorrador = actualizada.Estado == EstadoRemesa.Borrador;
            var esConfirmacion = original.Estado == EstadoRemesa.Borrador && actualizada.Estado == EstadoRemesa.Confirmada;
            using var transaccion = db.Database.BeginTransaction(esBorrador || esConfirmacion
                ? IsolationLevel.RepeatableRead : IsolationLevel.ReadCommitted);
            // El UPDATE toma el bloqueo de escritura y comprueba la versión operativa del documento
            // antes de tocar el instrumento o el boleto en la misma transacción.
            var filas = db.Remesas.Where(r => r.Id == original.Id && r.Estado == original.Estado
                && r.FacturaClienteId == original.FacturaClienteId && r.VehiculoId == original.VehiculoId
                && r.TipoVehiculo == original.TipoVehiculo && r.VehiculoPlaca == original.VehiculoPlaca
                && r.PesajePorCarga == original.PesajePorCarga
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
                && r.EmpleadoCosechadoraId == original.EmpleadoCosechadoraId && r.OperadorNombre == original.OperadorNombre
                && r.EmpleadoTractorId == original.EmpleadoTractorId && r.TractoristaNombre == original.TractoristaNombre
                && r.EmpleadoAlzadoraId == original.EmpleadoAlzadoraId && r.OperadorAlzadoraNombre == original.OperadorAlzadoraNombre
                && r.EmpleadoChoferId == original.EmpleadoChoferId && r.ChoferNombre == original.ChoferNombre
                && r.EmpleadoRemeseroId == original.EmpleadoRemeseroId && r.RemeseroNombre == original.RemeseroNombre
                && r.EmpleadoSupervisorId == original.EmpleadoSupervisorId && r.SupervisorNombre == original.SupervisorNombre
                && r.VehiculoPlaca == original.VehiculoPlaca && r.TipoVehiculo == original.TipoVehiculo
                && r.CosechadoraCodigo == original.CosechadoraCodigo && r.TractorCodigo == original.TractorCodigo
                && r.AlzadoraCodigo == original.AlzadoraCodigo
                && r.InicioCarga == original.InicioCarga && r.FinCarga == original.FinCarga
                && r.OdometroInicioKm == original.OdometroInicioKm && r.OdometroLlegadaKm == original.OdometroLlegadaKm
                && r.HorometroInicioCosechadora == original.HorometroInicioCosechadora && r.HorometroFinCosechadora == original.HorometroFinCosechadora
                && r.HorometroInicioTractor == original.HorometroInicioTractor && r.HorometroFinTractor == original.HorometroFinTractor
                && r.HorometroInicioAlzadora == original.HorometroInicioAlzadora && r.HorometroFinAlzadora == original.HorometroFinAlzadora)
                .ExecuteUpdate(c => c.SetProperty(r => r.Estado, r => r.Estado));
            if (filas == 0)
                throw new InvalidOperationException("La remesa cambió mientras estaba abierta. Actualice el listado y vuelva a intentarlo.");

            var asignaciones = db.Set<RemolqueRemesa>().Where(r => r.RemesaId == original.Id);
            if (!CoincidenRemolques(asignaciones.AsNoTracking().ToList(), original.Remolques))
                throw new InvalidOperationException("Los remolques de la remesa cambiaron. Actualice el listado y vuelva a intentarlo.");

            if (esBorrador || esConfirmacion)
                ValidarRemolques(db, actualizada);

            if (esBorrador)
            {
                ProcesarLecturas(db, actualizada, LecturasRemesa.InicialesDe(actualizada), finales: false, avanzar: false);
            }
            else if (esConfirmacion)
            {
                ProcesarLecturas(db, actualizada, LecturasRemesa.InicialesDe(actualizada), finales: false, avanzar: true);
            }
            else if (original.Estado == EstadoRemesa.Confirmada && actualizada.Estado == EstadoRemesa.Recibida)
            {
                var finales = new LecturasRemesa(actualizada.OdometroLlegadaKm, actualizada.HorometroFinCosechadora,
                    actualizada.HorometroFinTractor, actualizada.HorometroFinAlzadora);
                ProcesarLecturas(db, actualizada, finales, finales: true, avanzar: true, original);
            }

            if (!CoincidenRemolques(original.Remolques, actualizada.Remolques))
            {
                asignaciones.ExecuteDelete();
                db.Set<RemolqueRemesa>().AddRange(actualizada.Remolques.Select(r => new RemolqueRemesa
                {
                    RemesaId = actualizada.Id, ActivoId = r.ActivoId, Posicion = r.Posicion, Placa = r.Placa
                }));
            }

            var cabecera = actualizada.Clonar();
            cabecera.Remolques = [];
            db.Remesas.Update(cabecera);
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

    private static bool CoincidenRemolques(IEnumerable<RemolqueRemesa> antes, IEnumerable<RemolqueRemesa> despues) =>
        antes.OrderBy(r => r.Posicion).Select(r => (r.Posicion, r.ActivoId, r.Placa))
            .SequenceEqual(despues.OrderBy(r => r.Posicion).Select(r => (r.Posicion, r.ActivoId, r.Placa)));

    private static void ValidarRemolques(AsoDbContext db, Remesa remesa)
    {
        foreach (var remolque in remesa.Remolques.Where(r => r.ActivoId > 0).OrderBy(r => r.ActivoId))
        {
            if (!db.ActivosFlota.Any(a => a.Id == remolque.ActivoId && a.Tipo == TipoActivo.Remolque &&
                    a.Estado == EstadoActivo.Operativo && a.Placa == remolque.Placa))
                throw new InvalidOperationException("Cambió la disponibilidad o la placa de un remolque. Revise las unidades asignadas.");
        }
    }

    private static void ProcesarLecturas(AsoDbContext db, Remesa remesa, LecturasRemesa lecturas, bool finales,
        bool avanzar, Remesa? original = null)
    {
        var iniciales = LecturasRemesa.InicialesDe(remesa);
        var anteriores = original is null ? default : LecturasRemesa.InicialesDe(original);
        var capturas = LecturasRemesa.TiposDe(remesa)
            .Select(tipo => (Tipo: tipo, Id: LecturasRemesa.ActivoAsignado(remesa, tipo), Lectura: lecturas.De(tipo)))
            .Where(c => c.Lectura.HasValue)
            .OrderBy(c => c.Id);

        foreach (var captura in capturas)
        {
            var unidad = captura.Id is { } id ? SqlActivoFlotaDataSource.BloquearActivo(db, id) : null;
            if (unidad is null || unidad.Tipo != captura.Tipo)
                throw new InvalidOperationException($"La unidad de {captura.Tipo.ToString().ToLowerInvariant()} ya no está disponible.");
            var lectura = captura.Lectura!.Value;

            if (finales)
            {
                var inicialGuardada = anteriores.De(captura.Tipo);
                var inicial = iniciales.De(captura.Tipo);
                if (inicialGuardada.HasValue && inicialGuardada != inicial)
                    throw new InvalidOperationException($"La lectura inicial de {unidad.Etiqueta} ya estaba registrada.");
                if (LecturaInstrumento.ErrorFinal(inicial, lectura, unidad.EsTransporte, unidad.Etiqueta) is { } errorFinal)
                    throw new InvalidOperationException(errorFinal);
                if (inicialGuardada is null && LecturaInstrumento.ErrorRegistro(unidad, inicial) is { } errorInicial)
                    throw new InvalidOperationException(errorInicial);
            }

            if (LecturaInstrumento.ErrorRegistro(unidad, lectura) is { } error)
                throw new InvalidOperationException(error);
            if (avanzar)
                SqlActivoFlotaDataSource.FijarLectura(unidad, lectura);
        }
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
