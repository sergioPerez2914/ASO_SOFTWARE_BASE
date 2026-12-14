using System;
using System.Collections.ObjectModel;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Alta y edición de un empleado propio.
/// La cédula identifica a la persona ante el CAM, así que se valida que no se repita.
/// </summary>
public sealed class EmpleadoEditorViewModel : CrudEditorViewModelBase<Empleado>
{
    private readonly Empleado _original;
    private readonly IEmpleadoDataSource _empleados;

    public EmpleadoEditorViewModel(Empleado original, IEmpleadoDataSource empleados)
    {
        _original = original;
        _empleados = empleados;

        Nombre = original.Nombre;
        Cedula = original.Cedula;
        Cargo = original.Cargo;
        Activo = original.Activo;
        _tipoNomina = original.TipoNomina;
        Frecuencia = original.Frecuencia;
        Sueldo = original.SueldoMensualUsd?.ToString() ?? string.Empty;
        Tarifa = original.TarifaToneladaUsd?.ToString() ?? string.Empty;
        Roles = Enum.GetValues<RolEmpleado>().Where(r => r != RolEmpleado.Ninguno)
            .Select(r => new OpcionRolEmpleado(r, original.Roles.HasFlag(r))).ToArray();

        CargosExistentes = new ObservableCollection<string>(
            empleados.GetAll()
                .Select(e => e.Cargo.Trim().ToUpperInvariant())
                .Where(c => c.Length > 0)
                .Distinct()
                .OrderBy(c => c, StringComparer.Ordinal));
    }

    public override string Titulo => _original.Id == 0 ? "Nuevo empleado" : $"Editar empleado Nº {_original.Id}";

    public ObservableCollection<string> CargosExistentes { get; }

    public TipoNomina[] TiposNomina { get; } = Enum.GetValues<TipoNomina>();
    public FrecuenciaNomina[] Frecuencias { get; } = Enum.GetValues<FrecuenciaNomina>();
    public OpcionRolEmpleado[] Roles { get; }
    public FrecuenciaNomina Frecuencia { get; set; }
    public string Sueldo { get; set; }
    public string Tarifa { get; set; }

    private TipoNomina _tipoNomina;
    public TipoNomina TipoNomina
    {
        get => _tipoNomina;
        set
        {
            if (SetProperty(ref _tipoNomina, value))
            {
                OnPropertyChanged(nameof(EsRegular));
                OnPropertyChanged(nameof(EsTemporal));
            }
        }
    }

    public bool EsRegular => TipoNomina == TipoNomina.Regular;
    public bool EsTemporal => !EsRegular;

    private string _nombre = string.Empty;
    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, value);
    }

    private string _cedula = string.Empty;
    public string Cedula
    {
        get => _cedula;
        set => SetProperty(ref _cedula, value);
    }

    private string _cargo = string.Empty;
    public string Cargo
    {
        get => _cargo;
        set => SetProperty(ref _cargo, value);
    }

    private bool _activo = true;
    public bool Activo
    {
        get => _activo;
        set => SetProperty(ref _activo, value);
    }

    protected override bool Validar(out string? error)
    {
        if (string.IsNullOrWhiteSpace(Nombre))
        {
            error = "Indique el nombre del empleado.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(Cedula))
        {
            error = "Indique la cédula del empleado.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(EsRegular ? Sueldo : Tarifa) &&
            LeerImporte(EsRegular ? Sueldo : Tarifa, EsRegular ? 2 : 6) is null)
        {
            error = "Indique un importe positivo con hasta dos decimales para el sueldo o seis para la tarifa.";
            return false;
        }

        var repetida = _empleados.GetAll()
            .Any(e => e.Id != _original.Id
                      && string.Equals(NormalizarCedula(e.Cedula), NormalizarCedula(Cedula), StringComparison.OrdinalIgnoreCase));

        if (repetida)
        {
            error = $"Ya existe un empleado con la cédula {Cedula.Trim()}.";
            return false;
        }

        error = null;
        return true;
    }

    private static string NormalizarCedula(string cedula) => cedula.Trim().Replace(" ", "").Replace("-", "");

    private static decimal? LeerImporte(string texto, int decimales) =>
        decimal.TryParse(texto, out var monto) && monto > 0 &&
        monto < (decimales == 2 ? 10_000_000_000_000_000m : 1_000_000_000_000m)
        && monto == Math.Round(monto, decimales) ? monto : null;

    public override Empleado ObtenerResultado() => new()
    {
        Id = _original.Id,
        Nombre = Nombre.Trim(),
        Cedula = Cedula.Trim(),
        Cargo = Cargo.Trim().ToUpperInvariant(),
        TipoNomina = TipoNomina,
        Frecuencia = Frecuencia,
        Roles = Roles.Where(r => r.Seleccionado).Aggregate(RolEmpleado.Ninguno, (roles, opcion) => roles | opcion.Rol),
        SueldoMensualUsd = EsRegular ? LeerImporte(Sueldo, 2) : _original.SueldoMensualUsd,
        TarifaToneladaUsd = EsRegular ? _original.TarifaToneladaUsd : LeerImporte(Tarifa, 6),
        Activo = Activo
    };
}

public sealed class OpcionRolEmpleado(RolEmpleado rol, bool seleccionado)
{
    public RolEmpleado Rol { get; } = rol;
    public string Nombre => Rol == RolEmpleado.Mecanico ? "Mecánico" : Rol.ToString();
    public bool Seleccionado { get; set; } = seleccionado;
}
