using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>Registro de trabajos de flota y recomendaciones de revisión por intervalos.</summary>
public sealed class MantenimientoService
{
    /// <summary>"Próximo" = 90 % del intervalo consumido.</summary>
    private const decimal UmbralProximo = 0.90m;

    private readonly IMantenimientoRegistroDataSource _registros;
    private readonly IActivoFlotaDataSource _activos;
    private readonly IReglaMantenimientoDataSource _reglas;
    private readonly IEmpleadoDataSource _empleados;
    private readonly BancoService _banco;
    private readonly IRemesaDataSource _remesas;
    private readonly ISesionActual _sesion;

    public MantenimientoService(IMantenimientoRegistroDataSource registros,
                                IActivoFlotaDataSource activos,
                                IReglaMantenimientoDataSource reglas,
                                IEmpleadoDataSource empleados,
                                BancoService banco,
                                IRemesaDataSource remesas,
                                ISesionActual sesion)
    {
        _registros = registros;
        _activos = activos;
        _reglas = reglas;
        _empleados = empleados;
        _banco = banco;
        _remesas = remesas;
        _sesion = sesion;
    }

    public MantenimientoRegistro Registrar(MantenimientoRegistro registro, CompraDirecta? compra,
        IReadOnlyList<SalidaInventario> salidas, AsientoBanco? asiento)
    {
        if (!_sesion.Puede(Permisos.Mantenimiento.Registrar))
            throw new InvalidOperationException("No tienes permiso para registrar mantenimientos.");

        var activo = _activos.GetById(registro.ActivoId)
            ?? throw new InvalidOperationException("El activo indicado no existe.");

        if (activo.EsDeTerceros)
            throw new InvalidOperationException("Los mantenimientos se registran para activos propios.");

        if (string.IsNullOrWhiteSpace(registro.Descripcion) || registro.Descripcion.Trim().Length > 500)
            throw new InvalidOperationException("Describe el trabajo realizado en hasta 500 caracteres.");
        registro.Descripcion = registro.Descripcion.Trim();

        if (registro.Fecha > DateTime.Now)
            throw new InvalidOperationException("La fecha del mantenimiento no puede ser futura.");

        if (registro.CostoManoObra is { } costo &&
            (costo < 0 || costo >= 10_000_000_000_000_000m || costo != Dinero.Redondear(costo)))
            throw new InvalidOperationException("Indica un costo no negativo en USD con hasta dos decimales.");

        if (registro.EsExterno)
        {
            if (registro.EmpleadoId.HasValue || salidas.Count != 0 || registro.CostoManoObra is not > 0 ||
                (compra is null) == (asiento is null) || registro.PagoDirecto != (asiento is not null))
                throw new InvalidOperationException("Indica el costo del servicio externo y elige una sola forma de pago.");
            if (compra is not null && !_sesion.Puede(compra.FacturaExistenteId.HasValue
                    ? Permisos.FacturasProveedor.Editar : Permisos.FacturasProveedor.Crear))
                throw new InvalidOperationException("No tienes permiso para registrar esa cuenta por pagar.");
            if (compra is { FacturaExistenteId: null } && compra.Importe != registro.CostoManoObra)
                throw new InvalidOperationException("El importe de la cuenta debe ser igual al costo del servicio.");
        }
        else
        {
            if (compra is not null || asiento is not null || registro.PagoDirecto ||
                registro.EmpleadoId is not { } empleadoId || _empleados.GetById(empleadoId) is not { Activo: true } empleado)
                throw new InvalidOperationException("Selecciona a un empleado activo para el mantenimiento interno.");
            registro.RealizadoPor = empleado.Nombre;
            if (salidas.Count > 0 && (!_sesion.Puede(Permisos.Inventario.RegistrarSalida) ||
                !_sesion.Puede(Permisos.Inventario.ConfirmarSalida)))
                throw new InvalidOperationException("No tienes permiso para registrar y confirmar salidas de almacén.");
        }
        registro.CostoRepuestos = null;
        registro.RepuestosUsados = string.Empty;

        if (LecturaInstrumento.ErrorRegistro(activo, registro.LecturaUso) is { } errorLectura)
            throw new InvalidOperationException(errorLectura);

        if (registro.RemesaId is { } remesaId)
        {
            var remesa = _remesas.GetById(remesaId)
                ?? throw new InvalidOperationException("La remesa vinculada no existe.");

            if ((ActivoFlota.EsVehiculoMotorizado(activo.Tipo) && remesa.VehiculoId != activo.Id) ||
                (activo.Tipo == TipoActivo.Remolque && !remesa.TieneRemolque(activo.Id)))
                throw new InvalidOperationException(
                    $"La remesa Nº {remesaId} no corresponde a la unidad {activo.Etiqueta}.");
        }

        // 1. Persistir la constancia con sus snapshots.
        registro.ActivoCodigo = activo.Codigo;
        registro.ActivoEtiqueta = activo.Etiqueta;
        registro.FechaRegistro = DateTime.Now;
        var tasa = ReferenciaMonetaria.DeFecha(registro.Fecha);
        if (registro.MonedaImporte is not null and not Moneda.USD)
            throw new InvalidOperationException("Los costos de mantenimiento deben estar en USD.");
        registro.MonedaImporte = Moneda.USD;
        registro.TasaBcvReferencia = tasa?.Valor;
        registro.FechaBcvReferencia = tasa?.Fecha;
        var usuarioId = _sesion.UsuarioActual?.Id ?? 0;
        var factura = compra?.Preparar(registro.Fecha, registro.CostoTotal,
            $"Mantenimiento {activo.Etiqueta}: {registro.Descripcion}", usuarioId, tasa);
        var pago = asiento is not null ? _banco.PrepararPagoMantenimiento(registro, asiento, usuarioId) : null;

        var movimientos = salidas.Select(salida =>
        {
            if (string.IsNullOrWhiteSpace(salida.ArticuloCodigo) || salida.Cantidad <= 0 ||
                salida.Cantidad != Dinero.Redondear(salida.Cantidad) || salida.Cantidad >= 10_000_000_000_000_000m)
                throw new InvalidOperationException("Indica un artículo y una cantidad válida con hasta dos decimales.");
            return new SalidaInventario
            {
                ArticuloCodigo = salida.ArticuloCodigo,
                Cantidad = salida.Cantidad,
                ActivoId = activo.Id,
                ActivoEtiqueta = activo.Etiqueta,
                Fecha = registro.Fecha,
                Motivo = registro.Descripcion[..Math.Min(registro.Descripcion.Length, 500)],
                CreadoPorId = usuarioId,
                FechaCreacion = DateTime.Now
            };
        }).ToArray();

        var evento = registro.RemesaId is { } idRemesa ? new EventoOperacion
        {
            RemesaId = idRemesa,
            Tipo = TipoEventoOperacion.Mantenimiento,
            FechaHora = registro.Fecha,
            Descripcion = $"{registro.TipoTexto} de {registro.ActivoEtiqueta}: {registro.Descripcion}",
            Autor = registro.RealizadoPor
        } : null;

        return _registros.RegistrarTrabajo(registro, factura, compra?.FacturaExistenteId,
            movimientos, pago, evento, activo.EsTransporte);
    }

    public IReadOnlyList<MantenimientoRegistro> ObtenerPorActivo(int activoId)
        => [.. _registros.GetByActivo(activoId).OrderByDescending(r => r.Fecha)];

    public MantenimientoRegistro? UltimoDe(int activoId)
        => _registros.GetByActivo(activoId).MaxBy(r => r.Fecha);

    /// <summary>Recomendaciones de toda la flota, las más urgentes primero.</summary>
    public IReadOnlyList<RecomendacionMantenimiento> CalcularRecomendaciones()
        => [.. _activos.GetAll()
                .SelectMany(CalcularParaActivo)
                .OrderBy(r => r.Estado)
                .ThenByDescending(r => r.Avance)];

    public IReadOnlyList<RecomendacionMantenimiento> CalcularParaActivo(ActivoFlota activo)
        => activo.EsDeTerceros ? [] : [.. _reglas.GetByTipo(activo.Tipo)
                .Select(regla => Evaluar(activo, regla))
                .OrderBy(r => r.Estado)
                .ThenByDescending(r => r.Avance)];

    private RecomendacionMantenimiento Evaluar(ActivoFlota activo, ReglaMantenimiento regla)
    {
        var historial = _registros.GetByActivo(activo.Id).ToList();

        if (historial.Count == 0)
        {
            return new RecomendacionMantenimiento
            {
                Activo = activo, Regla = regla,
                Estado = EstadoRecomendacion.Vencido,
                Detalle = "Sin mantenimientos registrados.",
                Avance = 1m
            };
        }

        // Base de días: el último registro. Base de horas: la última lectura capturada.
        var fechaBase = historial.Max(r => r.Fecha);
        var lecturaBase = historial.Where(r => r.LecturaUso is not null)
                                   .MaxBy(r => r.Fecha)?.LecturaUso;

        decimal? avanceHoras = null;
        string? detalleHoras = null;
        if (regla.IntervaloHoras is { } intervaloHoras && !activo.EsTransporte
            && activo.HorometroHoras is { } horasActuales && lecturaBase is { } lecturaHoras)
        {
            var transcurridas = horasActuales - lecturaHoras;
            avanceHoras = transcurridas / intervaloHoras;
            detalleHoras = $"Hace {transcurridas:N0} h del último registro (intervalo {intervaloHoras:N0} h).";
        }

        decimal? avanceDias = null;
        string? detalleDias = null;
        if (regla.IntervaloDias is { } intervaloDias)
        {
            var dias = (DateTime.Today - fechaBase.Date).Days;
            avanceDias = (decimal)dias / intervaloDias;
            detalleDias = $"Hace {dias} días del último registro (intervalo {intervaloDias} días).";
        }

        // Rige el intervalo que se consuma primero.
        var (avance, detalle) = (avanceHoras ?? -1m) >= (avanceDias ?? -1m)
            ? (avanceHoras, detalleHoras)
            : (avanceDias, detalleDias);

        if (avance is null)
        {
            // La regla no aplica con los datos disponibles (p. ej. horas sin lectura registrada).
            return new RecomendacionMantenimiento
            {
                Activo = activo, Regla = regla,
                Estado = EstadoRecomendacion.Vencido,
                Detalle = "Sin lecturas de uso para evaluar el intervalo.",
                Avance = 1m
            };
        }

        var estado = avance >= 1m ? EstadoRecomendacion.Vencido
                   : avance >= UmbralProximo ? EstadoRecomendacion.Proximo
                   : EstadoRecomendacion.AlDia;

        return new RecomendacionMantenimiento
        {
            Activo = activo, Regla = regla,
            Estado = estado, Detalle = detalle!, Avance = avance.Value
        };
    }
}
