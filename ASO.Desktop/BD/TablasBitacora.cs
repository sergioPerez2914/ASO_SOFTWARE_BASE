using Microsoft.EntityFrameworkCore.Migrations;

namespace ASO.Desktop.BD;

// Catálogo del esquema al introducir la bitácora. Las migraciones que cambien una tabla
// auditada deben volver a generar su trigger con las columnas del esquema resultante.
internal static class TablasBitacora
{
    private sealed record Tabla(string Nombre, string Clave = "Id",
        string Nucleo = "COALESCE(i.OrganizacionId, d.OrganizacionId)", string Union = "");

    private static readonly Tabla[] Tablas =
    [
        new("ActivosFlota"), new("AjustesCombustible"), new("ConceptosNomina"),
        new("CotizacionesProveedor"), new("CuentasBancarias"), new("Empleados"),
        new("EntradasAlmacen"), new("EventosOperacion"), new("FacturasCliente"),
        new("FacturasProveedor"), new("Fincas"), new("Jornadas"), new("LecturasTelemetria"),
        new("Liquidaciones"), new("MantenimientoRegistros"), new("MovimientosBanco"),
        new("NucleosColaboradores"), new("OrdenesCompra"), new("PermisosUsuario"),
        new("PersonalCampo"), new("PeticionesCambio"), new("Proveedores"), new("RecargasCombustible"),
        new("RecepcionesMercancia"), new("ReglasMantenimiento"), new("Remesas"), new("Requisiciones"),
        new("SalidasInventario"), new("StockCombustible"), new("Tarifas"), new("TasasBcv"),
        new("TasasBcvPorDia"), new("TrasladosCombustible"), new("Usuarios"), new("ValesCombustible"), new("Zafras"),
        new("BoletosPesaje", "RemesaId Unidad Posicion"), new("FotosBoletosPesaje", "RemesaId Unidad Posicion"),
        new("FotosArticulosAlmacen", "OrganizacionId ArticuloCodigo"), new("Inventarios", "Codigo"),
        new("RemolquesRemesa", "RemesaId Posicion"), new("Organizaciones", Nucleo: "COALESCE(i.Id, d.Id)"),
        Hija("CotizacionProveedorLinea", "CotizacionesProveedor", "CotizacionProveedorId"),
        Hija("FacturaClienteLinea", "FacturasCliente", "FacturaClienteId"),
        Hija("FacturaProveedorLinea", "FacturasProveedor", "FacturaProveedorId"),
        Hija("LiquidacionLinea", "Liquidaciones", "LiquidacionId"),
        Hija("OrdenCompraLinea", "OrdenesCompra", "OrdenCompraId"),
        Hija("RecepcionMercanciaLinea", "RecepcionesMercancia", "RecepcionMercanciaId"),
        Hija("RequisicionLinea", "Requisiciones", "RequisicionId"),
        Hija("Lote", "Fincas", "FincaId"),
        Hija("Tablon", "Lote", "LoteId",
            enlaceNucleo: "LEFT JOIN dbo.Fincas AS p ON p.Id = padre.FincaId"),
        Hija("DestinosRecepcionCombustible", "RecepcionMercanciaLinea", "RecepcionMercanciaLineaId",
            clave: "RecepcionMercanciaLineaId StockId",
            enlaceNucleo: "LEFT JOIN dbo.RecepcionesMercancia AS p ON p.Id = padre.RecepcionMercanciaId")
    ];

    private static Tabla Hija(string nombre, string padre, string fk, string clave = "Id",
        string? enlaceNucleo = null)
    {
        var alias = enlaceNucleo is null ? "p" : "padre";
        return new Tabla(nombre, clave,
            "COALESCE(p.OrganizacionId, TRY_CONVERT(int, SESSION_CONTEXT(N'AsoNucleo')))",
            $"LEFT JOIN dbo.[{padre}] AS {alias} ON {alias}.Id = COALESCE(i.[{fk}], d.[{fk}]) {enlaceNucleo}");
    }

    internal static bool Incluye(string tabla) => Tablas.Any(t => t.Nombre == tabla);

    internal static void CrearTriggers(MigrationBuilder migration)
    {
        foreach (var tabla in Tablas)
            migration.Sql(ConstruirTrigger(tabla));
    }

    internal static void QuitarTriggers(MigrationBuilder migration)
    {
        foreach (var tabla in Tablas)
            migration.Sql($"DROP TRIGGER IF EXISTS dbo.[TR_ASO_Bitacora_{tabla.Nombre}];");
    }

    private static string ConstruirTrigger(Tabla tabla)
    {
        var claves = tabla.Clave.Split(' ');
        var unionClaves = string.Join(" AND ", claves.Select(c => $"i.[{c}] = d.[{c}]"));
        var valoresClave = claves.Select(c => $"CONVERT(nvarchar(450), COALESCE(i.[{c}], d.[{c}]))").ToArray();
        var registro = valoresClave.Length == 1 ? valoresClave[0] : $"CONCAT_WS(N' / ', {string.Join(", ", valoresClave)})";
        var clave = claves[0];
        var camposPrivados = tabla.Nombre switch
        {
            "Usuarios" => CampoReservado("PasswordHash", "Contraseña") + CampoReservado("PasswordSalt", "Datos de autenticación"),
            "FotosBoletosPesaje" => CampoReservado("Contenido", "Imagen"),
            "FotosArticulosAlmacen" => CampoReservado("Datos", "Imagen"),
            _ => ""
        };
        var cuerpo = $"""
            CREATE OR ALTER TRIGGER dbo.[TR_ASO_Bitacora_{tabla.Nombre}] ON dbo.[{tabla.Nombre}]
            AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                INSERT dbo.RegistrosAuditoria
                    (OrganizacionId, UsuarioId, UsuarioNombre, Accion, Entidad, Registro, Detalle)
                SELECT nucleo.Id, TRY_CONVERT(int, SESSION_CONTEXT(N'AsoUsuarioId')),
                    COALESCE(CONVERT(nvarchar(150), SESSION_CONTEXT(N'AsoUsuario')), N'Sistema'),
                    CASE WHEN d.[{clave}] IS NULL THEN N'Alta' WHEN i.[{clave}] IS NULL THEN N'Baja' ELSE N'Modificación' END,
                    N'{tabla.Nombre}', {registro}, COALESCE(cambios.Detalle, N'[]')
                FROM inserted AS i FULL JOIN deleted AS d ON {unionClaves}
                {tabla.Union}
                CROSS APPLY (SELECT {tabla.Nucleo} AS Id) AS nucleo
                CROSS APPLY (
                    SELECT (
                        SELECT campo.Campo, campo.Antes, campo.Despues
                        FROM (
                            SELECT COALESCE(a.[key], n.[key]) AS Campo, a.value AS Antes, n.value AS Despues
                            FROM OPENJSON((SELECT _COLUMNAS_ANTES_ FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)) AS a
                            FULL JOIN OPENJSON((SELECT _COLUMNAS_DESPUES_ FOR JSON PATH, WITHOUT_ARRAY_WRAPPER)) AS n
                                ON a.[key] = n.[key]
                            WHERE a.value IS NULL OR n.value IS NULL
                                OR DATALENGTH(a.value) <> DATALENGTH(n.value)
                                OR CONVERT(varbinary(max), a.value) <> CONVERT(varbinary(max), n.value)
                            {camposPrivados}
                        ) AS campo
                        ORDER BY campo.Campo
                        FOR JSON PATH, INCLUDE_NULL_VALUES
                    ) AS Detalle
                ) AS cambios
                WHERE nucleo.Id IS NOT NULL
                    AND (i.[{clave}] IS NULL OR d.[{clave}] IS NULL OR cambios.Detalle <> N'[]');
            END;
            """;

        return $"""
            DECLARE @antes nvarchar(max), @despues nvarchar(max), @trigger nvarchar(max);
            SELECT
                @antes = STRING_AGG(CONVERT(nvarchar(max), N'd.' + QUOTENAME(name) + N' AS ' + QUOTENAME(name)), N',')
                    WITHIN GROUP (ORDER BY column_id),
                @despues = STRING_AGG(CONVERT(nvarchar(max), N'i.' + QUOTENAME(name) + N' AS ' + QUOTENAME(name)), N',')
                    WITHIN GROUP (ORDER BY column_id)
            FROM sys.columns
            WHERE object_id = OBJECT_ID(N'dbo.{tabla.Nombre}') AND is_computed = 0
                AND system_type_id NOT IN (34, 165, 173, 189)
                AND name <> N'OrganizacionId'
                AND name NOT LIKE N'%Password%' AND name NOT LIKE N'%Contrase%'
                AND name NOT LIKE N'%Token%' AND name NOT LIKE N'%Clave%' AND name NOT LIKE N'%Secreto%'
                AND name NOT LIKE N'%Salt%';
            SET @trigger = REPLACE(REPLACE(CONVERT(nvarchar(max), N'{cuerpo.Replace("'", "''")}'), N'_COLUMNAS_ANTES_', @antes),
                N'_COLUMNAS_DESPUES_', @despues);
            EXEC sys.sp_executesql @trigger;
            """;
    }

    private static string CampoReservado(string columna, string etiqueta) => $"""

        UNION ALL
        SELECT N'{etiqueta}', N'(reservado)', N'(actualizado)'
        WHERE (i.[{columna}] IS NOT NULL OR d.[{columna}] IS NOT NULL)
          AND (i.[{columna}] IS NULL OR d.[{columna}] IS NULL
               OR DATALENGTH(i.[{columna}]) <> DATALENGTH(d.[{columna}])
               OR CONVERT(varbinary(max), i.[{columna}]) <> CONVERT(varbinary(max), d.[{columna}]))
        """;
}
