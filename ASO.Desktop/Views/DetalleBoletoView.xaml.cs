using System.Windows.Controls;

namespace ASO.Desktop.Views;

/// <summary>
/// Ficha de solo lectura del boleto del central, con estructura de factura.
/// Toda la lógica vive en <see cref="ViewModels.DetalleBoletoViewModel"/>.
/// </summary>
public partial class DetalleBoletoView : UserControl
{
    public DetalleBoletoView()
    {
        InitializeComponent();
    }
}
