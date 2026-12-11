using System;
using System.Windows;
using ASO.Desktop.ViewModels;
using ASO.Desktop.Views;

namespace ASO.Desktop.Services;

/// <summary>
/// Implementación por defecto de <see cref="IServicioDialogo"/> usando ventanas WPF.
/// </summary>
public class ServicioDialogo : IServicioDialogo
{
    public bool MostrarEditor(CrudEditorViewModelBase editor)
    {
        var ventana = new CrudEditorWindow(editor);
        var app = Application.Current;
        var propietario = app?.Windows.OfType<Window>().FirstOrDefault(v => v.IsActive)
            ?? (app?.MainWindow is { IsVisible: true } principal ? principal : null);

        void Cerrar(object? sender, bool guardo) => ventana.DialogResult = guardo;
        editor.SolicitarCierre += Cerrar;
        try
        {
            return EscalaVentana.MostrarDialogo(ventana, propietario);
        }
        finally
        {
            editor.SolicitarCierre -= Cerrar;
        }
    }

    public bool Confirmar(string titulo, string mensaje)
    {
        var resultado = MessageBox.Show(mensaje, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question);
        return resultado == MessageBoxResult.Yes;
    }

    public void Informar(string titulo, string mensaje)
    {
        MessageBox.Show(mensaje, titulo, MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
