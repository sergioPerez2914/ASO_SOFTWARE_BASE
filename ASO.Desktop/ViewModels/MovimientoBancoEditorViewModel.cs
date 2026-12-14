using System;
using System.Collections.Generic;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

/// <summary>
/// Alta/edición de un movimiento tecleado a mano: la comisión que cobró el banco, un retiro, un
/// aporte de capital, el anticipo que se le adelantó a alguien en efectivo.
///
/// Solo llega aquí lo que NO viene de un documento. Un cobro o un pago se registran desde su
/// factura y bajan solos al libro; este editor no los ofrece ni los deja corregir.
/// </summary>
public sealed class MovimientoBancoEditorViewModel : CrudEditorViewModelBase<MovimientoBanco>
{
    private readonly MovimientoBanco _original;
    private readonly BancoService _servicio;

    public MovimientoBancoEditorViewModel(MovimientoBanco original,
                                          IReadOnlyList<CuentaBancaria> cuentas,
                                          BancoService servicio)
    {
        _original = original;
        _servicio = servicio;

        Cuentas = cuentas;

        Concepto = original.Concepto;
        Referencia = original.Referencia;
        Monto = original.Monto == 0 ? string.Empty : original.Monto.ToString("0.##");
        Fecha = original.Fecha == default ? DateTime.Today : original.Fecha;
        EsSalida = original.Tipo == TipoMovimientoBanco.Salida;
        CategoriaSeleccionada = original.Categoria;

        _cuentaSeleccionada = BuscarCuenta(original.CuentaId) ?? (cuentas.Count == 1 ? cuentas[0] : null);
        CargarTasa();
    }

    public override string Titulo =>
        _original.Id == 0 ? "Nuevo movimiento" : $"Editar movimiento Nº {_original.Id}";

    public override double AnchoEditor => Ancho.Estandar;

    public IReadOnlyList<CuentaBancaria> Cuentas { get; }

    /// <summary>
    /// Las categorías que tiene sentido teclear. Faltan a propósito las tres que solo produce el
    /// sistema —cobro a cliente, pago a proveedor y transferencia—: ofrecerlas invitaría a
    /// duplicar a mano un asiento que ya baja solo desde su documento, y el saldo contaría el
    /// mismo dinero dos veces. Nómina sí está: el anticipo en efectivo no tiene documento propio
    /// (se deduce del neto de la liquidación, pero el desembolso no se registró en ningún lado).
    /// </summary>
    public IReadOnlyList<CategoriaMovimiento> Categorias { get; } =
    [
        CategoriaMovimiento.ComisionBancaria,
        CategoriaMovimiento.Impuesto,
        CategoriaMovimiento.GastoVario,
        CategoriaMovimiento.Nomina,
        CategoriaMovimiento.AporteCapital,
        CategoriaMovimiento.Retiro,
        CategoriaMovimiento.Otro
    ];

    private CategoriaMovimiento _categoriaSeleccionada = CategoriaMovimiento.GastoVario;
    public CategoriaMovimiento CategoriaSeleccionada
    {
        get => _categoriaSeleccionada;
        set => SetProperty(ref _categoriaSeleccionada, value);
    }

    private CuentaBancaria? _cuentaSeleccionada;
    public CuentaBancaria? CuentaSeleccionada
    {
        get => _cuentaSeleccionada;
        set
        {
            if (SetProperty(ref _cuentaSeleccionada, value))
            {
                OnPropertyChanged(nameof(MonedaTexto));
                OnPropertyChanged(nameof(TasaTexto));
            }
        }
    }

    /// <summary>
    /// Entrada o salida, como un par de opciones y no como un desplegable de dos: es la decisión
    /// que más cambia el significado de la pantalla y conviene que se vea sin abrir nada.
    /// </summary>
    private bool _esSalida = true;
    public bool EsSalida
    {
        get => _esSalida;
        set
        {
            if (SetProperty(ref _esSalida, value))
                OnPropertyChanged(nameof(EsEntrada));
        }
    }

    public bool EsEntrada
    {
        get => !EsSalida;
        set { if (value) EsSalida = false; }
    }

    private string _concepto = string.Empty;
    public string Concepto
    {
        get => _concepto;
        set => SetProperty(ref _concepto, value);
    }

    private string _referencia = string.Empty;
    public string Referencia
    {
        get => _referencia;
        set => SetProperty(ref _referencia, value);
    }

    private string _monto = string.Empty;
    public string Monto
    {
        get => _monto;
        set { if (SetProperty(ref _monto, value)) OnPropertyChanged(nameof(TasaTexto)); }
    }

    private DateTime _fecha = DateTime.Today;
    public DateTime Fecha
    {
        get => _fecha;
        set
        {
            if (SetProperty(ref _fecha, value))
                CargarTasa();
        }
    }

    private TasaBcvDia? _tasa;
    public string MonedaTexto => CuentaSeleccionada?.Moneda ?? string.Empty;
    private bool ConservaTasaOriginal => _original.TasaBcvAplicada.HasValue && Fecha.Date == _original.Fecha.Date &&
        Dinero.MonedaCuenta(CuentaSeleccionada?.Moneda) == _original.MonedaReal &&
        decimal.TryParse(Monto, out var monto) && monto == _original.Monto;
    public string TasaTexto => ConservaTasaOriginal ? $"BCV aplicado: {_original.TasaBcvTexto}"
        : _tasa?.Texto ?? $"Falta confirmar la tasa BCV del {Fecha:dd/MM/yyyy}.";

    private void CargarTasa()
    {
        try { _tasa = BancoService.ExigirTasa(Fecha); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            _tasa = null;
        }
        OnPropertyChanged(nameof(TasaTexto));
    }

    protected override bool Validar(out string? error)
    {
        if (!decimal.TryParse(Monto, out var monto) || monto <= 0 || monto != Dinero.Redondear(monto))
        {
            error = "El monto debe ser un número mayor que cero.";
            return false;
        }

        if (Dinero.MonedaCuenta(CuentaSeleccionada?.Moneda) is null || (!ConservaTasaOriginal && _tasa is null))
        {
            error = Dinero.MonedaCuenta(CuentaSeleccionada?.Moneda) is null
                ? "Selecciona una cuenta en Bs. o USD." : TasaTexto;
            return false;
        }
        if (!ConservaTasaOriginal)
        {
            try { BancoService.ExigirTasa(Fecha, _tasa); }
            catch (InvalidOperationException ex) { error = ex.Message; return false; }
        }
        return _servicio.Validar(ObtenerResultado(), out error);
    }

    public override MovimientoBanco ObtenerResultado()
    {
        var movimiento = _original.Clonar();

        movimiento.CuentaId = CuentaSeleccionada?.Id ?? 0;
        movimiento.CuentaNombre = CuentaSeleccionada?.Nombre ?? string.Empty;
        movimiento.Fecha = Fecha.Date;
        movimiento.Tipo = EsSalida ? TipoMovimientoBanco.Salida : TipoMovimientoBanco.Entrada;
        movimiento.Monto = decimal.TryParse(Monto, out var monto) ? monto : 0m;
        movimiento.MonedaReal = Dinero.MonedaCuenta(CuentaSeleccionada?.Moneda);
        if (!ConservaTasaOriginal)
        {
            movimiento.TasaBcvAplicada = _tasa?.Valor;
            movimiento.FechaTasaBcv = _tasa?.Fecha;
            movimiento.FechaFuenteBcv = _tasa?.FechaFuente;
        }
        movimiento.Concepto = Concepto.Trim();
        movimiento.Referencia = Referencia.Trim();
        movimiento.Categoria = CategoriaSeleccionada;

        // Lo que sale de este editor es manual por definición; un asiento derivado no llega aquí.
        movimiento.Origen = OrigenMovimiento.Manual;
        movimiento.OrigenId = null;

        return movimiento;
    }

    private CuentaBancaria? BuscarCuenta(int id)
    {
        foreach (var cuenta in Cuentas)
        {
            if (cuenta.Id == id)
                return cuenta;
        }

        return null;
    }
}
