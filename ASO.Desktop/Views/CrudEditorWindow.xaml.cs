using System.Windows;
using ASO.Desktop.ViewModels;

namespace ASO.Desktop.Views;

public partial class CrudEditorWindow : Window
{
    public CrudEditorWindow(CrudEditorViewModelBase editor)
    {
        InitializeComponent();
        Width = editor.AnchoEditor;
        // Por debajo de este ancho conservamos el espacio de las columnas y se desplaza el formulario.
        Formulario.MinWidth = editor.AnchoEditor * 0.75;
        DataContext = editor;
    }
}
