namespace ASO.Desktop.Models;

/// <summary>
/// Empleado del centro. Dato maestro: cruza zafras, no lleva <c>ZafraId</c>.
/// </summary>
public class Empleado : IEntidad<int>, IDeOrganizacion
{
    /// <summary>Nucleo (organizacion) duenno de la fila; lo estampa AsoDbContext.SaveChanges.</summary>
    public int OrganizacionId { get; set; }

    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Cedula { get; set; } = string.Empty;
    public string Cargo { get; set; } = string.Empty;
    public TipoNomina TipoNomina { get; set; }
    public FrecuenciaNomina Frecuencia { get; set; }
    public RolEmpleado Roles { get; set; }
    public decimal? SueldoMensualUsd { get; set; }
    public decimal? TarifaToneladaUsd { get; set; }

    public string NominaTexto => TipoNomina == TipoNomina.Regular ? "Nómina Regular" : "Nómina Temporal";
    public string RolesTexto => Roles == RolEmpleado.Ninguno ? "—" : Roles.ToString().Replace("Mecanico", "Mecánico");

    public string BasePagoTexto => TipoNomina switch
    {
        TipoNomina.Regular when SueldoMensualUsd is { } sueldo => $"{Dinero.Texto(sueldo, Moneda.USD)} al mes · {Frecuencia}",
        TipoNomina.Temporal when TarifaToneladaUsd is { } tarifa => $"USD {tarifa:0.00####} / t",
        _ => "Por configurar"
    };

    public bool Activo { get; set; } = true;

    public string EstadoTexto => Activo ? "Activo" : "Inactivo";
}

public enum TipoNomina { Regular, Temporal }

public enum FrecuenciaNomina { Mensual, Quincenal }

[Flags]
public enum RolEmpleado
{
    Ninguno = 0,
    Operador = 1,
    Chofer = 2,
    Supervisor = 4,
    Mecanico = 8,
    Remesero = 16
}
