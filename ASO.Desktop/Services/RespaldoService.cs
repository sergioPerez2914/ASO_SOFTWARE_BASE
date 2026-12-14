using System.Data;
using System.Globalization;
using System.IO;
using ASO.Desktop.BD;
using ASO.Desktop.Configuration;
using ASO.Desktop.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASO.Desktop.Services;

internal sealed record ResultadoRespaldo(int Codigo, string Mensaje);

internal sealed class RespaldoService(ISesionActual sesion)
{
    private const string Candado = "ASO:Respaldo";
    private const int Conservar = 14;
    private const string Patron = "ASO-*.bak";

    internal bool PuedeAdministrar => sesion.UsuarioActual?.Rol == Rol.Desarrollador;

    internal string Carpeta
    {
        get { ExigirDesarrollador(); return AppConfig.CarpetaRespaldos; }
    }

    internal string? DiagnosticoLocal()
    {
        ExigirDesarrollador();
        return LeerRegistroLocal();
    }

    internal async Task<(List<RegistroRespaldo> Filas, RegistroRespaldo? Ultimo)> HistorialAsync()
    {
        ExigirDesarrollador();
        await using var db = new AsoDbContext();
        var consulta = db.RegistrosRespaldo.AsNoTracking().OrderByDescending(r => r.FechaUtc).ThenByDescending(r => r.Id);
        var filas = await consulta.Take(50).ToListAsync();
        var ultimo = filas.FirstOrDefault(r => r.Verificado) ?? await consulta.FirstOrDefaultAsync(r => r.Verificado);
        return (filas, ultimo);
    }

    internal Task<ResultadoRespaldo> ManualAsync()
    {
        ExigirDesarrollador();
        return EjecutarAsync(false, sesion.UsuarioActual!.NombreUsuario);
    }

    internal static Task<ResultadoRespaldo> ProgramadoAsync() => EjecutarAsync(true, "Programador de Windows");

    private void ExigirDesarrollador()
    {
        if (!PuedeAdministrar)
            throw new InvalidOperationException("Solo el Desarrollador puede administrar los respaldos.");
    }

    private static async Task<ResultadoRespaldo> EjecutarAsync(bool programado, string usuario)
    {
        var registro = new RegistroRespaldo
        {
            FechaUtc = DateTime.UtcNow,
            Programado = programado,
            UsuarioNombre = usuario,
            Equipo = Environment.MachineName
        };
        string? temporal = null;
        string etapa = "conectar a la base";
        try
        {
            // Mantener abierta esta conexión conserva el candado de sesión durante todo el trabajo.
            await using var conexion = new SqlConnection(AppConfig.ConnectionString);
            await conexion.OpenAsync().ConfigureAwait(false);
            using var local = new SqlCommand("SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'));", conexion);
            if (await local.ExecuteScalarAsync().ConfigureAwait(false) is not 1)
                throw new InvalidOperationException("El respaldo local requiere una instancia SQL Server LocalDB.");

            etapa = "obtener el bloqueo de respaldo";
            using var bloquear = new SqlCommand("""
                DECLARE @resultado int;
                EXEC @resultado = sys.sp_getapplock @Resource=@recurso, @LockMode='Exclusive',
                    @LockOwner='Session', @LockTimeout=0;
                SELECT @resultado;
                """, conexion);
            bloquear.Parameters.Add("@recurso", SqlDbType.NVarChar, 255).Value = Candado;
            if (await bloquear.ExecuteScalarAsync().ConfigureAwait(false) is not int codigo || codigo < 0)
            {
                const string ocupado = "Hay otro respaldo en curso. Intenta de nuevo cuando termine.";
                if (programado)
                    GuardarRegistroLocal(ocupado);
                return new ResultadoRespaldo(2, ocupado);
            }

            try
            {
                etapa = "consultar el historial";
                await using var db = new AsoDbContext();
                if (programado)
                {
                    var inicioDiaUtc = DateTime.Today.ToUniversalTime();
                    var respaldosHoy = await db.RegistrosRespaldo.AsNoTracking()
                        .Where(r => r.Programado && r.Verificado && r.FechaUtc >= inicioDiaUtc)
                        .Select(r => r.Archivo).ToListAsync().ConfigureAwait(false);
                    if (respaldosHoy.Any(File.Exists))
                        return new ResultadoRespaldo(0, "Ya existe un respaldo programado verificado hoy.");
                }

                etapa = "preparar la carpeta";
                var carpeta = AppConfig.CarpetaRespaldos;
                Directory.CreateDirectory(carpeta);
                var marca = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                var archivo = Path.Combine(carpeta, $"ASO-{marca}-{Guid.NewGuid():N}.bak");
                temporal = archivo + ".parcial";
                if (temporal.Length > 1024)
                    throw new PathTooLongException();

                etapa = "generar la copia";
                // El nombre sale de la conexión activa. Se escapa como identificador SQL.
                var baseSql = conexion.Database.Replace("]", "]]", StringComparison.Ordinal);
                await EjecutarArchivoAsync(conexion, $"BACKUP DATABASE [{baseSql}] TO DISK = @ruta WITH COPY_ONLY, CHECKSUM;",
                    temporal).ConfigureAwait(false);
                etapa = "verificar la copia";
                await EjecutarArchivoAsync(conexion, "RESTORE VERIFYONLY FROM DISK = @ruta WITH CHECKSUM;",
                    temporal).ConfigureAwait(false);
                var tamano = new FileInfo(temporal).Length;
                etapa = "publicar la copia";
                File.Move(temporal, archivo);
                temporal = null;
                registro.Archivo = archivo;
                registro.TamanoBytes = tamano;
                registro.Verificado = true;
                registro.FechaUtc = DateTime.UtcNow;

                etapa = "guardar el historial";
                db.RegistrosRespaldo.Add(registro);
                await db.SaveChangesAsync().ConfigureAwait(false);
                await LimpiarAsync(db, carpeta).ConfigureAwait(false);
                return new ResultadoRespaldo(0, $"Respaldo verificado en {archivo}");
            }
            finally
            {
                // Con pooling, cerrar no siempre termina la sesión física.
                await LiberarAsync(conexion).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            var mensaje = $"Falló el respaldo al {etapa}. {DescripcionError(ex)}";
            if (registro.Verificado)
                mensaje += $" La copia verificada está en {registro.Archivo}.";

            GuardarRegistroLocal(mensaje);
            if (temporal is not null)
                BorrarTemporal(temporal);
            if (!registro.Verificado)
                await AnotarFalloAsync(registro, mensaje).ConfigureAwait(false);
            return new ResultadoRespaldo(1, mensaje);
        }
    }

    private static async Task EjecutarArchivoAsync(SqlConnection conexion, string sql, string ruta)
    {
        using var comando = new SqlCommand(sql, conexion) { CommandTimeout = 3600 };
        comando.Parameters.Add("@ruta", SqlDbType.NVarChar, 1024).Value = ruta;
        await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    private static async Task LiberarAsync(SqlConnection conexion)
    {
        try
        {
            using var comando = new SqlCommand("EXEC sys.sp_releaseapplock @Resource=@recurso, @LockOwner='Session';", conexion);
            comando.Parameters.Add("@recurso", SqlDbType.NVarChar, 255).Value = Candado;
            await comando.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            SqlConnection.ClearPool(conexion);
            GuardarRegistroLocal($"No se pudo liberar el bloqueo. {DescripcionError(ex)}");
        }
    }

    private static async Task LimpiarAsync(AsoDbContext db, string carpeta)
    {
        try
        {
            var archivos = Directory.EnumerateFiles(carpeta, Patron).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var verificados = await db.RegistrosRespaldo.AsNoTracking().Where(r => r.Verificado)
                .OrderByDescending(r => r.FechaUtc).ThenByDescending(r => r.Id)
                .Select(r => r.Archivo).ToListAsync().ConfigureAwait(false);
            foreach (var anterior in verificados.Distinct(StringComparer.OrdinalIgnoreCase).Where(archivos.Contains).Skip(Conservar))
                File.Delete(anterior);
        }
        catch (Exception ex)
        {
            GuardarRegistroLocal($"No se pudieron limpiar las copias anteriores. {DescripcionError(ex)}");
        }
    }

    private static async Task AnotarFalloAsync(RegistroRespaldo registro, string mensaje)
    {
        try
        {
            await using var db = new AsoDbContext();
            registro.Error = mensaje.Length <= 500 ? mensaje : mensaje[..500];
            db.RegistrosRespaldo.Add(registro);
            await db.SaveChangesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            GuardarRegistroLocal($"No se pudo guardar el intento en la base. {DescripcionError(ex)}");
        }
    }

    private static string DescripcionError(Exception ex) => ex switch
    {
        SqlException sql => $"SQL Server devolvió el código {sql.Number}.",
        UnauthorizedAccessException => "La cuenta de Windows no tiene acceso a la carpeta.",
        IOException io => $"Error de archivo ({io.HResult:X8}). Revisa el espacio y la carpeta.",
        InvalidOperationException { Message: "El respaldo local requiere una instancia SQL Server LocalDB." } => ex.Message,
        _ => $"Código {ex.HResult:X8}."
    };

    private static void BorrarTemporal(string temporal)
    {
        try { File.Delete(temporal); }
        catch (Exception ex) { GuardarRegistroLocal($"Quedó un archivo parcial. {DescripcionError(ex)}"); }
    }

    private static string? LeerRegistroLocal()
    {
        try { return File.Exists(AppConfig.RegistroRespaldos) ? File.ReadLines(AppConfig.RegistroRespaldos).LastOrDefault() : null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static void GuardarRegistroLocal(string mensaje)
    {
        try
        {
            var ruta = AppConfig.RegistroRespaldos;
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.AppendAllText(ruta, $"{DateTimeOffset.Now:O} {mensaje}{Environment.NewLine}");
        }
        catch (Exception ex) { System.Diagnostics.Trace.TraceError(mensaje + " " + DescripcionError(ex)); }
    }
}
