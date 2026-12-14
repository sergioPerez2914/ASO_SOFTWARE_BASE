using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class RespaldosViewModel : ViewModelBase
{
    private readonly RespaldoService _servicio;
    private bool _ocupado;
    private string _estado = "";
    private string _ultimaCopia = "";
    private string? _diagnostico;
    private IReadOnlyList<RegistroRespaldo> _filas = [];

    internal RespaldosViewModel(ISesionActual sesion)
    {
        _servicio = new RespaldoService(sesion);
        RespaldarAhora = new RelayCommand(async () => await RespaldarAsync(), Disponible);
        Actualizar = new RelayCommand(async () => await CargarAsync(), Disponible);
        AbrirCarpeta = new RelayCommand(Abrir, Disponible);
    }

    public bool PuedeVer => _servicio.PuedeAdministrar;
    private bool Disponible() => PuedeVer && !_ocupado;
    public ICommand RespaldarAhora { get; }
    public ICommand Actualizar { get; }
    public ICommand AbrirCarpeta { get; }
    public string Estado { get => _estado; private set => SetProperty(ref _estado, value); }
    public string UltimaCopia { get => _ultimaCopia; private set => SetProperty(ref _ultimaCopia, value); }
    public string? Diagnostico { get => _diagnostico; private set => SetProperty(ref _diagnostico, value); }
    public IReadOnlyList<RegistroRespaldo> Filas { get => _filas; private set => SetProperty(ref _filas, value); }

    internal Task CargarAsync() => EjecutarAsync(false);

    private Task RespaldarAsync() => EjecutarAsync(true);

    private async Task EjecutarAsync(bool respaldar)
    {
        if (!Disponible())
            return;
        _ocupado = true;
        Estado = respaldar ? "Generando y verificando el respaldo…" : "Consultando los respaldos…";
        CommandManager.InvalidateRequerySuggested();
        ResultadoRespaldo? resultado = null;
        try
        {
            if (respaldar)
                resultado = await _servicio.ManualAsync();
            if (!PuedeVer)
                return;
            Diagnostico = _servicio.DiagnosticoLocal();
            var historial = await _servicio.HistorialAsync();
            if (!PuedeVer)
                return;
            Filas = historial.Filas;
            UltimaCopia = historial.Ultimo is { } ultimo
                ? $"Último respaldo verificado · {ultimo.FechaLocal} · {ultimo.Tamano}"
                : "Aún no hay respaldos verificados.";
            Estado = resultado?.Mensaje ?? "";
        }
        catch (Exception)
        {
            Estado = resultado?.Mensaje ?? "No se pudo consultar el historial de respaldos. Revisa la conexión.";
        }
        finally
        {
            _ocupado = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private void Abrir()
    {
        if (!Disponible())
            return;
        try
        {
            var carpeta = _servicio.Carpeta;
            Directory.CreateDirectory(carpeta);
            Process.Start(new ProcessStartInfo(carpeta) { UseShellExecute = true });
        }
        catch (Exception)
        {
            Estado = "No se pudo abrir la carpeta de respaldos. Revisa la ruta y los permisos.";
        }
    }
}
