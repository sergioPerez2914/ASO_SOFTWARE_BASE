using System.Collections.Generic;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class HistorialTrabajoViewModel : CrudEditorViewModelBase
{
    private readonly Empleado _empleado;
    private readonly JornadaTrabajo[] _cerradas;
    private readonly JornadaTrabajo? _abierta;

    public HistorialTrabajoViewModel(Empleado empleado, IEnumerable<JornadaTrabajo> jornadas)
    {
        _empleado = empleado;
        Jornadas = jornadas.OrderByDescending(j => j.HoraEntrada).ToArray();
        _cerradas = Jornadas.Where(j => !j.EstaAbierta).ToArray();
        _abierta = Jornadas.FirstOrDefault(j => j.EstaAbierta);
    }

    public override string Titulo => $"Jornadas históricas · {_empleado.Nombre}";

    public override string TextoAccion => "Cerrar";

    public override bool MuestraCancelar => false;

    /// <summary>Lleva una lista dentro, que es lo que pide el ancho amplio.</summary>
    public override double AnchoEditor => Ancho.Amplio;

    public IReadOnlyList<JornadaTrabajo> Jornadas { get; }
    public string Subtitulo => _empleado.NominaTexto;

    public string ResumenHoras =>
        $"{_cerradas.Sum(j => j.HorasTrabajadas ?? 0m):N2} h en {_cerradas.Length} jornada(s) cerrada(s)";

    /// <summary>La tabla y el estado vacío se turnan: aquí no hay hueco para superponerlos.</summary>
    public bool HayJornadas => Jornadas.Count > 0;

    public bool TieneJornadaAbierta => _abierta is not null;

    /// <summary>
    /// Las horas de arriba no la incluyen —todavía no se sabe cuánto durará—, así que hay que
    /// decir que está ahí o el resumen parecería quedarse corto.
    /// </summary>
    public string AvisoJornadaAbierta => _abierta is { } abierta
        ? $"Jornada abierta desde el {abierta.EntradaTexto}; sus horas no entran en el resumen."
        : string.Empty;

    protected override bool Validar(out string? error)
    {
        // No hay nada que validar: el historial no escribe.
        error = null;
        return true;
    }
}
