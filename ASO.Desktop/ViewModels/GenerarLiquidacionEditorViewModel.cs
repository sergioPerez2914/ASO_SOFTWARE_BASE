using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Parámetros para generar una liquidación: a quién y por qué período. El cálculo lo hace
/// <see cref="LiquidacionService"/>; aquí solo se elige el sujeto y el rango.
/// </summary>
public sealed class GenerarLiquidacionEditorViewModel : CrudEditorViewModelBase
{
    public GenerarLiquidacionEditorViewModel(IEmpleadoDataSource empleados, IReadOnlyList<NucleoColaborador> nucleos)
    {
        Empleados = empleados.GetAll().Where(e => e.Activo).OrderBy(e => e.Nombre).ToList();
        Nucleos = nucleos;
        NucleoSeleccionado = nucleos.FirstOrDefault();

        // Por defecto, la semana pasada completa: es el corte más habitual al liquidar.
        Hasta = DateTime.Today;
        Desde = DateTime.Today.AddDays(-7);

        EmpleadoSeleccionado = Empleados.FirstOrDefault();

        CambiarSujetoCommand = new RelayCommand<string>(sujeto =>
            SujetoTipo = sujeto == "Empleado" ? SujetoLiquidacion.Empleado : SujetoLiquidacion.Nucleo);
    }

    public override string Titulo => "Generar liquidación";
    public override string TextoAccion => "Generar la liquidación";
    public override double AnchoEditor => Ancho.Estandar;

    public ICommand CambiarSujetoCommand { get; }

    public IReadOnlyList<Empleado> Empleados { get; }

    public IReadOnlyList<NucleoColaborador> Nucleos { get; }
    public NucleoColaborador? NucleoSeleccionado { get; set; }

    private SujetoLiquidacion _sujetoTipo = SujetoLiquidacion.Nucleo;
    public SujetoLiquidacion SujetoTipo
    {
        get => _sujetoTipo;
        set
        {
            if (SetProperty(ref _sujetoTipo, value))
            {
                OnPropertyChanged(nameof(EsNucleo));
                OnPropertyChanged(nameof(EsEmpleado));
                NotificarPeriodo();
            }
        }
    }

    public bool EsNucleo => SujetoTipo == SujetoLiquidacion.Nucleo;
    public bool EsEmpleado => SujetoTipo == SujetoLiquidacion.Empleado;

    public bool EsRegular => EsEmpleado && EmpleadoSeleccionado?.TipoNomina == TipoNomina.Regular;
    public bool UsarRango => !EsRegular;
    public (DateTime Desde, DateTime Hasta) Periodo => EsRegular
        ? LiquidacionService.PeriodoRegular(FechaPeriodo, EmpleadoSeleccionado!.Frecuencia)
        : (Desde.Date, Hasta.Date);
    public string PeriodoTexto => $"{Periodo.Desde:dd/MM/yyyy} – {Periodo.Hasta:dd/MM/yyyy}";

    private DateTime _fechaPeriodo = DateTime.Today;
    public DateTime FechaPeriodo
    {
        get => _fechaPeriodo;
        set { if (SetProperty(ref _fechaPeriodo, value)) NotificarPeriodo(); }
    }

    private void NotificarPeriodo()
    {
        OnPropertyChanged(nameof(EsRegular));
        OnPropertyChanged(nameof(UsarRango));
        OnPropertyChanged(nameof(AyudaSujeto));
        OnPropertyChanged(nameof(PeriodoTexto));
    }

    public string AyudaSujeto => EsNucleo
        ? "Se liquidan las toneladas de las remesas recibidas del período por cada servicio que prestó el núcleo seleccionado."
        : EsRegular ? "Selecciona un día del mes o quincena que quieres liquidar."
            : "Se incluyen las toneladas netas de las remesas recibidas en las que trabajó el empleado.";

    private Empleado? _empleadoSeleccionado;
    public Empleado? EmpleadoSeleccionado
    {
        get => _empleadoSeleccionado;
        set { if (SetProperty(ref _empleadoSeleccionado, value)) NotificarPeriodo(); }
    }

    private DateTime _desde;
    public DateTime Desde
    {
        get => _desde;
        set => SetProperty(ref _desde, value);
    }

    private DateTime _hasta;
    public DateTime Hasta
    {
        get => _hasta;
        set => SetProperty(ref _hasta, value);
    }

    protected override bool Validar(out string? error)
    {
        if (EsNucleo && NucleoSeleccionado is null)
        {
            error = "Seleccione el núcleo a liquidar.";
            return false;
        }

        if (EsEmpleado && EmpleadoSeleccionado is null)
        {
            error = "Seleccione el empleado a liquidar.";
            return false;
        }

        if (UsarRango && Hasta.Date < Desde.Date)
        {
            error = "La fecha de fin no puede ser anterior a la de inicio.";
            return false;
        }

        error = null;
        return true;
    }
}
