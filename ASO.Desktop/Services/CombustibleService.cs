using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Configuration;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Reglas del despacho de combustible. Mismo contrato que <see cref="RemesaService"/>: los
/// <c>PuedeX</c> alimentan el <c>CanExecute</c> y las transiciones revalidan antes de aplicar
/// efectos.
///
/// Al confirmar se calcula el consumo, se actualiza el instrumento y se registra
/// el despacho desde existencias o el pago de una compra en ruta.
/// </summary>
public sealed class CombustibleService
{
    private readonly IValeCombustibleDataSource _vales;
    private readonly IStockCombustibleDataSource _stockCombustible;
    private readonly IRecargaCombustibleDataSource _recargas;
    private readonly BancoService _banco;
    private readonly ISesionActual _sesion;

    public CombustibleService(IValeCombustibleDataSource vales,
                              IStockCombustibleDataSource stockCombustible,
                              IRecargaCombustibleDataSource recargas,
                              BancoService banco,
                              ISesionActual sesion)
    {
        _vales = vales;
        _stockCombustible = stockCombustible;
        _recargas = recargas;
        _banco = banco;
        _sesion = sesion;
    }

    // --- Reglas de transición (alimentan el CanExecute) ---

    public bool PuedeAdministrarDepositos => _sesion.Puede(Permisos.Combustible.AdministrarDepositos);

    public static bool LitrosValidos(decimal litros) =>
        litros > 0 && litros < 10_000_000_000_000_000m && litros == decimal.Round(litros, 2);

    public static bool DistribucionValida(decimal recibidos, IReadOnlyList<DestinoRecepcionCombustible> destinos) =>
        LitrosValidos(recibidos) && destinos.Count > 0 &&
        destinos.All(d => d.StockId > 0 && LitrosValidos(d.Litros)) &&
        destinos.Select(d => d.StockId).Distinct().Count() == destinos.Count &&
        destinos.Sum(d => d.Litros) == recibidos;

    public StockCombustible CrearDeposito(string nombre, decimal capacidad)
    {
        if (!PuedeAdministrarDepositos)
            throw new InvalidOperationException("No tienes permiso para crear depósitos de combustible.");
        nombre = nombre.Trim();
        if (nombre.Length is 0 or > 150 || !LitrosValidos(capacidad))
            throw new InvalidOperationException("Indica el nombre del depósito y una capacidad positiva con hasta dos decimales.");
        return _stockCombustible.Add(new StockCombustible
        {
            Nombre = nombre, CapacidadL = capacidad, Clase = ClaseStockCombustible.Deposito,
            Producto = ProductoCombustible.Gasoil
        });
    }

    public void RegistrarTraslado(TrasladoCombustible traslado)
    {
        if (!PuedeAdministrarDepositos || _sesion.UsuarioActual is not { } usuario)
            throw new InvalidOperationException("No tienes permiso para trasladar combustible.");
        if (traslado.Motivo.Trim().Length is 0 or > 500)
            throw new InvalidOperationException("Indica el motivo del traslado, hasta 500 caracteres.");
        traslado.UsuarioId = usuario.Id;
        traslado.UsuarioNombre = usuario.NombreCompleto;
        traslado.FechaUtc = DateTime.UtcNow;
        _stockCombustible.RegistrarTraslado(traslado);
    }

    public bool PuedeAnularAjuste(AjusteCombustible ajuste) =>
        ajuste.FechaAnulacionUtc is null && _sesion.Puede(Permisos.Combustible.Anular);

    internal static string? ErrorAjuste(AjusteCombustible ajuste)
    {
        if (ajuste.Id == Guid.Empty || ajuste.StockId <= 0)
            return "Selecciona un saldo de combustible.";
        if (!Enum.IsDefined(ajuste.Tipo) || !LitrosValidos(ajuste.Litros))
            return "Indica una cantidad positiva de litros con hasta dos decimales.";
        if (ajuste.Motivo.Trim().Length is 0 or > 500)
            return "Indica el motivo del ajuste, hasta 500 caracteres.";

        return null;
    }

    public void RegistrarAjuste(AjusteCombustible ajuste)
    {
        if (!PuedeAdministrarDepositos || _sesion.UsuarioActual is not { } usuario)
            throw new InvalidOperationException("No tienes permiso para registrar ajustes de combustible.");

        ajuste.UsuarioId = usuario.Id;
        ajuste.UsuarioNombre = usuario.NombreCompleto;
        _stockCombustible.RegistrarAjuste(ajuste);
    }

    public void AnularAjuste(AjusteCombustible ajuste, string motivo)
    {
        if (!PuedeAnularAjuste(ajuste) || _sesion.UsuarioActual is not { } usuario)
            throw new InvalidOperationException("El ajuste ya está anulado o no tienes permiso para anularlo.");

        _stockCombustible.AnularAjuste(ajuste.Id, motivo, usuario.Id, usuario.NombreCompleto);
    }

    public bool PuedeEditar(ValeCombustible v) => v.Estado == EstadoVale.Borrador;

    public bool PuedeEliminar(ValeCombustible v) => v.Estado == EstadoVale.Borrador;

    public bool PuedeConfirmar(ValeCombustible v) => v.Estado == EstadoVale.Borrador &&
        _sesion.Puede(Permisos.Combustible.Confirmar) && (!v.EsCompraEnRuta || _sesion.Puede(Permisos.Finanzas.Pagar));

    public bool PuedeAnular(ValeCombustible v) =>
        v.Estado is EstadoVale.Borrador ||
        (v.Estado == EstadoVale.Confirmado && (!v.EsCompraEnRuta || _sesion.Puede(Permisos.Banco.Anular)));

    public static bool EstaCompleto(ValeCombustible v, out string? faltantes)
    {
        var falta = new List<string>();

        if (v.EsCompraEnRuta)
        {
            if (v.StockCombustibleId != 0)
                falta.Add("quitar el origen interno");
            if (string.IsNullOrWhiteSpace(v.EstacionServicio) || v.EstacionServicio.Length > 150)
                falta.Add("la estación de servicio");
            if (string.IsNullOrWhiteSpace(v.ComprobanteCompra) || v.ComprobanteCompra.Length > 150)
                falta.Add("el comprobante de compra");
            if (v.TotalCompraUsd is null)
                falta.Add("un precio por litro válido en USD");
            if (v.Fecha == default || v.Fecha.Date > ReferenciaMonetaria.Hoy)
                falta.Add("una fecha válida de repostaje");
        }
        else if (v.StockCombustibleId <= 0)
            falta.Add("el stock de combustible de origen");

        if (v.ActivoId == 0)
            falta.Add("el activo que recibe el combustible");

        if (!LitrosValidos(v.Litros))
            falta.Add("los litros despachados");

        if (v.Lectura is null)
            falta.Add(v.EsTransporte ? "la lectura del odómetro" : "la lectura del horómetro");

        faltantes = falta.Count == 0 ? null : string.Join(", ", falta);
        return falta.Count == 0;
    }

    // --- Transiciones ---

    /// <summary>
    /// Confirma el despacho: descuenta el stock de combustible, calcula el rendimiento y adelanta
    /// la lectura del activo. A partir de aquí el vale es inmutable.
    /// </summary>
    public ValeCombustible Confirmar(ValeCombustible vale, AsientoBanco? pago = null)
    {
        if (vale.Estado != EstadoVale.Borrador)
            throw new InvalidOperationException("Solo se puede confirmar un vale en borrador.");

        if (!_sesion.Puede(Permisos.Combustible.Confirmar))
            throw new InvalidOperationException("No tienes permiso para confirmar vales de combustible.");

        if (!EstaCompleto(vale, out var faltantes))
            throw new InvalidOperationException($"Faltan datos para confirmar el vale: {faltantes}.");

        if (vale.EsCompraEnRuta)
        {
            if (!_sesion.Puede(Permisos.Finanzas.Pagar) || _sesion.UsuarioActual is not { } usuario)
                throw new InvalidOperationException("No tienes permiso para registrar el pago de un vale de compra en ruta.");
            if (pago is null)
                throw new InvalidOperationException("Selecciona una cuenta y registra el pago real del combustible.");
            return _vales.Confirmar(vale, _banco.PrepararPagoValeEnRuta(vale, pago, usuario.Id));
        }

        if (pago is not null)
            throw new InvalidOperationException("El pago solo corresponde a un vale de compra en ruta.");
        return _vales.Confirmar(vale);
    }

    internal static void PrepararConfirmacion(ValeCombustible vale, ActivoFlota activo, IReadOnlyList<ValeCombustible> historial)
    {
        if (!EstaCompleto(vale, out var faltantes))
            throw new InvalidOperationException($"Faltan datos para confirmar el vale: {faltantes}.");
        if (activo.Tipo == TipoActivo.Remolque)
            throw new InvalidOperationException("Los remolques no reciben vales de combustible.");

        vale.EsTransporte = activo.EsTransporte;
        var lecturaAnterior = LecturaInstrumento.UltimaRegistrada(activo);
        if (LecturaInstrumento.ErrorRegistro(activo, vale.Lectura) is { } error)
            throw new InvalidOperationException(error);

        var referencia = historial.OrderByDescending(v => v.Fecha).Select(v => v.Lectura)
            .FirstOrDefault(lectura => lectura.HasValue) ?? lecturaAnterior;
        var recorrido = vale.Lectura - referencia;
        vale.ConsumoPorUnidad = recorrido is > 0 ? vale.Litros / recorrido.Value : null;
        vale.PromedioHistorico = historial.Where(v => v.ConsumoPorUnidad is > 0).Average(v => v.ConsumoPorUnidad);
        vale.AlertaConsumo = vale.ConsumoPorUnidad is { } consumo
                              && vale.PromedioHistorico is { } promedio and > 0
                              && consumo > promedio * (1 + Ajustes.UmbralAlertaConsumoEfectivo);
    }

    /// <summary>
    /// Anula el vale. Si estaba confirmado repone los litros al stock de combustible, pero NO
    /// revierte la lectura del activo: el instrumento marca lo que marca, y anular un papel no
    /// deshace las horas que la máquina trabajó.
    /// </summary>
    public ValeCombustible Anular(ValeCombustible vale, string motivo)
    {
        if (vale.Estado is not (EstadoVale.Borrador or EstadoVale.Confirmado))
            throw new InvalidOperationException("Solo se puede anular un vale en borrador o confirmado.");

        if (!_sesion.Puede(Permisos.Combustible.Anular))
            throw new InvalidOperationException("No tienes permiso para anular vales de combustible.");
        if (!PuedeAnular(vale))
            throw new InvalidOperationException("Necesitas permiso para anular movimientos de Banco para anular esta compra en ruta.");

        if (motivo.Trim().Length is 0 or > 500)
            throw new InvalidOperationException("Indique el motivo de la anulación, hasta 500 caracteres.");

        return _vales.Anular(vale, motivo.Trim());
    }

    /// <summary>Registra una recarga y suma sus litros al stock de combustible en la misma operación.</summary>
    public RecargaCombustible RegistrarRecarga(RecargaCombustible recarga, CompraDirecta? compra = null)
    {
        if (!_sesion.Puede(Permisos.Combustible.Recargar))
            throw new InvalidOperationException("No tienes permiso para registrar recargas de combustible.");

        if (recarga.StockCombustibleId == 0)
            throw new InvalidOperationException("Seleccione el stock de combustible que se recarga.");

        if (!LitrosValidos(recarga.Litros))
            throw new InvalidOperationException("Indica una cantidad positiva de litros con hasta dos decimales.");
        if (recarga.CostoTotal is < 0)
            throw new InvalidOperationException("El costo de la recarga no puede ser negativo.");

        var stock = _stockCombustible.GetById(recarga.StockCombustibleId)
            ?? throw new InvalidOperationException("El stock de combustible indicado ya no existe.");

        if (stock.Producto != ProductoCombustible.Gasoil || !stock.Activo || stock.Clase == ClaseStockCombustible.General)
            throw new InvalidOperationException("Selecciona un depósito o un saldo activo de gasoil.");
        if (stock.CapacidadL > 0 && stock.ExistenciaL + recarga.Litros > stock.CapacidadL)
            throw new InvalidOperationException(
                $"El stock de {stock.Nombre} tiene {stock.ExistenciaL:N2} L de {stock.CapacidadL:N2} L " +
                $"y no admite {recarga.Litros:N2} L más. Verifique la cantidad recibida.");

        recarga.StockCombustibleNombre = stock.NombreVisible;
        var tasa = ReferenciaMonetaria.DeFecha(recarga.Fecha);
        if (recarga.MonedaImporte is not null and not Moneda.USD)
            throw new InvalidOperationException("El costo de la recarga debe estar en USD.");
        recarga.MonedaImporte = recarga.CostoTotal.HasValue ? Moneda.USD : null;
        recarga.TasaBcvReferencia = tasa?.Valor;
        recarga.FechaBcvReferencia = tasa?.Fecha;
        var factura = compra?.Preparar(recarga.Fecha, recarga.CostoTotal ?? 0m,
            $"Recarga de {stock.Nombre} ({recarga.Litros:N2} L)", recarga.CreadoPorId, tasa);
        return _recargas.RegistrarConFactura(recarga, factura, compra?.FacturaExistenteId);
    }

    // --- Consultas de rendimiento ---

    /// <summary>
    /// Litros por tonelada del centro en los últimos días: cruza lo despachado contra la caña
    /// efectivamente recibida en el central.
    ///
    /// PROVISIONAL: es un indicador global. El desglose por frente o por máquina necesita
    /// una regla de atribución de cada vale a las remesas de ese activo.
    /// </summary>
    public decimal? LitrosPorTonelada(IRemesaDataSource remesas, int dias = 7)
    {
        var desde = DateTime.Today.AddDays(-dias);

        var litros = _vales.GetAll()
            .Where(v => v.Estado == EstadoVale.Confirmado && v.Fecha >= desde)
            .Sum(v => v.Litros);

        var toneladas = remesas.GetAll()
            .Where(r => r.Estado == EstadoRemesa.Recibida && (r.LlegadaCentral ?? r.FechaConfirmacion) >= desde)
            .Sum(r => r.PesoNetoT ?? 0m);

        return toneladas > 0 ? litros / toneladas : null;
    }

}
