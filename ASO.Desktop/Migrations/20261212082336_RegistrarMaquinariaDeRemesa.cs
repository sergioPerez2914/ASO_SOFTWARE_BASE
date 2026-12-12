using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASO.Desktop.Migrations
{
    /// <inheritdoc />
    public partial class RegistrarMaquinariaDeRemesa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CosechadoraCodigo",
                table: "Remesas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CosechadoraId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HorometroFinCosechadora",
                table: "Remesas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HorometroFinTractor",
                table: "Remesas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HorometroInicioCosechadora",
                table: "Remesas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "HorometroInicioTractor",
                table: "Remesas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TractorCodigo",
                table: "Remesas",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TractorId",
                table: "Remesas",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Remesas_CosechadoraId_OrganizacionId",
                table: "Remesas",
                columns: new[] { "CosechadoraId", "OrganizacionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Remesas_TractorId_OrganizacionId",
                table: "Remesas",
                columns: new[] { "TractorId", "OrganizacionId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Remesas_ActivosFlota_CosechadoraId",
                table: "Remesas",
                column: "CosechadoraId",
                principalTable: "ActivosFlota",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Remesas_ActivosFlota_TractorId",
                table: "Remesas",
                column: "TractorId",
                principalTable: "ActivosFlota",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Remesas_ActivosFlota_CosechadoraId",
                table: "Remesas");

            migrationBuilder.DropForeignKey(
                name: "FK_Remesas_ActivosFlota_TractorId",
                table: "Remesas");

            migrationBuilder.DropIndex(
                name: "IX_Remesas_CosechadoraId_OrganizacionId",
                table: "Remesas");

            migrationBuilder.DropIndex(
                name: "IX_Remesas_TractorId_OrganizacionId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "CosechadoraCodigo",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "CosechadoraId",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "HorometroFinCosechadora",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "HorometroFinTractor",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "HorometroInicioCosechadora",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "HorometroInicioTractor",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "TractorCodigo",
                table: "Remesas");

            migrationBuilder.DropColumn(
                name: "TractorId",
                table: "Remesas");
        }
    }
}
