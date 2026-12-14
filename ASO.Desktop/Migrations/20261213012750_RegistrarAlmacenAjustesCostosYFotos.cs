using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarAlmacenAjustesCostosYFotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CategoriaArticulo",
                table: "SalidasInventario",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Descripcion",
                table: "Inventarios",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Notas",
                table: "Inventarios",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "EntradasAlmacen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    ArticuloCodigo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ArticuloNombre = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Categoria = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Unidad = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Origen = table.Column<int>(type: "int", nullable: false),
                    RecepcionId = table.Column<int>(type: "int", nullable: true),
                    Anulada = table.Column<bool>(type: "bit", nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RegistradoPorId = table.Column<int>(type: "int", nullable: false),
                    RegistradoPor = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Cantidad = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ExistenciaAnterior = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ExistenciaResultante = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CostoUnitario = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MonedaCosto = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntradasAlmacen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FotosArticulosAlmacen",
                columns: table => new
                {
                    ArticuloCodigo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    Datos = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FotosArticulosAlmacen", x => new { x.OrganizacionId, x.ArticuloCodigo });
                    table.ForeignKey(
                        name: "FK_FotosArticulosAlmacen_Inventarios_ArticuloCodigo",
                        column: x => x.ArticuloCodigo,
                        principalTable: "Inventarios",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntradasAlmacen_OrganizacionId_ArticuloCodigo_FechaUtc_Id",
                table: "EntradasAlmacen",
                columns: new[] { "OrganizacionId", "ArticuloCodigo", "FechaUtc", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_EntradasAlmacen_OrganizacionId_Origen_Id",
                table: "EntradasAlmacen",
                columns: new[] { "OrganizacionId", "Origen", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_EntradasAlmacen_OrganizacionId_RecepcionId",
                table: "EntradasAlmacen",
                columns: new[] { "OrganizacionId", "RecepcionId" });

            migrationBuilder.CreateIndex(
                name: "IX_FotosArticulosAlmacen_ArticuloCodigo",
                table: "FotosArticulosAlmacen",
                column: "ArticuloCodigo");

            migrationBuilder.Sql("""
                INSERT INTO [EntradasAlmacen]
                    ([OrganizacionId], [ArticuloCodigo], [ArticuloNombre], [Categoria], [Unidad], [Origen],
                     [RecepcionId], [Anulada], [FechaUtc], [RegistradoPorId], [RegistradoPor], [Motivo],
                     [Cantidad], [CostoUnitario], [MonedaCosto])
                SELECT TOP (9223372036854775807)
                    r.[OrganizacionId], i.[Codigo], l.[ArticuloNombre], N'', l.[UnidadTexto], 1, r.[Id], 0,
                    DATEADD(hour, 4, COALESCE(r.[FechaConfirmacion], r.[FechaCreacion])),
                    0, N'', N'Recepción histórica',
                    l.[CantidadRecibida], CASE WHEN l.[PrecioUnitario] > 0 THEN l.[PrecioUnitario] END,
                    COALESCE(r.[MonedaImporte], o.[MonedaImporte])
                FROM [RecepcionesMercancia] r
                JOIN [RecepcionMercanciaLinea] l ON l.[RecepcionMercanciaId] = r.[Id]
                JOIN [Inventarios] i ON i.[Codigo] = l.[ArticuloCodigo] AND i.[OrganizacionId] = r.[OrganizacionId]
                LEFT JOIN [OrdenesCompra] o ON o.[Id] = r.[OrdenCompraId] AND o.[OrganizacionId] = r.[OrganizacionId]
                WHERE r.[Estado] = 1 AND l.[TipoInsumo] = 1 AND l.[CantidadRecibida] > 0
                ORDER BY COALESCE(r.[FechaConfirmacion], r.[FechaCreacion]), r.[Id], l.[Id];

                INSERT INTO [EntradasAlmacen]
                    ([OrganizacionId], [ArticuloCodigo], [ArticuloNombre], [Categoria], [Unidad], [Origen], [Anulada],
                     [RegistradoPorId], [RegistradoPor], [Motivo], [Cantidad], [CostoUnitario], [MonedaCosto])
                SELECT i.[OrganizacionId], i.[Codigo], i.[Nombre], i.[Categoria], i.[Unidad], 0, 0,
                    0, N'', N'Costo conservado al migrar', 0, i.[CostoUnitario], i.[MonedaCosto]
                FROM [Inventarios] i
                OUTER APPLY
                (
                    SELECT TOP (1) e.[CostoUnitario], e.[MonedaCosto]
                    FROM [EntradasAlmacen] e
                    WHERE e.[OrganizacionId] = i.[OrganizacionId] AND e.[ArticuloCodigo] = i.[Codigo]
                        AND e.[CostoUnitario] IS NOT NULL
                    ORDER BY e.[FechaUtc] DESC, e.[Id] DESC
                ) c
                WHERE (i.[CostoUnitario] <> 0 OR i.[MonedaCosto] IS NOT NULL)
                    AND (c.[CostoUnitario] IS NULL OR c.[CostoUnitario] <> i.[CostoUnitario]
                        OR ISNULL(c.[MonedaCosto], -1) <> ISNULL(i.[MonedaCosto], -1));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EntradasAlmacen");

            migrationBuilder.DropTable(
                name: "FotosArticulosAlmacen");

            migrationBuilder.DropColumn(
                name: "CategoriaArticulo",
                table: "SalidasInventario");

            migrationBuilder.DropColumn(
                name: "Descripcion",
                table: "Inventarios");

            migrationBuilder.DropColumn(
                name: "Notas",
                table: "Inventarios");
        }
    }
}
