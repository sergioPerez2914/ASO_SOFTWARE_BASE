namespace ASO.Desktop.Models;

public sealed class RegistroAuditoria : IDeOrganizacion
{
    public long Id { get; set; }
    public int OrganizacionId { get; set; }
    public DateTime FechaUtc { get; set; }
    public int? UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = "";
    public string Accion { get; set; } = "";
    public string Entidad { get; set; } = "";
    public string Registro { get; set; } = "";
    public string Detalle { get; set; } = "";

    public string FechaLocal => FechaUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
}

// El respaldo abarca la base completa, por eso su historial no pertenece a un núcleo.
public sealed class RegistroRespaldo
{
    public long Id { get; set; }
    public DateTime FechaUtc { get; set; }
    public bool Programado { get; set; }
    public string UsuarioNombre { get; set; } = "";
    public string Equipo { get; set; } = "";
    public bool Verificado { get; set; }
    public string Archivo { get; set; } = "";
    public long TamanoBytes { get; set; }
    public string Error { get; set; } = "";

    public string FechaLocal => FechaUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
    public string Origen => Programado ? "Programado" : "Manual";
    public string Estado => Verificado ? "Verificado" : "Falló";
    public string Tamano => Verificado ? $"{TamanoBytes / (1024m * 1024m):N2} MB" : "—";
}
