using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarOdometrosDeRemesa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OdometroInicioKm",
                table: "Remesas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OdometroLlegadaKm",
                table: "Remesas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CantidadFacturable",
                table: "FacturaClienteLinea",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UnidadFacturable",
                table: "FacturaClienteLinea",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OdometroInicioKm",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "OdometroLlegadaKm",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "CantidadFacturable",
                table: "FacturaClienteLinea");

            migrationBuilder.DropColumn(
                name: "UnidadFacturable",
                table: "FacturaClienteLinea");
        }
    }
}
