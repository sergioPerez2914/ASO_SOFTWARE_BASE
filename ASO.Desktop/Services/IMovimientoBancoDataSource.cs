using System.Collections.Generic;
using ASO.Desktop.Models;

namespace ASO.Desktop.Services;

/// <summary>
/// Asientos del libro de banco. La implementa una fuente EF Core; la interfaz mantiene la UI y
/// los ViewModels ajenos a la persistencia.
/// </summary>
public interface IMovimientoBancoDataSource : ICrudDataSource<MovimientoBanco, int>
{
    IEnumerable<MovimientoBanco> GetByCuenta(int cuentaId);

    /// <summary>
    /// Los asientos que ya nacieron de un documento. Es la consulta que sostiene el
    /// anti-doble-asiento: antes de escribir el cobro o el pago se comprueba que ese documento no
    /// tenga ya el suyo.
    /// </summary>
    IEnumerable<MovimientoBanco> GetByOrigen(OrigenMovimiento origen, int origenId);

    MovimientoBanco AsentarDocumento(MovimientoBanco movimiento);
    MovimientoBanco AnularConOrigen(int id, string motivo);
    MovimientoBanco RevisarHistorico(MovimientoBanco revisado);
    void AsentarTransferencia(MovimientoBanco salida, MovimientoBanco entrada);
    MovimientoBanco CambiarConciliacion(int id, int? usuarioId);
}
