using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarEmisorFacturaCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DireccionFiscal",
                table: "Organizaciones",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RazonSocial",
                table: "Organizaciones",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Rif",
                table: "Organizaciones",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Telefono",
                table: "Organizaciones",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EmisorCodigoCam",
                table: "FacturasCliente",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmisorDireccionFiscal",
                table: "FacturasCliente",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmisorRazonSocial",
                table: "FacturasCliente",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmisorRif",
                table: "FacturasCliente",
                type: "nvarchar(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EmisorTelefono",
                table: "FacturasCliente",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DireccionFiscal",
                table: "Organizaciones");

            migrationBuilder.DropColumn(
                name: "RazonSocial",
                table: "Organizaciones");

            migrationBuilder.DropColumn(
                name: "Rif",
                table: "Organizaciones");

            migrationBuilder.DropColumn(
                name: "Telefono",
                table: "Organizaciones");

            migrationBuilder.DropColumn(
                name: "EmisorCodigoCam",
                table: "FacturasCliente");

            migrationBuilder.DropColumn(
                name: "EmisorDireccionFiscal",
                table: "FacturasCliente");

            migrationBuilder.DropColumn(
                name: "EmisorRazonSocial",
                table: "FacturasCliente");

            migrationBuilder.DropColumn(
                name: "EmisorRif",
                table: "FacturasCliente");

            migrationBuilder.DropColumn(
                name: "EmisorTelefono",
                table: "FacturasCliente");
        }
    }
}
