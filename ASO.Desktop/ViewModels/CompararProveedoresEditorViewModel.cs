using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Fila de solo lectura del panel "Necesidades": cuánto pide una línea de la requisición y cuánto
/// llevan cubierto, hasta ahora, las líneas de compra agregadas contra ella. Puramente informativa
/// — no bloquea agregar de más ni de menos, mismo criterio que "Pedido" vs. "Recibido" en Recepción.
/// </summary>
public sealed class NecesidadCobertura
{
    public required string DestinoTexto { get; init; }
    public required string PedidoTexto { get; init; }
    public required string CubiertoTexto { get; init; }

    /// <summary>"Sin cubrir" / "Falta X" / "Completo" — es lo que colorea el chip
    /// (<c>ChipCoberturaStyle</c>) para que se note de un vistazo, sin tener que leer los números.</summary>
    public required string EstadoTexto { get; init; }

    public required bool Completo { get; init; }
    public required bool SinCubrir { get; init; }
}

/// <summary>
/// Comparar precios entre proveedores para una requisición enviada y elegir el ganador. Cada
/// proveedor se cotiza como una factura propia: se arma su detalle línea por línea con "Agregar
/// línea" (mismo arquetipo que <see cref="RequisicionEditorViewModel"/>) y el monto sale solo,
/// sumando línea por línea — no se teclea un total suelto. No hereda de la base genérica: no edita
/// una entidad existente, solo junta las cotizaciones (cada una ya con su detalle completo) con la
/// que <see cref="ComprasService.CrearDesdeRequisicion"/> arma la orden — ya completa, lista para
/// que "Órdenes de compra" solo la autorice.
///
/// Una necesidad puede cubrirse con varias líneas de compra. El panel de necesidades muestra
/// la cobertura en la unidad de cada artículo.
///
/// Cada cotización se guarda al agregarla, no al cerrar el editor: así el historial de precios
/// comparados queda aunque, al final, no se arme la orden en ese mismo momento.
/// </summary>
public sealed class CompararProveedoresEditorViewModel : CrudEditorViewModelBase
{
    private readonly IProveedorDataSource _proveedores;
    private readonly ICotizacionProveedorDataSource _cotizacionesFuente;
    private readonly ComprasService _servicio;
    private readonly IServicioDialogo _dialogos;
    private readonly ISesionActual _sesion;

    public CompararProveedoresEditorViewModel(Requisicion requisicion,
                                              IProveedorDataSource proveedores,
                                              ICotizacionProveedorDataSource cotizacionesFuente,
                                              ComprasService servicio,
                                              IServicioDialogo dialogos,
                                              ISesionActual sesion)
    {
        Requisicion = requisicion;
        _proveedores = proveedores;
        _cotizacionesFuente = cotizacionesFuente;
        _servicio = servicio;
        _dialogos = dialogos;
        _sesion = sesion;

        Proveedores = new ObservableCollection<Proveedor>(
            proveedores.GetAll().Where(p => p.Activo).OrderBy(p => p.Nombre));
        ProveedorLineaSeleccionado = Proveedores.FirstOrDefault();

        Cotizaciones = new ObservableCollection<CotizacionProveedor>(
            cotizacionesFuente.GetByRequisicion(requisicion.Id));


        LineasCotizacion = new ObservableCollection<CotizacionProveedorLinea>();

        NecesidadSeleccionada = Requisicion.Lineas.FirstOrDefault();

        AgregarLineaCotizacionCommand = new RelayCommand(AgregarLineaCotizacion);
        QuitarLineaCotizacionCommand = new RelayCommand<CotizacionProveedorLinea>(QuitarLineaCotizacion);
        AgregarCotizacionCommand = new RelayCommand(AgregarCotizacion);
        NuevoProveedorCommand = new RelayCommand(NuevoProveedor, () => _sesion.Puede(Permisos.Proveedores.Crear));

        RecalcularCobertura();

        GanadoraSeleccionada = Cotizaciones.FirstOrDefault();
    }

    public override string Titulo => $"Comparar proveedores — Requisición Nº {Requisicion.Id}";
    public override string TextoAccion => "Armar orden de compra";
    public override double AnchoEditor => Ancho.Amplio;

    public Requisicion Requisicion { get; }

    public ObservableCollection<Proveedor> Proveedores { get; }

    public ObservableCollection<CotizacionProveedor> Cotizaciones { get; }

    /// <summary>Líneas de compra ya agregadas contra el proveedor que se está cotizando ahora
    /// mismo — se reinicia después de cada "Agregar cotización" para cotizar al siguiente.</summary>
    public ObservableCollection<CotizacionProveedorLinea> LineasCotizacion { get; private set; }



    /// <summary>Panel de solo lectura: pedido vs. cubierto por cada línea de la requisición, con
    /// las líneas de compra agregadas hasta ahora. Se reconstruye entero en cada Agregar/Quitar —
    /// los modelos no implementan INotifyPropertyChanged, mismo criterio que el resto de la app.</summary>
    public IReadOnlyList<NecesidadCobertura> NecesidadesCobertura { get; private set; } = [];

    public ICommand AgregarLineaCotizacionCommand { get; }
    public ICommand QuitarLineaCotizacionCommand { get; }
    public ICommand AgregarCotizacionCommand { get; }
    public ICommand NuevoProveedorCommand { get; }

    private void NuevoProveedor()
    {
        var editor = new ProveedorEditorViewModel(new Proveedor(), _proveedores);
        if (!_dialogos.MostrarEditor(editor))
            return;

        var nuevo = _proveedores.Add(editor.ObtenerResultado());
        Proveedores.Add(nuevo);
        ProveedorLineaSeleccionado = nuevo;
    }

    private Proveedor? _proveedorLineaSeleccionado;
    public Proveedor? ProveedorLineaSeleccionado
    {
        get => _proveedorLineaSeleccionado;
        set => SetProperty(ref _proveedorLineaSeleccionado, value);
    }

    private string _notasLineaTexto = string.Empty;
    public string NotasLineaTexto
    {
        get => _notasLineaTexto;
        set => SetProperty(ref _notasLineaTexto, value);
    }

    private RequisicionLinea? _necesidadSeleccionada;
    /// <summary>A qué línea de la requisición corresponde la próxima línea de compra a agregar.</summary>
    public RequisicionLinea? NecesidadSeleccionada
    {
        get => _necesidadSeleccionada;
        set
        {
            if (SetProperty(ref _necesidadSeleccionada, value))
            {
                OnPropertyChanged(nameof(EsNecesidadRepuestoSinCatalogar));
                OnPropertyChanged(nameof(EtiquetaCantidadLinea));
            }
        }
    }

    /// <summary>La necesidad pide un repuesto que todavía no resolvió a un artículo del catálogo
    /// (se escribió como descripción libre en la Requisición) — hay que elegirlo o crearlo acá,
    /// antes de que la línea de compra pueda armarse.</summary>
    public bool EsNecesidadRepuestoSinCatalogar =>
        NecesidadSeleccionada?.TipoInsumo == TipoInsumo.Repuesto
        && string.IsNullOrWhiteSpace(NecesidadSeleccionada?.ArticuloCodigo);

    public string EtiquetaCantidadLinea => NecesidadSeleccionada?.UnidadTexto is { Length: > 0 } unidad
        ? $"Cantidad ({unidad})"
        : "Cantidad";

    private string _cantidadLineaTexto = string.Empty;
    public string CantidadLineaTexto
    {
        get => _cantidadLineaTexto;
        set => SetProperty(ref _cantidadLineaTexto, value);
    }

    /// <summary>Suma de subtotales de la cotización en borrador, como el total de una factura.
    /// Igual que el resto de la app, no se refresca solo mientras se escriben los precios línea
    /// por línea (los modelos no implementan INotifyPropertyChanged) — se recalcula al agregar o
    /// quitar una línea, y al terminar de agregar una cotización.</summary>
    private TasaBcvDia? _tasaCotizacion = ReferenciaMonetaria.DeFecha(ReferenciaMonetaria.Hoy);
    public string TotalLineasCotizacionTexto => Dinero.ConReferencia(LineasCotizacion.Sum(l => l.Subtotal),
        Moneda.USD, _tasaCotizacion?.Valor, _tasaCotizacion?.Fecha);
    public void RefrescarTotal() => OnPropertyChanged(nameof(TotalLineasCotizacionTexto));

    private CotizacionProveedor? _ganadoraSeleccionada;
    public CotizacionProveedor? GanadoraSeleccionada
    {
        get => _ganadoraSeleccionada;
        set
        {
            if (!SetProperty(ref _ganadoraSeleccionada, value))
                return;

            OnPropertyChanged(nameof(HayGanadora));
            OnPropertyChanged(nameof(LineasGanadora));
        }
    }

    public bool HayGanadora => GanadoraSeleccionada is not null;

    /// <summary>Vista previa de solo lectura del detalle ya completo de la cotización ganadora —
    /// no hace falta volver a llenar nada, ya se cargó al cotizar a ese proveedor.</summary>
    public IReadOnlyList<CotizacionProveedorLinea> LineasGanadora => GanadoraSeleccionada?.Lineas ?? [];

    private void AgregarLineaCotizacion()
    {
        if (NecesidadSeleccionada is not { } necesidad)
        {
            ErrorValidacion = "Seleccione a qué necesidad de la requisición corresponde esta línea.";
            return;
        }

        if (necesidad.TipoCombustibleSolicitado == TipoCombustible.Lubricante)
        {
            ErrorValidacion = ComprasService.CompraLubricanteAnterior;
            return;
        }

        if (!decimal.TryParse(CantidadLineaTexto, out var cantidad) || !ComprasService.CantidadValida(cantidad))
        {
            ErrorValidacion = "Indica una cantidad positiva con hasta dos decimales.";
            return;
        }

        var linea = new CotizacionProveedorLinea
        {
            RequisicionLineaIndex = Requisicion.Lineas.IndexOf(necesidad),
            TipoInsumo = necesidad.TipoInsumo,
            TipoCombustibleSolicitado = necesidad.TipoCombustibleSolicitado,
            ArticuloCodigo = necesidad.ArticuloCodigo,
            ArticuloNombre = necesidad.ArticuloNombre,
            ActivoId = necesidad.ActivoId,
            ActivoEtiqueta = necesidad.ActivoEtiqueta,
            Cantidad = cantidad,
            UnidadTexto = necesidad.UnidadTexto,
            PrecioUnitario = 0m
        };

        if (EsNecesidadRepuestoSinCatalogar)
        {
            // La necesidad solo traía una descripción libre (se escribió sin catálogo en la
            // Requisición) — se resuelve sola contra el catálogo (se busca por ese nombre o se
            // crea), sin pedirle a quien cotiza que la vuelva a escribir.
            var articulo = _servicio.ResolverOCrearArticulo(necesidad.ArticuloNombre);
            linea.ArticuloCodigo = articulo.Codigo;
            linea.ArticuloNombre = articulo.Nombre;
            linea.UnidadTexto = articulo.Unidad;
        }

        LineasCotizacion.Add(linea);
        RecalcularCobertura();
        OnPropertyChanged(nameof(TotalLineasCotizacionTexto));

        ErrorValidacion = null;
        CantidadLineaTexto = string.Empty;
    }

    private void QuitarLineaCotizacion(CotizacionProveedorLinea? linea)
    {
        if (linea is null)
            return;

        LineasCotizacion.Remove(linea);
        RecalcularCobertura();
        OnPropertyChanged(nameof(TotalLineasCotizacionTexto));
    }

    private void RecalcularCobertura()
    {
        NecesidadesCobertura = Requisicion.Lineas.Select((necesidad, indice) =>
        {
            var cubierto = LineasCotizacion.Where(l => l.RequisicionLineaIndex == indice).Sum(l => l.Cantidad);
            var completo = cubierto >= necesidad.Cantidad;
            var sinCubrir = cubierto <= 0;

            return new NecesidadCobertura
            {
                DestinoTexto = necesidad.DestinoTexto,
                PedidoTexto = necesidad.CantidadTexto,
                CubiertoTexto = $"{cubierto:N2} {necesidad.UnidadTexto}".Trim(),
                Completo = completo,
                SinCubrir = sinCubrir,
                EstadoTexto = completo
                    ? "Completo"
                    : sinCubrir
                        ? "Sin cubrir"
                        : $"Falta {necesidad.Cantidad - cubierto:N2}"
            };
        }).ToList();

        OnPropertyChanged(nameof(NecesidadesCobertura));
    }

    private void AgregarCotizacion()
    {
        if (ProveedorLineaSeleccionado is not { } proveedor)
        {
            ErrorValidacion = "Seleccione el proveedor cotizado.";
            return;
        }

        if (!ComprasService.CotizacionEstaCompleta(Requisicion, [.. LineasCotizacion], out var faltantes))
        {
            ErrorValidacion = $"Faltan datos para cotizar: {faltantes}.";
            return;
        }

        var fecha = ReferenciaMonetaria.Hoy;
        _tasaCotizacion = ReferenciaMonetaria.DeFecha(fecha);
        var cotizacion = _cotizacionesFuente.Add(new CotizacionProveedor
        {
            MonedaImporte = Moneda.USD,
            TasaBcvReferencia = _tasaCotizacion?.Valor,
            FechaBcvReferencia = _tasaCotizacion?.Fecha,
            RequisicionId = Requisicion.Id,
            ProveedorId = proveedor.Id,
            ProveedorNombre = proveedor.Nombre,
            Notas = NotasLineaTexto.Trim(),
            Fecha = fecha,
            Lineas = LineasCotizacion.Select(l => l.Clonar()).ToList()
        });

        Cotizaciones.Add(cotizacion);
        GanadoraSeleccionada ??= cotizacion;

        // Se reinicia para cotizar al siguiente proveedor: no vale la pena conservar lo que ya
        // quedó guardado en esta cotización.
        LineasCotizacion = new ObservableCollection<CotizacionProveedorLinea>();
        OnPropertyChanged(nameof(LineasCotizacion));
        OnPropertyChanged(nameof(TotalLineasCotizacionTexto));
        RecalcularCobertura();

        ErrorValidacion = null;
        NotasLineaTexto = string.Empty;
    }

    protected override bool Validar(out string? error)
    {
        if (Cotizaciones.Count == 0)
        {
            error = "Capture al menos una cotización antes de armar la orden de compra.";
            return false;
        }

        if (GanadoraSeleccionada is null)
        {
            error = "Seleccione la cotización ganadora.";
            return false;
        }

        error = null;
        return true;
    }
}
