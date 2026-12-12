using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

public sealed class NucleoColaboradorService(ICrudDataSource<NucleoColaborador, int> fuente, ISesionActual sesion)
{
    public bool PuedeRegistrar => sesion.Puede(Permisos.Nucleo.Editar);

    public IReadOnlyList<NucleoColaborador> ObtenerOpciones()
    {
        var propio = Ambito.Actual ?? throw new InvalidOperationException("Seleccione un núcleo para continuar.");
        return
        [
            new NucleoColaborador { CodigoCam = propio.CodigoCam, Nombre = propio.Nombre },
            .. fuente.GetAll().Where(n => !Coincide(n.CodigoCam, propio.CodigoCam)).OrderBy(n => n.Nombre)
        ];
    }

    public NucleoColaborador Registrar(string codigo, string nombre)
    {
        if (!PuedeRegistrar)
            throw new InvalidOperationException("No tienes permiso para registrar núcleos colaboradores.");
        codigo = codigo.Trim().ToUpperInvariant();
        nombre = nombre.Trim();
        if (codigo.Length is 0 or > 30 || nombre.Length is 0 or > 150)
            throw new InvalidOperationException("Indique el C.O.D. y el nombre del núcleo colaborador.");
        if (ObtenerOpciones().Any(n => Coincide(n.CodigoCam, codigo)))
            throw new InvalidOperationException("Ya hay un núcleo con ese C.O.D.");
        return fuente.Add(new NucleoColaborador { CodigoCam = codigo, Nombre = nombre });
    }

    public void ValidarAsignaciones(Remesa remesa, Remesa? original)
    {
        var opciones = ObtenerOpciones();
        Validar(remesa.NucleoCorteCodigo, original?.NucleoCorteCodigo);
        Validar(remesa.NucleoAlzaEmpujeCodigo, original?.NucleoAlzaEmpujeCodigo);
        Validar(remesa.NucleoTransporteCodigo, original?.NucleoTransporteCodigo);

        void Validar(string codigo, string? previo)
        {
            if (!string.IsNullOrWhiteSpace(codigo) && !Coincide(codigo, previo) &&
                !opciones.Any(n => Coincide(n.CodigoCam, codigo)))
                throw new InvalidOperationException("Seleccione un núcleo registrado para cada servicio.");
        }
    }

    public IReadOnlyList<PrestadorRemesa> ClasificarPrestadores(Remesa remesa)
    {
        var opciones = ObtenerOpciones();
        return CobroRemesa.ClasificarPrestadores(remesa, opciones[0].CodigoCam, CodigosColaboradores(opciones));
    }

    public ServiciosPropios? ResolverServiciosPropios(Remesa remesa)
    {
        if (remesa.ServiciosConfirmadosParaCobro is { } guardados)
            return guardados;

        var opciones = ObtenerOpciones();
        return CobroRemesa.Resolver(remesa, opciones[0].CodigoCam, CodigosColaboradores(opciones));
    }

    private static HashSet<string> CodigosColaboradores(IReadOnlyList<NucleoColaborador> opciones) =>
        opciones.Skip(1).Select(n => n.CodigoCam.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool Coincide(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
