using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarAjustesDeCombustible : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Los catálogos retirados se conservan como archivo fuera del modelo operativo.
            migrationBuilder.CreateTable(
                name: "AjustesCombustible",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    StockId = table.Column<int>(type: "int", nullable: false),
                    StockNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Producto = table.Column<int>(type: "int", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Litros = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExistenciaAnterior = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExistenciaResultante = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    FechaAnulacionUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AnuladoPorId = table.Column<int>(type: "int", nullable: true),
                    AnuladoPorNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AjustesCombustible", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AjustesCombustible_StockCombustible_StockId",
                        column: x => x.StockId,
                        principalTable: "StockCombustible",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AjustesCombustible_OrganizacionId_FechaUtc",
                table: "AjustesCombustible",
                columns: new[] { "OrganizacionId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AjustesCombustible_StockId",
                table: "AjustesCombustible",
                column: "StockId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM dbo.AjustesCombustible)
                    THROW 50000, 'Hay ajustes de combustible registrados. La reversión del esquema perdería el historial de los saldos.', 1;
                """);

            migrationBuilder.DropTable(name: "AjustesCombustible");
        }
    }
}
