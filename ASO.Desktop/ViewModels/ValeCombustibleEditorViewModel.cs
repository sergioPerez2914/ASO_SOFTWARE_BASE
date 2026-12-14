using System;
using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Alta/edición de un vale de combustible (solo en borrador).
///
/// La etiqueta y la ayuda del campo de lectura cambian según el activo elegido: en transporte
/// se pide odómetro y en máquinas horómetro. Mostrar la última lectura conocida evita el error
/// más común del despacho, que es teclear una lectura por debajo de la anterior.
/// </summary>
public sealed class ValeCombustibleEditorViewModel : CrudEditorViewModelBase<ValeCombustible>
{
    private readonly ValeCombustible _original;

    public ValeCombustibleEditorViewModel(ValeCombustible original,
                                          IStockCombustibleDataSource stockCombustible,
                                          IActivoFlotaDataSource activos)
    {
        _original = original;

        Activos = activos.GetAll().Where(a => a.Tipo != TipoActivo.Remolque).OrderBy(a => a.Codigo).ToList();

        Fecha = original.Fecha == default ? DateTime.Today : original.Fecha;
        Litros = original.Litros == 0 ? string.Empty : original.Litros.ToString("0.##");
        Lectura = original.Lectura?.ToString("0.##") ?? string.Empty;
        ResponsableNombre = original.ResponsableNombre;
        Notas = original.Notas;
        EsCompraEnRuta = original.EsCompraEnRuta;
        EstacionServicio = original.EstacionServicio;
        ComprobanteCompra = original.ComprobanteCompra;
        PrecioLitroTexto = original.PrecioLitroUsd?.ToString("0.####") ?? string.Empty;

        Origenes = stockCombustible.GetAll().Where(s => s.Activo && s.Producto == ProductoCombustible.Gasoil)
            .OrderBy(s => s.NombreVisible).ToList();
        Stock = Origenes.FirstOrDefault(s => s.Id == original.StockCombustibleId)
            ?? (Origenes.Count == 1 ? Origenes[0] : null);

        ActivoSeleccionado = Activos.FirstOrDefault(a => a.Id == original.ActivoId);
    }

    public override string Titulo => _original.Id == 0 ? "Nuevo vale de combustible" : $"Editar vale Nº {_original.Id}";
    public override double AnchoEditor => Ancho.Estandar;

    public IReadOnlyList<ActivoFlota> Activos { get; }
    public IReadOnlyList<OpcionTipoVale> TiposVale { get; } =
        [new("Despacho interno", false), new("Compra en ruta", true)];

    private bool _esCompraEnRuta;
    public bool EsCompraEnRuta
    {
        get => _esCompraEnRuta;
        set
        {
            if (!SetProperty(ref _esCompraEnRuta, value))
                return;
            OnPropertyChanged(nameof(EsDespachoInterno));
            OnPropertyChanged(nameof(FechaEtiqueta));
        }
    }
    public bool EsDespachoInterno => !EsCompraEnRuta;
    public string FechaEtiqueta => EsCompraEnRuta ? "Fecha del repostaje" : "Fecha";
    public string EstacionServicio { get; set; } = string.Empty;
    public string ComprobanteCompra { get; set; } = string.Empty;

    private string _precioLitroTexto = string.Empty;
    public string PrecioLitroTexto
    {
        get => _precioLitroTexto;
        set { if (SetProperty(ref _precioLitroTexto, value)) OnPropertyChanged(nameof(TotalUsdTexto)); }
    }
    private decimal? PrecioLitroUsd => decimal.TryParse(PrecioLitroTexto, out var precio) ? precio : null;
    public string TotalUsdTexto => decimal.TryParse(Litros, out var litros) &&
        ValeCombustible.CalcularTotalCompraUsd(litros, PrecioLitroUsd) is { } total
        ? Dinero.Texto(total, Moneda.USD) : "—";

    public IReadOnlyList<StockCombustible> Origenes { get; }
    private StockCombustible? _stock;
    public StockCombustible? Stock
    {
        get => _stock;
        set { if (SetProperty(ref _stock, value)) OnPropertyChanged(nameof(ExistenciaTexto)); }
    }

    private ActivoFlota? _activoSeleccionado;
    public ActivoFlota? ActivoSeleccionado
    {
        get => _activoSeleccionado;
        set
        {
            if (SetProperty(ref _activoSeleccionado, value))
            {
                OnPropertyChanged(nameof(EtiquetaLectura));
                OnPropertyChanged(nameof(AyudaLectura));
            }
        }
    }

    private DateTime _fecha = DateTime.Today;
    public DateTime Fecha
    {
        get => _fecha;
        set => SetProperty(ref _fecha, value);
    }

    private string _litros = string.Empty;
    public string Litros
    {
        get => _litros;
        set { if (SetProperty(ref _litros, value)) OnPropertyChanged(nameof(TotalUsdTexto)); }
    }

    private string _lectura = string.Empty;
    public string Lectura
    {
        get => _lectura;
        set => SetProperty(ref _lectura, value);
    }

    private string _responsableNombre = string.Empty;
    public string ResponsableNombre
    {
        get => _responsableNombre;
        set => SetProperty(ref _responsableNombre, value);
    }

    private string _notas = string.Empty;
    public string Notas
    {
        get => _notas;
        set => SetProperty(ref _notas, value);
    }

    public string ExistenciaTexto => Stock is { } stock ? $"Disponible: {stock.ExistenciaL:N2} L" : string.Empty;

    public string EtiquetaLectura => ActivoSeleccionado?.EsTransporte == true
        ? "Odómetro (km)"
        : "Horómetro (h)";

    public string AyudaLectura => ActivoSeleccionado is null
        ? "Elija el activo para saber qué instrumento se lee."
        : LecturaInstrumento.Referencia(ActivoSeleccionado);

    protected override bool Validar(out string? error)
    {
        if (ActivoSeleccionado is null)
        {
            error = "Seleccione el activo que recibe el combustible.";
            return false;
        }

        if (EsDespachoInterno && Stock is null)
        {
            error = "Selecciona de dónde sale el gasoil.";
            return false;
        }
        if (!decimal.TryParse(Litros, out var litros) || !CombustibleService.LitrosValidos(litros))
        {
            error = "Indica una cantidad positiva de litros con hasta dos decimales.";
            return false;
        }

        if (EsCompraEnRuta && (string.IsNullOrWhiteSpace(EstacionServicio) ||
            ValeCombustible.CalcularTotalCompraUsd(litros, PrecioLitroUsd) is null ||
            Fecha == default || Fecha.Date > ReferenciaMonetaria.Hoy))
        {
            error = "Indica la estación, la fecha del repostaje y un precio por litro válido en USD.";
            return false;
        }

        if (!LecturaInstrumento.IntentarLeer(Lectura, out var lectura))
        {
            error = LecturaInstrumento.FormatoEsperado;
            return false;
        }

        error = LecturaInstrumento.ErrorRegistro(ActivoSeleccionado, lectura);
        return error is null;
    }

    public override ValeCombustible ObtenerResultado()
    {
        var vale = _original.Clonar();

        vale.Fecha = Fecha;
        vale.EsCompraEnRuta = EsCompraEnRuta;
        vale.StockCombustibleId = EsCompraEnRuta ? 0 : Stock!.Id;
        vale.StockCombustibleNombre = EsCompraEnRuta ? string.Empty : Stock!.NombreVisible;
        vale.EstacionServicio = EsCompraEnRuta ? EstacionServicio.Trim() : string.Empty;
        vale.ComprobanteCompra = EsCompraEnRuta ? ComprobanteCompra.Trim() : string.Empty;
        vale.PrecioLitroUsd = EsCompraEnRuta ? PrecioLitroUsd : null;
        vale.ActivoId = ActivoSeleccionado?.Id ?? 0;
        vale.ActivoCodigo = ActivoSeleccionado?.Codigo ?? string.Empty;
        vale.ActivoEtiqueta = ActivoSeleccionado?.Etiqueta ?? string.Empty;
        vale.EsTransporte = ActivoSeleccionado?.EsTransporte ?? false;
        vale.Litros = decimal.TryParse(Litros, out var litros) ? litros : 0m;
        vale.Lectura = LecturaInstrumento.IntentarLeer(Lectura, out var lectura) ? lectura : null;
        vale.ResponsableNombre = ResponsableNombre.Trim();
        vale.Notas = Notas.Trim();

        return vale;
    }
}

public sealed record OpcionTipoVale(string Texto, bool EsCompraEnRuta);
