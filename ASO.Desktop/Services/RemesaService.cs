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
    private readonly IActivoFlotaDataSource _activos;
    private readonly ISesionActual _sesion;
    private readonly IEmpleadoDataSource _empleados;
    private readonly NucleoColaboradorService _colaboradores;

    public RemesaService(IRemesaDataSource source, IEventoOperacionDataSource eventos,
        IActivoFlotaDataSource activos, ISesionActual sesion, NucleoColaboradorService colaboradores,
        IEmpleadoDataSource empleados)
    {
        _source = source;
        _eventos = eventos;
        _activos = activos;
        _sesion = sesion;
        _empleados = empleados;
        _colaboradores = colaboradores;
    }

    public bool PuedeEditar(Remesa remesa) => remesa.Estado == EstadoRemesa.Borrador;

    public bool PuedeEliminar(Remesa remesa) => remesa.Estado == EstadoRemesa.Borrador;

    public bool PuedeConfirmar(Remesa remesa) => remesa.Estado == EstadoRemesa.Borrador;

    public bool PuedeAnular(Remesa remesa)
        => remesa.Estado is EstadoRemesa.Borrador or EstadoRemesa.Confirmada;

    public bool PuedeCargarBoleto(Remesa remesa) => remesa.Estado == EstadoRemesa.Confirmada;

    public Remesa CrearBorrador(Remesa remesa)
    {
        if (!_sesion.Puede(Permisos.Remesas.Crear))
            throw new InvalidOperationException("No tienes permiso para crear remesas.");

        if (remesa.Id != 0 || remesa.Estado != EstadoRemesa.Borrador)
            throw new InvalidOperationException("Las remesas nuevas se guardan como borrador.");

        ValidarBorrador(remesa);
        _colaboradores.ValidarAsignaciones(remesa, null);
        remesa.ServiciosConfirmadosParaCobro = null;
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

        if (editada.Id != original.Id || editada.Estado != EstadoRemesa.Borrador)
            throw new InvalidOperationException("La edición debe corresponder al mismo borrador.");

        ValidarBorrador(editada);
        _colaboradores.ValidarAsignaciones(editada, original);
        editada.ServiciosConfirmadosParaCobro = null;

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
            ("Operador asignado al tractor", antes.TractoristaNombre, ahora.TractoristaNombre),
            ("Operador asignado a la alzadora", antes.OperadorAlzadoraNombre, ahora.OperadorAlzadoraNombre),
            ("Supervisor", antes.SupervisorNombre, ahora.SupervisorNombre),
            ("Cosechadora", IdentificarActivo(antes.CosechadoraId, antes.CosechadoraCodigo),
                IdentificarActivo(ahora.CosechadoraId, ahora.CosechadoraCodigo)),
            ("Tractor", IdentificarActivo(antes.TractorId, antes.TractorCodigo),
                IdentificarActivo(ahora.TractorId, ahora.TractorCodigo)),
            ("Alzadora", IdentificarActivo(antes.AlzadoraId, antes.AlzadoraCodigo),
                IdentificarActivo(ahora.AlzadoraId, ahora.AlzadoraCodigo)),
            ("Chofer", antes.ChoferNombre, ahora.ChoferNombre),
            ("Vehículo", IdentificarActivo(antes.VehiculoId, antes.VehiculoPlaca),
                IdentificarActivo(ahora.VehiculoId, ahora.VehiculoPlaca)),
            ("Remolques", IdentificarRemolques(antes), IdentificarRemolques(ahora)),
            ("Odómetro inicial", Lectura(antes.OdometroInicioKm), Lectura(ahora.OdometroInicioKm)),
            ("Horómetro inicial de cosechadora", Lectura(antes.HorometroInicioCosechadora), Lectura(ahora.HorometroInicioCosechadora)),
            ("Horómetro inicial de tractor", Lectura(antes.HorometroInicioTractor), Lectura(ahora.HorometroInicioTractor)),
            ("Horómetro inicial de alzadora", Lectura(antes.HorometroInicioAlzadora), Lectura(ahora.HorometroInicioAlzadora)),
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

    private static string IdentificarRemolques(Remesa remesa) =>
        string.Join(", ", remesa.Remolques.OrderBy(r => r.Posicion).Select(r => IdentificarActivo(r.ActivoId, r.Placa)));

    private static string IdentificarActivo(int? activoId, string? identificador) => activoId is { } id
        && id > 0 ? $"{identificador} (activo Nº {id})"
        : identificador ?? string.Empty;

    private void ValidarBorrador(Remesa remesa)
    {
        if (remesa.InicioCarga == default)
            throw new InvalidOperationException("Indique la fecha y la hora de inicio de carga.");

        var servicios = ServiciosParaConfirmacion(remesa);
        ValidarAsignaciones(remesa, servicios);
        remesa.PesajePorCarga = true;
        ValidarLecturasIniciales(remesa, servicios);
        remesa.OdometroLlegadaKm = null;
        remesa.HorometroFinCosechadora = null;
        remesa.HorometroFinTractor = null;
        remesa.HorometroFinAlzadora = null;
    }

    private void ValidarAsignaciones(Remesa remesa, ServiciosPropios servicios)
    {
        bool PermiteExterno(ServiciosPropios servicio) => (servicios & servicio) == 0;
        var corteExterno = PermiteExterno(ServiciosPropios.Corte);
        var alzaExterna = PermiteExterno(ServiciosPropios.AlzaEmpuje);
        var transporteExterno = PermiteExterno(ServiciosPropios.Transporte);
        var tieneOtroPrestador = corteExterno || alzaExterna || transporteExterno;
        if (transporteExterno && (remesa.VehiculoId == 0 || remesa.Remolques.Any(r => r.ActivoId is null)))
            remesa.NucleoTransporteNombre = _colaboradores.ObtenerOpciones()
                .Single(n => string.Equals(n.CodigoCam, remesa.NucleoTransporteCodigo, StringComparison.OrdinalIgnoreCase)).Nombre;

        if (remesa.VehiculoId > 0)
        {
            if (_activos.GetById(remesa.VehiculoId) is not { } vehiculo ||
                !ActivoFlota.EsVehiculoMotorizado(vehiculo.Tipo) || string.IsNullOrWhiteSpace(vehiculo.Placa) ||
                (vehiculo.EsDeTerceros && !transporteExterno))
                throw new InvalidOperationException("Seleccione un chuto o camión rígido válido para el transporte.");

            remesa.TipoVehiculo = vehiculo.Tipo;
            remesa.VehiculoPlaca = vehiculo.Placa;
        }
        else if (!transporteExterno || !ActivoFlota.EsVehiculoMotorizado(remesa.TipoVehiculo) ||
            !TextoValido(remesa.VehiculoPlaca, 20))
        {
            throw new InvalidOperationException("Indique una unidad de transporte válida y su placa.");
        }

        var asignados = new List<RemolqueRemesa>();
        var placas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { remesa.VehiculoPlaca };
        foreach (var asignacion in remesa.Remolques.OrderBy(r => r.Posicion))
        {
            var placa = asignacion.Placa.Trim();
            if (asignacion.ActivoId is { } activoId)
            {
                if (_activos.GetById(activoId) is not { Tipo: TipoActivo.Remolque, Estado: EstadoActivo.Operativo } remolque ||
                    (remolque.EsDeTerceros && !transporteExterno))
                    throw new InvalidOperationException("Seleccione remolques operativos válidos para el transporte.");

                placa = remolque.Placa;
            }
            else if (!transporteExterno)
            {
                throw new InvalidOperationException("Los remolques externos se admiten cuando otro núcleo presta el transporte.");
            }

            if (!TextoValido(placa, 20) || !placas.Add(placa))
                throw new InvalidOperationException("Indique una placa válida y distinta para cada unidad de transporte.");

            asignados.Add(new RemolqueRemesa
            {
                ActivoId = asignacion.ActivoId,
                Placa = placa,
                Posicion = asignados.Count + 1
            });
        }
        remesa.Remolques = asignados;
        remesa.RemolqueId = null;
        remesa.RemolquePlaca = null;

        remesa.TractorCodigo = IdentificarMaquina(remesa.TractorId, remesa.TractorCodigo, TipoActivo.Tractor, alzaExterna);
        if (remesa.AlzadoraId.HasValue || !string.IsNullOrWhiteSpace(remesa.AlzadoraCodigo))
            remesa.AlzadoraCodigo = IdentificarMaquina(remesa.AlzadoraId, remesa.AlzadoraCodigo, TipoActivo.Alzadora, alzaExterna);
        if (remesa.TipoCosecha == TipoCosecha.Mecanizada)
            remesa.CosechadoraCodigo = IdentificarMaquina(remesa.CosechadoraId, remesa.CosechadoraCodigo, TipoActivo.Cosechadora, corteExterno);

        remesa.OperadorNombre = IdentificarPersona(remesa.EmpleadoCosechadoraId, remesa.OperadorId,
            remesa.OperadorNombre, RolEmpleado.Operador, corteExterno);
        remesa.TractoristaNombre = IdentificarPersona(remesa.EmpleadoTractorId, remesa.TractoristaId,
            remesa.TractoristaNombre, RolEmpleado.Operador, alzaExterna);
        remesa.OperadorAlzadoraNombre = IdentificarPersona(remesa.EmpleadoAlzadoraId, 0,
            remesa.OperadorAlzadoraNombre, RolEmpleado.Operador, alzaExterna);
        remesa.ChoferNombre = IdentificarPersona(remesa.EmpleadoChoferId, remesa.ChoferId,
            remesa.ChoferNombre, RolEmpleado.Chofer, transporteExterno);
        remesa.RemeseroNombre = IdentificarPersona(remesa.EmpleadoRemeseroId, remesa.RemeseroId,
            remesa.RemeseroNombre, RolEmpleado.Remesero, tieneOtroPrestador);
        remesa.SupervisorNombre = IdentificarPersona(remesa.EmpleadoSupervisorId, 0,
            remesa.SupervisorNombre, RolEmpleado.Supervisor, tieneOtroPrestador);
    }

    private string IdentificarMaquina(int? id, string? texto, TipoActivo tipo, bool externo)
    {
        if (id.HasValue)
        {
            var unidad = ObtenerUnidad(id, tipo);
            if (!unidad.EsDeTerceros || externo)
                return unidad.Codigo;
        }
        else if (externo && TextoValido(texto, 30))
        {
            return texto!.Trim();
        }

        throw new InvalidOperationException($"Indique una unidad válida de {tipo.ToString().ToLowerInvariant()}.");
    }

    private string IdentificarPersona(int? id, int idHistorico, string nombre, RolEmpleado rol, bool externo)
    {
        if (id is { } empleadoId)
        {
            if (_empleados.GetById(empleadoId) is not { Activo: true } empleado || !empleado.Roles.HasFlag(rol))
                throw new InvalidOperationException($"Seleccione un empleado activo con el rol {rol}.");

            return empleado.Nombre;
        }

        if (string.IsNullOrWhiteSpace(nombre))
            return string.Empty;
        if ((externo || idHistorico > 0) && TextoValido(nombre, 150))
            return nombre.Trim();

        throw new InvalidOperationException($"Seleccione un empleado del padrón con el rol {rol}.");
    }

    private static bool TextoValido(string? texto, int longitud) =>
        !string.IsNullOrWhiteSpace(texto) && texto.Trim().Length <= longitud;

    private ActivoFlota ObtenerUnidad(int? id, TipoActivo tipo)
    {
        if (id is { } activoId && _activos.GetById(activoId) is { } activo && activo.Tipo == tipo)
            return activo;

        throw new InvalidOperationException($"Seleccione una unidad de {tipo.ToString().ToLowerInvariant()} de la flota del núcleo.");
    }

    /// <summary>Confirma la remesa: a partir de aquí es inmutable y cuenta para la liquidación.</summary>
    public Remesa Confirmar(Remesa remesa)
    {
        if (!PuedeConfirmar(remesa))
            throw new InvalidOperationException($"No se puede confirmar una remesa en estado {remesa.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Confirmar))
            throw new InvalidOperationException("No tienes permiso para confirmar remesas.");

        var actualizada = remesa.Clonar();
        var servicios = ServiciosParaConfirmacion(remesa);
        ValidarAsignaciones(actualizada, servicios);
        if (!EstaCompleta(actualizada, out var faltantes))
            throw new InvalidOperationException($"La remesa está incompleta. Faltan: {faltantes}.");

        actualizada.PesajePorCarga = true;
        ValidarLecturasIniciales(actualizada, servicios);
        actualizada.ServiciosConfirmadosParaCobro = servicios;
        actualizada.Estado = EstadoRemesa.Confirmada;
        actualizada.FechaConfirmacion = DateTime.Now;
        _source.GuardarOperacion(remesa, actualizada);
        return actualizada;
    }

    public ServiciosPropios ServiciosParaConfirmacion(Remesa remesa)
    {
        var prestadores = _colaboradores.ClasificarPrestadores(remesa);
        if (prestadores.Any(p => p.EsPropio is null))
            throw new InvalidOperationException("Seleccione un núcleo registrado como prestador de cada servicio.");
        return CobroRemesa.AgruparPropios(prestadores);
    }

    public ServiciosPropios ServiciosParaRecepcion(Remesa remesa) =>
        _colaboradores.ResolverServiciosPropios(remesa) ?? ServiciosPropios.Ninguno;

    public IReadOnlyList<ActivoFlota> ObtenerUnidadesLectura(Remesa remesa, ServiciosPropios servicios)
    {
        var unidades = new List<ActivoFlota>();
        foreach (var tipo in LecturasRemesa.TiposDe(remesa))
            if (LecturasRemesa.ActivoElegible(remesa, servicios, tipo) is { } id)
                unidades.Add(ObtenerUnidad(id, tipo));
        return unidades;
    }

    public string? ErrorLecturas(Remesa remesa, ServiciosPropios servicios, LecturasRemesa lecturas, bool finales,
        LecturasRemesa inicialesFaltantes = default)
    {
        if (lecturas.Error(remesa, servicios, finales, inicialesFaltantes) is { } error)
            return error;

        foreach (var unidad in ObtenerUnidadesLectura(remesa, servicios))
        {
            if (LecturaInstrumento.ErrorRegistro(unidad, inicialesFaltantes.De(unidad.Tipo)) is { } errorInicial)
                return errorInicial;
            if (LecturaInstrumento.ErrorRegistro(unidad, lecturas.De(unidad.Tipo)) is { } errorUnidad)
                return errorUnidad;
        }

        return null;
    }

    public void ValidarLecturasIniciales(Remesa remesa, ServiciosPropios servicios)
    {
        if (ErrorLecturas(remesa, servicios, LecturasRemesa.InicialesDe(remesa), finales: false) is { } error)
            throw new InvalidOperationException($"{error} Complete las lecturas al guardar el borrador.");
    }

    public bool PuedeRevisarPrestadores(Remesa remesa) =>
        _sesion.Puede(Permisos.Finanzas.Facturar) && remesa.Estado == EstadoRemesa.Recibida &&
        !remesa.Facturada && _colaboradores.ResolverServiciosPropios(remesa) is null;

    public Remesa RevisarPrestadores(Remesa remesa, IReadOnlyDictionary<ServicioZafra, bool> decisiones, string motivo)
    {
        if (!PuedeRevisarPrestadores(remesa))
            throw new InvalidOperationException("La remesa no está disponible para revisar sus prestadores.");
        motivo = motivo.Trim();
        if (motivo.Length is 0 or > 380)
            throw new InvalidOperationException("Indique la fuente o el motivo de la revisión.");

        var revisados = new List<PrestadorRemesa>();
        foreach (var prestador in _colaboradores.ClasificarPrestadores(remesa))
        {
            if (prestador.EsPropio is not null)
                revisados.Add(prestador);
            else if (decisiones.TryGetValue(prestador.Servicio, out var propio))
                revisados.Add(prestador with { EsPropio = propio });
            else
                throw new InvalidOperationException("Indique quién prestó cada servicio pendiente.");
        }

        var actualizada = remesa.Clonar();
        var servicios = CobroRemesa.AgruparPropios(revisados);
        actualizada.ServiciosConfirmadosParaCobro = servicios;
        _source.GuardarOperacion(remesa, actualizada, evento: new EventoOperacion
        {
            RemesaId = remesa.Id, OrigenId = remesa.Id, Tipo = TipoEventoOperacion.Edicion, FechaHora = DateTime.Now,
            Autor = _sesion.UsuarioActual?.NombreCompleto ?? string.Empty,
            Descripcion = $"Prestadores revisados · Para cobrar: {CobroRemesa.Describir(remesa, servicios)} · {motivo}"
        });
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
                                  BoletoCentral boleto, DateTime? finCarga = null, LecturasRecepcion lecturas = default)
    {
        if (!PuedeCargarBoleto(remesa))
            throw new InvalidOperationException($"El boleto se carga cuando la remesa está en proceso. Estado actual: {remesa.EstadoTexto}.");

        if (!_sesion.Puede(Permisos.Remesas.Recepcion))
            throw new InvalidOperationException("No tienes permiso para registrar la recepción de remesas.");

        if (remesa.UsaBoletosPorUnidad)
            throw new InvalidOperationException("Registre el boleto de cada unidad de carga de la remesa.");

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

        var copiaBoleto = boleto.Clonar();
        copiaBoleto.Numero = boleto.Numero.Trim();

        var actualizada = remesa.Clonar();
        actualizada.FinCarga = finCarga ?? remesa.FinCarga;
        GuardarLecturasFinales(actualizada, lecturas);
        actualizada.LlegadaCentral = llegada;
        actualizada.PesoBrutoT = pesoBrutoT;
        actualizada.TaraT = taraT;
        actualizada.Boleto = copiaBoleto;
        actualizada.Estado = EstadoRemesa.Recibida;
        _source.GuardarOperacion(remesa, actualizada);
        return actualizada;
    }

    private static IEnumerable<UnidadPesaje> UnidadesEsperadas(Remesa remesa)
    {
        if (!remesa.UsaBoletosPorUnidad)
            yield break;

        if (!remesa.PesajePorCarga)
        {
            yield return new UnidadPesaje(UnidadBoletoPesaje.Chuto);
            yield return new UnidadPesaje(UnidadBoletoPesaje.Remolque);
            yield break;
        }

        if (remesa.TipoVehiculo == TipoActivo.CamionRigido)
            yield return new UnidadPesaje(UnidadBoletoPesaje.Camion);
        foreach (var remolque in remesa.Remolques.OrderBy(r => r.Posicion))
            yield return new UnidadPesaje(UnidadBoletoPesaje.Remolque, remolque.Posicion);
    }

    public IReadOnlyList<UnidadPesaje> ObtenerPesajesPendientes(Remesa remesa)
    {
        var guardados = _source.ObtenerBoletosPesaje(remesa.Id).Select(b => b.Identidad).ToHashSet();
        return UnidadesEsperadas(remesa).Where(u => !guardados.Contains(u)).ToList();
    }

    private static RemolqueRemesa? RemolqueDe(Remesa remesa, UnidadPesaje unidad) =>
        unidad.Tipo == UnidadBoletoPesaje.Remolque
            ? remesa.Remolques.Single(r => r.Posicion == (remesa.PesajePorCarga ? unidad.Posicion : 1))
            : null;

    public static string PlacaDePesaje(Remesa remesa, UnidadPesaje unidad) =>
        RemolqueDe(remesa, unidad)?.Placa ?? remesa.VehiculoPlaca;

    public (string Placa, string Motorista) ObtenerIdentificacionPesaje(Remesa remesa, UnidadPesaje unidad)
    {
        if (!UnidadesEsperadas(remesa).Contains(unidad))
            throw new InvalidOperationException("La unidad del boleto no corresponde a la remesa.");
        var remolque = RemolqueDe(remesa, unidad);
        var id = remolque is null ? remesa.VehiculoId : remolque.ActivoId;
        var placa = remolque?.Placa ?? remesa.VehiculoPlaca;
        if (string.IsNullOrWhiteSpace(placa))
            throw new InvalidOperationException("La unidad asignada a la remesa debe tener placa.");

        var activo = id is > 0 ? _activos.GetById(id.Value) ??
            throw new InvalidOperationException("La unidad de la remesa ya no está disponible en Flota.") : null;
        var motorista = activo is null ? remesa.NucleoTransporteNombre
            : activo?.EsDeTerceros == true ? activo.Propietario : Ambito.Actual?.Nombre;
        if (string.IsNullOrWhiteSpace(motorista) || motorista.Trim().Length > 200)
            throw new InvalidOperationException("Complete el nombre del dueño de la unidad para registrar el boleto.");

        return (placa, motorista.Trim());
    }

    public Remesa RegistrarPesaje(Remesa remesa, DatosComunesPesaje datos, BoletoPesaje boleto,
        DateTime? finCarga = null, LecturasRecepcion lecturas = default)
    {
        if (!_sesion.Puede(Permisos.Remesas.Recepcion))
            throw new InvalidOperationException("No tienes permiso para registrar la recepción de remesas.");
        if (!PuedeCargarBoleto(remesa) || !remesa.UsaBoletosPorUnidad)
            throw new InvalidOperationException("La remesa debe estar en proceso para registrar sus boletos.");
        var guardados = _source.ObtenerBoletosPesaje(remesa.Id);
        var identidades = guardados.Select(b => b.Identidad).ToHashSet();
        var pendientes = UnidadesEsperadas(remesa).Where(u => !identidades.Contains(u)).ToList();
        if (!pendientes.Contains(boleto.Identidad))
            throw new InvalidOperationException("El boleto ya está guardado o la unidad no pertenece a la remesa.");
        if (!remesa.PesajePorCarga && pendientes[0] != boleto.Identidad)
            throw new InvalidOperationException("Registre primero el boleto histórico del chuto.");

        var orden = datos.OrdenCosecha.Trim();
        var carga = datos.NumeroCarga.Trim();
        if (orden.Length is 0 or > 30 || carga.Length is 0 or > 30)
            throw new InvalidOperationException("Indique la orden de cosecha y el número de carga.");
        if (!LecturaInstrumento.EsValida(datos.DistanciaKm) || datos.DistanciaKm <= 0)
            throw new InvalidOperationException("Indique la distancia positiva impresa en el boleto.");

        var identificacion = ObtenerIdentificacionPesaje(remesa, boleto.Identidad);
        if (!string.Equals(boleto.Placa, identificacion.Placa, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("La placa del boleto debe corresponder a la unidad asignada.");
        if (string.IsNullOrWhiteSpace(boleto.NumeroEntrada) || boleto.NumeroEntrada.Length > 30 ||
            string.IsNullOrWhiteSpace(boleto.Vehiculo) || boleto.Vehiculo.Length > 200 ||
            string.IsNullOrWhiteSpace(boleto.OperadorBascula) || boleto.OperadorBascula.Length > 150 ||
            boleto.Transportadora.Length > 200 || boleto.Observaciones.Length > 500)
            throw new InvalidOperationException("Revise el número de entrada, el vehículo, el operador de báscula y la longitud de los datos.");
        if (ErrorTiemposRecepcion(remesa, boleto.Entrada, finCarga) is { } error)
            throw new InvalidOperationException(error);
        if (boleto.Salida < boleto.Entrada)
            throw new InvalidOperationException("La salida del boleto debe ser igual o posterior a su entrada.");
        if (boleto.TaraKg <= 0 || boleto.BrutoKg < boleto.TaraKg)
            throw new InvalidOperationException("Ingrese la tara en toneladas y un peso bruto igual o mayor que la tara.");
        if (guardados.Count > 0 &&
            (remesa.OrdenCosecha != orden || remesa.NumeroCarga != carga || remesa.DistanciaBoletoKm != datos.DistanciaKm))
            throw new InvalidOperationException("La orden de cosecha, la carga y la distancia deben coincidir con el primer boleto.");
        if (guardados.Any(b => string.Equals(b.NumeroEntrada.Trim(), boleto.NumeroEntrada.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Indique un número de entrada distinto para cada boleto de la remesa.");

        // Se guarda el nombre del dueño con el boleto para conservar el dato en futuras consultas.
        boleto.Motorista = identificacion.Motorista;
        var actualizada = remesa.Clonar();
        actualizada.OrdenCosecha = orden;
        actualizada.NumeroCarga = carga;
        actualizada.DistanciaBoletoKm = datos.DistanciaKm;
        actualizada.VersionPesaje = Guid.NewGuid();

        if (pendientes.Count > 1)
        {
            _source.GuardarOperacion(remesa, actualizada, boletoPesaje: boleto);
            return actualizada;
        }

        var completos = guardados.Append(boleto).ToList();
        if (completos.Sum(b => b.NetoToneladas) <= 0)
            throw new InvalidOperationException("El peso neto total de la remesa debe ser mayor que cero.");
        var llegada = completos.Min(b => b.Entrada);
        if (ErrorTiemposRecepcion(remesa, llegada, finCarga) is { } errorLlegada)
            throw new InvalidOperationException(errorLlegada);

        actualizada.LlegadaCentral = llegada;
        actualizada.FinCarga = finCarga ?? remesa.FinCarga;
        GuardarLecturasFinales(actualizada, lecturas);
        actualizada.PesoBrutoT = completos.Sum(b => b.BrutoToneladas);
        actualizada.TaraT = completos.Sum(b => b.TaraToneladas);
        actualizada.Estado = EstadoRemesa.Recibida;
        _source.GuardarOperacion(remesa, actualizada, boletoPesaje: boleto);
        return actualizada;
    }

    private void GuardarLecturasFinales(Remesa remesa, LecturasRecepcion lecturas)
    {
        var finales = lecturas.Finales;
        var iniciales = lecturas.InicialesFaltantes;
        if (ErrorLecturas(remesa, ServiciosParaRecepcion(remesa), finales, finales: true, iniciales) is { } error)
            throw new InvalidOperationException(error);
        if ((finales.Cosechadora.HasValue || finales.Tractor.HasValue || finales.Alzadora.HasValue) &&
            remesa.FinCarga == default)
            throw new InvalidOperationException("Indique la fecha y la hora del fin de carga para registrar los horómetros finales.");

        remesa.OdometroInicioKm ??= iniciales.Vehiculo;
        remesa.HorometroInicioCosechadora ??= iniciales.Cosechadora;
        remesa.HorometroInicioTractor ??= iniciales.Tractor;
        remesa.HorometroInicioAlzadora ??= iniciales.Alzadora;
        remesa.OdometroLlegadaKm = finales.Vehiculo;
        remesa.HorometroFinCosechadora = finales.Cosechadora;
        remesa.HorometroFinTractor = finales.Tractor;
        remesa.HorometroFinAlzadora = finales.Alzadora;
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
    public static bool EstaCompleta(Remesa remesa, out string? faltantes)
    {
        var pendientes = new List<string>();

        if (remesa.FincaId == 0) pendientes.Add("finca");
        if (string.IsNullOrWhiteSpace(remesa.LoteNombre)) pendientes.Add("lote");
        if (string.IsNullOrWhiteSpace(remesa.TablonNombre)) pendientes.Add("tablón");
        if (remesa.TipoCosecha == TipoCosecha.Mecanizada && string.IsNullOrWhiteSpace(remesa.OperadorNombre))
            pendientes.Add("operador");
        if (string.IsNullOrWhiteSpace(remesa.TractoristaNombre)) pendientes.Add("operador asignado al tractor");
        if (!string.IsNullOrWhiteSpace(remesa.AlzadoraCodigo) && string.IsNullOrWhiteSpace(remesa.OperadorAlzadoraNombre))
            pendientes.Add("operador asignado a la alzadora");
        if (string.IsNullOrWhiteSpace(remesa.ChoferNombre)) pendientes.Add("chofer");
        if (string.IsNullOrWhiteSpace(remesa.VehiculoPlaca)) pendientes.Add("vehículo de transporte");
        if (remesa.TipoVehiculo == TipoActivo.Chuto && remesa.Remolques.Count == 0) pendientes.Add("al menos un remolque");
        if (remesa.TipoCosecha == TipoCosecha.Mecanizada && string.IsNullOrWhiteSpace(remesa.CosechadoraCodigo))
            pendientes.Add("cosechadora");
        if (string.IsNullOrWhiteSpace(remesa.TractorCodigo)) pendientes.Add("tractor");
        if (string.IsNullOrWhiteSpace(remesa.RemeseroNombre)) pendientes.Add("remesero");
        if (string.IsNullOrWhiteSpace(remesa.NucleoCorteCodigo)) pendientes.Add("núcleo de corte");
        if (string.IsNullOrWhiteSpace(remesa.NucleoAlzaEmpujeCodigo)) pendientes.Add("núcleo de alza y empuje");
        if (string.IsNullOrWhiteSpace(remesa.NucleoTransporteCodigo)) pendientes.Add("núcleo de transporte");
        if (remesa.InicioCarga == default) pendientes.Add("inicio de carga");

        faltantes = pendientes.Count == 0 ? null : string.Join(", ", pendientes);
        return pendientes.Count == 0;
    }
}
