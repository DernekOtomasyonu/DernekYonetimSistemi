using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class NotificationTemplatesAndPrivacyReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Locale",
                table: "FieldStaffGrant",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "PrivacyEvidenceId",
                table: "FieldMedia",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PrivacyReviewerId",
                table: "FieldMedia",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_OperationEvents_TenantId_Id",
                table: "OperationEvents",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "FieldDeliveryAttempt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    State = table.Column<string>(type: "text", nullable: false),
                    FinishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldDeliveryAttempt", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldDeliveryAttempt_OperationEvents_TenantId_EventId",
                        columns: x => new { x.TenantId, x.EventId },
                        principalTable: "OperationEvents",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TelegramFieldTemplate",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Locale = table.Column<string>(type: "text", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramFieldTemplate", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMedia_TenantId_PrivacyEvidenceId",
                table: "FieldMedia",
                columns: new[] { "TenantId", "PrivacyEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldDeliveryAttempt_TenantId",
                table: "FieldDeliveryAttempt",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldDeliveryAttempt_TenantId_CreatedAtUtc",
                table: "FieldDeliveryAttempt",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldDeliveryAttempt_TenantId_EventId",
                table: "FieldDeliveryAttempt",
                columns: new[] { "TenantId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldTemplate_TenantId",
                table: "TelegramFieldTemplate",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldTemplate_TenantId_CreatedAtUtc",
                table: "TelegramFieldTemplate",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldTemplate_TenantId_Kind_Locale",
                table: "TelegramFieldTemplate",
                columns: new[] { "TenantId", "Kind", "Locale" },
                unique: true,
                filter: "\"Active\"");

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldTemplate_TenantId_Kind_Locale_Version",
                table: "TelegramFieldTemplate",
                columns: new[] { "TenantId", "Kind", "Locale", "Version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_FieldMedia_EvidenceDocuments_TenantId_PrivacyEvidenceId",
                table: "FieldMedia",
                columns: new[] { "TenantId", "PrivacyEvidenceId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FieldMedia_EvidenceDocuments_TenantId_PrivacyEvidenceId",
                table: "FieldMedia");

            migrationBuilder.DropTable(
                name: "FieldDeliveryAttempt");

            migrationBuilder.DropTable(
                name: "TelegramFieldTemplate");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_OperationEvents_TenantId_Id",
                table: "OperationEvents");

            migrationBuilder.DropIndex(
                name: "IX_FieldMedia_TenantId_PrivacyEvidenceId",
                table: "FieldMedia");

            migrationBuilder.DropColumn(
                name: "Locale",
                table: "FieldStaffGrant");

            migrationBuilder.DropColumn(
                name: "PrivacyEvidenceId",
                table: "FieldMedia");

            migrationBuilder.DropColumn(
                name: "PrivacyReviewerId",
                table: "FieldMedia");
        }
    }
}
