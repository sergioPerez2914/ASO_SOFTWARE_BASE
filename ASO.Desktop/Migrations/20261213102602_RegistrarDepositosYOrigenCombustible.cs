using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarDepositosYOrigenCombustible : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Clase",
                table: "StockCombustible",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Producto",
                table: "StockCombustible",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Presentacion",
                table: "RecepcionMercanciaLinea",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "DestinosRecepcionCombustible",
                columns: table => new
                {
                    StockId = table.Column<int>(type: "int", nullable: false),
                    RecepcionMercanciaLineaId = table.Column<int>(type: "int", nullable: false),
                    Litros = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DestinosRecepcionCombustible", x => new { x.RecepcionMercanciaLineaId, x.StockId });
                    table.ForeignKey(
                        name: "FK_DestinosRecepcionCombustible_RecepcionMercanciaLinea_RecepcionMercanciaLineaId",
                        column: x => x.RecepcionMercanciaLineaId,
                        principalTable: "RecepcionMercanciaLinea",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DestinosRecepcionCombustible_StockCombustible_StockId",
                        column: x => x.StockId,
                        principalTable: "StockCombustible",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TrasladosCombustible",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    OrigenId = table.Column<int>(type: "int", nullable: false),
                    DestinoId = table.Column<int>(type: "int", nullable: false),
                    OrigenNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DestinoNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Producto = table.Column<int>(type: "int", nullable: false),
                    Litros = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    UsuarioNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrasladosCombustible", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrasladosCombustible_StockCombustible_DestinoId",
                        column: x => x.DestinoId,
                        principalTable: "StockCombustible",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TrasladosCombustible_StockCombustible_OrigenId",
                        column: x => x.OrigenId,
                        principalTable: "StockCombustible",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockCombustible_OrganizacionId_Nombre",
                table: "StockCombustible",
                columns: new[] { "OrganizacionId", "Nombre" },
                unique: true,
                filter: "[Clase] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_StockCombustible_OrganizacionId_Producto_Clase",
                table: "StockCombustible",
                columns: new[] { "OrganizacionId", "Producto", "Clase" },
                unique: true,
                filter: "[Clase] >= 2 AND [Producto] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DestinosRecepcionCombustible_StockId",
                table: "DestinosRecepcionCombustible",
                column: "StockId");

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosCombustible_DestinoId",
                table: "TrasladosCombustible",
                column: "DestinoId");

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosCombustible_OrganizacionId_FechaUtc",
                table: "TrasladosCombustible",
                columns: new[] { "OrganizacionId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TrasladosCombustible_OrigenId",
                table: "TrasladosCombustible",
                column: "OrigenId");

            migrationBuilder.Sql("""
                UPDATE [StockCombustible]
                SET [Producto] = 1
                WHERE LTRIM(RTRIM([Nombre])) COLLATE Latin1_General_100_CI_AI IN (N'Diesel', N'Gasoil');

                INSERT INTO [StockCombustible] ([OrganizacionId], [Nombre], [CapacidadL], [ExistenciaL], [Activo], [Producto], [Clase])
                SELECT o.[Id], saldos.[Nombre], 0, 0, 1, 1, saldos.[Clase]
                FROM [Organizaciones] o
                CROSS JOIN (VALUES (N'Diesel', 0), (N'Galoneras', 2), (N'Tambores/Barriles', 3)) saldos([Nombre], [Clase])
                WHERE NOT EXISTS (
                    SELECT 1 FROM [StockCombustible] s
                    WHERE s.[OrganizacionId] = o.[Id] AND s.[Producto] = 1 AND s.[Clase] = saldos.[Clase]
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [StockCombustible] WHERE [Clase] = 1 OR ([Clase] >= 2 AND [ExistenciaL] <> 0))
                    OR EXISTS (SELECT 1 FROM [DestinosRecepcionCombustible])
                    OR EXISTS (SELECT 1 FROM [TrasladosCombustible])
                    OR EXISTS (SELECT 1 FROM [ValesCombustible] v JOIN [StockCombustible] s ON s.[Id] = v.[StockCombustibleId] WHERE s.[Clase] >= 2)
                    OR EXISTS (SELECT 1 FROM [RecargasCombustible] r JOIN [StockCombustible] s ON s.[Id] = r.[StockCombustibleId] WHERE s.[Clase] >= 2)
                    OR EXISTS (SELECT 1 FROM [RecepcionMercanciaLinea] WHERE DATALENGTH([Presentacion]) > 40)
                BEGIN
                    THROW 51000, N'La versión anterior no puede conservar los depósitos o movimientos de combustible registrados.', 1;
                END;

                DELETE FROM [StockCombustible] WHERE [Clase] >= 2;
                """);

            migrationBuilder.DropTable(
                name: "DestinosRecepcionCombustible");

            migrationBuilder.DropTable(
                name: "TrasladosCombustible");

            migrationBuilder.DropIndex(
                name: "IX_StockCombustible_OrganizacionId_Nombre",
                table: "StockCombustible");

            migrationBuilder.DropIndex(
                name: "IX_StockCombustible_OrganizacionId_Producto_Clase",
                table: "StockCombustible");

            migrationBuilder.DropColumn(
                name: "Clase",
                table: "StockCombustible");

            migrationBuilder.DropColumn(
                name: "Producto",
                table: "StockCombustible");

            migrationBuilder.AlterColumn<string>(
                name: "Presentacion",
                table: "RecepcionMercanciaLinea",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40,
                oldNullable: true);
        }
    }
}
