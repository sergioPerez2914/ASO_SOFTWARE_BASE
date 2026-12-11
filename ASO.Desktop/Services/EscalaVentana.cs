using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace ASO.Desktop.Services;

/// <summary>
/// Escala lógica de la interfaz y dimensionado inicial de las ventanas modales.
/// </summary>
public static class EscalaVentana
{
    /// <summary>
    /// El factor guardado, acotado. Fuera de rango vale 1: un archivo de ajustes corrupto no
    /// puede dejar la ventana a escala 40 y sin forma de volver a Configuración para arreglarlo.
    /// </summary>
    public static double Factor
    {
        get
        {
            var escala = Ajustes.Actual.EscalaInterfaz;
            return escala is >= 0.5 and <= 3 ? escala : 1;
        }
    }

    /// <summary>
    /// Ajusta el tamaño antes de mostrar la ventana para que WPF la centre con sus límites definitivos.
    /// </summary>
    public static bool MostrarDialogo(Window ventana, Window? propietario = null)
    {
        ventana.Owner = propietario;
        ventana.WindowStartupLocation = propietario is null
            ? WindowStartupLocation.CenterScreen
            : WindowStartupLocation.CenterOwner;

        var factor = Factor;
        if (factor != 1 && ventana.Content is FrameworkElement raiz)
            raiz.LayoutTransform = new ScaleTransform(factor, factor);

        var area = ObtenerAreaTrabajo(propietario ?? ventana);
        ventana.MaxWidth = Math.Min(ventana.MaxWidth * factor, area.Width);
        ventana.MaxHeight = Math.Min(ventana.MaxHeight * factor, area.Height);
        ventana.MinWidth = Math.Min(ventana.MinWidth, ventana.MaxWidth);
        ventana.MinHeight = Math.Min(ventana.MinHeight, ventana.MaxHeight);
        // Math.Min conserva NaN (Auto) para que SizeToContent mida el formulario.
        ventana.Width = Math.Min(ventana.Width * factor, ventana.MaxWidth);
        ventana.Height = Math.Min(ventana.Height * factor, ventana.MaxHeight);
        ventana.SizeChanged += MantenerVisibleAlCrecer;

        return ventana.ShowDialog() == true;
    }

    private static void MantenerVisibleAlCrecer(object sender, SizeChangedEventArgs e)
    {
        var ventana = (Window)sender;
        if (!ventana.IsLoaded || ventana.WindowState != WindowState.Normal ||
            ventana.SizeToContent != SizeToContent.Height || e.NewSize.Height <= e.PreviousSize.Height)
            return;

        // WPF conserva la posición al crecer por contenido (por ejemplo, al aparecer un error).
        var area = ObtenerAreaTrabajo(ventana);
        var tope = Math.Max(area.Top, area.Bottom - e.NewSize.Height);
        if (ventana.Top > tope)
            ventana.Top = tope;
    }

    private static Rect ObtenerAreaTrabajo(Window referencia)
    {
        const uint monitorMasCercano = 2;
        var handle = new WindowInteropHelper(referencia).Handle;
        var monitor = IntPtr.Zero;
        if (handle != IntPtr.Zero)
            monitor = MonitorFromWindow(handle, monitorMasCercano);
        else if (GetCursorPos(out var cursor))
            monitor = MonitorFromPoint(cursor, monitorMasCercano);

        var info = new MonitorInfo { Tamano = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
            return SystemParameters.WorkArea;

        var dpi = VisualTreeHelper.GetDpi(referencia);
        return new Rect(
            info.AreaTrabajo.Izquierda / dpi.DpiScaleX,
            info.AreaTrabajo.Arriba / dpi.DpiScaleY,
            (info.AreaTrabajo.Derecha - info.AreaTrabajo.Izquierda) / dpi.DpiScaleX,
            (info.AreaTrabajo.Abajo - info.AreaTrabajo.Arriba) / dpi.DpiScaleY);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Punto
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangulo
    {
        public int Izquierda, Arriba, Derecha, Abajo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Tamano;
        public Rectangulo AreaTotal, AreaTrabajo;
        public uint Indicadores;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr ventana, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Punto punto, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Punto punto);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
