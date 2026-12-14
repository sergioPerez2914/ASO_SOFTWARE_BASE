using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Existencias de combustible y movimientos de recepción, traslado y ajuste.
/// </summary>
public sealed class CombustibleRecibidoViewModel : ViewModelBase
{
    private const int VistaSalidas = 2;
    private const int VistaEntradasPorAjuste = 3;

    private readonly IStockCombustibleDataSource _stockCombustible;
    private readonly IRecepcionMercanciaDataSource _recepciones;
    private readonly IEnumerable<ValeCombustible> _vales;

    public CombustibleRecibidoViewModel(IStockCombustibleDataSource stockCombustible,
                                        IRecepcionMercanciaDataSource recepciones,
                                        IEnumerable<ValeCombustible> vales,
                                        CombustibleService servicio, IServicioDialogo dialogos)
    {
        _stockCombustible = stockCombustible;
        _recepciones = recepciones;
        _vales = vales;

        CrearDepositoCommand = new RelayCommand(() => Operar(() =>
        {
            var editor = new DepositoCombustibleEditorViewModel();
            if (dialogos.MostrarEditor(editor))
                servicio.CrearDeposito(editor.Nombre, editor.Capacidad);
        }), () => servicio.PuedeAdministrarDepositos);
        TrasladarCommand = new RelayCommand(() => Operar(() =>
        {
            var editor = new TrasladoCombustibleEditorViewModel(CargarSaldos());
            if (dialogos.MostrarEditor(editor))
                servicio.RegistrarTraslado(editor.ObtenerTraslado());
        }), () => servicio.PuedeAdministrarDepositos && Saldos.Any(s => s.ExistenciaL > 0));
        RegistrarAjusteCommand = new RelayCommand(() =>
        {
            var editor = new AjusteCombustibleEditorViewModel(_stockCombustible.GetAll()
                .Where(s => s.Activo && s.Producto.HasValue).OrderBy(s => s.NombreVisible).ToArray(), servicio);
            if (dialogos.MostrarEditor(editor))
                VistaHistorial = editor.Tipo == TipoAjusteCombustible.Salida ? VistaSalidas : VistaEntradasPorAjuste;
        }, () => servicio.PuedeAdministrarDepositos && Saldos.Count > 0);

        AnularAjusteCommand = new RelayCommand<AjusteCombustible>(ajuste => Operar(() =>
        {
            var editor = new MotivoEditorViewModel("Anular ajuste de combustible",
                $"{ajuste.StockNombre} · {ajuste.VariacionTexto} · {ajuste.FechaTexto}");
            if (dialogos.MostrarEditor(editor))
                servicio.AnularAjuste(ajuste, editor.Motivo);
        }), servicio.PuedeAnularAjuste);

        Recargar();

        void Operar(Action operacion)
        {
            try { operacion(); }
            catch (InvalidOperationException ex) { dialogos.Informar("Combustible", ex.Message); }
        }
    }

    public ICommand CrearDepositoCommand { get; }
    public ICommand TrasladarCommand { get; }
    public ICommand RegistrarAjusteCommand { get; }
    public ICommand AnularAjusteCommand { get; }
    public ObservableCollection<FilaSalidaCombustible> Salidas { get; } = [];
    public ObservableCollection<AjusteCombustible> EntradasPorAjuste { get; } = [];

    private FilaSalidaCombustible? _salidaSeleccionada;
    public FilaSalidaCombustible? SalidaSeleccionada
    {
        get => _salidaSeleccionada;
        set => SetProperty(ref _salidaSeleccionada, value);
    }

    private AjusteCombustible? _entradaSeleccionada;
    public AjusteCombustible? EntradaSeleccionada
    {
        get => _entradaSeleccionada;
        set
        {
            if (SetProperty(ref _entradaSeleccionada, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    private int _vistaHistorial;
    public int VistaHistorial
    {
        get => _vistaHistorial;
        set => SetProperty(ref _vistaHistorial, value);
    }

    public ObservableCollection<RenglonCombustibleRecibido> Recibos { get; } = [];
    public ObservableCollection<StockCombustible> Saldos { get; } = [];
    public ObservableCollection<TrasladoCombustible> Traslados { get; } = [];

    private decimal _existenciaTotalL;
    public decimal ExistenciaTotalL
    {
        get => _existenciaTotalL;
        private set => SetProperty(ref _existenciaTotalL, value);
    }

    public string ExistenciaTotalTexto => $"{ExistenciaTotalL:N2} L";

    private List<StockCombustible> CargarSaldos() => _stockCombustible.GetAll()
        .Where(s => s.Activo && s.Producto == ProductoCombustible.Gasoil)
        .OrderBy(s => s.Clase != ClaseStockCombustible.Deposito).ThenBy(s => s.NombreVisible).ToList();

    public void Recargar()
    {
        var saldos = CargarSaldos();
        ExistenciaTotalL = saldos.Sum(s => s.ExistenciaL);
        OnPropertyChanged(nameof(ExistenciaTotalTexto));
        Saldos.Clear();
        foreach (var saldo in saldos)
            Saldos.Add(saldo);
        CommandManager.InvalidateRequerySuggested();

        Traslados.Clear();
        foreach (var traslado in _stockCombustible.ObtenerTraslados())
            Traslados.Add(traslado);

        var ajustes = _stockCombustible.ObtenerAjustes();
        var recepciones = _recepciones.GetAll().ToArray();
        var entradaAnterior = EntradaSeleccionada?.Id;
        EntradasPorAjuste.Clear();
        foreach (var ajuste in ajustes.Where(a => a.Tipo == TipoAjusteCombustible.Entrada))
            EntradasPorAjuste.Add(ajuste);
        EntradaSeleccionada = EntradasPorAjuste.FirstOrDefault(a => a.Id == entradaAnterior);

        var salidaAnterior = SalidaSeleccionada?.Ajuste?.Id;
        Salidas.Clear();
        foreach (var salida in FilaSalidaCombustible.CrearHistorial(_vales, Traslados, ajustes, recepciones)
                     .OrderByDescending(s => s.Fecha))
            Salidas.Add(salida);
        SalidaSeleccionada = salidaAnterior is { } id ? Salidas.FirstOrDefault(s => s.Ajuste?.Id == id) : null;

        Recibos.Clear();
        var renglones = recepciones
            .Where(r => r.Estado == EstadoRecepcionMercancia.Confirmada)
            .SelectMany(r => r.Lineas
                .Where(l => l.EsDiesel && l.CantidadRecibida > 0)
                .SelectMany(l => Renglones(r, l)))
            .OrderByDescending(x => x.Fecha);

        foreach (var renglon in renglones)
            Recibos.Add(renglon);
    }

    private static IEnumerable<RenglonCombustibleRecibido> Renglones(RecepcionMercancia r, RecepcionMercanciaLinea l)
    {
        var fecha = r.FechaConfirmacion ?? r.Fecha;
        var presentacion = l.Presentacion ?? "—";
        if (l.DestinosCombustible.Count == 0)
        {
            yield return new(fecha, presentacion, l.CantidadRecibida, l.StockCombustibleNombre, r.ProveedorNombre, r.OrdenCompraId);
            yield break;
        }
        foreach (var destino in l.DestinosCombustible)
            yield return new(fecha, presentacion, destino.Litros, destino.Nombre, r.ProveedorNombre, r.OrdenCompraId);
    }
}

/// <summary>Fila de solo lectura para la tabla de recepciones de diésel.</summary>
public sealed record RenglonCombustibleRecibido(
    DateTime Fecha, string Presentacion, decimal Litros, string Destino, string ProveedorNombre, int OrdenCompraId)
{
    public string FechaTexto => Fecha.ToString("dd/MM/yyyy");

    public string LitrosTexto => $"{Litros:N2} L";

    public string OrdenTexto => $"OC Nº {OrdenCompraId}";
}
