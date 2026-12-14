using System;
using System.Windows.Input;
using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class EmpleadosAdminViewModel : CrudViewModelBase<Empleado, int>
{
    private const string FiltroTodos = "Todos";

    private readonly IEmpleadoDataSource _empleados;
    private TipoNomina _tipoNomina;
    private string _filtroEstado = FiltroTodos;

    public EmpleadosAdminViewModel(IEmpleadoDataSource empleados,
                                   IServicioDialogo dialogos,
                                   ISesionActual sesion)
        : base(empleados, dialogos, sesion)
    {
        _empleados = empleados;

        CambiarFiltroEstadoCommand = new RelayCommand<string>(filtro =>
        {
            _filtroEstado = filtro;
            ItemsView.Refresh();
        });

        VerHistorialCommand = new RelayCommand(() =>
        {
            if (SelectedItem is not { } empleado)
                return;
            var jornadas = DataSourceFactory.CrearJornadas();
            var anteriores = DataSourceFactory.CrearPersonalCampo().GetAll()
                .Where(p => p.EmpleadoUnificadoId == empleado.Id)
                .SelectMany(p => jornadas.GetByPersona(TipoPersonal.Campo, p.Id));
            dialogos.MostrarEditor(new HistorialTrabajoViewModel(empleado,
                jornadas.GetByPersona(TipoPersonal.Administrativo, empleado.Id).Concat(anteriores)));
        }, () => SelectedItem is not null);
    }

    public ICommand CambiarFiltroEstadoCommand { get; }
    public ICommand VerHistorialCommand { get; }

    public TipoNomina TipoNomina
    {
        get => _tipoNomina;
        set
        {
            if (SetProperty(ref _tipoNomina, value))
            {
                SelectedItem = null;
                ItemsView.Refresh();
            }
        }
    }

    protected override string ModuloPermiso => "Empleados";

    protected override bool CoincideBusqueda(Empleado item, string texto) =>
        item.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.Cedula.Contains(texto, StringComparison.OrdinalIgnoreCase)
        || item.Cargo.Contains(texto, StringComparison.OrdinalIgnoreCase);

    protected override bool PasaFiltroExtra(Empleado item) => item.TipoNomina == TipoNomina && (_filtroEstado switch
    {
        "Activos" => item.Activo,
        "Inactivos" => !item.Activo,
        _ => true
    });

    protected override Empleado CrearNuevo() => new() { Activo = true, TipoNomina = TipoNomina };

    protected override CrudEditorViewModelBase<Empleado> CrearEditor(Empleado item) =>
        new EmpleadoEditorViewModel(item, _empleados);
}
