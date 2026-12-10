using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class RegulatoryFormsAndAccessProfiles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActorUserId",
                table: "AuditLogs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RegulatoryFormFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FormId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Order = table.Column<int>(type: "int", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Provenance = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegulatoryFormFields", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegulatoryForms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    SubjectReference = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReviewedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExternalSubmissionReference = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SubmissionEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegulatoryForms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantAccessProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Finance = table.Column<bool>(type: "bit", nullable: false),
                    Accounting = table.Column<bool>(type: "bit", nullable: false),
                    Compliance = table.Column<bool>(type: "bit", nullable: false),
                    Privacy = table.Column<bool>(type: "bit", nullable: false),
                    Archive = table.Column<bool>(type: "bit", nullable: false),
                    Membership = table.Column<bool>(type: "bit", nullable: false),
                    AccessManagement = table.Column<bool>(type: "bit", nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantAccessProfiles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegulatoryFormFields_TenantId",
                table: "RegulatoryFormFields",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RegulatoryFormFields_TenantId_CreatedAtUtc",
                table: "RegulatoryFormFields",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RegulatoryFormFields_TenantId_FormId_Order",
                table: "RegulatoryFormFields",
                columns: new[] { "TenantId", "FormId", "Order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegulatoryForms_TenantId",
                table: "RegulatoryForms",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RegulatoryForms_TenantId_CreatedAtUtc",
                table: "RegulatoryForms",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccessProfiles_TenantId",
                table: "TenantAccessProfiles",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccessProfiles_TenantId_CreatedAtUtc",
                table: "TenantAccessProfiles",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccessProfiles_TenantId_UserId",
                table: "TenantAccessProfiles",
                columns: new[] { "TenantId", "UserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegulatoryFormFields");

            migrationBuilder.DropTable(
                name: "RegulatoryForms");

            migrationBuilder.DropTable(
                name: "TenantAccessProfiles");

            migrationBuilder.DropColumn(
                name: "ActorUserId",
                table: "AuditLogs");
        }
    }
}
