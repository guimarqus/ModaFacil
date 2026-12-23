using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModaFacil.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PaymentRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SaleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ArrangementChannel = table.Column<int>(type: "integer", nullable: false),
                    Method = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ExternalReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedByAdminId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    RefundRecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RefundRecordedByAdminId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    RefundReference = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentRecords", x => x.Id);
                    table.CheckConstraint("CK_PaymentRecords_Amount_Positive", "\"Amount\" > 0");
                    table.ForeignKey(
                        name: "FK_PaymentRecords_Sales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "Sales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentRecords_SaleId_CreatedAtUtc",
                table: "PaymentRecords",
                columns: new[] { "SaleId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentRecords");
        }
    }
}
