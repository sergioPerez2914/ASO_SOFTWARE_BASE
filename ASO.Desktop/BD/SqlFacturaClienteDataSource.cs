using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

/// <summary>La factura de venta se guarda entera con sus lineas.</summary>
public class SqlFacturaClienteDataSource : SqlAgregadoDataSource<FacturaCliente, int>, IFacturaClienteDataSource
{
    protected override IQueryable<FacturaCliente> Incluir(IQueryable<FacturaCliente> consulta)
        => consulta.Include(f => f.Lineas);

    protected override Expression<Func<FacturaCliente, bool>> PorId(int id) => f => f.Id == id;

    protected override IEnumerable<object> HijosDe(FacturaCliente raiz) => raiz.Lineas;

    protected override void CopiarHijos(FacturaCliente destino, FacturaCliente origen)
        => destino.Lineas = origen.Lineas;

    public override void Delete(int id) => EliminarEnTransaccion(id, db =>
        db.FacturasCliente.Where(f => f.Id == id && f.Estado == EstadoFacturaCliente.Borrador)
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, f => f.Estado)));

    public FacturaCliente Emitir(FacturaCliente factura)
    {
        var organizacionId = Ambito.Exigir();
        if (factura.TasaBcvEmision is not > 0 || factura.FechaTasaBcvEmision is null)
            throw new InvalidOperationException("Confirma la tasa BCV antes de emitir la factura.");

        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        var emisor = db.Organizaciones.AsNoTracking()
            .SingleOrDefault(o => o.Id == organizacionId)
            ?? throw new InvalidOperationException("No se encontró el núcleo de la factura.");
        if (emisor.ErrorDatosEmisor() is { } error)
            throw new InvalidOperationException($"{error} Completa los datos en Administración → Núcleo.");

        var filas = db.FacturasCliente.Where(f => f.Id == factura.Id && f.OrganizacionId == organizacionId
                && f.Estado == EstadoFacturaCliente.Borrador)
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, factura.Estado)
                .SetProperty(f => f.FechaEmision, factura.FechaEmision)
                .SetProperty(f => f.FechaVencimiento, factura.FechaVencimiento)
                .SetProperty(f => f.EmisorRazonSocial, emisor.RazonSocial)
                .SetProperty(f => f.EmisorRif, Rif.Normalizar(emisor.Rif))
                .SetProperty(f => f.EmisorDireccionFiscal, emisor.DireccionFiscal)
                .SetProperty(f => f.EmisorTelefono, emisor.Telefono)
                .SetProperty(f => f.EmisorCodigoCam, emisor.CodigoCam)
                .SetProperty(f => f.TasaBcvEmision, factura.TasaBcvEmision)
                .SetProperty(f => f.FechaTasaBcvEmision, factura.FechaTasaBcvEmision)
                .SetProperty(f => f.TasaBcvUltimaDisponible, factura.TasaBcvUltimaDisponible));
        if (filas == 0)
            throw new InvalidOperationException("La factura ya no está en borrador.");

        var guardada = Incluir(db.FacturasCliente.AsNoTracking()).Single(f => f.Id == factura.Id);
        if (guardada.Lineas.Count == 0)
            throw new InvalidOperationException("La factura no tiene líneas que cobrar.");

        foreach (var grupo in guardada.Lineas.GroupBy(l => l.RemesaId).OrderBy(g => g.Key))
        {
            var consulta = db.Remesas.Where(r => r.Id == grupo.Key && r.Estado == EstadoRemesa.Recibida);
            // El vínculo toma el bloqueo de escritura. Si la validación falla, se deshacen todos los vínculos.
            filas = consulta.Where(r => r.FacturaClienteId == null)
                .ExecuteUpdate(c => c.SetProperty(r => r.FacturaClienteId, factura.Id));
            if (filas == 0)
                throw new InvalidOperationException(
                    $"La remesa N.º {grupo.Key} ya no está disponible. Genere el borrador de nuevo.");

            var remesa = consulta.AsNoTracking().Single();
            var servicios = remesa.ServiciosConfirmadosParaCobro ?? ResolverHistoricos(db, remesa);
            var esperadas = CobroRemesa.Cantidades(remesa, remesa.PesoNetoT ?? 0m, servicios);
            if (esperadas.Count != grupo.Count() || esperadas.Any(c =>
                grupo.Count(l => l.Servicio == c.Servicio && l.UnidadFacturable == c.Unidad &&
                    l.CantidadFacturable == c.Cantidad &&
                    string.Equals(l.NucleoCodigo, c.Codigo, StringComparison.OrdinalIgnoreCase)) != 1))
                throw new InvalidOperationException(
                    $"El borrador no coincide con los servicios propios o las cantidades de la remesa N.º {grupo.Key}. Genérelo de nuevo.");

            if (remesa.ServiciosConfirmadosParaCobro is null)
                consulta.ExecuteUpdate(c => c.SetProperty(r => r.ServiciosConfirmadosParaCobro, servicios));
        }

        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return guardada;
    }

    public FacturaCliente Anular(FacturaCliente factura)
    {
        using var db = new AsoDbContext();
        using var transaccion = db.Database.BeginTransaction();
        var filas = db.FacturasCliente.Where(f => f.Id == factura.Id &&
                (f.Estado == EstadoFacturaCliente.Borrador || f.Estado == EstadoFacturaCliente.Emitida))
            .ExecuteUpdate(c => c.SetProperty(f => f.Estado, EstadoFacturaCliente.Anulada)
                .SetProperty(f => f.MotivoAnulacion, factura.MotivoAnulacion)
                .SetProperty(f => f.FechaAnulacion, factura.FechaAnulacion));
        if (filas != 1)
            throw new InvalidOperationException("La factura cambió de estado. Vuelve a abrirla.");

        var remesas = db.Remesas.Where(r => r.FacturaClienteId == factura.Id);
        var liberadas = remesas.Select(r => r.Id).ToList();
        remesas.ExecuteUpdate(c => c.SetProperty(r => r.FacturaClienteId, (int?)null));
        foreach (var id in liberadas)
            db.EventosOperacion.Add(new EventoOperacion
            {
                RemesaId = id,
                Tipo = TipoEventoOperacion.Facturacion,
                FechaHora = DateTime.Now,
                Descripcion = $"Anulada la factura {factura.NumeroTexto}: la remesa vuelve a estar pendiente de facturar.",
                OrigenId = factura.Id
            });
        db.SaveChanges();
        var guardada = Incluir(db.FacturasCliente.AsNoTracking()).Single(f => f.Id == factura.Id);
        transaccion.Commit();
        CambiosDeDatos.Publicar();
        return guardada;
    }

    private static ServiciosPropios ResolverHistoricos(AsoDbContext db, Remesa remesa)
    {
        var propio = db.Organizaciones.Where(n => n.Id == remesa.OrganizacionId).Select(n => n.CodigoCam).Single();
        var colaboradores = db.NucleosColaboradores.Select(n => n.CodigoCam).ToList()
            .Select(c => c.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return CobroRemesa.Resolver(remesa, propio, colaboradores)
            ?? throw new InvalidOperationException(CobroRemesa.RequiereRevision);
    }
}
