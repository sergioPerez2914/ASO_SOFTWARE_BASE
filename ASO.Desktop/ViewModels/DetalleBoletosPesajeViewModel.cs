using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using ASO.Desktop.Models;
using ASO.Desktop.Services;
using Microsoft.Win32;

namespace ASO.Desktop.ViewModels;

public sealed class DetalleBoletosPesajeViewModel : CrudEditorViewModelBase
{
    private const int MaximoFotoBytes = 10 * 1024 * 1024;
    private readonly Remesa _remesa;
    private readonly IRemesaDataSource _fuente;
    private readonly ISesionActual _sesion;
    private readonly IServicioDialogo _dialogos;

    public DetalleBoletosPesajeViewModel(Remesa remesa, IRemesaDataSource fuente,
        ISesionActual sesion, IServicioDialogo dialogos)
    {
        _remesa = remesa;
        _fuente = fuente;
        _sesion = sesion;
        _dialogos = dialogos;
        Boletos = fuente.ObtenerBoletosPesaje(remesa.Id);
        ExportarBoletoCommand = new RelayCommand(() =>
        {
            if (Seleccionado is { } boleto)
                Exportar([boleto], $"{boleto.Unidad.ToString().ToLowerInvariant()}-{boleto.Posicion}");
        }, () => Seleccionado is not null);
        ExportarTodosCommand = new RelayCommand(() => Exportar(Boletos, "boletos"), () => Boletos.Count > 1);
        AdjuntarFotoCommand = new RelayCommand(AdjuntarFoto, PuedeAdjuntar);
        Seleccionado = Boletos.FirstOrDefault();
    }

    public override string Titulo => $"Boletos de pesaje · Remesa Nº {_remesa.Id}";
    public override double AnchoEditor => Ancho.Amplio;
    public override string TextoAccion => "Cerrar";
    public override bool MuestraCancelar => false;
    public IReadOnlyList<BoletoPesaje> Boletos { get; }
    public string Resumen => _remesa.Estado == EstadoRemesa.Recibida
        ? $"Distancia impresa · {_remesa.DistanciaBoletoKm:0.##} km    Neto total · {_remesa.PesoNetoT:N3} t"
        : _remesa.RecepcionTexto;
    public ICommand ExportarBoletoCommand { get; }
    public ICommand ExportarTodosCommand { get; }
    public ICommand AdjuntarFotoCommand { get; }

    private BoletoPesaje? _seleccionado;
    public BoletoPesaje? Seleccionado
    {
        get => _seleccionado;
        set
        {
            if (!SetProperty(ref _seleccionado, value))
                return;
            OnPropertyChanged(nameof(Campos));
            RecargarFoto();
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public IReadOnlyList<CampoBoletoPesaje> Campos => Seleccionado is { } boleto
        ? PdfBoletoPesaje.Campos(_remesa, boleto) : [];

    private BitmapSource? _foto;
    public BitmapSource? Foto
    {
        get => _foto;
        private set
        {
            if (SetProperty(ref _foto, value))
                OnPropertyChanged(nameof(TieneFoto));
        }
    }

    public bool TieneFoto => Foto is not null;

    private bool PuedeAdjuntar() => Seleccionado is not null && _remesa.Estado == EstadoRemesa.Recibida &&
        _sesion.Puede(Permisos.Remesas.Recepcion);

    private void RecargarFoto()
    {
        Foto = null;
        if (Seleccionado is { } boleto && _fuente.ObtenerFotoBoleto(_remesa.Id, boleto.Identidad) is { } bytes)
            Foto = Decodificar(bytes);
    }

    private void AdjuntarFoto()
    {
        if (!PuedeAdjuntar() || Seleccionado is not { } boleto)
            return;
        var dialogo = new OpenFileDialog { Filter = "Fotos JPEG o PNG|*.jpg;*.jpeg;*.png", CheckFileExists = true };
        if (dialogo.ShowDialog() != true)
            return;
        if (TieneFoto && !_dialogos.Confirmar("Reemplazar foto", "¿Reemplazar la foto de referencia de este boleto?"))
            return;

        try
        {
            using var archivo = File.OpenRead(dialogo.FileName);
            if (archivo.Length is <= 0 or > MaximoFotoBytes)
                throw new InvalidOperationException("La foto debe tener un tamaño de hasta 10 MB.");
            var bytes = new byte[archivo.Length];
            archivo.ReadExactly(bytes);
            var imagen = Decodificar(bytes);
            _fuente.GuardarFotoBoleto(_remesa.Id, boleto.Identidad, bytes);
            Foto = imagen;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or FormatException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            _dialogos.Informar("Foto de referencia", ex.Message);
        }
    }

    private static BitmapSource Decodificar(byte[] bytes)
    {
        using var memoria = new MemoryStream(bytes, writable: false);
        var decoder = BitmapDecoder.Create(memoria, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder is not (JpegBitmapDecoder or PngBitmapDecoder))
            throw new InvalidOperationException("Seleccione una imagen JPEG o PNG.");
        var imagen = decoder.Frames[0];
        if (imagen.CanFreeze)
            imagen.Freeze();
        return imagen;
    }

    private void Exportar(IReadOnlyList<BoletoPesaje> boletos, string sufijo)
    {
        var dialogo = new SaveFileDialog
        {
            Filter = "Documento PDF|*.pdf", DefaultExt = ".pdf", AddExtension = true,
            FileName = $"remesa-{_remesa.Id}-{sufijo}.pdf"
        };
        if (dialogo.ShowDialog() != true)
            return;
        try
        {
            PdfBoletoPesaje.Exportar(dialogo.FileName, _remesa, boletos);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _dialogos.Informar("Exportar boletos", ex.Message);
        }
    }

    protected override bool Validar(out string? error)
    {
        error = null;
        return true;
    }
}
