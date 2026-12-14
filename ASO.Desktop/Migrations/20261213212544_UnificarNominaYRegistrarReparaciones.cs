using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class UnificarNominaYRegistrarReparaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            CambiarReferenciaRemolque(migrationBuilder, admiteExterno: true);

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoAlzadoraId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoChoferId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoCosechadoraId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoRemeseroId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoSupervisorId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoTractorId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NucleoTransporteNombre",
                table: "Remesas",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OperadorAlzadoraNombre",
                table: "Remesas",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SupervisorNombre",
                table: "Remesas",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "EmpleadoId",
                table: "MantenimientoRegistros",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EsExterno",
                table: "MantenimientoRegistros",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PagoDirecto",
                table: "MantenimientoRegistros",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<decimal>(
                name: "TarifaMonto",
                table: "LiquidacionLinea",
                type: "decimal(22,6)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Kilometros",
                table: "LiquidacionLinea",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MantenimientoId",
                table: "LiquidacionLinea",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RemesaId",
                table: "LiquidacionLinea",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FrecuenciaEmpleado",
                table: "Liquidaciones",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoNominaEmpleado",
                table: "Liquidaciones",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Frecuencia",
                table: "Empleados",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Roles",
                table: "Empleados",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "SueldoMensualUsd",
                table: "Empleados",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TarifaToneladaUsd",
                table: "Empleados",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TipoNomina",
                table: "Empleados",
                type: "int",
                nullable: false,
                defaultValue: 0);
            migrationBuilder.AddColumn<int>(
                name: "EmpleadoUnificadoId",
                table: "PersonalCampo",
                type: "int",
                nullable: true);

            // Conserva los dos identificadores históricos. El vínculo nuevo se establece solo
            // si el código pertenece al núcleo y la cédula identifica a una sola persona.
            const string migrarPersonal = """
                SELECT p.Id, p.OrganizacionId, p.Nombre, p.Activo, p.Rol,
                    UPPER(REPLACE(REPLACE(LTRIM(RTRIM(p.Cedula)), N' ', N''), N'-', N'')) AS Cedula,
                    UPPER(LTRIM(RTRIM(p.Nombre))) AS NombreNormalizado
                INTO #CampoPropio
                FROM dbo.PersonalCampo p
                JOIN dbo.Organizaciones o ON o.Id = p.OrganizacionId
                WHERE UPPER(LTRIM(RTRIM(p.NucleoCodigo))) = UPPER(LTRIM(RTRIM(o.CodigoCam)))
                    AND LTRIM(RTRIM(o.CodigoCam)) <> N'';

                SELECT c.OrganizacionId, c.Cedula,
                    MAX(CASE WHEN c.Rol IN (0, 1) THEN 1 ELSE 0 END) |
                    MAX(CASE WHEN c.Rol = 2 THEN 2 ELSE 0 END) |
                    MAX(CASE WHEN c.Rol = 3 THEN 16 ELSE 0 END) AS Roles,
                    MIN(c.Nombre) AS Nombre,
                    MAX(CONVERT(int, c.Activo)) AS Activo,
                    MIN(c.Id) AS PersonaId
                INTO #Candidatos
                FROM #CampoPropio c
                WHERE c.Cedula <> N'' AND c.NombreNormalizado <> N''
                GROUP BY c.OrganizacionId, c.Cedula
                HAVING MIN(c.NombreNormalizado) = MAX(c.NombreNormalizado);

                SELECT e.OrganizacionId,
                    UPPER(REPLACE(REPLACE(LTRIM(RTRIM(e.Cedula)), N' ', N''), N'-', N'')) AS Cedula,
                    COUNT(*) AS Coincidencias, MIN(e.Id) AS EmpleadoId
                INTO #EmpleadosPrevios
                FROM dbo.Empleados e
                GROUP BY e.OrganizacionId, UPPER(REPLACE(REPLACE(LTRIM(RTRIM(e.Cedula)), N' ', N''), N'-', N''));

                UPDATE dbo.Empleados
                SET Roles = Roles |
                    CASE UPPER(LTRIM(RTRIM(Cargo)))
                        WHEN N'TRACTORISTA' THEN 1 WHEN N'OPERADOR' THEN 1 WHEN N'CHOFER' THEN 2
                        WHEN N'SUPERVISOR' THEN 4 WHEN N'MECÁNICO' THEN 8 WHEN N'MECANICO' THEN 8
                        WHEN N'REMESERO' THEN 16 ELSE 0 END,
                    Cargo = CASE WHEN UPPER(LTRIM(RTRIM(Cargo))) = N'TRACTORISTA' THEN N'OPERADOR' ELSE Cargo END;

                INSERT INTO dbo.Empleados (OrganizacionId, Nombre, Cedula, Cargo, Activo, TipoNomina, Frecuencia, Roles)
                SELECT c.OrganizacionId, c.Nombre, p.Cedula, N'', c.Activo, 0, 0, c.Roles
                FROM #Candidatos c
                JOIN dbo.PersonalCampo p ON p.Id = c.PersonaId
                LEFT JOIN #EmpleadosPrevios e ON e.OrganizacionId = c.OrganizacionId AND e.Cedula = c.Cedula
                WHERE e.EmpleadoId IS NULL;

                SELECT e.OrganizacionId,
                    UPPER(REPLACE(REPLACE(LTRIM(RTRIM(e.Cedula)), N' ', N''), N'-', N'')) AS Cedula,
                    MIN(e.Id) AS EmpleadoId
                INTO #MapaEmpleados
                FROM dbo.Empleados e
                GROUP BY e.OrganizacionId, UPPER(REPLACE(REPLACE(LTRIM(RTRIM(e.Cedula)), N' ', N''), N'-', N''))
                HAVING COUNT(*) = 1;

                UPDATE e SET e.Roles = e.Roles | c.Roles
                FROM dbo.Empleados e
                JOIN #MapaEmpleados m ON m.EmpleadoId = e.Id
                JOIN #Candidatos c ON c.OrganizacionId = m.OrganizacionId AND c.Cedula = m.Cedula;

                UPDATE p SET p.EmpleadoUnificadoId = m.EmpleadoId
                FROM dbo.PersonalCampo p
                JOIN #CampoPropio cp ON cp.Id = p.Id
                JOIN #Candidatos c ON c.OrganizacionId = cp.OrganizacionId AND c.Cedula = cp.Cedula
                    AND cp.NombreNormalizado <> N''
                JOIN #MapaEmpleados m ON m.OrganizacionId = c.OrganizacionId AND m.Cedula = c.Cedula;

                UPDATE r SET r.EmpleadoCosechadoraId = corte.EmpleadoUnificadoId,
                    r.EmpleadoTractorId = tractor.EmpleadoUnificadoId,
                    r.EmpleadoChoferId = chofer.EmpleadoUnificadoId,
                    r.EmpleadoRemeseroId = remesero.EmpleadoUnificadoId
                FROM dbo.Remesas r
                LEFT JOIN dbo.PersonalCampo corte ON corte.Id = r.OperadorId AND corte.OrganizacionId = r.OrganizacionId
                LEFT JOIN dbo.PersonalCampo tractor ON tractor.Id = r.TractoristaId AND tractor.OrganizacionId = r.OrganizacionId
                LEFT JOIN dbo.PersonalCampo chofer ON chofer.Id = r.ChoferId AND chofer.OrganizacionId = r.OrganizacionId
                LEFT JOIN dbo.PersonalCampo remesero ON remesero.Id = r.RemeseroId AND remesero.OrganizacionId = r.OrganizacionId;

                UPDATE dbo.MantenimientoRegistros SET EsExterno = 1 WHERE FacturaProveedorId IS NOT NULL;

                DROP TABLE #MapaEmpleados, #EmpleadosPrevios, #Candidatos, #CampoPropio;
                """;
            migrationBuilder.Sql("EXEC(N'" + migrarPersonal.Replace("'", "''") + "')");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM dbo.RemolquesRemesa WHERE ActivoId IS NULL)
                    THROW 50000, 'Existen remolques externos sin referencia de flota. La versión anterior no admite esas remesas.', 1;
                """);
            CambiarReferenciaRemolque(migrationBuilder, admiteExterno: false);
            migrationBuilder.DropColumn(name: "EmpleadoUnificadoId", table: "PersonalCampo");

            migrationBuilder.DropColumn(
                name: "EmpleadoAlzadoraId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EmpleadoChoferId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EmpleadoCosechadoraId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EmpleadoRemeseroId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EmpleadoSupervisorId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EmpleadoTractorId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "NucleoTransporteNombre",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "OperadorAlzadoraNombre",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "SupervisorNombre",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EmpleadoId",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "EsExterno",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "PagoDirecto",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "Kilometros",
                table: "LiquidacionLinea");

            migrationBuilder.DropColumn(
                name: "MantenimientoId",
                table: "LiquidacionLinea");

            migrationBuilder.DropColumn(
                name: "RemesaId",
                table: "LiquidacionLinea");

            migrationBuilder.DropColumn(
                name: "FrecuenciaEmpleado",
                table: "Liquidaciones");

            migrationBuilder.DropColumn(
                name: "TipoNominaEmpleado",
                table: "Liquidaciones");

            migrationBuilder.DropColumn(
                name: "Frecuencia",
                table: "Empleados");

            migrationBuilder.DropColumn(
                name: "Roles",
                table: "Empleados");

            migrationBuilder.DropColumn(
                name: "SueldoMensualUsd",
                table: "Empleados");

            migrationBuilder.DropColumn(
                name: "TarifaToneladaUsd",
                table: "Empleados");

            migrationBuilder.DropColumn(
                name: "TipoNomina",
                table: "Empleados");

            migrationBuilder.AlterColumn<decimal>(
                name: "TarifaMonto",
                table: "LiquidacionLinea",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(22,6)",
                oldNullable: true);
        }

        private static void CambiarReferenciaRemolque(MigrationBuilder migrationBuilder, bool admiteExterno)
        {
            migrationBuilder.DropForeignKey("FK_RemolquesRemesa_ActivosFlota_ActivoId", "RemolquesRemesa");
            migrationBuilder.DropIndex("IX_RemolquesRemesa_RemesaId_ActivoId", "RemolquesRemesa");

            migrationBuilder.AlterColumn<int>(
                name: "ActivoId",
                table: "RemolquesRemesa",
                type: "int",
                nullable: admiteExterno,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: !admiteExterno);

            migrationBuilder.CreateIndex(
                name: "IX_RemolquesRemesa_RemesaId_ActivoId",
                table: "RemolquesRemesa",
                columns: new[] { "RemesaId", "ActivoId" },
                unique: true,
                filter: admiteExterno ? "[ActivoId] IS NOT NULL" : null);

            migrationBuilder.AddForeignKey(
                name: "FK_RemolquesRemesa_ActivosFlota_ActivoId",
                table: "RemolquesRemesa",
                column: "ActivoId",
                principalTable: "ActivosFlota",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction);
        }
    }
}
