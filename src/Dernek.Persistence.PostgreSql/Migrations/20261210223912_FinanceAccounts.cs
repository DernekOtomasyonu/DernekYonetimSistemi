using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class FinanceAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "FinanceAccountId",
                table: "CashflowEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PaymentEvidenceDocumentId",
                table: "CashflowEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FinanceAccounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Institution = table.Column<string>(type: "text", nullable: true),
                    AccountIdentifier = table.Column<string>(type: "text", nullable: true),
                    Currency = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinanceAccounts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_TenantId",
                table: "FinanceAccounts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_TenantId_CreatedAtUtc",
                table: "FinanceAccounts",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FinanceAccounts_TenantId_Name",
                table: "FinanceAccounts",
                columns: new[] { "TenantId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FinanceAccounts");

            migrationBuilder.DropColumn(
                name: "FinanceAccountId",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "PaymentEvidenceDocumentId",
                table: "CashflowEntries");
        }
    }
}
