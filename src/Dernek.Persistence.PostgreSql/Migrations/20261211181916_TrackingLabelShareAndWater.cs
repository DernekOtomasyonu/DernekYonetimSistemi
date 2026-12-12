using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class TrackingLabelShareAndWater : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TrackingLabel_Target",
                table: "OperationTrackingLabel");

            migrationBuilder.AddColumn<Guid>(
                name: "ShareId",
                table: "OperationTrackingLabel",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WaterProjectId",
                table: "OperationTrackingLabel",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_OperationId_WaterProjectId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "OperationId", "WaterProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_ShareId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "ShareId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL AND \"ShareId\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_WaterProjectId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "WaterProjectId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL AND \"WaterProjectId\" IS NOT NULL ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TrackingLabel_Target",
                table: "OperationTrackingLabel",
                sql: "CASE WHEN \"AnimalId\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"GroupId\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"WaterProjectId\" IS NULL THEN 0 ELSE 1 END + CASE WHEN \"ShareId\" IS NULL THEN 0 ELSE 1 END = 1");

            migrationBuilder.AddForeignKey(
                name: "FK_OperationTrackingLabel_CampaignShares_TenantId_ShareId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "ShareId" },
                principalTable: "CampaignShares",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationTrackingLabel_WaterProject_TenantId_OperationId_Wa~",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "OperationId", "WaterProjectId" },
                principalTable: "WaterProject",
                principalColumns: new[] { "TenantId", "OperationId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OperationTrackingLabel_CampaignShares_TenantId_ShareId",
                table: "OperationTrackingLabel");

            migrationBuilder.DropForeignKey(
                name: "FK_OperationTrackingLabel_WaterProject_TenantId_OperationId_Wa~",
                table: "OperationTrackingLabel");

            migrationBuilder.DropIndex(
                name: "IX_OperationTrackingLabel_TenantId_OperationId_WaterProjectId",
                table: "OperationTrackingLabel");

            migrationBuilder.DropIndex(
                name: "IX_OperationTrackingLabel_TenantId_ShareId",
                table: "OperationTrackingLabel");

            migrationBuilder.DropIndex(
                name: "IX_OperationTrackingLabel_TenantId_WaterProjectId",
                table: "OperationTrackingLabel");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TrackingLabel_Target",
                table: "OperationTrackingLabel");

            migrationBuilder.DropColumn(
                name: "ShareId",
                table: "OperationTrackingLabel");

            migrationBuilder.DropColumn(
                name: "WaterProjectId",
                table: "OperationTrackingLabel");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TrackingLabel_Target",
                table: "OperationTrackingLabel",
                sql: "(\"AnimalId\" IS NULL) <> (\"GroupId\" IS NULL)");
        }
    }
}
