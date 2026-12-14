using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Alta/edición de una requisición: solo las líneas de lo que hace falta, no hay cabecera propia
/// que llenar. Las líneas se arman en memoria con los campos de abajo y solo se fijan en
/// <see cref="Lineas"/> al pulsar "Agregar línea" — no hay edición de una línea ya agregada,
/// se quita y se vuelve a agregar (igual de simple que forzar a reabrir un formulario aparte).
/// </summary>
public sealed class RequisicionEditorViewModel : CrudEditorViewModelBase<Requisicion>
{
    private readonly Requisicion _original;

    public RequisicionEditorViewModel(Requisicion original, IInventoryDataSource articulos)
    {
        _original = original;

        Articulos = articulos.GetAll().OrderBy(a => a.Nombre).ToList();
        ArticulosView = CollectionViewSource.GetDefaultView(Articulos);
        ArticulosView.Filter = o => o is InventoryItem articulo && CoincideBusquedaArticulo(articulo);

        Lineas = new ObservableCollection<RequisicionLinea>(original.Lineas.Select(l => l.Clonar()));

        AgregarLineaCommand = new RelayCommand(AgregarLinea);
        QuitarLineaCommand = new RelayCommand<RequisicionLinea>(linea =>
        {
            if (linea is not null)
                Lineas.Remove(linea);
        });

        CambiarTipoLineaCommand = new RelayCommand<string>(tipo =>
            TipoLineaSeleccionado = tipo == "Repuesto" ? TipoInsumo.Repuesto : TipoInsumo.Combustible);
    }

    public override string Titulo =>
        _original.Id == 0 ? "Nueva requisición" : $"Editar requisición Nº {_original.Id}";

    public override double AnchoEditor => Ancho.Amplio;

    public IReadOnlyList<InventoryItem> Articulos { get; }

    /// <summary>Vista filtrada de <see cref="Articulos"/> para el combo buscable de la línea de
    /// Repuesto. Se refiltra en cada tecla desde el setter de <see cref="TextoBusquedaArticulo"/>,
    /// mismo mecanismo que <c>CrudViewModelBase.ItemsView</c> usa para la búsqueda de pantalla.</summary>
    public ICollectionView ArticulosView { get; }

    public ObservableCollection<RequisicionLinea> Lineas { get; }

    public ICommand AgregarLineaCommand { get; }
    public ICommand QuitarLineaCommand { get; }
    public ICommand CambiarTipoLineaCommand { get; }

    private TipoInsumo _tipoLineaSeleccionado = TipoInsumo.Combustible;
    public TipoInsumo TipoLineaSeleccionado
    {
        get => _tipoLineaSeleccionado;
        set
        {
            if (SetProperty(ref _tipoLineaSeleccionado, value))
            {
                OnPropertyChanged(nameof(EsLineaCombustible));
                OnPropertyChanged(nameof(EsLineaRepuesto));
                OnPropertyChanged(nameof(EtiquetaCantidad));
            }
        }
    }

    public bool EsLineaCombustible => TipoLineaSeleccionado == TipoInsumo.Combustible;
    public bool EsLineaRepuesto => TipoLineaSeleccionado == TipoInsumo.Repuesto;

    /// <summary>Aclara que la cantidad de combustible se pide en litros, no en unidades de
    /// envase (eso se decide recién al armar la orden de compra).</summary>
    public string EtiquetaCantidad => EsLineaCombustible ? "Cantidad (litros)"
        : ArticuloLineaSeleccionado is { } articulo && !string.IsNullOrWhiteSpace(articulo.Unidad)
            ? $"Cantidad ({articulo.Unidad})"
            : "Cantidad";

    private InventoryItem? _articuloLineaSeleccionado;
    public InventoryItem? ArticuloLineaSeleccionado
    {
        get => _articuloLineaSeleccionado;
        set
        {
            if (SetProperty(ref _articuloLineaSeleccionado, value))
                OnPropertyChanged(nameof(EtiquetaCantidad));
        }
    }

    private string _textoBusquedaArticulo = string.Empty;
    /// <summary>Lo que el usuario escribe en el combo de Artículo. Al cambiar, filtra
    /// <see cref="ArticulosView"/> y, si el texto ya no coincide con el artículo elegido, lo
    /// deselecciona — sin esto, escribir encima de la caja después de elegir uno dejaría la
    /// selección vieja pegada y "Agregar línea" lo agregaría en silencio en vez del que se ve.</summary>
    public string TextoBusquedaArticulo
    {
        get => _textoBusquedaArticulo;
        set
        {
            if (!SetProperty(ref _textoBusquedaArticulo, value))
                return;

            if (ArticuloLineaSeleccionado is { } seleccionado
                && !string.Equals(seleccionado.Nombre, value, StringComparison.Ordinal))
            {
                ArticuloLineaSeleccionado = null;
            }

            ArticulosView.Refresh();
        }
    }

    private bool CoincideBusquedaArticulo(InventoryItem item)
    {
        if (string.IsNullOrWhiteSpace(TextoBusquedaArticulo))
            return true;

        var texto = TextoBusquedaArticulo.Trim();
        return item.Codigo.Contains(texto, StringComparison.OrdinalIgnoreCase)
               || item.Nombre.Contains(texto, StringComparison.OrdinalIgnoreCase)
               || item.Categoria.ToString().Contains(texto, StringComparison.OrdinalIgnoreCase)
               || item.Ubicacion.Contains(texto, StringComparison.OrdinalIgnoreCase);
    }

    private string _cantidadLineaTexto = string.Empty;
    public string CantidadLineaTexto
    {
        get => _cantidadLineaTexto;
        set => SetProperty(ref _cantidadLineaTexto, value);
    }

    private void AgregarLinea()
    {
        if (!decimal.TryParse(CantidadLineaTexto, out var cantidad) || !ComprasService.CantidadValida(cantidad))
        {
            ErrorValidacion = "Indica una cantidad positiva con hasta dos decimales.";
            return;
        }

        if (EsLineaCombustible)
        {
            Lineas.Add(new RequisicionLinea
            {
                TipoInsumo = TipoInsumo.Combustible,
                TipoCombustibleSolicitado = TipoCombustible.Diesel,
                Cantidad = cantidad,
                UnidadTexto = "L"
            });
        }
        else if (ArticuloLineaSeleccionado is { } articulo)
        {
            Lineas.Add(new RequisicionLinea
            {
                TipoInsumo = TipoInsumo.Repuesto,
                ArticuloCodigo = articulo.Codigo,
                ArticuloNombre = articulo.Nombre,
                Cantidad = cantidad,
                UnidadTexto = articulo.Unidad
            });
        }
        else if (!string.IsNullOrWhiteSpace(TextoBusquedaArticulo))
        {
            // Todavía no está en el catálogo: se pide por descripción, sin un Id de catálogo.
            // Al cotizar se reutiliza o se crea el
            // InventoryItem real — ver ComprasService.CotizacionEstaCompleta.
            Lineas.Add(new RequisicionLinea
            {
                TipoInsumo = TipoInsumo.Repuesto,
                ArticuloCodigo = null,
                ArticuloNombre = TextoBusquedaArticulo.Trim(),
                Cantidad = cantidad,
                UnidadTexto = string.Empty
            });
        }
        else
        {
            ErrorValidacion = "Escriba o seleccione el artículo de la línea.";
            return;
        }

        ErrorValidacion = null;
        CantidadLineaTexto = string.Empty;
    }

    protected override bool Validar(out string? error)
    {
        if (Lineas.Count == 0)
        {
            error = "Agregue al menos una línea a la requisición.";
            return false;
        }

        if (Lineas.Any(l => l.TipoCombustibleSolicitado == TipoCombustible.Lubricante))
        {
            error = ComprasService.CompraLubricanteAnterior;
            return false;
        }

        error = null;
        return true;
    }

    public override Requisicion ObtenerResultado()
    {
        var requisicion = _original.Clonar();
        requisicion.Lineas = Lineas.Select(l => l.Clonar()).ToList();
        return requisicion;
    }
}
