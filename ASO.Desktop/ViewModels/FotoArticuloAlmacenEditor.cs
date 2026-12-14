using System.IO;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ASO.Desktop.Services;
using Microsoft.Win32;

namespace ASO.Desktop.ViewModels;

public sealed class FotoArticuloAlmacenEditor : ViewModelBase
{
    private readonly IServicioDialogo _dialogos;

    public FotoArticuloAlmacenEditor(byte[]? datos, IServicioDialogo dialogos)
    {
        _dialogos = dialogos;
        Datos = datos;
        Imagen = Cargar(datos);
        AdjuntarCommand = new RelayCommand(Adjuntar);
        QuitarCommand = new RelayCommand(() => Cambiar(null), () => Datos is not null);
    }

    public byte[]? Datos { get; private set; }
    public bool Cambio { get; private set; }
    public BitmapSource? Imagen { get; private set; }
    public ICommand AdjuntarCommand { get; }
    public ICommand QuitarCommand { get; }

    private void Adjuntar()
    {
        var archivo = new OpenFileDialog { Title = "Elegir foto del artículo", Filter = "Fotos JPG o PNG|*.jpg;*.jpeg;*.png" };
        if (archivo.ShowDialog() != true)
            return;

        try
        {
            using var origen = File.OpenRead(archivo.FileName);
            if (origen.Length > 32 * 1024 * 1024)
                throw new InvalidDataException("La foto supera el límite de 32 MB.");
            var decodificador = BitmapDecoder.Create(origen, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand);
            if (decodificador is not (PngBitmapDecoder or JpegBitmapDecoder))
                throw new InvalidDataException("Seleccione una imagen JPG o PNG.");

            var cuadro = decodificador.Frames[0];
            if ((long)cuadro.PixelWidth * cuadro.PixelHeight > 50_000_000)
                throw new InvalidDataException("La foto supera el límite de 50 megapíxeles.");
            var escala = Math.Min(1d, 1200d / Math.Max(cuadro.PixelWidth, cuadro.PixelHeight));
            var reducida = new TransformedBitmap(cuadro, new ScaleTransform(escala, escala));
            var codificador = new PngBitmapEncoder();
            codificador.Frames.Add(BitmapFrame.Create(reducida));
            using var salida = new MemoryStream();
            codificador.Save(salida);
            Cambiar(salida.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
                                       or FormatException or InvalidOperationException)
        {
            _dialogos.Informar("No se pudo abrir la foto", ex.Message);
        }
    }

    private void Cambiar(byte[]? datos)
    {
        Imagen = Cargar(datos);
        Datos = datos;
        Cambio = true;
        OnPropertyChanged(nameof(Imagen));
        CommandManager.InvalidateRequerySuggested();
    }

    internal static BitmapSource? Cargar(byte[]? datos)
    {
        if (datos is null)
            return null;
        using var origen = new MemoryStream(datos);
        var imagen = BitmapFrame.Create(origen, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        imagen.Freeze();
        return imagen;
    }
}
