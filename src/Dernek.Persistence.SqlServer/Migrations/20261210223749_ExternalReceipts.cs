using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class ExternalReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CollectionAuthorities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BoardDecisionNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GrantedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CollectionAuthorities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalReceiptLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CashflowEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevenueDescription = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalReceiptLines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExternalReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AuthorityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OfficialNumber = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IssueDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DonorName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExternalReceipts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CollectionAuthorities_TenantId",
                table: "CollectionAuthorities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CollectionAuthorities_TenantId_CreatedAtUtc",
                table: "CollectionAuthorities",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalReceiptLines_TenantId",
                table: "ExternalReceiptLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalReceiptLines_TenantId_CashflowEntryId",
                table: "ExternalReceiptLines",
                columns: new[] { "TenantId", "CashflowEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExternalReceiptLines_TenantId_CreatedAtUtc",
                table: "ExternalReceiptLines",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalReceipts_TenantId",
                table: "ExternalReceipts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ExternalReceipts_TenantId_CreatedAtUtc",
                table: "ExternalReceipts",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ExternalReceipts_TenantId_OfficialNumber",
                table: "ExternalReceipts",
                columns: new[] { "TenantId", "OfficialNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CollectionAuthorities");

            migrationBuilder.DropTable(
                name: "ExternalReceiptLines");

            migrationBuilder.DropTable(
                name: "ExternalReceipts");
        }
    }
}
