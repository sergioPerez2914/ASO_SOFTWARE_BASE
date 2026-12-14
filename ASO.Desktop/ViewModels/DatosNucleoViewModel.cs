using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Los datos del núcleo donde está instalado el sistema. No es un padrón: una instalación
/// atiende a un solo núcleo, que nace en el primer arranque. Aquí se actualizan su C.O.D.
/// y los datos del emisor que figuran en las facturas al ingenio.
///
/// Al guardar se refresca <see cref="Ambito"/>: los documentos siguientes deben llevar el
/// código nuevo sin esperar a que el usuario vuelva a entrar.
/// </summary>
public sealed class DatosNucleoViewModel : ViewModelBase
{
    private readonly IOrganizacionDataSource _organizaciones;
    private readonly IServicioDialogo _dialogos;
    private readonly ISesionActual _sesion;
    private readonly TasaBcvService _tasas;

    public DatosNucleoViewModel(IOrganizacionDataSource organizaciones,
                                IServicioDialogo dialogos,
                                ISesionActual sesion,
                                TasaBcvService tasas)
    {
        _organizaciones = organizaciones;
        _dialogos = dialogos;
        _sesion = sesion;
        _tasas = tasas;

        PuedeEditar = sesion.Puede(Permisos.Nucleo.Editar);

        if (Ambito.Actual is { } nucleo)
        {
            _codigo = nucleo.Codigo;
            _codigoCam = nucleo.CodigoCam;
            _nombre = nucleo.Nombre;
            _razonSocial = nucleo.RazonSocial;
            _rif = nucleo.Rif;
            _direccionFiscal = nucleo.DireccionFiscal;
            _telefono = nucleo.Telefono;
        }

        GuardarCommand = new RelayCommand(Guardar, () => PuedeEditar);
        ActualizarTasaCommand = new RelayCommand(() => _ = ActualizarTasaAsync(),
            () => PuedeEditar && !_actualizandoTasa);
        RegistrarTasaRespaldadaCommand = new RelayCommand(() => _ = RegistrarTasaRespaldadaAsync(),
            () => PuedeEditar && !_actualizandoTasa);
    }

    public bool PuedeEditar { get; }

    public ICommand GuardarCommand { get; }
    public ICommand ActualizarTasaCommand { get; }
    public ICommand RegistrarTasaRespaldadaCommand { get; }

    private DateTime? _fechaTasaRespaldada = DateTime.Today;
    public DateTime? FechaTasaRespaldada { get => _fechaTasaRespaldada; set => SetProperty(ref _fechaTasaRespaldada, value); }
    private string _valorTasaRespaldada = string.Empty;
    public string ValorTasaRespaldada { get => _valorTasaRespaldada; set => SetProperty(ref _valorTasaRespaldada, value); }
    private string _respaldoTasa = string.Empty;
    public string RespaldoTasa { get => _respaldoTasa; set => SetProperty(ref _respaldoTasa, value); }

    private async Task RegistrarTasaRespaldadaAsync()
    {
        if (_actualizandoTasa || !_sesion.Puede(Permisos.Nucleo.Editar))
            return;
        if (FechaTasaRespaldada is not { } fecha || !decimal.TryParse(ValorTasaRespaldada, out var valor))
        {
            _dialogos.Informar("Tasa BCV por fecha", "Completa la fecha, la tasa en Bs. por USD y la referencia del respaldo.");
            return;
        }

        _actualizandoTasa = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            var tasa = await _tasas.RegistrarTasaRespaldadaAsync(DateOnly.FromDateTime(fecha), valor, RespaldoTasa, _sesion);
            _dialogos.Informar("Tasa respaldada guardada", tasa.Texto);
            ValorTasaRespaldada = string.Empty;
            RespaldoTasa = string.Empty;
        }
        catch (Exception ex)
        {
            _dialogos.Informar("No se pudo guardar la tasa", ex.Message);
        }
        finally
        {
            _actualizandoTasa = false;
            CommandManager.InvalidateRequerySuggested();
            await CargarTasaAsync();
        }
    }

    private bool _actualizandoTasa;
    private int _lecturaTasa;
    private string _tasaBcvTexto = "Consultando tasa BCV…";
    public string TasaBcvTexto
    {
        get => _tasaBcvTexto;
        private set => SetProperty(ref _tasaBcvTexto, value);
    }

    internal async Task CargarTasaAsync()
    {
        if (Ambito.OrganizacionId is not { } organizacionId)
            return;

        var lectura = ++_lecturaTasa;
        try
        {
            var tasa = await _tasas.TextoActualAsync(organizacionId);
            if (lectura == _lecturaTasa && Ambito.OrganizacionId == organizacionId && !_actualizandoTasa)
                TasaBcvTexto = tasa ?? "Sin tasa BCV guardada.";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (lectura == _lecturaTasa && Ambito.OrganizacionId == organizacionId && !_actualizandoTasa)
                TasaBcvTexto = "Tasa BCV no disponible.";
        }
    }

    private async Task ActualizarTasaAsync()
    {
        if (_actualizandoTasa || !_sesion.Puede(Permisos.Nucleo.Editar) || Ambito.OrganizacionId is not { } organizacionId)
            return;

        _actualizandoTasa = true;
        _lecturaTasa++;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            var tasa = await _tasas.ActualizarAsync(organizacionId);
            if (Ambito.OrganizacionId == organizacionId)
                TasaBcvTexto = tasa.Texto;
        }
        catch (Exception ex)
        {
            if (Ambito.OrganizacionId == organizacionId)
                _dialogos.Informar("No se pudo actualizar la tasa BCV", ex.Message);
        }
        finally
        {
            _actualizandoTasa = false;
            CommandManager.InvalidateRequerySuggested();
            await CargarTasaAsync();
        }
    }

    private string _codigo = string.Empty;
    public string Codigo
    {
        get => _codigo;
        set => SetProperty(ref _codigo, value);
    }

    private string _codigoCam = string.Empty;
    public string CodigoCam
    {
        get => _codigoCam;
        set => SetProperty(ref _codigoCam, value);
    }

    private string _nombre = string.Empty;
    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, value);
    }

    private string _razonSocial = string.Empty;
    public string RazonSocial
    {
        get => _razonSocial;
        set => SetProperty(ref _razonSocial, value);
    }

    private string _rif = string.Empty;
    public string Rif
    {
        get => _rif;
        set => SetProperty(ref _rif, value);
    }

    private string _direccionFiscal = string.Empty;
    public string DireccionFiscal
    {
        get => _direccionFiscal;
        set => SetProperty(ref _direccionFiscal, value);
    }

    private string _telefono = string.Empty;
    public string Telefono
    {
        get => _telefono;
        set => SetProperty(ref _telefono, value);
    }

    private void Guardar()
    {
        if (Ambito.Actual is not { } actual)
            return;

        if (string.IsNullOrWhiteSpace(Codigo) || string.IsNullOrWhiteSpace(CodigoCam)
            || string.IsNullOrWhiteSpace(Nombre))
        {
            _dialogos.Informar("Datos incompletos",
                "El código interno, el C.O.D y el nombre del núcleo son obligatorios.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(Rif) && Services.Rif.Error(Rif) is { } errorRif)
        {
            _dialogos.Informar("RIF no válido", errorRif);
            return;
        }

        var actualizado = actual.Clonar();
        actualizado.Codigo = Codigo.Trim().ToUpperInvariant();
        actualizado.CodigoCam = CodigoCam.Trim().ToUpperInvariant();
        actualizado.Nombre = Nombre.Trim();
        actualizado.RazonSocial = RazonSocial.Trim();
        actualizado.Rif = Services.Rif.Normalizar(Rif) ?? string.Empty;
        actualizado.DireccionFiscal = DireccionFiscal.Trim();
        actualizado.Telefono = Telefono.Trim();

        try
        {
            _organizaciones.Update(actualizado);
            Ambito.Actualizar(actualizado);

            Codigo = actualizado.Codigo;
            CodigoCam = actualizado.CodigoCam;
            Nombre = actualizado.Nombre;
            RazonSocial = actualizado.RazonSocial;
            Rif = actualizado.Rif;
            DireccionFiscal = actualizado.DireccionFiscal;
            Telefono = actualizado.Telefono;

            _dialogos.Informar("Núcleo actualizado",
                "Los cambios se guardaron correctamente.");
        }
        catch (Exception ex)
        {
            _dialogos.Informar("No se pudo guardar", ex.Message);
        }
    }
}
