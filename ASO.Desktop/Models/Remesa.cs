using System;

namespace ASO.Desktop.Models;

[Flags]
public enum ServiciosPropios
{
    Ninguno = 0,
    Corte = 1,
    AlzaEmpuje = 2,
    Transporte = 4
}

/// <summary>Forma en que se cortó la caña, según el reglamento de remesas.</summary>
public enum TipoCosecha
{
    Manual,
    Mecanizada
}

/// <summary>
/// Estados del documento. <c>Borrador</c> es la ventana de corrección; al confirmar
/// la remesa pasa a En proceso; <c>Recibida</c> la marca personal del central al pesar la carga.
/// </summary>
public enum EstadoRemesa
{
    Borrador,
    Confirmada,
    Recibida,
    Anulada
}

/// <summary>
/// Remesa de caña: documento de movimiento que acompaña una carga desde el corte en la
/// finca hasta su entrega en el Central Azucarero Las Majaguas. Los campos siguen el
/// "Reglamento de llenado de la Remesa de caña" (ver <c>docs/</c>).
///
/// Los datos de catálogo se guardan por Id <b>y</b> como texto: una remesa confirmada es un
/// documento y debe conservar lo que decía el papel aunque el catálogo cambie después.
/// </summary>
public class Remesa : IEntidad<int>, IDeOrganizacion
{
    /// <summary>Nucleo (organizacion) duenno de la fila; lo estampa AsoDbContext.SaveChanges.</summary>
    public int OrganizacionId { get; set; }

    public int Id { get; set; }

    // --- Ubicación de la cosecha ---
    public int FincaId { get; set; }
    public string FincaCodigoCam { get; set; } = string.Empty;
    public string FincaNombre { get; set; } = string.Empty;
    public string FincaIdentificacionTexto => string.Join(" · ",
        new[] { FincaCodigoCam, FincaNombre }.Where(p => !string.IsNullOrWhiteSpace(p)));
    public string LoteNombre { get; set; } = string.Empty;
    public string TablonNombre { get; set; } = string.Empty;
    public TipoCosecha TipoCosecha { get; set; }

    // --- Personal y vehículo (C.O.D = código del núcleo en el sistema del CAM) ---
    // Los Ids del padrón anterior se conservan para consultar los documentos históricos.
    public int? EmpleadoCosechadoraId { get; set; }
    public int? EmpleadoTractorId { get; set; }
    public int? EmpleadoAlzadoraId { get; set; }
    public int? EmpleadoChoferId { get; set; }
    public int? EmpleadoRemeseroId { get; set; }
    public int? EmpleadoSupervisorId { get; set; }
    public string OperadorAlzadoraNombre { get; set; } = string.Empty;
    public string SupervisorNombre { get; set; } = string.Empty;
    public string NucleoTransporteNombre { get; set; } = string.Empty;

    public bool TrabajoEmpleado(int id) => EmpleadoCosechadoraId == id || EmpleadoTractorId == id ||
        EmpleadoAlzadoraId == id || EmpleadoChoferId == id || EmpleadoRemeseroId == id || EmpleadoSupervisorId == id;

    public int OperadorId { get; set; }
    public string OperadorNombre { get; set; } = string.Empty;
    public string OperadorNucleoCodigo { get; set; } = string.Empty;

    public int TractoristaId { get; set; }
    public string TractoristaNombre { get; set; } = string.Empty;
    public string TractoristaNucleoCodigo { get; set; } = string.Empty;

    public int? CosechadoraId { get; set; }
    public string? CosechadoraCodigo { get; set; }
    public decimal? HorometroInicioCosechadora { get; set; }
    public decimal? HorometroFinCosechadora { get; set; }
    public int? TractorId { get; set; }
    public string? TractorCodigo { get; set; }
    public decimal? HorometroInicioTractor { get; set; }
    public decimal? HorometroFinTractor { get; set; }
    public int? AlzadoraId { get; set; }
    public string? AlzadoraCodigo { get; set; }
    public decimal? HorometroInicioAlzadora { get; set; }
    public decimal? HorometroFinAlzadora { get; set; }

    public (decimal? Inicio, decimal? Fin, string? Codigo) HorometrosDe(int activoId) =>
        activoId == CosechadoraId ? (HorometroInicioCosechadora, HorometroFinCosechadora, CosechadoraCodigo)
        : activoId == TractorId ? (HorometroInicioTractor, HorometroFinTractor, TractorCodigo)
        : activoId == AlzadoraId ? (HorometroInicioAlzadora, HorometroFinAlzadora, AlzadoraCodigo)
        : (null, null, null);

    public int ChoferId { get; set; }
    public string ChoferNombre { get; set; } = string.Empty;

    public int VehiculoId { get; set; }
    public TipoActivo TipoVehiculo { get; set; } = TipoActivo.Chuto;
    public string VehiculoPlaca { get; set; } = string.Empty;
    // Columnas de origen de las asignaciones anteriores a la lista de remolques.
    public int? RemolqueId { get; set; }
    public string? RemolquePlaca { get; set; }
    public List<RemolqueRemesa> Remolques { get; set; } = [];
    public bool TieneRemolque(int activoId) => Remolques.Any(r => r.ActivoId == activoId);
    public string PlacasRemolques => string.Join(", ", Remolques.OrderBy(r => r.Posicion).Select(r => r.Placa));
    public string VehiculoTexto => $"{(TipoVehiculo == TipoActivo.CamionRigido ? "Camión Rígido" : "Chuto")} {VehiculoPlaca}";
    public string PlacasTransporteTexto
    {
        get
        {
            return Remolques.Count == 0 ? VehiculoTexto : $"{VehiculoTexto} · Remolques {PlacasRemolques}";
        }
    }

    public decimal? OdometroInicioKm { get; set; }
    public decimal? OdometroLlegadaKm { get; set; }
    public decimal? KilometrosRecorridos => OdometroInicioKm is >= 0 && OdometroLlegadaKm > OdometroInicioKm
        ? OdometroLlegadaKm - OdometroInicioKm
        : null;
    public string KilometrosTexto => KilometrosRecorridos is { } km ? $"{km:N2} km" : "—";
    public decimal? DistanciaBoletoKm { get; set; }
    public decimal? KilometrosEstimadosRemolque => KilometrosRecorridos ?? DistanciaBoletoKm;
    public decimal? KilometrosFacturables => DistanciaBoletoKm ?? KilometrosRecorridos;
    public string KilometrosFacturablesTexto => KilometrosFacturables is { } km ? $"{km:N2} km" : "—";
    public string OrdenCosecha { get; set; } = string.Empty;
    public string NumeroCarga { get; set; } = string.Empty;
    public Guid? VersionPesaje { get; set; }
    public bool PesajePorCarga { get; set; } = true;
    public bool UsaBoletosPorUnidad => Boleto is null && (PesajePorCarga || Remolques.Count > 0);
    public string ReferenciaBoleto => VersionPesaje.HasValue ? $"Colecta {OrdenCosecha} · Carga {NumeroCarga}"
        : Boleto?.NumeroTexto ?? "—";

    public int RemeseroId { get; set; }
    public string RemeseroNombre { get; set; } = string.Empty;

    // --- Núcleos que determinan el pago ---
    public string NucleoCorteCodigo { get; set; } = string.Empty;
    public string NucleoAlzaEmpujeCodigo { get; set; } = string.Empty;
    public string NucleoTransporteCodigo { get; set; } = string.Empty;
    public ServiciosPropios? ServiciosConfirmadosParaCobro { get; set; }

    // --- Tiempos ---
    public DateTime InicioCarga { get; set; }
    /// <summary>Opcional en el boleto. El valor predeterminado indica que no se registró.</summary>
    public DateTime FinCarga { get; set; }

    /// <summary>La llena personal del CAM en la Pre-Romana, no quien registra la remesa.</summary>
    public DateTime? LlegadaCentral { get; set; }

    // --- Pesaje en la romana del central (toneladas) ---
    public decimal? PesoBrutoT { get; set; }
    public decimal? TaraT { get; set; }
    public decimal? PesoNetoT => PesoBrutoT - TaraT;

    /// <summary>
    /// El boleto que emite el central al recibir la carga. Sin él la remesa no se cierra: es el
    /// papel que dice qué calidad tenía la caña y cuánto reconoce pagar el central.
    /// </summary>
    public BoletoCentral? Boleto { get; set; }

    public bool TieneBoleto => Boleto is not null || (VersionPesaje.HasValue && Estado == EstadoRemesa.Recibida);

    // --- Documento ---
    public EstadoRemesa Estado { get; set; }
    public string? MotivoAnulacion { get; set; }

    /// <summary>Cuándo se firmó cada decisión sobre el documento (auditoría y seguimiento).</summary>
    public DateTime? FechaConfirmacion { get; set; }
    public DateTime? FechaAnulacion { get; set; }

    public int CreadoPorId { get; set; }
    public DateTime FechaCreacion { get; set; }
    // TODO: ZafraId cuando exista el maestro de zafras; todo se filtra por la zafra activa.

    /// <summary>
    /// Factura de Cuentas por Cobrar que incluyó esta remesa. Va en un campo aparte y no como
    /// un valor más de <see cref="Estado"/> a propósito: "Recibida" sigue siendo el estado
    /// terminal de la operación, y facturar es un hecho de Finanzas que no debe alterar la
    /// máquina de estados del documento de campo. Además, así la bandera sirve de control
    /// antifacturación doble: si tiene factura, no vuelve a ofrecerse para facturar.
    /// </summary>
    public int? FacturaClienteId { get; set; }

    public bool Facturada => FacturaClienteId is not null;

    public string EstadoTexto => Estado switch
    {
        EstadoRemesa.Borrador => "Borrador",
        EstadoRemesa.Confirmada => "En proceso",
        EstadoRemesa.Recibida => "Recibida",
        _ => "Anulada"
    };

    public string RecepcionTexto => Estado == EstadoRemesa.Confirmada && VersionPesaje.HasValue
        ? "Boletos pendientes"
        : EstadoTexto;

    public string TipoCosechaTexto => TipoCosecha == TipoCosecha.Manual ? "Manual" : "Mecanizada";

    public string UbicacionTexto => $"{LoteNombre} · {TablonNombre}";

    public string FacturadaTexto => FacturaClienteId is { } id ? $"FC-{id:D4}" : "No facturada";

    /// <summary>
    /// Copia para no mutar el original que está en la lista. El boleto se clona aparte:
    /// <c>MemberwiseClone</c> compartiría la misma instancia y editar la copia cambiaría lo que
    /// hay en pantalla, igual que pasa con las líneas de los documentos que las llevan.
    /// </summary>
    public Remesa Clonar()
    {
        var copia = (Remesa)MemberwiseClone();
        copia.Boleto = Boleto?.Clonar();
        copia.Remolques = [.. Remolques];
        return copia;
    }
}
