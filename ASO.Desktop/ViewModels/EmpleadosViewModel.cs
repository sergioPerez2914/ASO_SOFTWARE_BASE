using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class EmpleadosViewModel : PantallaViewModelBase
{
    public EmpleadosViewModel(Modulo modulo, Submodulo submodulo) : base(modulo, submodulo)
    {
        Empleados = new EmpleadosAdminViewModel(DataSourceFactory.CrearEmpleados(),
            new ServicioDialogo(), SesionActual.Instancia);
        CargarPendientes();
    }

    public EmpleadosAdminViewModel Empleados { get; }

    public bool EsRegular
    {
        get => Empleados.TipoNomina == TipoNomina.Regular;
        set { if (value) CambiarVista(TipoNomina.Regular); }
    }

    public bool EsTemporal
    {
        get => Empleados.TipoNomina == TipoNomina.Temporal;
        set { if (value) CambiarVista(TipoNomina.Temporal); }
    }

    private void CambiarVista(TipoNomina tipo)
    {
        Empleados.TipoNomina = tipo;
        OnPropertyChanged(nameof(EsRegular));
        OnPropertyChanged(nameof(EsTemporal));
    }

    public IReadOnlyList<PersonalCampo> Pendientes { get; private set; } = [];
    public bool HayPendientes => Pendientes.Count > 0;

    private void CargarPendientes()
    {
        var codigoPropio = Ambito.Actual?.CodigoCam?.Trim();
        var colaboradores = DataSourceFactory.CrearNucleosColaboradores().GetAll()
            .Select(n => n.CodigoCam.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Pendientes = DataSourceFactory.CrearPersonalCampo().GetAll()
            .Where(p => p.EmpleadoUnificadoId is null && (string.Equals(p.NucleoCodigo.Trim(), codigoPropio,
                StringComparison.OrdinalIgnoreCase) || !colaboradores.Contains(p.NucleoCodigo.Trim())))
            .OrderBy(p => p.Nombre).ToArray();
        OnPropertyChanged(nameof(Pendientes));
        OnPropertyChanged(nameof(HayPendientes));
    }

    public override void Recargar()
    {
        Empleados.Recargar();
        CargarPendientes();
    }
}
