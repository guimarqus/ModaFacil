using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModaFacil.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleCompletionAndAftercare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_SaleId_CreatedAtUtc",
                table: "PaymentRecords");

            migrationBuilder.AddColumn<string>(
                name: "CompletedByAdminId",
                table: "Sales",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "PaymentRecords",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "SaleAftercareRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DecidedByAdminId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    ItemReceivedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InspectedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InspectedByAdminId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    InspectedCondition = table.Column<int>(type: "integer", nullable: true),
                    InspectionNotes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleAftercareRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaleAftercareRequests_Sales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "Sales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    ActorUserId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaleEvents_Sales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "Sales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_SaleId",
                table: "PaymentRecords",
                column: "SaleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleAftercareRequests_SaleId_Type",
                table: "SaleAftercareRequests",
                columns: new[] { "SaleId", "Type" },
                unique: true,
                filter: "\"Status\" IN (0, 1, 3)");

            migrationBuilder.CreateIndex(
                name: "IX_SaleEvents_SaleId_OccurredAtUtc",
                table: "SaleEvents",
                columns: new[] { "SaleId", "OccurredAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SaleAftercareRequests");

            migrationBuilder.DropTable(
                name: "SaleEvents");

            migrationBuilder.DropIndex(
                name: "IX_PaymentRecords_SaleId",
                table: "PaymentRecords");

            migrationBuilder.DropColumn(
                name: "CompletedByAdminId",
                table: "Sales");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "PaymentRecords");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_SaleId_CreatedAtUtc",
                table: "PaymentRecords",
                columns: new[] { "SaleId", "CreatedAtUtc" });
        }
    }
}
