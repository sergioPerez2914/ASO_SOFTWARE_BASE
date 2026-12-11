using System.Globalization;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.ViewModels;

public sealed class LecturaTelemetriaEditorViewModel(ActivoFlota activo, TelemetriaService servicio)
    : CrudEditorViewModelBase
{
    private readonly Guid _id = Guid.NewGuid();

    public override string Titulo => "Registrar lectura";
    public override string TextoAccion => "Registrar";
    public string Activo => activo.Etiqueta;
    public string Instrumento => activo.EsTransporte ? "Odómetro (km)" : "Horómetro (h)";
    public string Lectura { get; set; } = string.Empty;
    public string Nota { get; set; } = string.Empty;

    protected override bool Validar(out string? error)
    {
        const NumberStyles formato = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!decimal.TryParse(Lectura.Trim(), formato, CultureInfo.CurrentCulture, out var valor))
        {
            error = "Ingrese una lectura numérica sin separador de miles.";
            return false;
        }

        try
        {
            servicio.Registrar(_id, activo.Id, activo.EsTransporte, valor, Nota);
            error = null;
            return true;
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
