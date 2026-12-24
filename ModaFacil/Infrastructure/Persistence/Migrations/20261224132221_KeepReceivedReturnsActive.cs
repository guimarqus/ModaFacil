using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModaFacil.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KeepReceivedReturnsActive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"SaleAftercareRequests\" SET \"Status\" = CASE \"Status\" WHEN 4 THEN 5 WHEN 5 THEN 6 WHEN 6 THEN 7 ELSE \"Status\" END WHERE \"Status\" IN (4, 5, 6)");
            migrationBuilder.DropIndex(
                name: "IX_SaleAftercareRequests_SaleId_Type",
                table: "SaleAftercareRequests");

            migrationBuilder.CreateIndex(
                name: "IX_SaleAftercareRequests_SaleId_Type",
                table: "SaleAftercareRequests",
                columns: new[] { "SaleId", "Type" },
                unique: true,
                filter: "\"Status\" IN (0, 1, 3, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SaleAftercareRequests_SaleId_Type",
                table: "SaleAftercareRequests");

            migrationBuilder.Sql("UPDATE \"SaleAftercareRequests\" SET \"Status\" = CASE \"Status\" WHEN 5 THEN 4 WHEN 6 THEN 5 WHEN 7 THEN 6 ELSE \"Status\" END WHERE \"Status\" IN (5, 6, 7)");

            migrationBuilder.CreateIndex(
                name: "IX_SaleAftercareRequests_SaleId_Type",
                table: "SaleAftercareRequests",
                columns: new[] { "SaleId", "Type" },
                unique: true,
                filter: "\"Status\" IN (0, 1, 3)");
        }
    }
}
