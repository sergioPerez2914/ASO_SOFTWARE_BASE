using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarValeCompraCombustibleEnRuta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ComprobanteCompra",
                table: "ValesCombustible",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "EsCompraEnRuta",
                table: "ValesCombustible",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "EstacionServicio",
                table: "ValesCombustible",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioLitroUsd",
                table: "ValesCombustible",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosBanco_ValeCompraCombustible",
                table: "MovimientosBanco",
                columns: new[] { "OrganizacionId", "OrigenId" },
                unique: true,
                filter: "[Origen] = 5 AND [OrigenId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ValesCombustible] WHERE [EsCompraEnRuta] = 1)
                    OR EXISTS (SELECT 1 FROM [MovimientosBanco] WHERE [Origen] = 5)
                BEGIN
                    THROW 51000, N'La versión anterior no puede conservar los vales de compra en ruta ni sus pagos.', 1;
                END;
                """);

            migrationBuilder.DropIndex(
                name: "IX_MovimientosBanco_ValeCompraCombustible",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "ComprobanteCompra",
                table: "ValesCombustible");

            migrationBuilder.DropColumn(
                name: "EsCompraEnRuta",
                table: "ValesCombustible");

            migrationBuilder.DropColumn(
                name: "EstacionServicio",
                table: "ValesCombustible");

            migrationBuilder.DropColumn(
                name: "PrecioLitroUsd",
                table: "ValesCombustible");
        }
    }
}
