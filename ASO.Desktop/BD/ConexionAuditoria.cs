using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ASO.Desktop.BD;

// Los triggers reciben el actor de ASO en la misma conexión que ejecuta la escritura.
internal sealed class ConexionAuditoria : DbConnectionInterceptor
{
    internal static ConexionAuditoria Instancia { get; } = new();

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (eventData.Context is AsoDbContext contexto)
        {
            using var comando = Preparar(connection, contexto);
            comando.ExecuteNonQuery();
        }
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is AsoDbContext contexto)
        {
            await using var comando = Preparar(connection, contexto);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static DbCommand Preparar(DbConnection conexion, AsoDbContext contexto)
    {
        var comando = conexion.CreateCommand();
        comando.CommandText = """
            EXEC sys.sp_set_session_context @key=N'AsoUsuarioId', @value=@usuarioId;
            EXEC sys.sp_set_session_context @key=N'AsoUsuario', @value=@usuario;
            EXEC sys.sp_set_session_context @key=N'AsoNucleo', @value=@nucleo;
            """;
        Agregar(comando, "@usuarioId", DbType.Int32, contexto.Actor?.Id);
        Agregar(comando, "@usuario", DbType.String, contexto.Actor?.NombreUsuario);
        Agregar(comando, "@nucleo", DbType.Int32, contexto.OrganizacionDelContexto);
        return comando;
    }

    private static void Agregar(DbCommand comando, string nombre, DbType tipo, object? valor)
    {
        var parametro = comando.CreateParameter();
        parametro.ParameterName = nombre;
        parametro.DbType = tipo;
        parametro.Value = valor ?? DBNull.Value;
        comando.Parameters.Add(parametro);
    }
}
