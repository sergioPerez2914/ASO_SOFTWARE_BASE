using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarCamionRigidoYBoletosPorCarga : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FotosBoletosPesaje_BoletosPesaje_RemesaId_Unidad",
                table: "FotosBoletosPesaje");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FotosBoletosPesaje",
                table: "FotosBoletosPesaje");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BoletosPesaje",
                table: "BoletosPesaje");

            migrationBuilder.AddColumn<bool>(
                name: "PesajePorCarga",
                table: "Remesas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TipoVehiculo",
                table: "Remesas",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Posicion",
                table: "FotosBoletosPesaje",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Posicion",
                table: "BoletosPesaje",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_FotosBoletosPesaje",
                table: "FotosBoletosPesaje",
                columns: new[] { "RemesaId", "Unidad", "Posicion" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_BoletosPesaje",
                table: "BoletosPesaje",
                columns: new[] { "RemesaId", "Unidad", "Posicion" });

            migrationBuilder.CreateTable(
                name: "RemolquesRemesa",
                columns: table => new
                {
                    RemesaId = table.Column<int>(type: "int", nullable: false),
                    Posicion = table.Column<int>(type: "int", nullable: false),
                    OrganizacionId = table.Column<int>(type: "int", nullable: false),
                    ActivoId = table.Column<int>(type: "int", nullable: false),
                    Placa = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemolquesRemesa", x => new { x.RemesaId, x.Posicion });
                    table.ForeignKey(
                        name: "FK_RemolquesRemesa_ActivosFlota_ActivoId",
                        column: x => x.ActivoId,
                        principalTable: "ActivosFlota",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RemolquesRemesa_Remesas_RemesaId",
                        column: x => x.RemesaId,
                        principalTable: "Remesas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RemolquesRemesa_ActivoId",
                table: "RemolquesRemesa",
                column: "ActivoId");

            migrationBuilder.CreateIndex(
                name: "IX_RemolquesRemesa_OrganizacionId_ActivoId",
                table: "RemolquesRemesa",
                columns: new[] { "OrganizacionId", "ActivoId" });

            migrationBuilder.CreateIndex(
                name: "IX_RemolquesRemesa_RemesaId_ActivoId",
                table: "RemolquesRemesa",
                columns: new[] { "RemesaId", "ActivoId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FotosBoletosPesaje_BoletosPesaje_RemesaId_Unidad_Posicion",
                table: "FotosBoletosPesaje",
                columns: new[] { "RemesaId", "Unidad", "Posicion" },
                principalTable: "BoletosPesaje",
                principalColumns: new[] { "RemesaId", "Unidad", "Posicion" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.Sql("""
                INSERT INTO [RemolquesRemesa] ([RemesaId], [Posicion], [OrganizacionId], [ActivoId], [Placa])
                SELECT r.[Id], 1, r.[OrganizacionId], r.[RemolqueId],
                       COALESCE(NULLIF(r.[RemolquePlaca], N''), a.[Placa], N'')
                FROM [Remesas] r
                JOIN [ActivosFlota] a ON a.[Id] = r.[RemolqueId] AND a.[OrganizacionId] = r.[OrganizacionId];

                UPDATE r
                SET [TipoVehiculo] = CASE WHEN a.[Tipo] = 6 THEN 6 ELSE 4 END,
                    [PesajePorCarga] = CASE
                        WHEN r.[Estado] = 0 THEN 1
                        WHEN r.[Estado] = 1 AND r.[RemolqueId] IS NOT NULL AND r.[VersionPesaje] IS NULL
                            AND r.[Boleto_Numero] IS NULL
                            AND NOT EXISTS (SELECT 1 FROM [BoletosPesaje] b WHERE b.[RemesaId] = r.[Id]) THEN 1
                        ELSE 0
                    END
                FROM [Remesas] r
                LEFT JOIN [ActivosFlota] a ON a.[Id] = r.[VehiculoId] AND a.[OrganizacionId] = r.[OrganizacionId];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ActivosFlota] WHERE [Tipo] = 6)
                    OR EXISTS (SELECT 1 FROM [BoletosPesaje] WHERE [Posicion] <> 0 OR [Unidad] = 2)
                    OR EXISTS (SELECT 1 FROM [RemolquesRemesa] WHERE [Posicion] > 1)
                BEGIN
                    THROW 51000, N'La versión anterior no admite camiones rígidos, nuevos boletos ni varios remolques.', 1;
                END;

                UPDATE r
                SET [RemolqueId] = a.[ActivoId], [RemolquePlaca] = a.[Placa]
                FROM [Remesas] r
                LEFT JOIN [RemolquesRemesa] a ON a.[RemesaId] = r.[Id] AND a.[Posicion] = 1
                WHERE r.[PesajePorCarga] = 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_FotosBoletosPesaje_BoletosPesaje_RemesaId_Unidad_Posicion",
                table: "FotosBoletosPesaje");

            migrationBuilder.DropTable(
                name: "RemolquesRemesa");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FotosBoletosPesaje",
                table: "FotosBoletosPesaje");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BoletosPesaje",
                table: "BoletosPesaje");

            migrationBuilder.DropColumn(
                name: "PesajePorCarga",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "TipoVehiculo",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "Posicion",
                table: "FotosBoletosPesaje");

            migrationBuilder.DropColumn(
                name: "Posicion",
                table: "BoletosPesaje");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FotosBoletosPesaje",
                table: "FotosBoletosPesaje",
                columns: new[] { "RemesaId", "Unidad" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_BoletosPesaje",
                table: "BoletosPesaje",
                columns: new[] { "RemesaId", "Unidad" });

            migrationBuilder.AddForeignKey(
                name: "FK_FotosBoletosPesaje_BoletosPesaje_RemesaId_Unidad",
                table: "FotosBoletosPesaje",
                columns: new[] { "RemesaId", "Unidad" },
                principalTable: "BoletosPesaje",
                principalColumns: new[] { "RemesaId", "Unidad" },
                onDelete: ReferentialAction.Cascade);
        }
    }
}
