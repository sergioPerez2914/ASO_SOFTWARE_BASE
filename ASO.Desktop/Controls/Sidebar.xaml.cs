using System;
using System.Windows.Controls;
using ASO.Desktop.Configuration;
using ASO.Desktop.Navigation;
using ASO.Desktop.Services;
using ASO.Desktop.ViewModels;

namespace ASO.Desktop.Controls;

public partial class Sidebar : UserControl
{
    private readonly SidebarViewModel _viewModel = new();
    private int _lecturaTasa;

    /// <summary>
    /// Se dispara cuando el usuario elige un módulo o uno de sus submódulos.
    /// </summary>
    public event EventHandler<NavegacionEventArgs>? NavegacionSolicitada;

    public Sidebar()
    {
        InitializeComponent();

        DataContext = _viewModel;
        _viewModel.NavegacionSolicitada += (_, e) => NavegacionSolicitada?.Invoke(this, e);

        Loaded += (_, _) =>
        {
            DataSourceFactory.TasaBcv.Actualizada += MostrarTasaActualizada;
            _ = CargarTasaAsync();
        };
        Unloaded += (_, _) =>
        {
            DataSourceFactory.TasaBcv.Actualizada -= MostrarTasaActualizada;
            _lecturaTasa++;
        };
    }

    private async Task CargarTasaAsync()
    {
        if (Ambito.OrganizacionId is not { } organizacionId)
            return;

        var lectura = ++_lecturaTasa;
        try
        {
            var tasa = await DataSourceFactory.TasaBcv.TextoActualAsync(organizacionId);
            if (lectura == _lecturaTasa && Ambito.OrganizacionId == organizacionId)
                TasaBcvLabel.Text = tasa ?? "Sin tasa BCV guardada";
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (lectura == _lecturaTasa && Ambito.OrganizacionId == organizacionId)
                TasaBcvLabel.Text = "Tasa BCV no disponible";
        }
    }

    private void MostrarTasaActualizada(int organizacionId)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (IsLoaded && Ambito.OrganizacionId == organizacionId)
                _ = CargarTasaAsync();
        });
    }

    /// <summary>Marca en el menú la sección visible, sin volver a pedir navegación.</summary>
    public void Sincronizar(Modulo modulo, Submodulo? submodulo) => _viewModel.Sincronizar(modulo, submodulo);
}
