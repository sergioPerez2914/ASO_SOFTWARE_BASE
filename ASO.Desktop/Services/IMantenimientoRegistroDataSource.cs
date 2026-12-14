using System.Collections.Generic;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>Constancias de mantenimiento realizado. Se registran vía <see cref="MantenimientoService"/>.</summary>
public interface IMantenimientoRegistroDataSource : ICrudDataSource<MantenimientoRegistro, int>
{
    IEnumerable<MantenimientoRegistro> GetByActivo(int activoId);
    IEnumerable<MantenimientoRegistro> ObtenerExtras(int empleadoId, DateTime hasta);
    MantenimientoRegistro RegistrarTrabajo(MantenimientoRegistro registro, FacturaProveedor? factura, int? existenteId,
        IReadOnlyList<SalidaInventario> salidas, MovimientoBanco? pago, EventoOperacion? evento, bool usaOdometro);
}
