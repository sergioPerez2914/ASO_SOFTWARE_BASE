using System.Text.Json;
using System.Windows.Input;
using ASO.Desktop.BD;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.ViewModels;

public sealed record CampoAuditoria(string Campo, string? Antes, string? Despues);

public sealed class BitacoraViewModel : ViewModelBase
{
    private const int TamanoPagina = 50;
    private readonly ISesionActual _sesion;
    private int _pagina;
    private bool _haySiguiente;
    private bool _ocupado;
    private string _estado = "";
    private string _busqueda = "";
    private string _usuario = "";
    private string _accion = "Todas";
    private DateTime? _desde;
    private DateTime? _hasta;
    private IReadOnlyList<RegistroAuditoria> _filas = [];
    private IReadOnlyList<CampoAuditoria> _campos = [];
    private RegistroAuditoria? _seleccion;
    private Filtros _filtros = new("", "", "Todas", null, null);

    private sealed record Filtros(string Busqueda, string Usuario, string Accion, DateTime? DesdeUtc, DateTime? HastaUtc);

    internal BitacoraViewModel(ISesionActual sesion)
    {
        _sesion = sesion;
        Buscar = new RelayCommand(async () => await BuscarAsync(), Disponible);
        Anterior = new RelayCommand(async () => await CargarAsync(_pagina - 1), () => Disponible() && _pagina > 0);
        Siguiente = new RelayCommand(async () => await CargarAsync(_pagina + 1), () => Disponible() && _haySiguiente);
    }

    public bool PuedeVer => _sesion.UsuarioActual?.Rol is Rol.AdministradorNucleo or Rol.Desarrollador
        && Ambito.EstaFijado;
    private bool Disponible() => PuedeVer && !_ocupado;

    public ICommand Buscar { get; }
    public ICommand Anterior { get; }
    public ICommand Siguiente { get; }
    public string Busqueda { get => _busqueda; set => SetProperty(ref _busqueda, value); }
    public string Usuario { get => _usuario; set => SetProperty(ref _usuario, value); }
    public string Accion { get => _accion; set => SetProperty(ref _accion, value); }
    public DateTime? Desde { get => _desde; set => SetProperty(ref _desde, value); }
    public DateTime? Hasta { get => _hasta; set => SetProperty(ref _hasta, value); }
    public IReadOnlyList<string> Acciones { get; } = ["Todas", "Alta", "Modificación", "Baja"];
    public string Estado { get => _estado; private set => SetProperty(ref _estado, value); }
    public IReadOnlyList<RegistroAuditoria> Filas { get => _filas; private set => SetProperty(ref _filas, value); }
    public IReadOnlyList<CampoAuditoria> Campos { get => _campos; private set => SetProperty(ref _campos, value); }

    public RegistroAuditoria? Seleccion
    {
        get => _seleccion;
        set
        {
            if (!SetProperty(ref _seleccion, value))
                return;
            try
            {
                Campos = value is null ? [] : JsonSerializer.Deserialize<CampoAuditoria[]>(value.Detalle) ?? [];
            }
            catch (JsonException)
            {
                Campos = [new CampoAuditoria("No se pudo leer el detalle de este registro", null, null)];
            }
        }
    }

    private async Task BuscarAsync()
    {
        if (!Disponible())
            return;
        if (Desde?.Date > Hasta?.Date)
        {
            Estado = "La fecha inicial debe ser anterior o igual a la final.";
            return;
        }
        var hasta = Hasta is { } fecha && fecha.Date < DateTime.MaxValue.Date
            ? fecha.Date.AddDays(1).ToUniversalTime()
            : (DateTime?)null;
        _filtros = new Filtros(Busqueda.Trim(), Usuario.Trim(), Accion, Desde?.Date.ToUniversalTime(), hasta);
        await CargarAsync(0);
    }

    internal async Task CargarAsync() => await CargarAsync(_pagina);

    private async Task CargarAsync(int pagina)
    {
        if (!Disponible() || pagina < 0)
            return;
        var nucleo = Ambito.Exigir();
        var actor = _sesion.UsuarioActual;
        var filtros = _filtros;
        _ocupado = true;
        Estado = "Consultando la bitácora…";
        CommandManager.InvalidateRequerySuggested();
        try
        {
            await using var db = new AsoDbContext(nucleo);
            var consulta = db.RegistrosAuditoria.AsNoTracking();
            if (filtros.DesdeUtc is { } desde)
                consulta = consulta.Where(r => r.FechaUtc >= desde);
            if (filtros.HastaUtc is { } hasta)
                consulta = consulta.Where(r => r.FechaUtc < hasta);
            if (filtros.Accion != "Todas")
                consulta = consulta.Where(r => r.Accion == filtros.Accion);
            if (filtros.Usuario.Length > 0)
                consulta = consulta.Where(r => r.UsuarioNombre.Contains(filtros.Usuario));
            if (filtros.Busqueda.Length > 0)
                consulta = consulta.Where(r => r.Entidad.Contains(filtros.Busqueda) || r.Registro.Contains(filtros.Busqueda));

            var filas = await consulta.OrderByDescending(r => r.FechaUtc).ThenByDescending(r => r.Id)
                .Skip(pagina * TamanoPagina).Take(TamanoPagina + 1).ToListAsync();
            if (!PuedeVer || Ambito.OrganizacionId != nucleo || !ReferenceEquals(actor, _sesion.UsuarioActual))
                return;

            _pagina = pagina;
            _haySiguiente = filas.Count > TamanoPagina;
            var seleccionado = Seleccion?.Id;
            Filas = filas.Take(TamanoPagina).ToList();
            Seleccion = Filas.FirstOrDefault(r => r.Id == seleccionado);
            Estado = Filas.Count == 0 ? "No hay movimientos que coincidan con los filtros."
                : $"Página {pagina + 1} · {Filas.Count} registros";
        }
        catch (Exception)
        {
            Estado = "No se pudo consultar la bitácora. Comprueba la conexión e intenta actualizar.";
        }
        finally
        {
            _ocupado = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}
