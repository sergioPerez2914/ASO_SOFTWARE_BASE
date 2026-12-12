using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ASO.Desktop.Views;

public partial class BoletoPesajeEditorView : UserControl
{
    public BoletoPesajeEditorView() => InitializeComponent();

    private void AceptarDigitos(object sender, TextCompositionEventArgs e) =>
        e.Handled = e.Text.Any(c => !char.IsAsciiDigit(c));

    private void CompletarDosDigitos(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { Text.Length: 1 } casilla && char.IsAsciiDigit(casilla.Text[0]))
            casilla.SetCurrentValue(TextBox.TextProperty, "0" + casilla.Text);
    }
}
