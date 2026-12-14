using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class AsientoBancoEditorViewModel : CrudEditorViewModelBase
{
    private readonly IReadOnlyList<CuentaBancaria> _cuentas;
    private readonly IServicioDialogo _dialogos;
    private readonly bool _historico;
    private readonly MovimientoBanco? _original;
    private readonly bool _elegirCuenta;
    private TasaBcvDia? _tasa;
    private string? _errorTasa;
    private bool _diferenciaConfirmada;

    public AsientoBancoEditorViewModel(string titulo, string descripcion, decimal monto, Moneda? monedaDocumento,
        bool esEntrada, IReadOnlyList<CuentaBancaria> cuentas, IServicioDialogo dialogos, string textoAccion,
        MovimientoBanco? historico = null, DateTime? fechaInicial = null,
        string? comprobanteInicial = null, bool requiereComprobante = false, bool elegirCuenta = false)
    {
        Titulo = titulo;
        Descripcion = descripcion;
        TextoAccion = textoAccion;
        Monto = monto;
        MonedaDocumento = monedaDocumento;
        EsEntrada = esEntrada;
        _dialogos = dialogos;
        _cuentas = cuentas;
        _historico = historico is not null;
        _original = historico;
        _elegirCuenta = elegirCuenta;
        RequiereComprobante = requiereComprobante;
        _comprobante = comprobanteInicial ?? string.Empty;
        RequiereConfirmarMoneda = !_historico && monedaDocumento is null;
        _fecha = historico?.Fecha ?? fechaInicial ?? ReferenciaMonetaria.Hoy;
        _referencia = historico?.Referencia ?? string.Empty;
        _monedaReal = historico is null ? Moneda.Bs :
            Dinero.MonedaCuenta(cuentas.FirstOrDefault(c => c.Id == historico.CuentaId)?.Moneda) ?? Moneda.Bs;
        RecargarCuenta();
        if (historico is not null)
            CuentaSeleccionada = Cuentas.FirstOrDefault(c => c.Id == historico.CuentaId);
        CargarTasa();
        ActualizarImporte();
    }

    public override string Titulo { get; }
    public override string TextoAccion { get; }
    public string Descripcion { get; }
    public decimal Monto { get; }
    private Moneda? MonedaDocumento { get; }
    public bool RequiereConfirmarMoneda { get; }
    public bool RequiereComprobante { get; }
    private string _respaldoMoneda = string.Empty;
    public string RespaldoMoneda { get => _respaldoMoneda; set => SetProperty(ref _respaldoMoneda, value); }
    public bool EsEntrada { get; }
    public bool PuedeCambiarFechaYMoneda => _original?.ContraparteId is null;
    public IReadOnlyList<Moneda> Monedas => Dinero.Monedas;
    public IReadOnlyList<CuentaBancaria> Cuentas => _cuentas.Where(c => Dinero.MonedaCuenta(c.Moneda) == MonedaReal).ToArray();
    public bool NoHayCuentas => Cuentas.Count == 0;
    public string AvisoSinCuentas => $"No hay una cuenta habilitada para {MonedaReal}.";
    public string MontoTexto => _historico ? $"Importe asentado anteriormente: {Monto:N2}"
        : $"{(EsEntrada ? "Por cobrar" : "Por pagar")} {Dinero.Texto(Monto, MonedaDocumento)}";
    public string TasaTexto => _tasa?.Texto ?? _errorTasa ??
        $"Falta la tasa BCV del {Fecha:dd/MM/yyyy}. Regístrala en Administración → Núcleo.";
    public decimal? Sugerido => _historico ? Monto
        : (MonedaDocumento == Moneda.USD || RequiereConfirmarMoneda) && _tasa is { } tasa
            ? BancoService.CalcularImporteEsperado(Monto, MonedaReal, tasa.Valor) : null;
    public string SugeridoTexto => Sugerido is { } monto ? $"Importe esperado: {Dinero.Texto(monto, MonedaReal)}" : string.Empty;
    private bool CambiaCuentaOFecha => _original is { } original &&
        ((CuentaSeleccionada is { } cuenta && cuenta.Id != original.CuentaId) || Fecha.Date != original.Fecha.Date);
    public bool HayDiferencia => Diferencia is not null and not 0 || CambiaCuentaOFecha;
    private decimal? Diferencia => decimal.TryParse(MontoRealTexto, out var real) ? real - Sugerido : null;
    public string DiferenciaTexto => Diferencia is { } diferencia && diferencia != 0
        ? $"Diferencia: {Dinero.Texto(diferencia, MonedaReal)}"
        : CambiaCuentaOFecha ? "Se corregirá la cuenta o fecha del movimiento original." : string.Empty;

    private Moneda _monedaReal;
    public Moneda MonedaReal
    {
        get => _monedaReal;
        set
        {
            if (SetProperty(ref _monedaReal, value))
            {
                RecargarCuenta();
                ActualizarImporte();
            }
        }
    }

    private CuentaBancaria? _cuentaSeleccionada;
    public CuentaBancaria? CuentaSeleccionada
    {
        get => _cuentaSeleccionada;
        set { if (SetProperty(ref _cuentaSeleccionada, value)) NotificarDiferencia(); }
    }

    private DateTime _fecha;
    public DateTime Fecha
    {
        get => _fecha;
        set
        {
            if (SetProperty(ref _fecha, value))
            {
                CargarTasa();
                ActualizarImporte();
            }
        }
    }

    private string _referencia = string.Empty;
    public string Referencia { get => _referencia; set => SetProperty(ref _referencia, value); }

    private string _comprobante = string.Empty;
    public string Comprobante { get => _comprobante; set => SetProperty(ref _comprobante, value); }

    private string _motivoDiferencia = string.Empty;
    public string MotivoDiferencia { get => _motivoDiferencia; set => SetProperty(ref _motivoDiferencia, value); }

    private string _montoRealTexto = string.Empty;
    public string MontoRealTexto
    {
        get => _montoRealTexto;
        set
        {
            if (SetProperty(ref _montoRealTexto, value))
                NotificarDiferencia();
        }
    }

    public AsientoBanco Resultado => new(CuentaSeleccionada!.Id, Fecha, Referencia, MonedaReal,
        decimal.Parse(MontoRealTexto), _tasa!, Comprobante, MotivoDiferencia, _diferenciaConfirmada,
        RespaldoMoneda);

    protected override bool Validar(out string? error)
    {
        _diferenciaConfirmada = false;
        if (RequiereConfirmarMoneda && string.IsNullOrWhiteSpace(RespaldoMoneda))
            error = "Indica el respaldo que confirma que el importe original está en USD.";
        else if (!_historico && MonedaDocumento is not null and not Moneda.USD)
            error = "Revisa el importe del documento. Debe estar respaldado en USD para registrar el movimiento.";
        else if (CuentaSeleccionada is null)
            error = NoHayCuentas ? AvisoSinCuentas : "Selecciona la cuenta del movimiento.";
        else if (!decimal.TryParse(MontoRealTexto, out var monto) || monto < 0.01m ||
                 monto >= 10_000_000_000_000_000m || monto != Dinero.Redondear(monto))
            error = "Indica un importe real positivo con hasta dos decimales.";
        else if (_tasa is null)
            error = TasaTexto;
        else if (Sugerido is null)
            error = "El equivalente supera el importe máximo que se puede registrar.";
        else if (Fecha.Date < CuentaSeleccionada.FechaApertura.Date)
            error = "La fecha del movimiento es anterior a la apertura de la cuenta.";
        else if ((HayDiferencia || _historico || RequiereComprobante) && string.IsNullOrWhiteSpace(Comprobante))
            error = "Indica el comprobante que respalda el importe real y la moneda.";
        else if (HayDiferencia && string.IsNullOrWhiteSpace(MotivoDiferencia))
            error = "Indica el motivo de la diferencia.";
        else
        {
            try { BancoService.ExigirTasa(Fecha, _tasa); }
            catch (InvalidOperationException ex) { error = ex.Message; return false; }

            error = null;
            _diferenciaConfirmada = !HayDiferencia || _dialogos.Confirmar("Confirmar importe real",
                $"{SugeridoTexto}\nImporte real: {Dinero.Texto(monto, MonedaReal)} · {CuentaSeleccionada.Nombre}\n" +
                $"{Fecha:dd/MM/yyyy} · {DiferenciaTexto}\n\n" +
                "¿Confirmar con el motivo y comprobante indicados?");
            return _diferenciaConfirmada;
        }
        return false;
    }

    private void RecargarCuenta()
    {
        var cuentas = Cuentas;
        OnPropertyChanged(nameof(Cuentas));
        CuentaSeleccionada = cuentas.Count == 1 && !_elegirCuenta ? cuentas[0] : null;
        OnPropertyChanged(nameof(NoHayCuentas));
        OnPropertyChanged(nameof(AvisoSinCuentas));
    }

    private void CargarTasa()
    {
        try
        {
            _tasa = DataSourceFactory.TasaBcv.ObtenerParaMovimiento(DateOnly.FromDateTime(Fecha));
            _errorTasa = null;
        }
        catch (Exception ex)
        {
            _tasa = null;
            _errorTasa = $"No se pudo leer la tasa: {ex.Message}";
        }
        OnPropertyChanged(nameof(TasaTexto));
    }

    private void ActualizarImporte()
    {
        OnPropertyChanged(nameof(SugeridoTexto));
        MontoRealTexto = Sugerido?.ToString("0.00") ?? string.Empty;
        NotificarDiferencia();
    }

    private void NotificarDiferencia()
    {
        OnPropertyChanged(nameof(HayDiferencia));
        OnPropertyChanged(nameof(DiferenciaTexto));
    }
}
