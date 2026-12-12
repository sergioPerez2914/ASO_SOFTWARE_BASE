using ASO.Desktop.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.BD;

public sealed class SqlNucleoColaboradorDataSource : SqlCrudDataSource<NucleoColaborador, int>
{
    public override NucleoColaborador Add(NucleoColaborador item)
    {
        try
        {
            return base.Add(item);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new InvalidOperationException("Ya hay un núcleo colaborador con ese C.O.D.", ex);
        }
    }
}
