using ASO.Desktop.Models;

namespace ASO.Desktop.ViewModels;

public sealed class AsignacionRemesa<T>(IEnumerable<T> opciones, Func<T, string> etiqueta, int longitud = 150)
    : ViewModelBase where T : class, IEntidad<int>
{
    public IReadOnlyList<T> Opciones { get; } = opciones.ToArray();
    public int Longitud { get; } = longitud;

    private T? _seleccion;
    public T? Seleccion
    {
        get => _seleccion;
        set => SetProperty(ref _seleccion, value);
    }

    private bool _permitirExterno;
    public bool PermitirExterno
    {
        get => _permitirExterno;
        set
        {
            if (SetProperty(ref _permitirExterno, value) && !value)
                EsExterno = false;
        }
    }

    private bool _esExterno;
    public bool EsExterno
    {
        get => _esExterno;
        set
        {
            if (SetProperty(ref _esExterno, value && PermitirExterno))
                OnPropertyChanged(nameof(EsPropio));
        }
    }

    private string _texto = string.Empty;
    public string Texto
    {
        get => _texto;
        set => SetProperty(ref _texto, value);
    }

    public bool EsPropio => !EsExterno;
    public bool TieneTexto => !string.IsNullOrWhiteSpace(Texto) && Texto.Trim().Length <= Longitud;
    public int? Id => EsPropio ? Seleccion?.Id : null;
    public bool Indicada => EsExterno ? TieneTexto : Seleccion is not null;
    public string Identificacion => EsExterno ? Texto.Trim() : Seleccion is { } item ? etiqueta(item) : string.Empty;

    public void Cargar(int? id, string? texto)
    {
        Seleccion = Opciones.FirstOrDefault(e => e.Id == id);
        if (Seleccion is null && PermitirExterno && !string.IsNullOrWhiteSpace(texto))
        {
            Texto = texto;
            EsExterno = true;
        }
    }
}
