using System.Windows.Controls;

namespace ASO.Desktop.Views;

public partial class CompararProveedoresEditorView : UserControl
{
    public CompararProveedoresEditorView()
    {
        InitializeComponent();
    }

    private void RefrescarTotal(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (DataContext is ViewModels.CompararProveedoresEditorViewModel editor)
            Dispatcher.InvokeAsync(editor.RefrescarTotal);
    }
}
