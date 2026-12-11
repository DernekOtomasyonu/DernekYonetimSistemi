using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AnimalReviewSlotsAndGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AnimalReviewMandateId",
                table: "TenantAccessProfiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAtUtc",
                table: "CampaignAnimals",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedBy",
                table: "CampaignAnimals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CapacitySnapshot",
                table: "CampaignAnimals",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewEvidenceId",
                table: "CampaignAnimals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewerMandateId",
                table: "CampaignAnimals",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignAnimals_TenantId_Id",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignAnimals_TenantId_OperationId_SiteId_Id",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "OperationId", "SiteId", "Id" });

            migrationBuilder.CreateTable(
                name: "CampaignAnimalGroup",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignAnimalGroup", x => x.Id);
                    table.UniqueConstraint("AK_CampaignAnimalGroup_TenantId_OperationId_SiteId_Id", x => new { x.TenantId, x.OperationId, x.SiteId, x.Id });
                    table.ForeignKey(
                        name: "FK_CampaignAnimalGroup_CampaignOperations_TenantId_OperationId",
                        columns: x => new { x.TenantId, x.OperationId },
                        principalTable: "CampaignOperations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAnimalGroup_OperationSites_TenantId_SiteId",
                        columns: x => new { x.TenantId, x.SiteId },
                        principalTable: "OperationSites",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignAnimalSlot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignAnimalSlot", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignAnimalSlot_CampaignAnimals_TenantId_AnimalId",
                        columns: x => new { x.TenantId, x.AnimalId },
                        principalTable: "CampaignAnimals",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignGroupMember",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uuid", nullable: false),
                    Active = table.Column<bool>(type: "boolean", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignGroupMember", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignGroupMember_CampaignAnimalGroup_TenantId_OperationI~",
                        columns: x => new { x.TenantId, x.OperationId, x.SiteId, x.GroupId },
                        principalTable: "CampaignAnimalGroup",
                        principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignGroupMember_CampaignAnimals_TenantId_OperationId_Si~",
                        columns: x => new { x.TenantId, x.OperationId, x.SiteId, x.AnimalId },
                        principalTable: "CampaignAnimals",
                        principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccessProfiles_TenantId_AnimalReviewMandateId",
                table: "TenantAccessProfiles",
                columns: new[] { "TenantId", "AnimalReviewMandateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_ReviewerMandateId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "ReviewerMandateId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_ReviewEvidenceId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "ReviewEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimalGroup_TenantId",
                table: "CampaignAnimalGroup",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimalGroup_TenantId_CreatedAtUtc",
                table: "CampaignAnimalGroup",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimalGroup_TenantId_SiteId",
                table: "CampaignAnimalGroup",
                columns: new[] { "TenantId", "SiteId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimalSlot_TenantId",
                table: "CampaignAnimalSlot",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimalSlot_TenantId_AnimalId_Number",
                table: "CampaignAnimalSlot",
                columns: new[] { "TenantId", "AnimalId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimalSlot_TenantId_CreatedAtUtc",
                table: "CampaignAnimalSlot",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignGroupMember_TenantId",
                table: "CampaignGroupMember",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignGroupMember_TenantId_AnimalId",
                table: "CampaignGroupMember",
                columns: new[] { "TenantId", "AnimalId" },
                unique: true,
                filter: "\"Active\"");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignGroupMember_TenantId_CreatedAtUtc",
                table: "CampaignGroupMember",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignGroupMember_TenantId_GroupId_AnimalId",
                table: "CampaignGroupMember",
                columns: new[] { "TenantId", "GroupId", "AnimalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignGroupMember_TenantId_OperationId_SiteId_AnimalId",
                table: "CampaignGroupMember",
                columns: new[] { "TenantId", "OperationId", "SiteId", "AnimalId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignGroupMember_TenantId_OperationId_SiteId_GroupId",
                table: "CampaignGroupMember",
                columns: new[] { "TenantId", "OperationId", "SiteId", "GroupId" });

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignAnimals_EvidenceDocuments_TenantId_ReviewEvidenceId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "ReviewEvidenceId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignAnimals_EvidenceDocuments_TenantId_ReviewerMandateId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "ReviewerMandateId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TenantAccessProfiles_EvidenceDocuments_TenantId_AnimalRevie~",
                table: "TenantAccessProfiles",
                columns: new[] { "TenantId", "AnimalReviewMandateId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampaignAnimals_EvidenceDocuments_TenantId_ReviewEvidenceId",
                table: "CampaignAnimals");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignAnimals_EvidenceDocuments_TenantId_ReviewerMandateId",
                table: "CampaignAnimals");

            migrationBuilder.DropForeignKey(
                name: "FK_TenantAccessProfiles_EvidenceDocuments_TenantId_AnimalRevie~",
                table: "TenantAccessProfiles");

            migrationBuilder.DropTable(
                name: "CampaignAnimalSlot");

            migrationBuilder.DropTable(
                name: "CampaignGroupMember");

            migrationBuilder.DropTable(
                name: "CampaignAnimalGroup");

            migrationBuilder.DropIndex(
                name: "IX_TenantAccessProfiles_TenantId_AnimalReviewMandateId",
                table: "TenantAccessProfiles");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignAnimals_TenantId_Id",
                table: "CampaignAnimals");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignAnimals_TenantId_OperationId_SiteId_Id",
                table: "CampaignAnimals");

            migrationBuilder.DropIndex(
                name: "IX_CampaignAnimals_TenantId_ReviewerMandateId",
                table: "CampaignAnimals");

            migrationBuilder.DropIndex(
                name: "IX_CampaignAnimals_TenantId_ReviewEvidenceId",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "AnimalReviewMandateId",
                table: "TenantAccessProfiles");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "CapacitySnapshot",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "ReviewEvidenceId",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "ReviewerMandateId",
                table: "CampaignAnimals");
        }
    }
}
