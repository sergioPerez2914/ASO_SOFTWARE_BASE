using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarImportesYLiquidacionesBcv : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MonedaCosto",
                table: "SalidasInventario",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "RecepcionesMercancia",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "RecepcionesMercancia",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "RecepcionesMercancia",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FacturaProveedorId",
                table: "RecargasCombustible",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "RecargasCombustible",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "RecargasCombustible",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "RecargasCombustible",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "OrdenesCompra",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "OrdenesCompra",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "OrdenesCompra",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Comprobante",
                table: "MovimientosBanco",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "CorrigeMovimientoId",
                table: "MovimientosBanco",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaFuenteBcv",
                table: "MovimientosBanco",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FechaRevision",
                table: "MovimientosBanco",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaTasaBcv",
                table: "MovimientosBanco",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteDocumento",
                table: "MovimientosBanco",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImporteEsperado",
                table: "MovimientosBanco",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaDocumento",
                table: "MovimientosBanco",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaReal",
                table: "MovimientosBanco",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MotivoDiferencia",
                table: "MovimientosBanco",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RespaldoMonedaDocumento",
                table: "MovimientosBanco",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "RevisadoPorId",
                table: "MovimientosBanco",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvAplicada",
                table: "MovimientosBanco",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FacturaProveedorId",
                table: "MantenimientoRegistros",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "MantenimientoRegistros",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "MantenimientoRegistros",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "MantenimientoRegistros",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaCosto",
                table: "Lubricantes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "Liquidaciones",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "Liquidaciones",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "Liquidaciones",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaCosto",
                table: "Inventarios",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "FacturasProveedor",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MantenimientoRegistroId",
                table: "FacturasProveedor",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "FacturasProveedor",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RecargaCombustibleId",
                table: "FacturasProveedor",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "FacturasProveedor",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FechaBcvReferencia",
                table: "CotizacionesProveedor",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonedaImporte",
                table: "CotizacionesProveedor",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TasaBcvReferencia",
                table: "CotizacionesProveedor",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TasasBcvPorDia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    FechaFuente = table.Column<DateOnly>(type: "date", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Respaldo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RegistradaPorId = table.Column<int>(type: "int", nullable: true),
                    RegistradaUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TasasBcvPorDia", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FacturasProveedor_MantenimientoRegistroId",
                table: "FacturasProveedor",
                column: "MantenimientoRegistroId",
                unique: true,
                filter: "[MantenimientoRegistroId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FacturasProveedor_RecargaCombustibleId",
                table: "FacturasProveedor",
                column: "RecargaCombustibleId",
                unique: true,
                filter: "[RecargaCombustibleId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TasasBcvPorDia_OrganizacionId_Fecha",
                table: "TasasBcvPorDia",
                columns: new[] { "OrganizacionId", "Fecha" },
                unique: true);

            migrationBuilder.Sql("""
                WITH Consultas AS
                (
                    SELECT [OrganizacionId], CAST(SWITCHOFFSET([ConsultadaUtc], '-04:00') AS date) AS [Dia],
                        [Fecha], [Valor], [ConsultadaUtc],
                        ROW_NUMBER() OVER (
                            PARTITION BY [OrganizacionId], CAST(SWITCHOFFSET([ConsultadaUtc], '-04:00') AS date)
                            ORDER BY [ConsultadaUtc] DESC, [Fecha] DESC
                        ) AS [Fila]
                    FROM [TasasBcv]
                    WHERE [Valor] > 0 AND [Fecha] <= CAST(SWITCHOFFSET([ConsultadaUtc], '-04:00') AS date)
                )
                INSERT INTO [TasasBcvPorDia] ([OrganizacionId], [Fecha], [FechaFuente], [Valor], [Respaldo], [RegistradaUtc])
                SELECT [OrganizacionId], [Dia], [Fecha], [Valor], N'DolarAPI · consulta registrada', [ConsultadaUtc]
                FROM Consultas WHERE [Fila] = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TasasBcvPorDia");

            migrationBuilder.DropIndex(
                name: "IX_FacturasProveedor_MantenimientoRegistroId",
                table: "FacturasProveedor");

            migrationBuilder.DropIndex(
                name: "IX_FacturasProveedor_RecargaCombustibleId",
                table: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "MonedaCosto",
                table: "SalidasInventario");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "RecepcionesMercancia");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "RecepcionesMercancia");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "RecepcionesMercancia");

            migrationBuilder.DropColumn(
                name: "FacturaProveedorId",
                table: "RecargasCombustible");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "RecargasCombustible");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "RecargasCombustible");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "RecargasCombustible");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "OrdenesCompra");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "OrdenesCompra");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "OrdenesCompra");

            migrationBuilder.DropColumn(
                name: "Comprobante",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "CorrigeMovimientoId",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "FechaFuenteBcv",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "FechaRevision",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "FechaTasaBcv",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "ImporteDocumento",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "ImporteEsperado",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "MonedaDocumento",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "MonedaReal",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "MotivoDiferencia",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "RespaldoMonedaDocumento",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "RevisadoPorId",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "TasaBcvAplicada",
                table: "MovimientosBanco");

            migrationBuilder.DropColumn(
                name: "FacturaProveedorId",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "MantenimientoRegistros");

            migrationBuilder.DropColumn(
                name: "MonedaCosto",
                table: "Lubricantes");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "Liquidaciones");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "Liquidaciones");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "Liquidaciones");

            migrationBuilder.DropColumn(
                name: "MonedaCosto",
                table: "Inventarios");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "MantenimientoRegistroId",
                table: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "RecargaCombustibleId",
                table: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "FechaBcvReferencia",
                table: "CotizacionesProveedor");

            migrationBuilder.DropColumn(
                name: "MonedaImporte",
                table: "CotizacionesProveedor");

            migrationBuilder.DropColumn(
                name: "TasaBcvReferencia",
                table: "CotizacionesProveedor");
        }
    }
}
