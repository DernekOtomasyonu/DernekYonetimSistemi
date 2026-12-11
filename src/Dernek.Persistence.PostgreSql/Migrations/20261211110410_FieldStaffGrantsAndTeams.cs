using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class FieldStaffGrantsAndTeams : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_HrStaff_TenantId_Id",
                table: "HrStaff",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "OperationFieldTeam",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationTeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationFieldTeam", x => x.Id);
                    table.UniqueConstraint("AK_OperationFieldTeam_TenantId_OperationId_SiteId_Id", x => new { x.TenantId, x.OperationId, x.SiteId, x.Id });
                    table.CheckConstraint("CK_FieldTeam_Capacity", "\"Capacity\" > 0");
                    table.ForeignKey(
                        name: "FK_OperationFieldTeam_CampaignOperations_TenantId_OperationId",
                        columns: x => new { x.TenantId, x.OperationId },
                        principalTable: "CampaignOperations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationFieldTeam_OperationSites_TenantId_SiteId",
                        columns: x => new { x.TenantId, x.SiteId },
                        principalTable: "OperationSites",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationFieldTeam_OrganizationTeams_TenantId_OrganizationT~",
                        columns: x => new { x.TenantId, x.OrganizationTeamId },
                        principalTable: "OrganizationTeams",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FieldStaffGrant",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    FieldTeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    IssuedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpectedTelegramId = table.Column<long>(type: "bigint", nullable: false),
                    InviteHash = table.Column<string>(type: "text", nullable: false),
                    ProtectedInvite = table.Column<string>(type: "text", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RevocationReason = table.Column<string>(type: "text", nullable: true),
                    Lead = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldStaffGrant", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldStaffGrant_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldStaffGrant_HrStaff_TenantId_StaffId",
                        columns: x => new { x.TenantId, x.StaffId },
                        principalTable: "HrStaff",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldStaffGrant_OperationFieldTeam_TenantId_OperationId_Sit~",
                        columns: x => new { x.TenantId, x.OperationId, x.SiteId, x.FieldTeamId },
                        principalTable: "OperationFieldTeam",
                        principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId",
                table: "FieldStaffGrant",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_CreatedAtUtc",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_EvidenceId",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_FieldTeamId",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "FieldTeamId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL AND \"Lead\" ");

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_FieldTeamId_ExpectedTelegramId",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "FieldTeamId", "ExpectedTelegramId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_FieldTeamId_StaffId",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "FieldTeamId", "StaffId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_InviteHash",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "InviteHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_OperationId_SiteId_FieldTeamId",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "OperationId", "SiteId", "FieldTeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldStaffGrant_TenantId_StaffId",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "StaffId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTeam_TenantId",
                table: "OperationFieldTeam",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTeam_TenantId_CreatedAtUtc",
                table: "OperationFieldTeam",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTeam_TenantId_OperationId_SiteId_Organization~",
                table: "OperationFieldTeam",
                columns: new[] { "TenantId", "OperationId", "SiteId", "OrganizationTeamId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTeam_TenantId_OrganizationTeamId",
                table: "OperationFieldTeam",
                columns: new[] { "TenantId", "OrganizationTeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTeam_TenantId_SiteId",
                table: "OperationFieldTeam",
                columns: new[] { "TenantId", "SiteId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FieldStaffGrant");

            migrationBuilder.DropTable(
                name: "OperationFieldTeam");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_HrStaff_TenantId_Id",
                table: "HrStaff");
        }
    }
}
