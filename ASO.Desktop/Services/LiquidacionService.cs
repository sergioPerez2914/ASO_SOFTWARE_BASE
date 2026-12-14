using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>Genera liquidaciones de sueldo fijo, por tonelada trabajada y por servicios de núcleos.</summary>
public sealed class LiquidacionService
{
    private readonly ILiquidacionDataSource _liquidaciones;
    private readonly IRemesaDataSource _remesas;
    private readonly TarifaService _tarifas;
    private readonly IMantenimientoRegistroDataSource _mantenimientos;
    private readonly BancoService _banco;
    private readonly ISesionActual _sesion;

    /// <summary>
    /// El <see cref="BancoService"/> es obligatorio: la nómina es la salida de caja más grande
    /// del centro y no puede pagarse sin dejar rastro en el libro (ver <see cref="Pagar"/>).
    /// </summary>
    public LiquidacionService(ILiquidacionDataSource liquidaciones,
                              IRemesaDataSource remesas,
                              TarifaService tarifas,
                              IMantenimientoRegistroDataSource mantenimientos,
                              BancoService banco,
                              ISesionActual sesion)
    {
        _liquidaciones = liquidaciones;
        _remesas = remesas;
        _tarifas = tarifas;
        _mantenimientos = mantenimientos;
        _banco = banco;
        _sesion = sesion;
    }

    // --- Reglas de transición (alimentan el CanExecute) ---

    public bool PuedeEditarLineas(Liquidacion l) => l.Estado == EstadoLiquidacion.Borrador;

    public bool PuedeEliminar(Liquidacion l) => l.Estado == EstadoLiquidacion.Borrador;

    public bool PuedeCerrar(Liquidacion l) => l.Estado == EstadoLiquidacion.Borrador;

    public bool PuedePagar(Liquidacion l) => l.Estado == EstadoLiquidacion.Cerrada;

    public bool PuedeAnular(Liquidacion l) =>
        l.Estado is EstadoLiquidacion.Borrador or EstadoLiquidacion.Cerrada;

    // --- Generación ---

    /// <summary>
    /// Arma el borrador de un núcleo: una línea por cada servicio que prestó en el período
    /// (corte, alza y empuje, transporte), con las toneladas netas de sus remesas por la tarifa
    /// de pago vigente al cierre del período.
    /// </summary>
    public Liquidacion GenerarParaNucleo(string nucleoCodigo, string nucleoNombre,
                                         DateTime desde, DateTime hasta, int creadoPorId)
    {
        if (!_sesion.Puede(Permisos.Nomina.Generar))
            throw new InvalidOperationException("No tienes permiso para generar liquidaciones.");

        ValidarPeriodo(desde, hasta);

        var yaLiquidadas = RemesasYaLiquidadas(SujetoLiquidacion.Nucleo, nucleoCodigo);

        var candidatas = _remesas.GetAll()
            .Where(r => r.Estado == EstadoRemesa.Recibida && r.PesoNetoT is > 0)
            .Where(r => EnPeriodo(r, desde, hasta))
            .Where(r => !yaLiquidadas.Contains(r.Id))
            .ToList();

        var liquidacion = new Liquidacion
        {
            MonedaImporte = Moneda.USD,
            SujetoTipo = SujetoLiquidacion.Nucleo,
            SujetoCodigo = nucleoCodigo,
            SujetoNombre = nucleoNombre,
            PeriodoDesde = desde,
            PeriodoHasta = hasta,
            Estado = EstadoLiquidacion.Borrador,
            CreadoPorId = creadoPorId,
            FechaCreacion = DateTime.Now
        };

        var incluidas = new HashSet<int>();

        foreach (var (servicio, remesasDelServicio) in AgruparPorServicio(candidatas, nucleoCodigo))
        {
            var toneladas = remesasDelServicio.Sum(r => r.PesoNetoT ?? 0m);
            if (toneladas <= 0)
                continue;

            var tarifa = _tarifas.ExigirVigente(servicio, AmbitoTarifa.PagoDestajo, hasta, UnidadTarifa.Tonelada);

            liquidacion.Lineas.Add(new LiquidacionLinea
            {
                Concepto = tarifa.Concepto,
                Origen = OrigenLinea.Destajo,
                Cantidad = toneladas,
                UnidadTexto = "t",
                TarifaMonto = tarifa.MontoPorUnidad,
                Monto = Math.Round(toneladas * tarifa.MontoPorUnidad, 2)
            });

            foreach (var remesa in remesasDelServicio)
                incluidas.Add(remesa.Id);
        }

        if (liquidacion.Lineas.Count == 0)
            throw new InvalidOperationException(
                $"No hay toneladas pendientes de liquidar para {nucleoCodigo} entre el " +
                $"{desde:dd/MM/yyyy} y el {hasta:dd/MM/yyyy}. " +
                "Las remesas sin pesaje registrado todavía no aportan toneladas.");

        liquidacion.RemesaIdsIncluidas = [.. incluidas];
        return _liquidaciones.Add(liquidacion);
    }

    public static (DateTime Desde, DateTime Hasta) PeriodoRegular(DateTime fecha, FrecuenciaNomina frecuencia)
    {
        var inicioMes = new DateTime(fecha.Year, fecha.Month, 1);
        var finMes = inicioMes.AddMonths(1).AddDays(-1);
        if (frecuencia == FrecuenciaNomina.Mensual)
            return (inicioMes, finMes);

        return fecha.Day <= 15 ? (inicioMes, inicioMes.AddDays(14)) : (inicioMes.AddDays(15), finMes);
    }

    public Liquidacion GenerarParaEmpleado(Empleado empleado, DateTime desde, DateTime hasta, int creadoPorId)
    {
        if (!_sesion.Puede(Permisos.Nomina.Generar))
            throw new InvalidOperationException("No tienes permiso para generar liquidaciones.");
        if (!empleado.Activo)
            throw new InvalidOperationException("Seleccione un empleado activo.");

        desde = desde.Date;
        hasta = hasta.Date;
        ValidarPeriodo(desde, hasta);

        var liquidacion = new Liquidacion
        {
            MonedaImporte = Moneda.USD,
            SujetoTipo = SujetoLiquidacion.Empleado,
            SujetoCodigo = empleado.Id.ToString(),
            SujetoNombre = empleado.Nombre,
            TipoNominaEmpleado = empleado.TipoNomina,
            FrecuenciaEmpleado = empleado.TipoNomina == TipoNomina.Regular ? empleado.Frecuencia : null,
            PeriodoDesde = desde,
            PeriodoHasta = hasta,
            Estado = EstadoLiquidacion.Borrador,
            CreadoPorId = creadoPorId,
            FechaCreacion = DateTime.Now
        };
        var vigentes = _liquidaciones.GetAll().Where(l => l.SujetoTipo == SujetoLiquidacion.Empleado &&
            l.SujetoCodigo == liquidacion.SujetoCodigo && l.Estado != EstadoLiquidacion.Anulada).ToList();

        if (empleado.TipoNomina == TipoNomina.Regular)
        {
            if (PeriodoRegular(desde, empleado.Frecuencia) != (desde, hasta))
                throw new InvalidOperationException("Selecciona un período completo según la frecuencia del empleado.");
            if (empleado.SueldoMensualUsd is not > 0)
                throw new InvalidOperationException("Configura el sueldo mensual en la ficha del empleado.");
            var sueldoMensual = empleado.SueldoMensualUsd.Value;
            var primeraQuincena = Dinero.Redondear(sueldoMensual / 2m);
            var basePagar = empleado.Frecuencia == FrecuenciaNomina.Mensual ? sueldoMensual
                : desde.Day == 1 ? primeraQuincena : sueldoMensual - primeraQuincena;
            liquidacion.Lineas.Add(new LiquidacionLinea
            {
                Concepto = empleado.Frecuencia == FrecuenciaNomina.Mensual ? "Sueldo mensual" : "Sueldo quincenal",
                Origen = OrigenLinea.Sueldo,
                Cantidad = 1m,
                TarifaMonto = sueldoMensual,
                Monto = basePagar
            });
        }
        else
        {
            var reservadas = vigentes.SelectMany(l => l.RemesaIdsIncluidas).ToHashSet();
            AgregarToneladas(liquidacion, empleado, reservadas);
        }

        var extrasReservados = vigentes.SelectMany(l => l.Lineas).Where(l => l.MantenimientoId.HasValue)
            .Select(l => l.MantenimientoId!.Value).ToHashSet();
        foreach (var trabajo in _mantenimientos.ObtenerExtras(empleado.Id, hasta))
        {
            if (extrasReservados.Contains(trabajo.Id))
                continue;
            liquidacion.Lineas.Add(new LiquidacionLinea
            {
                Concepto = $"Extra de mano de obra · Mantenimiento Nº {trabajo.Id}",
                Origen = OrigenLinea.ExtraMantenimiento,
                MantenimientoId = trabajo.Id,
                Monto = trabajo.CostoManoObra!.Value
            });
        }

        if (liquidacion.Neto <= 0)
            throw new InvalidOperationException("El período no tiene un importe positivo pendiente de liquidar.");

        return _liquidaciones.AgregarParaEmpleado(liquidacion, empleado);
    }

    private void AgregarToneladas(Liquidacion liquidacion, Empleado empleado, HashSet<int> reservadas)
    {
        var remesas = _remesas.GetAll().Where(r => r.Estado == EstadoRemesa.Recibida && r.PesoNetoT is > 0 &&
            r.LlegadaCentral is { } llegada && llegada.Date >= liquidacion.PeriodoDesde &&
            llegada.Date <= liquidacion.PeriodoHasta && r.TrabajoEmpleado(empleado.Id) && !reservadas.Contains(r.Id))
            .OrderBy(r => r.LlegadaCentral).ThenBy(r => r.Id).ToList();

        if (remesas.Count == 0)
            return;
        if (empleado.TarifaToneladaUsd is not > 0)
            throw new InvalidOperationException("Configura la tarifa por tonelada en la ficha del empleado.");

        var tarifa = empleado.TarifaToneladaUsd.Value;
        var toneladas = 0m;
        var importeAcumulado = 0m;
        foreach (var remesa in remesas)
        {
            toneladas += remesa.PesoNetoT!.Value;
            var total = Dinero.Redondear(toneladas * tarifa);
            liquidacion.Lineas.Add(new LiquidacionLinea
            {
                Concepto = $"Remesa Nº {remesa.Id}",
                Origen = OrigenLinea.Toneladas,
                RemesaId = remesa.Id,
                Cantidad = remesa.PesoNetoT.Value,
                UnidadTexto = "t",
                TarifaMonto = tarifa,
                Kilometros = remesa.EmpleadoChoferId == empleado.Id
                    ? remesa.KilometrosRecorridos ?? remesa.DistanciaBoletoKm : null,
                Monto = total - importeAcumulado
            });
            importeAcumulado = total;
            liquidacion.RemesaIdsIncluidas.Add(remesa.Id);
        }
    }

    // --- Ajustes y transiciones ---

    /// <summary>Agrega un bono o una deducción del catálogo de conceptos.</summary>
    public Liquidacion AgregarLineaConcepto(Liquidacion liquidacion, ConceptoNomina concepto, decimal monto)
    {
        if (!PuedeEditarLineas(liquidacion))
            throw new InvalidOperationException("Solo se pueden agregar conceptos a una liquidación en borrador.");

        if (liquidacion.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("Genera una liquidación en USD para agregar conceptos a sus líneas.");

        if (!_sesion.Puede(Permisos.Nomina.EditarLineas))
            throw new InvalidOperationException("No tienes permiso para editar líneas de liquidación.");

        if (monto <= 0)
            throw new InvalidOperationException("El monto del concepto debe ser mayor que cero.");

        var copia = liquidacion.Clonar();
        copia.Lineas.Add(new LiquidacionLinea
        {
            Concepto = concepto.Nombre,
            Origen = OrigenLinea.Concepto,
            UnidadTexto = "—",
            Monto = monto,
            EsDeduccion = concepto.Tipo == TipoConcepto.Deduccion
        });

        _liquidaciones.Update(copia);
        return copia;
    }

    /// <summary>
    /// Quita una línea agregada a mano. Las líneas calculadas no se borran: si están mal, lo que
    /// está mal es el dato de origen (la remesa o la jornada), y ahí hay que corregirlo.
    /// </summary>
    public Liquidacion QuitarLinea(Liquidacion liquidacion, LiquidacionLinea linea)
    {
        if (!PuedeEditarLineas(liquidacion))
            throw new InvalidOperationException("Solo se pueden quitar líneas de una liquidación en borrador.");

        if (!_sesion.Puede(Permisos.Nomina.EditarLineas))
            throw new InvalidOperationException("No tienes permiso para editar líneas de liquidación.");

        if (linea.Origen != OrigenLinea.Concepto)
            throw new InvalidOperationException(
                "Las líneas calculadas se corrigen en la ficha o en el documento de origen.");

        var copia = liquidacion.Clonar();
        var indice = liquidacion.Lineas.IndexOf(linea);
        if (indice >= 0)
            copia.Lineas.RemoveAt(indice);

        _liquidaciones.Update(copia);
        return copia;
    }

    /// <summary>Cierra la liquidación: a partir de aquí es inmutable y está lista para pago.</summary>
    public Liquidacion Cerrar(Liquidacion liquidacion)
    {
        if (!PuedeCerrar(liquidacion))
            throw new InvalidOperationException("Solo se puede cerrar una liquidación en borrador.");

        if (!_sesion.Puede(Permisos.Nomina.Cerrar))
            throw new InvalidOperationException("No tienes permiso para cerrar liquidaciones.");

        if (liquidacion.Lineas.Count == 0)
            throw new InvalidOperationException("La liquidación no tiene líneas que pagar.");

        if (liquidacion.Neto < 0)
            throw new InvalidOperationException(
                $"El neto sería negativo ({liquidacion.Neto:N2}): las deducciones superan lo devengado. " +
                "Revise los anticipos antes de cerrar.");

        var copia = liquidacion.Clonar();
        copia.Estado = EstadoLiquidacion.Cerrada;
        copia.FechaCierre = DateTime.Now;
        var tasa = ReferenciaMonetaria.DeFecha(ReferenciaMonetaria.Hoy);
        copia.TasaBcvReferencia = tasa?.Valor;
        copia.FechaBcvReferencia = tasa?.Fecha;
        _liquidaciones.Update(copia);
        return copia;
    }

    /// <summary>
    /// Paga la liquidación y anota la salida en el libro de banco, en una sola operación. El
    /// monto que sale de caja es el NETO: lo devengado menos las deducciones, que es lo que de
    /// verdad se entrega.
    ///
    /// El asiento va primero porque es el que puede rechazar; ver
    /// <see cref="FacturaClienteService.RegistrarCobro"/>.
    /// </summary>
    public Liquidacion Pagar(Liquidacion liquidacion, AsientoBanco asiento, int usuarioId)
    {
        if (!PuedePagar(liquidacion))
            throw new InvalidOperationException("Solo se puede pagar una liquidación cerrada.");

        if (!_sesion.Puede(Permisos.Nomina.Pagar))
            throw new InvalidOperationException("No tienes permiso para pagar liquidaciones.");

        _banco.RegistrarPagoLiquidacion(liquidacion, asiento, usuarioId);

        return _liquidaciones.GetById(liquidacion.Id)!;
    }

    /// <summary>
    /// Anula la liquidación. Sus remesas vuelven a quedar liquidables, porque el descarte mira
    /// solo las liquidaciones no anuladas. Una liquidación pagada no se anula: eso sería revertir
    /// un pago ya hecho.
    /// </summary>
    public Liquidacion Anular(Liquidacion liquidacion, string motivo)
    {
        if (!PuedeAnular(liquidacion))
            throw new InvalidOperationException(
                liquidacion.Estado == EstadoLiquidacion.Pagada
                    ? "Una liquidación pagada no se anula: registre el ajuste en el período siguiente."
                    : "Solo se puede anular una liquidación en borrador o cerrada.");

        if (!_sesion.Puede(Permisos.Nomina.Anular))
            throw new InvalidOperationException("No tienes permiso para anular liquidaciones.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Indique el motivo de la anulación.");

        var copia = liquidacion.Clonar();
        copia.Estado = EstadoLiquidacion.Anulada;
        copia.MotivoAnulacion = motivo.Trim();
        copia.FechaAnulacion = DateTime.Now;
        _liquidaciones.Update(copia);
        return copia;
    }

    // --- Auxiliares ---

    /// <summary>
    /// Remesas del período agrupadas por el servicio que el núcleo prestó en cada una. Una misma
    /// remesa puede aportar a los tres servicios si el núcleo cortó, alzó y transportó.
    /// </summary>
    private static IEnumerable<(ServicioZafra Servicio, List<Remesa> Remesas)> AgruparPorServicio(
        List<Remesa> remesas, string nucleoCodigo)
    {
        yield return (ServicioZafra.Corte,
            remesas.Where(r => Coincide(r.NucleoCorteCodigo, nucleoCodigo)).ToList());

        yield return (ServicioZafra.AlzaEmpuje,
            remesas.Where(r => Coincide(r.NucleoAlzaEmpujeCodigo, nucleoCodigo)).ToList());

        yield return (ServicioZafra.Transporte,
            remesas.Where(r => Coincide(r.NucleoTransporteCodigo, nucleoCodigo)).ToList());
    }

    private static bool Coincide(string codigoRemesa, string nucleoCodigo) =>
        string.Equals(codigoRemesa?.Trim(), nucleoCodigo?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>La remesa cae en el período por su confirmación; si no la tiene, por su creación.</summary>
    private static bool EnPeriodo(Remesa remesa, DateTime desde, DateTime hasta)
    {
        var fecha = (remesa.FechaConfirmacion ?? remesa.FechaCreacion).Date;
        return fecha >= desde.Date && fecha <= hasta.Date;
    }

    private HashSet<int> RemesasYaLiquidadas(SujetoLiquidacion tipo, string sujetoCodigo) =>
        [.. _liquidaciones.GetAll()
            .Where(l => l.Estado != EstadoLiquidacion.Anulada
                        && l.SujetoTipo == tipo
                        && string.Equals(l.SujetoCodigo, sujetoCodigo, StringComparison.OrdinalIgnoreCase))
            .SelectMany(l => l.RemesaIdsIncluidas)];

    private static void ValidarPeriodo(DateTime desde, DateTime hasta)
    {
        if (hasta.Date < desde.Date)
            throw new InvalidOperationException("La fecha de fin del período no puede ser anterior a la de inicio.");
    }
}
