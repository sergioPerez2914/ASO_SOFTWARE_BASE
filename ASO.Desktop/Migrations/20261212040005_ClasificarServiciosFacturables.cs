using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class ClasificarServiciosFacturables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ServiciosConfirmadosParaCobro",
                table: "Remesas",
                type: "int",
                nullable: true);

            // Fija la clasificación cuando el padrón identifica a los tres prestadores.
            // Los códigos desconocidos requieren una revisión explícita.
            migrationBuilder.Sql("""
                UPDATE r
                SET [ServiciosConfirmadosParaCobro] =
                    CASE WHEN cod.Corte = cod.Propio THEN 1 ELSE 0 END +
                    CASE WHEN cod.AlzaEmpuje = cod.Propio THEN 2 ELSE 0 END +
                    CASE WHEN cod.Transporte = cod.Propio THEN 4 ELSE 0 END
                FROM [Remesas] AS r
                INNER JOIN [Organizaciones] AS n ON n.[Id] = r.[OrganizacionId]
                CROSS APPLY (VALUES (
                    UPPER(LTRIM(RTRIM(n.[CodigoCam]))),
                    UPPER(LTRIM(RTRIM(r.[NucleoCorteCodigo]))),
                    UPPER(LTRIM(RTRIM(r.[NucleoAlzaEmpujeCodigo]))),
                    UPPER(LTRIM(RTRIM(r.[NucleoTransporteCodigo])))
                )) AS cod(Propio, Corte, AlzaEmpuje, Transporte)
                WHERE r.[Estado] IN (1, 2) AND r.[FacturaClienteId] IS NULL
                    AND NOT EXISTS (
                        SELECT 1
                        FROM (VALUES (cod.Corte), (cod.AlzaEmpuje), (cod.Transporte)) AS p(Codigo)
                        WHERE p.Codigo = N'' OR (p.Codigo <> cod.Propio AND NOT EXISTS (
                            SELECT 1 FROM [NucleosColaboradores] AS c
                            WHERE c.[OrganizacionId] = r.[OrganizacionId]
                                AND UPPER(LTRIM(RTRIM(c.[CodigoCam]))) = p.Codigo
                        ))
                    );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ServiciosConfirmadosParaCobro",
                table: "Remesas");
        }
    }
}
