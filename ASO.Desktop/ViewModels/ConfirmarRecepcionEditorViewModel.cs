using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Confirma el responsable y los destinos físicos de la mercancía recibida.
/// </summary>
public sealed class ConfirmarRecepcionEditorViewModel : CrudEditorViewModelBase<RecepcionMercancia>
{
    private readonly RecepcionMercancia _original;

    /// <summary>Posición de cada línea de <see cref="LineasRepuesto"/> dentro de
    /// <c>_original.Lineas</c> — las líneas no tienen identidad propia en C# (el Id es una shadow
    /// property de EF), así que es la única forma de devolverlas a su lugar en
    /// <see cref="ObtenerResultado"/>.</summary>
    private readonly List<int> _indicesLineasRepuesto;

    public ConfirmarRecepcionEditorViewModel(RecepcionMercancia original, IReadOnlyList<Empleado> empleados,
        IEnumerable<StockCombustible> saldos)
    {
        _original = original;
        Notas = original.Notas;
        Empleados = empleados;

        // Solo las que de verdad se van a aplicar al confirmar — mismo filtro "aAplicar" que usa
        // ComprasService.ConfirmarRecepcion. Pedir la ubicación de una línea en cero no tendría
        // sentido: no va a mover stock.
        var conIndice = original.Lineas
            .Select((linea, indice) => (linea, indice))
            .Where(x => x.linea.TipoInsumo == TipoInsumo.Repuesto && x.linea.CantidadRecibida > 0)
            .ToList();

        _indicesLineasRepuesto = conIndice.Select(x => x.indice).ToList();
        LineasRepuesto = conIndice.Select(x => x.linea.Clonar()).ToList();

        var depositos = saldos.Where(s => s.Activo && s.Producto == ProductoCombustible.Gasoil &&
                s.Clase == ClaseStockCombustible.Deposito)
            .OrderBy(s => s.Nombre).ToList();
        Distribuciones = original.Lineas
            .Select((linea, indice) => (linea, indice))
            .Where(x => x.linea.EsDiesel && x.linea.ClaseDestinoGasoil == ClaseStockCombustible.Deposito &&
                x.linea.CantidadRecibida > 0)
            .Select(x => new DistribucionGasoilEditor(x.indice, x.linea.CantidadRecibida, depositos))
            .ToList();
    }

    public List<RecepcionMercanciaLinea> LineasRepuesto { get; }
    public IReadOnlyList<DistribucionGasoilEditor> Distribuciones { get; }
    public bool HayDistribuciones => Distribuciones.Count > 0;

    /// <summary>Para no mostrar una sección vacía en recepciones que son solo combustible.</summary>
    public bool HayLineasRepuesto => LineasRepuesto.Count > 0;

    public override string Titulo => $"Confirmar recepción Nº {_original.Id}";
    public override string TextoAccion => "Confirmar";

    public string ResumenProveedor => $"{_original.ProveedorNombre} · orden de compra Nº {_original.OrdenCompraId}";

    public IReadOnlyList<Empleado> Empleados { get; }

    /// <summary>Sin personal administrativo activo no hay a quién asignarle la recepción. La
    /// vista lo dice en vez de mostrar una lista vacía que no explica por qué no deja continuar.</summary>
    public bool HayEmpleados => Empleados.Count > 0;

    public bool NoHayEmpleados => !HayEmpleados;

    public string AvisoSinEmpleados =>
        "No hay personal administrativo activo. Dé de alta uno en Nómina · Empleados.";

    private string _notas = string.Empty;
    public string Notas
    {
        get => _notas;
        set => SetProperty(ref _notas, value);
    }

    private Empleado? _responsableSeleccionado;
    public Empleado? ResponsableSeleccionado
    {
        get => _responsableSeleccionado;
        set => SetProperty(ref _responsableSeleccionado, value);
    }

    /// <summary>Lo que se le pasa al servicio de dominio, ya validado.</summary>
    public string ResponsableNombre => ResponsableSeleccionado?.Nombre ?? string.Empty;

    protected override bool Validar(out string? error)
    {
        if (ResponsableSeleccionado is null)
        {
            error = HayEmpleados
                ? "Seleccione quién recibió la mercancía."
                : AvisoSinEmpleados;
            return false;
        }
        if (Distribuciones.Any(d => d.Depositos.Count == 0))
        {
            error = "Crea un depósito de gasoil en Inventario → Combustible antes de confirmar la recepción a granel.";
            return false;
        }
        foreach (var distribucion in Distribuciones)
        {
            if (!CombustibleService.DistribucionValida(distribucion.Recibidos, distribucion.ObtenerDestinos()))
            {
                error = $"Línea {distribucion.Indice + 1}: distribuye los {distribucion.Recibidos:N2} L entre depósitos distintos.";
                return false;
            }
        }
        var asignados = Distribuciones.SelectMany(d => d.Filas).GroupBy(f => f.Deposito!.Id);
        foreach (var grupo in asignados)
        {
            var deposito = grupo.First().Deposito!;
            if (deposito.ExistenciaL + grupo.Sum(f => f.Litros) > deposito.CapacidadL)
            {
                error = $"{deposito.NombreVisible} tiene {deposito.EspacioTexto.ToLowerInvariant()}. Reparte los litros entre otros depósitos.";
                return false;
            }
        }

        error = null;
        return true;
    }

    public override RecepcionMercancia ObtenerResultado()
    {
        var recepcion = _original.Clonar();
        recepcion.Notas = Notas.Trim();

        for (var i = 0; i < _indicesLineasRepuesto.Count; i++)
            recepcion.Lineas[_indicesLineasRepuesto[i]].UbicacionArticulo = LineasRepuesto[i].UbicacionArticulo;
        foreach (var distribucion in Distribuciones)
            recepcion.Lineas[distribucion.Indice].DestinosCombustible = distribucion.ObtenerDestinos();

        return recepcion;
    }
}

public sealed class DistribucionGasoilEditor
{
    public DistribucionGasoilEditor(int indice, decimal recibidos, IReadOnlyList<StockCombustible> depositos)
    {
        Indice = indice;
        Recibidos = recibidos;
        Depositos = depositos;
        Filas.Add(new FilaDistribucionGasoil { LitrosTexto = recibidos.ToString("0.##") });
        AgregarCommand = new RelayCommand(() => Filas.Add(new FilaDistribucionGasoil()),
            () => Filas.Count < Depositos.Count);
        QuitarCommand = new RelayCommand<FilaDistribucionGasoil>(fila => Filas.Remove(fila!),
            fila => fila is not null && Filas.Count > 1);
    }

    public int Indice { get; }
    public decimal Recibidos { get; }
    public string Titulo => $"Línea {Indice + 1} · {Recibidos:N2} L recibidos";
    public IReadOnlyList<StockCombustible> Depositos { get; }
    public ObservableCollection<FilaDistribucionGasoil> Filas { get; } = [];
    public ICommand AgregarCommand { get; }
    public ICommand QuitarCommand { get; }

    public List<DestinoRecepcionCombustible> ObtenerDestinos() =>
        Filas.Select(f => new DestinoRecepcionCombustible(f.Deposito?.Id ?? 0, f.Litros)).ToList();
}

public sealed class FilaDistribucionGasoil
{
    public StockCombustible? Deposito { get; set; }
    public string LitrosTexto { get; set; } = string.Empty;
    public decimal Litros => decimal.TryParse(LitrosTexto, out var litros) ? litros : 0m;
}
