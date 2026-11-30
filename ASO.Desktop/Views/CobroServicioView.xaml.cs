using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ASO.Desktop.ViewModels;

namespace ASO.Desktop.Views;

public partial class CobroServicioView : UserControl
{
    public CobroServicioView()
    {
        InitializeComponent();
        Tabla.MouseDoubleClick += OnFilaDobleClick;
    }

    /// <summary>
    /// El doble clic sobre una fila abre la ficha del boleto, igual que en Registro de Operación.
    /// WPF no tiene gesto de doble clic enlazable a un comando, así que la vista solo traduce el
    /// gesto: lo que se abre y cuándo lo decide el comando del ViewModel.
    /// </summary>
    private void OnFilaDobleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject origen || !EsFila(origen))
            return;

        if (DataContext is CobroServicioViewModel vm && vm.VerBoletoCommand.CanExecute(null))
            vm.VerBoletoCommand.Execute(null);
    }

    private static bool EsFila(DependencyObject? nodo)
    {
        while (nodo is not null)
        {
            if (nodo is DataGridRow)
                return true;
            nodo = VisualTreeHelper.GetParent(nodo);
        }
        return false;
    }
}