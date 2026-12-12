using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class IncorporarAlzadoraEnRemesas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AlzadoraCodigo",
                table: "Remesas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AlzadoraId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HorometroFinAlzadora",
                table: "Remesas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HorometroInicioAlzadora",
                table: "Remesas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Remesas_AlzadoraId_OrganizacionId",
                table: "Remesas",
                columns: new[] { "AlzadoraId", "OrganizacionId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Remesas_ActivosFlota_AlzadoraId",
                table: "Remesas",
                column: "AlzadoraId",
                principalTable: "ActivosFlota",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Remesas_ActivosFlota_AlzadoraId",
                table: "Remesas");

            migrationBuilder.DropIndex(
                name: "IX_Remesas_AlzadoraId_OrganizacionId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "AlzadoraCodigo",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "AlzadoraId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "HorometroFinAlzadora",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "HorometroInicioAlzadora",
                table: "Remesas");
        }
    }
}
