using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class LimitarCategoriasAlmacen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Las categorías libres se normalizan antes de habilitar la restricción.
            // Una salida confirmada a flota o mantenimiento acredita el uso anterior como repuesto.
            migrationBuilder.Sql("""
                UPDATE i
                SET [Categoria] = CASE
                    WHEN LTRIM(RTRIM(i.[Categoria])) COLLATE Latin1_General_100_CI_AI
                        IN (N'Variado', N'Variados', N'Varios') THEN N'Variado'
                    WHEN LTRIM(RTRIM(i.[Categoria])) COLLATE Latin1_General_100_CI_AI
                        IN (N'Repuesto', N'Repuestos') THEN N'Repuestos'
                    WHEN EXISTS (
                        SELECT 1
                        FROM [SalidasInventario] s
                        WHERE s.[OrganizacionId] = i.[OrganizacionId]
                            AND s.[ArticuloCodigo] = i.[Codigo]
                            AND s.[Estado] = 1
                            AND (s.[ActivoId] IS NOT NULL OR s.[MantenimientoId] IS NOT NULL)
                    ) THEN N'Repuestos'
                    ELSE N'Variado'
                END
                FROM [Inventarios] i;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Inventarios_Categoria",
                table: "Inventarios",
                sql: "[Categoria] COLLATE Latin1_General_100_BIN2 IN (N'Repuestos', N'Variado') AND DATALENGTH([Categoria]) = DATALENGTH(RTRIM([Categoria]))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Inventarios_Categoria",
                table: "Inventarios");
        }
    }
}
