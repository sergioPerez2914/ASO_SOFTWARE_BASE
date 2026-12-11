using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Reglas de negocio del documento Remesa: máquina de estados
/// <c>Borrador → En proceso → Recibida</c>, con rama <c>Anulada</c>.
///
/// Regla de oro: las transiciones se validan aquí, no en el evento del botón. Los métodos
/// <c>PuedeX</c> alimentan los <c>CanExecute</c> (cortesía visual) y las transiciones vuelven
/// a validar y lanzan si el estado no lo permite (defensa en profundidad).
///
/// Cada transición devuelve una copia actualizada: los modelos no implementan INotifyPropertyChanged,
/// así que la lista debe reemplazar el elemento para que la grilla se entere.
/// </summary>
public sealed class RemesaService
{
    private readonly IRemesaDataSource _source;
    private readonly IEventoOperacionDataSource _eventos;
    private readonly ISesionActual _sesion;

    public RemesaService(IRemesaDataSource source, IEventoOperacionDataSource eventos, ISesionActual sesion)
    {
        _source = source;
        _eventos = eventos;
        _sesion = sesion;
    }

    public bool PuedeEditar(Remesa remesa) => remesa.Estado == EstadoRemesa.Borrador;

    public bool PuedeEliminar(Remesa remesa) => remesa.Estado == EstadoRemesa.Borrador;

    public bool PuedeConfirmar(Remesa remesa) => remesa.Estado == EstadoRemesa.Borrador;

    public bool PuedeAnular(Remesa remesa)
        => remesa.Estado is EstadoRemesa.Borrador or EstadoRemesa.Confirmada;

    public bool PuedeCargarBoleto(Remesa remesa) => remesa.Estado == EstadoRemesa.Confirmada;

    public bool PuedeCompletarOdometros(Remesa remesa) =>
        remesa.Estado == EstadoRemesa.Recibida && !remesa.Facturada &&
        (remesa.OdometroInicioKm is null || remesa.OdometroLlegadaKm is null);

    public Remesa CrearBorrador(Remesa remesa)
    {
        if (!_sesion.Puede(Permisos.Remesas.Crear))
            throw new InvalidOperationException("No tienes permiso para crear remesas.");

        if (remesa.Id != 0 || remesa.Estado != EstadoRemesa.Borrador)
            throw new InvalidOperationException("Las remesas nuevas se guardan como borrador.");

        ValidarBorrador(remesa);
        return _source.Add(remesa);
    }

    /// <summary>
    /// Guarda una edición del borrador dejando constancia de QUÉ cambió.
    ///
    /// Hasta ahora editar se escapaba por el CRUD genérico y no dejaba rastro ninguno: la remesa
    /// no guarda fecha de modificación ni quién la tocó, así que sin este evento no había forma
    /// de saber que el documento que se confirmó no era el que se registró.
    /// </summary>
    public Remesa Editar(Remesa original, Remesa editada, string autor)
    {
        if (!PuedeEditar(original))
            throw new InvalidOperationException($"No se puede editar una remesa en estado {original.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Editar))
            throw new InvalidOperationException("No tienes permiso para editar remesas.");

        ValidarBorrador(editada);

        var cambios = Comparar(original, editada);
        var evento = cambios.Count == 0 ? null : new EventoOperacion
        {
            RemesaId = editada.Id,
            Tipo = TipoEventoOperacion.Edicion,
            FechaHora = DateTime.Now,
            Descripcion = string.Join(" · ", cambios),
            Autor = autor,
            OrigenId = editada.Id
        };
        _source.GuardarOperacion(original, editada, evento: evento);
        return editada;
    }

    /// <summary>
    /// Borra un borrador y barre sus eventos.
    ///
    /// No se publica un evento de borrado a propósito: Seguimiento se recorre por remesa, así que
    /// una remesa que ya no existe no tiene línea de tiempo donde enseñarlo. Lo que sí hace falta
    /// es la limpieza — las tablas son planas y no hay cascada, así que sin esto quedarían notas
    /// y cambios de turno apuntando a un Id inexistente.
    /// </summary>
    public void Eliminar(Remesa remesa)
    {
        if (!PuedeEliminar(remesa))
            throw new InvalidOperationException($"No se puede eliminar una remesa en estado {remesa.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Eliminar))
            throw new InvalidOperationException("No tienes permiso para eliminar remesas.");

        _source.Delete(remesa.Id);
        _eventos.EliminarDeRemesa(remesa.Id);
    }

    /// <summary>
    /// Campos cuyo cambio merece contarse. Solo los que el editor deja tocar y significan algo
    /// para quien lea la historia después; los Id van con su texto, que es lo legible.
    /// </summary>
    private static List<string> Comparar(Remesa antes, Remesa ahora)
    {
        var campos = new (string Etiqueta, string Antes, string Ahora)[]
        {
            ("Finca", antes.FincaNombre, ahora.FincaNombre),
            ("Lote", antes.LoteNombre, ahora.LoteNombre),
            ("Tablón", antes.TablonNombre, ahora.TablonNombre),
            ("Cosecha", antes.TipoCosechaTexto, ahora.TipoCosechaTexto),
            ("Operador", antes.OperadorNombre, ahora.OperadorNombre),
            ("Tractorista", antes.TractoristaNombre, ahora.TractoristaNombre),
            ("Chofer", antes.ChoferNombre, ahora.ChoferNombre),
            ("Unidad", antes.VehiculoPlaca, ahora.VehiculoPlaca),
            ("Odómetro inicial", Lectura(antes.OdometroInicioKm), Lectura(ahora.OdometroInicioKm)),
            ("Remesero", antes.RemeseroNombre, ahora.RemeseroNombre),
            ("Núcleo de corte", antes.NucleoCorteCodigo, ahora.NucleoCorteCodigo),
            ("Núcleo de alza y empuje", antes.NucleoAlzaEmpujeCodigo, ahora.NucleoAlzaEmpujeCodigo),
            ("Núcleo de transporte", antes.NucleoTransporteCodigo, ahora.NucleoTransporteCodigo),
            ("Inicio de carga", Momento(antes.InicioCarga), Momento(ahora.InicioCarga)),
            ("Fin de carga", Momento(antes.FinCarga), Momento(ahora.FinCarga))
        };

        return [.. campos
            .Where(c => c.Antes != c.Ahora)
            .Select(c => $"{c.Etiqueta}: {Vacio(c.Antes)} → {Vacio(c.Ahora)}")];
    }

    private static string Momento(DateTime valor)
        => valor == default ? string.Empty : valor.ToString("dd/MM/yyyy HH:mm");

    private static string Vacio(string valor) => valor.Length == 0 ? "(sin dato)" : valor;

    private static void ValidarBorrador(Remesa remesa)
    {
        if (remesa.InicioCarga == default)
            throw new InvalidOperationException("Indique la fecha y la hora de inicio de carga.");

        if (remesa.VehiculoId == 0)
            throw new InvalidOperationException("Seleccione la gandola de la remesa.");

        if (remesa.OdometroInicioKm is { } lectura && !OdometroRemesa.EsValido(lectura))
            throw new InvalidOperationException(OdometroRemesa.FormatoEsperado);
    }

    /// <summary>Confirma la remesa: a partir de aquí es inmutable y cuenta para la liquidación.</summary>
    public Remesa Confirmar(Remesa remesa, decimal? odometroInicial = null)
    {
        if (!PuedeConfirmar(remesa))
            throw new InvalidOperationException($"No se puede confirmar una remesa en estado {remesa.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Confirmar))
            throw new InvalidOperationException("No tienes permiso para confirmar remesas.");

        var actualizada = remesa.Clonar();
        actualizada.OdometroInicioKm ??= odometroInicial;
        if (!EstaCompleta(actualizada, out var faltantes))
            throw new InvalidOperationException($"La remesa está incompleta. Faltan: {faltantes}.");

        actualizada.Estado = EstadoRemesa.Confirmada;
        actualizada.FechaConfirmacion = DateTime.Now;
        _source.GuardarOperacion(remesa, actualizada, actualizada.OdometroInicioKm);
        return actualizada;
    }

    /// <summary>Anula la remesa dejando constancia del motivo (toda firma lleva comentario).</summary>
    public Remesa Anular(Remesa remesa, string motivo)
    {
        if (!PuedeAnular(remesa))
            throw new InvalidOperationException($"No se puede anular una remesa en estado {remesa.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Anular))
            throw new InvalidOperationException("No tienes permiso para anular remesas.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new InvalidOperationException("Debe indicar el motivo de la anulación.");

        var actualizada = remesa.Clonar();
        actualizada.Estado = EstadoRemesa.Anulada;
        actualizada.MotivoAnulacion = motivo.Trim();
        actualizada.FechaAnulacion = DateTime.Now;
        _source.GuardarOperacion(remesa, actualizada);
        return actualizada;
    }

    /// <summary>
    /// Cierra la remesa con el boleto que emite el central: llegada, pesaje en la romana y los
    /// datos del papel (calidad y montos que reconoce pagar). Es el paso que hace personal del
    /// CAM en la Pre-Romana, no quien registró la remesa en el campo.
    ///
    /// El boleto es obligatorio: sin él la remesa no se cierra, porque es el único documento que
    /// respalda lo que después se le cobra al central.
    /// </summary>
    public Remesa RegistrarBoleto(Remesa remesa, DateTime llegada, decimal pesoBrutoT, decimal taraT,
                                  BoletoCentral boleto, decimal? odometroInicial, decimal odometroLlegada,
                                  DateTime? finCarga = null)
    {
        if (!PuedeCargarBoleto(remesa))
            throw new InvalidOperationException($"El boleto se carga cuando la remesa está en proceso. Estado actual: {remesa.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Recepcion))
            throw new InvalidOperationException("No tienes permiso para registrar la recepción de remesas.");

        if (ErrorTiemposRecepcion(remesa, llegada, finCarga) is { } error)
            throw new InvalidOperationException(error);

        if (taraT <= 0)
            throw new InvalidOperationException("La tara debe ser mayor que cero.");

        if (pesoBrutoT <= taraT)
            throw new InvalidOperationException("El peso bruto debe ser mayor que la tara.");

        if (string.IsNullOrWhiteSpace(boleto.Numero))
            throw new InvalidOperationException("Indique el número del boleto del central.");

        if (MontosNegativos(boleto))
            throw new InvalidOperationException("Los montos del boleto no pueden ser negativos.");

        var inicio = remesa.OdometroInicioKm ?? odometroInicial;
        ValidarOdometros(inicio, odometroLlegada);

        var copiaBoleto = boleto.Clonar();
        copiaBoleto.Numero = boleto.Numero.Trim();

        var actualizada = remesa.Clonar();
        actualizada.FinCarga = finCarga ?? remesa.FinCarga;
        actualizada.LlegadaCentral = llegada;
        actualizada.PesoBrutoT = pesoBrutoT;
        actualizada.TaraT = taraT;
        actualizada.Boleto = copiaBoleto;
        actualizada.OdometroInicioKm = inicio;
        actualizada.OdometroLlegadaKm = odometroLlegada;
        actualizada.Estado = EstadoRemesa.Recibida;
        _source.GuardarOperacion(remesa, actualizada, odometroLlegada);
        return actualizada;
    }

    public static string? ErrorTiemposRecepcion(Remesa remesa, DateTime llegada, DateTime? finCarga)
    {
        if (llegada == default || llegada < remesa.InicioCarga)
            return "La llegada al central debe ser igual o posterior al inicio de carga.";

        var fin = finCarga ?? remesa.FinCarga;
        if (fin != default && (fin < remesa.InicioCarga || fin > llegada))
            return "El fin de carga debe estar entre el inicio de carga y la llegada al central.";

        return null;
    }

    public Remesa CompletarOdometros(Remesa remesa, decimal inicio, decimal llegada, string motivo)
    {
        if (!_sesion.Puede(Permisos.Remesas.RegularizarOdometro))
            throw new InvalidOperationException("No tienes permiso para completar odómetros históricos.");

        if (!PuedeCompletarOdometros(remesa))
            throw new InvalidOperationException("Solo puede completar odómetros de una remesa recibida y pendiente de facturar.");

        motivo = motivo.Trim();
        if (motivo.Length is 0 or > OdometroRemesa.MaximoMotivo)
            throw new InvalidOperationException(
                $"Indique el motivo y la fuente de las lecturas, con hasta {OdometroRemesa.MaximoMotivo} caracteres.");

        var actualizada = remesa.Clonar();
        actualizada.OdometroInicioKm ??= inicio;
        actualizada.OdometroLlegadaKm ??= llegada;
        ValidarOdometros(actualizada.OdometroInicioKm, actualizada.OdometroLlegadaKm.Value);

        var evento = new EventoOperacion
        {
            RemesaId = remesa.Id,
            Tipo = TipoEventoOperacion.Edicion,
            FechaHora = DateTime.Now,
            Descripcion = $"Odómetros completados · Inicio {Lectura(actualizada.OdometroInicioKm)} · " +
                          $"Llegada {Lectura(actualizada.OdometroLlegadaKm)} · {motivo}",
            Autor = _sesion.UsuarioActual?.NombreCompleto ?? string.Empty,
            OrigenId = remesa.Id
        };
        _source.GuardarOperacion(remesa, actualizada, actualizada.OdometroLlegadaKm, evento);
        return actualizada;
    }

    private static void ValidarOdometros(decimal? inicio, decimal llegada)
    {
        if (inicio is not { } lectura)
            throw new InvalidOperationException("Indique el odómetro inicial de la remesa.");

        if (OdometroRemesa.ErrorRecorrido(lectura, llegada) is { } error)
            throw new InvalidOperationException(error);
    }

    private static string Lectura(decimal? valor) => valor is { } lectura ? $"{lectura:N2} km" : "—";

    /// <summary>
    /// El boleto se transcribe de un papel, así que un signo menos solo puede ser un desliz al
    /// teclear: los descuentos ya restan por su sitio en el documento, no por su signo.
    /// </summary>
    private static bool MontosNegativos(BoletoCentral boleto) =>
        boleto.MontoCanaEntregada < 0 || boleto.ValorLiquido < 0
        || boleto.DescuentoCorte < 0 || boleto.DescuentoAlzaEmpuje < 0 || boleto.DescuentoTransporte < 0
        || boleto.DescuentoAdministracion < 0 || boleto.DescuentoRural < 0 || boleto.DescuentoInvestigacion < 0;

    /// <summary>
    /// Campos que la normativa exige tener llenos ("Todos los datos de la Remesa de caña deben ser
    /// llenados") al confirmar. Los datos del boleto se registran en la recepción.
    /// </summary>
    public static bool EstaCompleta(Remesa remesa, out string? faltantes, bool exigirOdometro = true)
    {
        var pendientes = new List<string>();

        if (remesa.FincaId == 0) pendientes.Add("finca");
        if (string.IsNullOrWhiteSpace(remesa.LoteNombre)) pendientes.Add("lote");
        if (string.IsNullOrWhiteSpace(remesa.TablonNombre)) pendientes.Add("tablón");
        if (remesa.OperadorId == 0) pendientes.Add("operador");
        if (remesa.TractoristaId == 0) pendientes.Add("tractorista");
        if (remesa.ChoferId == 0) pendientes.Add("chofer");
        if (remesa.VehiculoId == 0) pendientes.Add("placa");
        if (exigirOdometro && (remesa.OdometroInicioKm is not { } odometro || !OdometroRemesa.EsValido(odometro)))
            pendientes.Add("odómetro inicial válido");
        if (remesa.RemeseroId == 0) pendientes.Add("remesero");
        if (string.IsNullOrWhiteSpace(remesa.NucleoCorteCodigo)) pendientes.Add("núcleo de corte");
        if (string.IsNullOrWhiteSpace(remesa.NucleoAlzaEmpujeCodigo)) pendientes.Add("núcleo de alza y empuje");
        if (string.IsNullOrWhiteSpace(remesa.NucleoTransporteCodigo)) pendientes.Add("núcleo de transporte");
        if (remesa.InicioCarga == default) pendientes.Add("inicio de carga");

        faltantes = pendientes.Count == 0 ? null : string.Join(", ", pendientes);
        return pendientes.Count == 0;
    }
}
