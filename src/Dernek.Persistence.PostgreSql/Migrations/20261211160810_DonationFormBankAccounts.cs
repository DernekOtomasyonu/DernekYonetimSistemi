using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class DonationFormBankAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AcceptsDonations",
                table: "FinanceAccounts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_FinanceAccounts_TenantId_Id",
                table: "FinanceAccounts",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "TransferReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransferReferences_FinanceAccounts_TenantId_AccountId",
                        columns: x => new { x.TenantId, x.AccountId },
                        principalTable: "FinanceAccounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TransferReferences_TenantId",
                table: "TransferReferences",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TransferReferences_TenantId_AccountId",
                table: "TransferReferences",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_TransferReferences_TenantId_CreatedAtUtc",
                table: "TransferReferences",
                columns: new[] { "TenantId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TransferReferences");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_FinanceAccounts_TenantId_Id",
                table: "FinanceAccounts");

            migrationBuilder.DropColumn(
                name: "AcceptsDonations",
                table: "FinanceAccounts");
        }
    }
}
