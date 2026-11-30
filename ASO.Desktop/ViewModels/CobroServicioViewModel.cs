using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Una fila del reporte: lo que una remesa con boleto cobra por el servicio. Los descuentos del
/// boleto son tarifas por tonelada, así que cada monto es tarifa × caña neta — el mismo cálculo
/// que muestra la ficha del boleto (<see cref="ConceptoBoleto"/>), para que las dos pantallas
/// nunca den cifras distintas.
/// </summary>
public sealed record FilaCobroServicio(
    int RemesaId,
    string BoletoNumero,
    DateTime Fecha,
    string FincaNombre,
    string Placa,
    decimal Toneladas,
    decimal Corte,
    decimal AlzaEmpuje,
    decimal Transporte,
    decimal Administracion)
{
    public decimal TotalServicio => Corte + AlzaEmpuje + Transporte + Administracion;

    public string FechaTexto => Fecha.ToString("dd/MM/yyyy");
    public string ToneladasTexto => $"{Toneladas:N2}";
    public string CorteTexto => $"{Corte:N2}";
    public string AlzaEmpujeTexto => $"{AlzaEmpuje:N2}";
    public string TransporteTexto => $"{Transporte:N2}";
    public string AdministracionTexto => $"{Administracion:N2}";
    public string TotalServicioTexto => $"{TotalServicio:N2}";
}

/// <summary>
/// Reportes · Cobro por Servicio: cuánto se le cobra al central por cada remesa cerrada, según
/// los descuentos que declara su boleto (tarifa × caña neta, ver <see cref="FilaCobroServicio"/>).
///
/// Es de solo lectura y no escribe nada: la cifra que aquí se cuadra contra el papel del central
/// es la que después se llevará a Cuentas por Cobrar, así que este reporte es el banco de pruebas
/// de ese monto antes de que mueva dinero.
/// </summary>
public sealed class CobroServicioViewModel : PantallaViewModelBase
{
    private const string TodasLasFincas = "Todas las fincas";

    private readonly IRemesaDataSource _remesas;
    private List<(DateTime Fecha, string FincaNombre)> _recibidasSinBoleto = [];

    public CobroServicioViewModel(Modulo modulo, Submodulo submodulo)
        : base(modulo, submodulo)
    {
        _remesas = DataSourceFactory.CrearRemesas();
        _dialogos = new ServicioDialogo();

        Filas = [];
        FilasView = CollectionViewSource.GetDefaultView(Filas);
        FilasView.Filter = FiltrarFila;

        Fincas = [TodasLasFincas];
        _fincaSeleccionada = TodasLasFincas;

        // Consultar el boleto no pide permiso, mismo criterio que el doble clic en Registro de
        // Operación: quien ve la remesa puede leer su papel.
        VerBoletoCommand = new RelayCommand(VerBoleto, () => FilaSeleccionada is not null);

        Cargar();
    }

    private readonly IServicioDialogo _dialogos;

    // --- Filtros ---

    public ObservableCollection<FilaCobroServicio> Filas { get; }
    public ICollectionView FilasView { get; }

    public ICommand VerBoletoCommand { get; }

    private FilaCobroServicio? _filaSeleccionada;
    public FilaCobroServicio? FilaSeleccionada
    {
        get => _filaSeleccionada;
        set => SetProperty(ref _filaSeleccionada, value);
    }

    public ObservableCollection<string> Fincas { get; }

    private string _fincaSeleccionada;
    public string FincaSeleccionada
    {
        get => _fincaSeleccionada;
        set
        {
            if (SetProperty(ref _fincaSeleccionada, value))
            {
                FilasView.Refresh();
                ActualizarIndicadores();
            }
        }
    }

    private DateTime? _fechaDesde;
    public DateTime? FechaDesde
    {
        get => _fechaDesde;
        set
        {
            if (SetProperty(ref _fechaDesde, value))
            {
                FilasView.Refresh();
                ActualizarIndicadores();
            }
        }
    }

    private DateTime? _fechaHasta;
    public DateTime? FechaHasta
    {
        get => _fechaHasta;
        set
        {
            if (SetProperty(ref _fechaHasta, value))
            {
                FilasView.Refresh();
                ActualizarIndicadores();
            }
        }
    }

    private string _textoBusqueda = string.Empty;
    public string TextoBusqueda
    {
        get => _textoBusqueda;
        set
        {
            if (SetProperty(ref _textoBusqueda, value))
            {
                FilasView.Refresh();
                ActualizarIndicadores();
            }
        }
    }

    // --- Indicadores del reporte (mirando lo filtrado, no todo el histórico) ---

    private string _totalServicioTexto = "0,00";
    public string TotalServicioTexto
    {
        get => _totalServicioTexto;
        private set => SetProperty(ref _totalServicioTexto, value);
    }

    private string _toneladasTexto = "0,00";
    public string ToneladasTexto
    {
        get => _toneladasTexto;
        private set => SetProperty(ref _toneladasTexto, value);
    }

    private string _remesasTexto = "0";
    public string RemesasTexto
    {
        get => _remesasTexto;
        private set => SetProperty(ref _remesasTexto, value);
    }

    private string _sinBoletoTexto = "0";
    public string SinBoletoTexto
    {
        get => _sinBoletoTexto;
        private set => SetProperty(ref _sinBoletoTexto, value);
    }

    /// <summary>Reporte de solo lectura: recargar es recalcularlo entero.</summary>
    public override void Recargar() => Cargar();

    /// <summary>
    /// Doble clic sobre la fila: la misma ficha del boleto que se abre en Registro de Operación.
    /// Se busca la remesa fresca por Id en vez de guardarla en la fila: la fila es un retrato del
    /// momento de la carga, y el papel que se abre debe ser el que está en la base ahora.
    /// </summary>
    private void VerBoleto()
    {
        if (FilaSeleccionada is not { } fila)
            return;

        if (_remesas.GetById(fila.RemesaId) is not { Boleto: not null } remesa)
        {
            _dialogos.Informar("Boleto del central",
                $"La remesa Nº {fila.RemesaId} todavía no tiene boleto cargado.");
            return;
        }

        _dialogos.MostrarEditor(new DetalleBoletoViewModel(remesa));
    }

    private void Cargar()
    {
        Filas.Clear();

        var recibidas = _remesas.GetAll()
            .Where(r => r.Estado == EstadoRemesa.Recibida)
            .ToList();

        foreach (var r in recibidas.Where(r => r.TieneBoleto)
                     .OrderByDescending(r => r.LlegadaCentral ?? r.FechaCreacion))
        {
            var boleto = r.Boleto!;
            var neto = r.PesoNetoT ?? 0m;

            Filas.Add(new FilaCobroServicio(
                r.Id,
                boleto.NumeroTexto,
                r.LlegadaCentral ?? r.FechaCreacion,
                r.FincaNombre,
                r.VehiculoPlaca,
                neto,
                boleto.DescuentoCorte * neto,
                boleto.DescuentoAlzaEmpuje * neto,
                boleto.DescuentoTransporte * neto,
                boleto.DescuentoAdministracion * neto));
        }

        // Recibidas sin boleto: dinero del servicio que todavía no se puede cobrar porque falta
        // el papel. Se cuentan aparte para que el hueco se vea en vez de desaparecer del reporte.
        _recibidasSinBoleto = [.. recibidas
            .Where(r => !r.TieneBoleto)
            .Select(r => (r.LlegadaCentral ?? r.FechaCreacion, r.FincaNombre))];

        RecargarFincas(recibidas.Select(r => r.FincaNombre));
        ActualizarIndicadores();
    }

    /// <summary>
    /// Las fincas del filtro salen de los datos, no del catálogo: solo interesan las que tienen
    /// remesas recibidas. Si la elegida ya no existe tras recargar, se vuelve a "todas".
    /// </summary>
    private void RecargarFincas(IEnumerable<string> nombres)
    {
        var seleccion = FincaSeleccionada;

        Fincas.Clear();
        Fincas.Add(TodasLasFincas);
        foreach (var nombre in nombres.Where(n => n.Length > 0).Distinct().Order())
            Fincas.Add(nombre);

        FincaSeleccionada = Fincas.Contains(seleccion) ? seleccion : TodasLasFincas;
    }

    private bool FiltrarFila(object obj)
    {
        if (obj is not FilaCobroServicio fila)
            return false;

        if (!EnFiltros(fila.Fecha, fila.FincaNombre))
            return false;

        var texto = TextoBusqueda.Trim();
        return string.IsNullOrWhiteSpace(texto)
            || fila.FincaNombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
            || fila.BoletoNumero.Contains(texto, StringComparison.OrdinalIgnoreCase)
            || fila.Placa.Contains(texto, StringComparison.OrdinalIgnoreCase)
            || fila.RemesaId.ToString().Contains(texto, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Fecha y finca, lo común entre las filas y las recibidas sin boleto.</summary>
    private bool EnFiltros(DateTime fecha, string finca)
    {
        if (FechaDesde is { } desde && fecha.Date < desde.Date)
            return false;
        if (FechaHasta is { } hasta && fecha.Date > hasta.Date)
            return false;
        return FincaSeleccionada == TodasLasFincas || finca == FincaSeleccionada;
    }

    private void ActualizarIndicadores()
    {
        var visibles = FilasView.Cast<FilaCobroServicio>().ToList();

        TotalServicioTexto = $"{visibles.Sum(f => f.TotalServicio):N2}";
        ToneladasTexto = $"{visibles.Sum(f => f.Toneladas):N2}";
        RemesasTexto = visibles.Count.ToString();
        SinBoletoTexto = _recibidasSinBoleto.Count(r => EnFiltros(r.Fecha, r.FincaNombre)).ToString();
    }
}