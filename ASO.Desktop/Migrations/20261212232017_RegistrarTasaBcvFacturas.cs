using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarTasaBcvFacturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaTasaBcvEmision",
                table: "FacturasCliente",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvEmision",
                table: "FacturasCliente",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TasaBcvUltimaDisponible",
                table: "FacturasCliente",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TasasBcv",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ConsultadaUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TasasBcv", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TasasBcv_OrganizacionId_Fecha",
                table: "TasasBcv",
                columns: new[] { "OrganizacionId", "Fecha" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TasasBcv");

            migrationBuilder.DropColumn(
                name: "FechaTasaBcvEmision",
                table: "FacturasCliente");

            migrationBuilder.DropColumn(
                name: "TasaBcvEmision",
                table: "FacturasCliente");

            migrationBuilder.DropColumn(
                name: "TasaBcvUltimaDisponible",
                table: "FacturasCliente");
        }
    }
}
