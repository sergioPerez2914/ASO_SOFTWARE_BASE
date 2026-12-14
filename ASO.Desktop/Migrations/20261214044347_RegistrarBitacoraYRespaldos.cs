using System;
using ASO.Desktop.BD;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarBitacoraYRespaldos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RegistrosAuditoria",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UsuarioId = table.Column<int>(type: "int", nullable: true),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Accion = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Entidad = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Registro = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Detalle = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosAuditoria", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegistrosRespaldo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Programado = table.Column<bool>(type: "bit", nullable: false),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Equipo = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Verificado = table.Column<bool>(type: "bit", nullable: false),
                    Archivo = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    TamanoBytes = table.Column<long>(type: "bigint", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrosRespaldo", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosAuditoria_OrganizacionId_FechaUtc_Id",
                table: "RegistrosAuditoria",
                columns: new[] { "OrganizacionId", "FechaUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrosRespaldo_FechaUtc_Id",
                table: "RegistrosRespaldo",
                columns: new[] { "FechaUtc", "Id" });

            TablasBitacora.CrearTriggers(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            TablasBitacora.QuitarTriggers(migrationBuilder);

            migrationBuilder.DropTable(
                name: "RegistrosAuditoria");

            migrationBuilder.DropTable(
                name: "RegistrosRespaldo");
        }
    }
}
