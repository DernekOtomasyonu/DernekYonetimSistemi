using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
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
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RegulatoryFormFields",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FormId = table.Column<Guid>(type: "uuid", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true),
                    Provenance = table.Column<string>(type: "text", nullable: false),
                    IsManual = table.Column<bool>(type: "boolean", nullable: false),
                    EvidenceDocumentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegulatoryFormFields", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegulatoryForms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    SubjectReference = table.Column<string>(type: "text", nullable: false),
                    SourceUrl = table.Column<string>(type: "text", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExternalSubmissionReference = table.Column<string>(type: "text", nullable: true),
                    SubmissionEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegulatoryForms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TenantAccessProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Finance = table.Column<bool>(type: "boolean", nullable: false),
                    Accounting = table.Column<bool>(type: "boolean", nullable: false),
                    Compliance = table.Column<bool>(type: "boolean", nullable: false),
                    Privacy = table.Column<bool>(type: "boolean", nullable: false),
                    Archive = table.Column<bool>(type: "boolean", nullable: false),
                    Membership = table.Column<bool>(type: "boolean", nullable: false),
                    AccessManagement = table.Column<bool>(type: "boolean", nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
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
