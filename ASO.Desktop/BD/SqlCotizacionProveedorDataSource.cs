using System.Collections.Generic;
using System.Linq;
using ASO.Desktop.Models;
using ASO.Desktop.Services;

namespace ASO.Desktop.BD;

public class SqlCotizacionProveedorDataSource : SqlCrudDataSource<CotizacionProveedor, int>, ICotizacionProveedorDataSource
{
    public override CotizacionProveedor Add(CotizacionProveedor item)
    {
        if (item.MonedaImporte != Moneda.USD)
            throw new InvalidOperationException("El precio de la cotización debe estar en USD.");
        return base.Add(item);
    }

    public IEnumerable<CotizacionProveedor> GetByRequisicion(int requisicionId)
        => Consultar(q => q.Where(c => c.RequisicionId == requisicionId));
}
