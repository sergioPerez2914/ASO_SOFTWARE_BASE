namespace ASO.Desktop.Models;

/// <summary>Función que cumple la persona dentro de la remesa.</summary>
public enum RolCampo
{
    Operador,
    OperadorHistorico,
    Chofer,
    Remesero
}

/// <summary>Registro del padrón anterior conservado para consultar remesas y jornadas históricas.</summary>
public class PersonalCampo : IEntidad<int>, IDeOrganizacion
{
    /// <summary>Nucleo (organizacion) duenno de la fila; lo estampa AsoDbContext.SaveChanges.</summary>
    public int OrganizacionId { get; set; }

    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Cedula { get; set; } = string.Empty;
    public RolCampo Rol { get; set; }
    public int? EmpleadoUnificadoId { get; set; }

    /// <summary>C.O.D: núcleo al que pertenece, según el sistema del CAM.</summary>
    public string NucleoCodigo { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;

    public string RolTexto => Rol switch
    {
        RolCampo.Operador => "Operador",
        RolCampo.OperadorHistorico => "Operador",
        RolCampo.Chofer => "Chofer",
        _ => "Remesero"
    };

    public string EstadoTexto => Activo ? "Activo" : "Inactivo";

    /// <summary>Copia superficial (solo hay tipos de valor y cadenas) para no mutar el original en la lista.</summary>
    public PersonalCampo Clonar() => (PersonalCampo)MemberwiseClone();
}
