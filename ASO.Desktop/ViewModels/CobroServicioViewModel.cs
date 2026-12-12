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
/// Importes facturados o estimados para una remesa con boleto.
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
    ServiciosPropios? Servicios = null,
    string? ErrorCobro = null)
{
    public decimal TotalServicio => Corte + AlzaEmpuje + Transporte;

    public string FechaTexto => Fecha.ToString("dd/MM/yyyy");
    public string ToneladasTexto => $"{Toneladas:N3}";
    public string CorteTexto => TextoMonto(Corte, ServiciosPropios.Corte);
    public string AlzaEmpujeTexto => TextoMonto(AlzaEmpuje, ServiciosPropios.AlzaEmpuje);
    public string TransporteTexto => TextoMonto(Transporte, ServiciosPropios.Transporte);
    public string TotalServicioTexto => Servicios switch
    {
        null => "Pendiente de revisión",
        ServiciosPropios.Ninguno => CobroRemesa.SinServicios,
        _ => ErrorCobro is null ? $"{TotalServicio:N2}" : "Pendiente de datos"
    };

    private string TextoMonto(decimal monto, ServiciosPropios servicio) =>
        ErrorCobro is null && Servicios?.HasFlag(servicio) == true ? $"{monto:N2}" : "—";
}

/// <summary>
/// Reportes · Cobro por Servicio: usa la factura emitida o el estimado por servicios propios.
/// </summary>
public sealed class CobroServicioViewModel : PantallaViewModelBase
{
    private const string TodasLasFincas = "Todas las fincas";

    private readonly IRemesaDataSource _remesas;
    private readonly TarifaService _tarifas;
    private readonly NucleoColaboradorService _colaboradores;
    private readonly IFacturaClienteDataSource _facturas;
    private List<(DateTime Fecha, string FincaNombre)> _recibidasSinBoleto = [];

    public CobroServicioViewModel(Modulo modulo, Submodulo submodulo)
        : base(modulo, submodulo)
    {
        _remesas = DataSourceFactory.CrearRemesas();
        _tarifas = new TarifaService(DataSourceFactory.CrearTarifas(), SesionActual.Instancia);
        _colaboradores = new NucleoColaboradorService(DataSourceFactory.CrearNucleosColaboradores(), SesionActual.Instancia);
        _facturas = DataSourceFactory.CrearFacturasCliente();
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

        if (_remesas.GetById(fila.RemesaId) is not { TieneBoleto: true } remesa)
        {
            _dialogos.Informar("Boleto del central",
                $"La remesa Nº {fila.RemesaId} todavía no tiene boleto cargado.");
            return;
        }

        if (remesa.VersionPesaje.HasValue)
            _dialogos.MostrarEditor(new DetalleBoletosPesajeViewModel(remesa, _remesas, SesionActual.Instancia, _dialogos));
        else
            _dialogos.MostrarEditor(new DetalleBoletoViewModel(remesa));
    }

    private void Cargar()
    {
        Filas.Clear();

        var recibidas = _remesas.GetAll()
            .Where(r => r.Estado == EstadoRemesa.Recibida)
            .ToList();
        var facturas = _facturas.GetAll().ToDictionary(f => f.Id);

        foreach (var r in recibidas.Where(r => r.TieneBoleto)
                     .OrderByDescending(r => r.LlegadaCentral ?? r.FechaCreacion))
        {
            var factura = r.FacturaClienteId is { } id ? facturas.GetValueOrDefault(id) : null;
            Filas.Add(CrearFila(r, factura));
        }

        // Recibidas sin boleto: dinero del servicio que todavía no se puede cobrar porque falta
        // el papel. Se cuentan aparte para que el hueco se vea en vez de desaparecer del reporte.
        _recibidasSinBoleto = [.. recibidas
            .Where(r => !r.TieneBoleto)
            .Select(r => (r.LlegadaCentral ?? r.FechaCreacion, r.FincaNombre))];

        RecargarFincas(recibidas.Select(r => r.FincaNombre));
        ActualizarIndicadores();
    }

    private FilaCobroServicio CrearFila(Remesa remesa, FacturaCliente? factura)
    {
        var fecha = remesa.LlegadaCentral ?? remesa.FechaCreacion;
        var neto = remesa.PesoNetoT ?? 0m;
        var fila = new FilaCobroServicio(remesa.Id, remesa.ReferenciaBoleto, fecha, remesa.FincaNombre,
            remesa.VehiculoPlaca, neto, 0m, 0m, 0m);
        if (factura is not null)
        {
            var lineas = factura.Lineas.Where(l => l.RemesaId == remesa.Id).ToArray();
            var hechos = CobroRemesa.Prestadores(remesa)
                .Where(p => lineas.Any(l => l.Servicio == p.Servicio))
                .Aggregate(ServiciosPropios.Ninguno, (s, p) => s | p.Indicador);
            return fila with
            {
                Servicios = hechos,
                Corte = lineas.Where(l => l.Servicio == ServicioZafra.Corte).Sum(l => l.Monto),
                AlzaEmpuje = lineas.Where(l => l.Servicio == ServicioZafra.AlzaEmpuje).Sum(l => l.Monto),
                Transporte = lineas.Where(l => l.Servicio == ServicioZafra.Transporte).Sum(l => l.Monto)
            };
        }

        var servicios = _colaboradores.ResolverServiciosPropios(remesa);
        if (servicios is null)
            return fila with { ErrorCobro = CobroRemesa.RequiereRevision };
        fila = fila with { Servicios = servicios };
        try
        {
            var cobros = _tarifas.CalcularCobroPorServicio(remesa, neto, CobroRemesa.FechaTarifa(remesa), servicios.Value);
            return fila with
            {
                Corte = cobros.Where(c => c.Servicio == ServicioZafra.Corte).Sum(c => c.Monto),
                AlzaEmpuje = cobros.Where(c => c.Servicio == ServicioZafra.AlzaEmpuje).Sum(c => c.Monto),
                Transporte = cobros.Where(c => c.Servicio == ServicioZafra.Transporte).Sum(c => c.Monto)
            };
        }
        catch (InvalidOperationException ex)
        {
            return fila with { ErrorCobro = ex.Message };
        }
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
        ToneladasTexto = $"{visibles.Sum(f => f.Toneladas):N3}";
        RemesasTexto = visibles.Count.ToString();
        SinBoletoTexto = _recibidasSinBoleto.Count(r => EnFiltros(r.Fecha, r.FincaNombre)).ToString();
    }
}
