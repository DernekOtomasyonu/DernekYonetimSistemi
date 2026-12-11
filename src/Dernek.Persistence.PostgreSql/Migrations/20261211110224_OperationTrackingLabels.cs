using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class OperationTrackingLabels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignAnimals_TenantId_OperationId_Id",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "OperationId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignAnimalGroup_TenantId_OperationId_Id",
                table: "CampaignAnimalGroup",
                columns: new[] { "TenantId", "OperationId", "Id" });

            migrationBuilder.CreateTable(
                name: "OperationTrackingLabel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uuid", nullable: true),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: true),
                    TargetRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    TokenHash = table.Column<string>(type: "text", nullable: false),
                    ProtectedValue = table.Column<string>(type: "text", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RevokedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevocationReason = table.Column<string>(type: "text", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationTrackingLabel", x => x.Id);
                    table.CheckConstraint("CK_TrackingLabel_Target", "(\"AnimalId\" IS NULL) <> (\"GroupId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_OperationTrackingLabel_CampaignAnimalGroup_TenantId_Operati~",
                        columns: x => new { x.TenantId, x.OperationId, x.GroupId },
                        principalTable: "CampaignAnimalGroup",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationTrackingLabel_CampaignAnimals_TenantId_OperationId~",
                        columns: x => new { x.TenantId, x.OperationId, x.AnimalId },
                        principalTable: "CampaignAnimals",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId",
                table: "OperationTrackingLabel",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_AnimalId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "AnimalId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL AND \"AnimalId\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_CreatedAtUtc",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_GroupId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "GroupId" },
                unique: true,
                filter: " \"RevokedAtUtc\" IS NULL AND \"GroupId\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_OperationId_AnimalId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "OperationId", "AnimalId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_OperationId_GroupId",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "OperationId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTrackingLabel_TenantId_TokenHash",
                table: "OperationTrackingLabel",
                columns: new[] { "TenantId", "TokenHash" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationTrackingLabel");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignAnimals_TenantId_OperationId_Id",
                table: "CampaignAnimals");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignAnimalGroup_TenantId_OperationId_Id",
                table: "CampaignAnimalGroup");
        }
    }
}
