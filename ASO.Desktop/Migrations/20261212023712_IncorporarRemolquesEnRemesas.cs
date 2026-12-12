using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class IncorporarRemolquesEnRemesas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RemolqueId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RemolquePlaca",
                table: "Remesas",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Remesas_RemolqueId_OrganizacionId",
                table: "Remesas",
                columns: new[] { "RemolqueId", "OrganizacionId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Remesas_ActivosFlota_RemolqueId",
                table: "Remesas",
                column: "RemolqueId",
                principalTable: "ActivosFlota",
                principalColumn: "Id");

            // Camión (3) pasa a Chuto (4). Los identificadores conservan todas las referencias.
            migrationBuilder.Sql("""
                UPDATE [ActivosFlota] SET [Tipo] = 4 WHERE [Tipo] = 3;
                UPDATE [ReglasMantenimiento] SET [Tipo] = 4 WHERE [Tipo] = 3;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // La versión anterior no reconoce Remolque (5).
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ActivosFlota] WHERE [Tipo] = 5)
                    THROW 50000, N'La versión anterior no admite los remolques registrados.', 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Remesas_ActivosFlota_RemolqueId",
                table: "Remesas");

            migrationBuilder.DropIndex(
                name: "IX_Remesas_RemolqueId_OrganizacionId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "RemolqueId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "RemolquePlaca",
                table: "Remesas");
        }
    }
}
