using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarBoletosPorUnidadYColaboradores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "TaraT",
                table: "Remesas",
                type: "decimal(19,3)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "PesoBrutoT",
                table: "Remesas",
                type: "decimal(19,3)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DistanciaBoletoKm",
                table: "Remesas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroCarga",
                table: "Remesas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OrdenCosecha",
                table: "Remesas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "VersionPesaje",
                table: "Remesas",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Cantidad",
                table: "LiquidacionLinea",
                type: "decimal(19,3)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Toneladas",
                table: "FacturaClienteLinea",
                type: "decimal(19,3)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)");

            migrationBuilder.AlterColumn<decimal>(
                name: "CantidadFacturable",
                table: "FacturaClienteLinea",
                type: "decimal(19,3)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(18,2)",
                oldNullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EsDeTerceros",
                table: "ActivosFlota",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Propietario",
                table: "ActivosFlota",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "BoletosPesaje",
                columns: table => new
                {
                    RemesaId = table.Column<int>(type: "int", nullable: false),
                    Unidad = table.Column<int>(type: "int", nullable: false),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    NumeroEntrada = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Entrada = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Salida = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Vehiculo = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Motorista = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Placa = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Transportadora = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OperadorBascula = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BrutoKg = table.Column<int>(type: "int", nullable: false),
                    TaraKg = table.Column<int>(type: "int", nullable: false),
                    Observaciones = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoletosPesaje", x => new { x.RemesaId, x.Unidad });
                    table.ForeignKey(
                        name: "FK_BoletosPesaje_Remesas_RemesaId",
                        column: x => x.RemesaId,
                        principalTable: "Remesas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NucleosColaboradores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    CodigoCam = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NucleosColaboradores", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FotosBoletosPesaje",
                columns: table => new
                {
                    RemesaId = table.Column<int>(type: "int", nullable: false),
                    Unidad = table.Column<int>(type: "int", nullable: false),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    Contenido = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FotosBoletosPesaje", x => new { x.RemesaId, x.Unidad });
                    table.ForeignKey(
                        name: "FK_FotosBoletosPesaje_BoletosPesaje_RemesaId_Unidad",
                        columns: x => new { x.RemesaId, x.Unidad },
                        principalTable: "BoletosPesaje",
                        principalColumns: new[] { "RemesaId", "Unidad" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NucleosColaboradores_OrganizacionId_CodigoCam",
                table: "NucleosColaboradores",
                columns: new[] { "OrganizacionId", "CodigoCam" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [BoletosPesaje])
                    OR EXISTS (SELECT 1 FROM [NucleosColaboradores])
                    OR EXISTS (SELECT 1 FROM [ActivosFlota] WHERE [EsDeTerceros] = 1)
                    THROW 50000, N'La versión anterior no admite los datos registrados de pesaje o de terceros.', 1;
                """);

            migrationBuilder.DropTable(
                name: "FotosBoletosPesaje");

            migrationBuilder.DropTable(
                name: "NucleosColaboradores");

            migrationBuilder.DropTable(
                name: "BoletosPesaje");

            migrationBuilder.DropColumn(
                name: "DistanciaBoletoKm",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "NumeroCarga",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "OrdenCosecha",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "VersionPesaje",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "EsDeTerceros",
                table: "ActivosFlota");

            migrationBuilder.DropColumn(
                name: "Propietario",
                table: "ActivosFlota");

            migrationBuilder.AlterColumn<decimal>(
                name: "TaraT",
                table: "Remesas",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,3)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "PesoBrutoT",
                table: "Remesas",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,3)",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Cantidad",
                table: "LiquidacionLinea",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,3)");

            migrationBuilder.AlterColumn<decimal>(
                name: "Toneladas",
                table: "FacturaClienteLinea",
                type: "decimal(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,3)");

            migrationBuilder.AlterColumn<decimal>(
                name: "CantidadFacturable",
                table: "FacturaClienteLinea",
                type: "decimal(18,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(19,3)",
                oldNullable: true);
        }
    }
}
