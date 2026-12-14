using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Configuration;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Administración del sistema: los usuarios del núcleo con sus permisos, la ficha del propio
/// núcleo, y el catálogo de zafras (temporadas de cosecha).
///
/// Los permisos NO son una pestaña aparte. Eran un CRUD de ajustes sueltos, y obligaba a trabajar
/// al revés: para saber qué podía hacer alguien había que recordar qué trae su rol y cruzarlo con
/// filas dispersas. Ahora al seleccionar un usuario se ven todos sus permisos al lado
/// (<see cref="PermisosDeUsuarioViewModel"/>), que es como se piensa la pregunta.
/// </summary>
public sealed class AdministracionViewModel : PantallaViewModelBase
{
    public const string VistaNucleo = "Nucleo";
    public const string VistaUsuarios = "Usuarios";
    public const string VistaZafra = "Zafra";
    public const string VistaBitacora = "Bitacora";
    public const string VistaRespaldos = "Respaldos";

    private readonly IServicioDialogo _dialogos;

    /// <summary>
    /// Para poder deshacer un cambio de selección: si el usuario declina descartar sus cambios,
    /// hay que devolver la grilla a donde estaba, y para entonces ya se movió.
    /// </summary>
    private Models.Usuario? _usuarioMostrado;
    private bool _restaurandoSeleccion;

    public AdministracionViewModel(Modulo modulo)
        : this(modulo, new ServicioDialogo(), SesionActual.Instancia)
    {
    }

    private AdministracionViewModel(Modulo modulo, IServicioDialogo dialogos, ISesionActual sesion)
        : base(modulo)
    {
        _dialogos = dialogos;

        Nucleo = new DatosNucleoViewModel(
            DataSourceFactory.CrearOrganizaciones(), dialogos, sesion, DataSourceFactory.TasaBcv);
        _ = Nucleo.CargarTasaAsync();
        Usuarios = new UsuariosCrudViewModel(DataSourceFactory.CrearUsuarios(), dialogos, sesion);
        PermisosDeUsuario = new PermisosDeUsuarioViewModel(
            DataSourceFactory.CrearPermisosUsuario(), dialogos, sesion);
        Zafras = new ZafraCrudViewModel(DataSourceFactory.CrearZafras(), dialogos, sesion);
        Bitacora = new BitacoraViewModel(sesion);
        Respaldos = new RespaldosViewModel(sesion);

        Usuarios.PropertyChanged += OnUsuarioSeleccionado;

        CambiarVistaCommand = new RelayCommand<string>(vista => VistaActual = vista);
    }

    public DatosNucleoViewModel Nucleo { get; }
    public UsuariosCrudViewModel Usuarios { get; }
    public PermisosDeUsuarioViewModel PermisosDeUsuario { get; }
    public ZafraCrudViewModel Zafras { get; }
    public BitacoraViewModel Bitacora { get; }
    public RespaldosViewModel Respaldos { get; }

    /// <summary>
    /// El panel de permisos sigue a la selección del padrón. Si hay cambios sin guardar se
    /// pregunta antes de descartarlos; al declinar se devuelve la selección a su sitio.
    /// </summary>
    private void OnUsuarioSeleccionado(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Usuarios.SelectedItem) || _restaurandoSeleccion)
            return;

        var nuevo = Usuarios.SelectedItem;
        if (ReferenceEquals(nuevo, _usuarioMostrado))
            return;

        if (PermisosDeUsuario.HayCambios
            && !_dialogos.Confirmar(
                "Cambios sin guardar",
                $"Hay permisos modificados de {PermisosDeUsuario.Usuario?.NombreUsuario} que no se han guardado. ¿Descartarlos?"))
        {
            _restaurandoSeleccion = true;
            Usuarios.SelectedItem = _usuarioMostrado;
            _restaurandoSeleccion = false;
            return;
        }

        _usuarioMostrado = nuevo;
        PermisosDeUsuario.Cargar(nuevo);
    }

    /// <summary>
    /// Relee el padrón de usuarios y vuelve a apuntar el panel de permisos al mismo usuario.
    ///
    /// Va con la guarda <c>_restaurandoSeleccion</c> puesta porque la recarga trae instancias
    /// NUEVAS: sin ella, <see cref="OnUsuarioSeleccionado"/> creería que se cambió de fila y
    /// ofrecería descartar los permisos que se estén editando. La ficha del núcleo no se toca —
    /// es un formulario de una sola fila y recargarlo pisaría lo que se está escribiendo.
    /// </summary>
    public override void Recargar()
    {
        var idMostrado = _usuarioMostrado?.Id;

        _restaurandoSeleccion = true;
        Usuarios.Recargar();
        _restaurandoSeleccion = false;

        _usuarioMostrado = idMostrado is { } id
            ? Usuarios.Items.FirstOrDefault(u => u.Id == id)
            : null;

        // Un panel con cambios a medio hacer no se pisa; se recarga cuando ya se guardaron.
        if (!PermisosDeUsuario.HayCambios)
            PermisosDeUsuario.Cargar(_usuarioMostrado);

        Zafras.Recargar();
        _ = Nucleo.CargarTasaAsync();
        if (MostrarBitacora)
            _ = Bitacora.CargarAsync();
        if (MostrarRespaldos)
            _ = Respaldos.CargarAsync();
    }

    private string _vistaActual = VistaUsuarios;
    public string VistaActual
    {
        get => _vistaActual;
        set
        {
            // Notifica todas: enumerar aqui un OnPropertyChanged por cada Mostrar… es
            // la lista que se queda corta el dia que se agrega un padron mas.
            if ((value == VistaBitacora && !Bitacora.PuedeVer) ||
                (value == VistaRespaldos && !Respaldos.PuedeVer) ||
                !SetProperty(ref _vistaActual, value))
                return;
            OnTodasLasPropiedadesCambiaron();
            if (MostrarBitacora)
                _ = Bitacora.CargarAsync();
            if (MostrarRespaldos)
                _ = Respaldos.CargarAsync();
        }
    }

    public bool MostrarNucleo => VistaActual == VistaNucleo;
    public bool MostrarUsuarios => VistaActual == VistaUsuarios;
    public bool MostrarZafra => VistaActual == VistaZafra;
    public bool MostrarBitacora => VistaActual == VistaBitacora && Bitacora.PuedeVer;
    public bool MostrarRespaldos => VistaActual == VistaRespaldos && Respaldos.PuedeVer;
    public bool EsBitacora { get => MostrarBitacora; set { if (value) VistaActual = VistaBitacora; } }
    public bool EsRespaldos { get => MostrarRespaldos; set { if (value) VistaActual = VistaRespaldos; } }

    /// <summary>
    /// Las dos pestanas, enlazadas en DOS VIAS al IsChecked de su boton. Antes la seleccion
    /// viajaba solo de la vista al ViewModel por Command, con IsChecked="True" a fuego en la
    /// primera: si algo cambiaba VistaActual desde el codigo, los botones no se enteraban.
    ///
    /// El setter solo actua al marcar: al desmarcar ya hay otro boton del grupo encendiendose.
    /// </summary>
    public bool EsUsuarios
    {
        get => MostrarUsuarios;
        set { if (value) VistaActual = VistaUsuarios; }
    }

    public bool EsNucleo
    {
        get => MostrarNucleo;
        set { if (value) VistaActual = VistaNucleo; }
    }

    public bool EsZafra
    {
        get => MostrarZafra;
        set { if (value) VistaActual = VistaZafra; }
    }

    public ICommand CambiarVistaCommand { get; }
}
