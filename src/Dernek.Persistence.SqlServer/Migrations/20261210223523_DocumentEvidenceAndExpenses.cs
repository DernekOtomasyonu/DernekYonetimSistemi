using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class DocumentEvidenceAndExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CashAidId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConfirmedAtUtc",
                table: "CashflowEntries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ConfirmedByUserId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EvidenceDocumentId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecordedByUserId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EvidenceDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    UploadedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvidenceDocuments", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceDocuments_TenantId",
                table: "EvidenceDocuments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceDocuments_TenantId_CreatedAtUtc",
                table: "EvidenceDocuments",
                columns: new[] { "TenantId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvidenceDocuments");

            migrationBuilder.DropColumn(
                name: "CashAidId",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "ConfirmedAtUtc",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "ConfirmedByUserId",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "EvidenceDocumentId",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "RecordedByUserId",
                table: "CashflowEntries");
        }
    }
}
