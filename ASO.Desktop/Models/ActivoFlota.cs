using System;
using ASO.Desktop.Controls;

namespace ASO.Desktop.Models;

/// <summary>Clase de activo. Chuto, Camión Rígido y Remolque son unidades de transporte.</summary>
public enum TipoActivo
{
    Cosechadora = 0,
    Tractor = 1,
    Alzadora = 2,
    Chuto = 4,
    Remolque = 5,
    CamionRigido = 6
}

/// <summary>Situación operativa del activo. No es dato de ficha: se cambia por comando.</summary>
public enum EstadoActivo
{
    Operativo,
    EnTaller,
    FueraDeServicio
}

/// <summary>
/// Activo de la flota. Las máquinas registran horas, los chutos lecturas de odómetro y
/// los remolques estiman su uso a partir del recorrido de las remesas.
/// </summary>
public class ActivoFlota : IEntidad<int>, IDeOrganizacion
{
    /// <summary>Nucleo (organizacion) duenno de la fila; lo estampa AsoDbContext.SaveChanges.</summary>
    public int OrganizacionId { get; set; }

    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;      // COS-01, TRA-01, CHU-01…
    public TipoActivo Tipo { get; set; }
    public string Marca { get; set; } = string.Empty;
    public string Modelo { get; set; } = string.Empty;
    public int Anio { get; set; }

    /// <summary>Solo transporte; es el dato que identifica la unidad en la remesa.</summary>
    public string Placa { get; set; } = string.Empty;

    /// <summary>Descripción libre de la unidad.</summary>
    public string Descripcion { get; set; } = string.Empty;

    public decimal? HorometroHoras { get; set; }            // máquinas
    public decimal? OdometroKm { get; set; }                // transporte

    public EstadoActivo Estado { get; set; }
    public string Notas { get; set; } = string.Empty;
    public bool EsDeTerceros { get; set; }
    public string Propietario { get; set; } = string.Empty;

    public static bool EsVehiculoMotorizado(TipoActivo tipo) => tipo is TipoActivo.Chuto or TipoActivo.CamionRigido;
    public bool EsTransporte => EsVehiculoMotorizado(Tipo) || Tipo == TipoActivo.Remolque;
    public bool TieneInstrumento => Tipo != TipoActivo.Remolque;

    public string TipoTexto => Tipo switch
    {
        TipoActivo.Cosechadora => "Cosechadora",
        TipoActivo.Tractor => "Tractor",
        TipoActivo.Alzadora => "Alzadora",
        TipoActivo.Chuto => "Chuto",
        TipoActivo.CamionRigido => "Camión Rígido",
        TipoActivo.Remolque => "Remolque",
        _ => Tipo.ToString()
    };

    public string EstadoTexto => Estado switch
    {
        EstadoActivo.Operativo => "Operativo",
        EstadoActivo.EnTaller => "En taller",
        _ => "Fuera de servicio"
    };

    public string Etiqueta => EsTransporte ? $"{Codigo} · {Placa}" : $"{Codigo} · {Marca} {Modelo}";
    public string EtiquetaTransporte => $"{TipoTexto} · {Etiqueta}";

    public string UsoTexto => this switch
    {
        { EsTransporte: true, OdometroKm: { } km } => $"{km:N0} km",
        { EsTransporte: false, HorometroHoras: { } h } => $"{h:N0} h",
        _ => "—"
    };

    /// <summary>Glifo que representa el tipo. Ver <see cref="Iconos"/>.</summary>
    public string Glifo => Tipo switch
    {
        TipoActivo.Cosechadora => Iconos.Cosechadora,
        TipoActivo.Tractor => Iconos.Tractor,
        TipoActivo.Alzadora => Iconos.Alzadora,
        TipoActivo.Chuto or TipoActivo.CamionRigido => Iconos.Camion,
        _ => Iconos.Vehiculo
    };

    /// <summary>Copia superficial (solo tipos de valor y cadenas) para no mutar el original en la lista.</summary>
    public ActivoFlota Clonar() => (ActivoFlota)MemberwiseClone();
}
