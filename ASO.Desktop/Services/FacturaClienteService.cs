using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Reglas de la facturación al ingenio.
///
/// La regla que manda sobre todas es que una remesa recibida se factura una sola vez. Se
/// aplica dos veces a propósito: al listar las facturables (para que no se ofrezcan) y otra vez
/// al emitir (por si otra factura las tomó mientras el borrador estaba abierto). Esa segunda
/// comprobación es la que de verdad protege el cobro; la primera es comodidad.
/// </summary>
public sealed class FacturaClienteService
{
    private readonly IFacturaClienteDataSource _facturas;
    private readonly IRemesaDataSource _remesas;
    private readonly TarifaService _tarifas;
    private readonly BancoService _banco;
    private readonly ISesionActual _sesion;
    private readonly NucleoColaboradorService _colaboradores;

    /// <summary>
    /// Recibe el <see cref="BancoService"/> como parámetro obligatorio, igual que ya recibía el
    /// tarifario: cobrar una factura y anotar la entrada en el libro son la misma operación, y un
    /// parámetro opcional dejaría un hueco silencioso por el que el dinero entraría sin aparecer
    /// en ninguna cuenta.
    /// </summary>
    public FacturaClienteService(IFacturaClienteDataSource facturas,
                                 IRemesaDataSource remesas,
                                 TarifaService tarifas,
                                 BancoService banco,
                                 ISesionActual sesion,
                                 NucleoColaboradorService colaboradores)
    {
        _facturas = facturas;
        _remesas = remesas;
        _tarifas = tarifas;
        _banco = banco;
        _sesion = sesion;
        _colaboradores = colaboradores;
    }

    // --- Reglas de transición (alimentan el CanExecute) ---

    public bool PuedeEmitir(FacturaCliente f) => f.Estado == EstadoFacturaCliente.Borrador;

    public bool PuedeRegistrarCobro(FacturaCliente f) => f.Estado == EstadoFacturaCliente.Emitida;

    public bool PuedeAnular(FacturaCliente f) =>
        f.Estado is EstadoFacturaCliente.Borrador or EstadoFacturaCliente.Emitida;

    public bool PuedeEliminar(FacturaCliente f) => f.Estado == EstadoFacturaCliente.Borrador;

    /// <summary>Remesas entregadas al central que todavía no están en ninguna factura.</summary>
    public IReadOnlyList<Remesa> RemesasFacturables() =>
        [.. _remesas.GetAll()
            .Where(r => r.Estado == EstadoRemesa.Recibida && r.FacturaClienteId is null)
            .OrderBy(r => r.LlegadaCentral ?? r.FechaConfirmacion)];

    public IReadOnlyList<CobroDeServicio> CalcularCobros(Remesa remesa)
    {
        var servicios = ServiciosParaCobro(remesa)
            ?? throw new InvalidOperationException(CobroRemesa.RequiereRevision);
        return _tarifas.CalcularCobroPorServicio(remesa, remesa.PesoNetoT ?? 0m, CobroRemesa.FechaTarifa(remesa), servicios);
    }

    public ServiciosPropios? ServiciosParaCobro(Remesa remesa) => _colaboradores.ResolverServiciosPropios(remesa);

    /// <summary>
    /// Arma las líneas de servicios propios con la tarifa de cobro vigente al recibir la caña.
    /// </summary>
    public FacturaCliente GenerarBorrador(IReadOnlyList<Remesa> seleccionadas, int creadoPorId)
    {
        if (!_sesion.Puede(Permisos.Finanzas.Facturar))
            throw new InvalidOperationException("No tienes permiso para facturar.");

        if (seleccionadas.Count == 0)
            throw new InvalidOperationException("Seleccione al menos una remesa para facturar.");

        var factura = new FacturaCliente
        {
            Estado = EstadoFacturaCliente.Borrador,
            CreadoPorId = creadoPorId,
            FechaCreacion = DateTime.Now
        };

        foreach (var id in seleccionadas.Select(r => r.Id).Distinct().Order())
        {
            var remesa = _remesas.GetById(id);
            if (remesa is null || remesa.Estado != EstadoRemesa.Recibida || remesa.Facturada)
                throw new InvalidOperationException($"La remesa N.º {id} ya no está disponible para facturar.");

            var cobros = CalcularCobros(remesa);
            if (cobros.Count == 0)
                throw new InvalidOperationException($"La remesa N.º {id} está sin servicios facturables.");

            foreach (var cobro in cobros)
            {
                factura.Lineas.Add(new FacturaClienteLinea
                {
                    RemesaId = remesa.Id,
                    FincaNombre = remesa.FincaNombre,
                    FechaRecepcion = CobroRemesa.FechaTarifa(remesa),
                    Servicio = cobro.Servicio,
                    NucleoCodigo = cobro.NucleoCodigo,
                    Toneladas = remesa.PesoNetoT ?? 0m,
                    CantidadFacturable = cobro.Cantidad,
                    UnidadFacturable = cobro.Unidad,
                    TarifaMonto = cobro.TarifaMonto
                });
            }
        }

        return _facturas.Add(factura);
    }

    /// <summary>
    /// Emite la factura: fija fechas, marca cada remesa con el número de factura y la deja
    /// inmutable. Vuelve a comprobar que ninguna remesa se coló en otra factura mientras tanto.
    /// </summary>
    public FacturaCliente Emitir(FacturaCliente factura, TasaBcvParaEmision tasa)
    {
        if (!PuedeEmitir(factura))
            throw new InvalidOperationException("Solo se puede emitir una factura en borrador.");

        if (!_sesion.Puede(Permisos.Finanzas.Facturar))
            throw new InvalidOperationException("No tienes permiso para facturar.");

        if (tasa.OrganizacionId != Ambito.OrganizacionId || tasa.OrganizacionId != factura.OrganizacionId
            || tasa.Valor <= 0 || tasa.FechaTasa > tasa.FechaEmision)
            throw new InvalidOperationException("La tasa BCV seleccionada no corresponde a esta factura.");

        if (tasa.FechaEmision != TasaBcvService.FechaCaracas(DateTimeOffset.UtcNow))
            throw new InvalidOperationException("Cambió la fecha en Venezuela. Vuelve a emitir para confirmar la tasa BCV.");

        var copia = factura.Clonar();
        copia.Estado = EstadoFacturaCliente.Emitida;
        copia.FechaEmision = tasa.FechaEmision.ToDateTime(TimeOnly.MinValue);
        copia.FechaVencimiento = copia.FechaEmision.Value.AddDays(factura.DiasCredito);
        copia.TasaBcvEmision = tasa.Valor;
        copia.FechaTasaBcvEmision = tasa.FechaTasa;
        copia.TasaBcvUltimaDisponible = tasa.UltimaDisponible;
        return _facturas.Emitir(copia);
    }

    /// <summary>
    /// Confirma la factura cobrada y su asiento en la misma transacción, con la fecha efectiva del cobro.
    /// </summary>
    public FacturaCliente RegistrarCobro(FacturaCliente factura, AsientoBanco asiento, int usuarioId)
    {
        if (!PuedeRegistrarCobro(factura))
            throw new InvalidOperationException("Solo se puede registrar el cobro de una factura emitida.");

        if (!_sesion.Puede(Permisos.Finanzas.RegistrarCobro))
            throw new InvalidOperationException("No tienes permiso para registrar cobros.");

        _banco.RegistrarCobroCliente(factura, asiento, usuarioId);

        return _facturas.GetById(factura.Id)!;
    }

    /// <summary>
    /// Anula la factura y libera sus remesas, que vuelven a quedar facturables. Una factura ya
    /// cobrada no se anula: el dinero entró y eso se corrige con una nota de crédito, no
    /// borrando el documento.
    /// </summary>
    public FacturaCliente Anular(FacturaCliente factura, string motivo)
    {
        if (!PuedeAnular(factura))
            throw new InvalidOperationException(
                factura.Estado == EstadoFacturaCliente.Cobrada
                    // PROVISIONAL: el reverso de cobros y las notas de crédito están pendientes
                    // de definición del socio.
                    ? "Una factura cobrada no se anula: requiere una nota de crédito."
                    : "Solo se puede anular una factura en borrador o emitida.");

        if (!_sesion.Puede(Permisos.Finanzas.Anular))
            throw new InvalidOperationException("No tienes permiso para anular facturas.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Indique el motivo de la anulación.");

        var copia = factura.Clonar();
        copia.Estado = EstadoFacturaCliente.Anulada;
        copia.MotivoAnulacion = motivo.Trim();
        copia.FechaAnulacion = DateTime.Now;
        return _facturas.Anular(copia);
    }

    /// <summary>Suma emitida y todavía no cobrada: es el saldo por cobrar del centro.</summary>
    public decimal TotalPorCobrar() =>
        _facturas.GetAll()
            .Where(f => f.Estado == EstadoFacturaCliente.Emitida)
            .Sum(f => f.Total);

    public decimal TotalVencido() =>
        _facturas.GetAll()
            .Where(f => f.EstaVencida)
            .Sum(f => f.Total);

}
