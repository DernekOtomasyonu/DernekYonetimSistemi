using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class ApprovedRulesAndShareFunding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SpeciesRuleId",
                table: "CampaignProducts",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovalEvidenceId",
                table: "CampaignPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RetiredAtUtc",
                table: "CampaignPrices",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RetiredBy",
                table: "CampaignPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RetirementEvidenceId",
                table: "CampaignPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SpeciesRuleId",
                table: "CampaignPrices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FundingIssue",
                table: "CampaignOrders",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RuleCapacitySnapshot",
                table: "CampaignOrderLines",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SpeciesRuleId",
                table: "CampaignOrderLines",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CampaignSpeciesRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Species = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CapacityUnitsPerRecord = table.Column<int>(type: "integer", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    RetiredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RetiredBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSpeciesRules", x => x.Id);
                    table.UniqueConstraint("AK_CampaignSpeciesRules_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_SpeciesRule_Capacity", "\"CapacityUnitsPerRecord\" > 0 AND \"Version\" > 0");
                    table.ForeignKey(
                        name: "FK_CampaignSpeciesRules_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignSpeciesRules_EvidenceDocuments_TenantId_ReviewEvide~",
                        columns: x => new { x.TenantId, x.ReviewEvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignProducts_TenantId_SpeciesRuleId",
                table: "CampaignProducts",
                columns: new[] { "TenantId", "SpeciesRuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignPrices_TenantId_ApprovalEvidenceId",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "ApprovalEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignPrices_TenantId_RetirementEvidenceId",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "RetirementEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignPrices_TenantId_SpeciesRuleId",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "SpeciesRuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderLines_TenantId_SpeciesRuleId",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "SpeciesRuleId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderLine_RuleSnapshot",
                table: "CampaignOrderLines",
                sql: "(\"SpeciesRuleId\" IS NULL AND \"RuleCapacitySnapshot\" IS NULL) OR (\"SpeciesRuleId\" IS NOT NULL AND \"RuleCapacitySnapshot\" IS NOT NULL AND \"RuleCapacitySnapshot\" > 0)");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSpeciesRules_TenantId",
                table: "CampaignSpeciesRules",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSpeciesRules_TenantId_CreatedAtUtc",
                table: "CampaignSpeciesRules",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSpeciesRules_TenantId_EvidenceId",
                table: "CampaignSpeciesRules",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSpeciesRules_TenantId_ReviewEvidenceId",
                table: "CampaignSpeciesRules",
                columns: new[] { "TenantId", "ReviewEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSpeciesRules_TenantId_Species_Version",
                table: "CampaignSpeciesRules",
                columns: new[] { "TenantId", "Species", "Version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignOrderLines_CampaignSpeciesRules_TenantId_SpeciesRul~",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "SpeciesRuleId" },
                principalTable: "CampaignSpeciesRules",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignPrices_CampaignSpeciesRules_TenantId_SpeciesRuleId",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "SpeciesRuleId" },
                principalTable: "CampaignSpeciesRules",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignPrices_EvidenceDocuments_TenantId_ApprovalEvidenceId",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "ApprovalEvidenceId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignPrices_EvidenceDocuments_TenantId_RetirementEvidenc~",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "RetirementEvidenceId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignProducts_CampaignSpeciesRules_TenantId_SpeciesRuleId",
                table: "CampaignProducts",
                columns: new[] { "TenantId", "SpeciesRuleId" },
                principalTable: "CampaignSpeciesRules",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampaignOrderLines_CampaignSpeciesRules_TenantId_SpeciesRul~",
                table: "CampaignOrderLines");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignPrices_CampaignSpeciesRules_TenantId_SpeciesRuleId",
                table: "CampaignPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignPrices_EvidenceDocuments_TenantId_ApprovalEvidenceId",
                table: "CampaignPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignPrices_EvidenceDocuments_TenantId_RetirementEvidenc~",
                table: "CampaignPrices");

            migrationBuilder.DropForeignKey(
                name: "FK_CampaignProducts_CampaignSpeciesRules_TenantId_SpeciesRuleId",
                table: "CampaignProducts");

            migrationBuilder.DropTable(
                name: "CampaignSpeciesRules");

            migrationBuilder.DropIndex(
                name: "IX_CampaignProducts_TenantId_SpeciesRuleId",
                table: "CampaignProducts");

            migrationBuilder.DropIndex(
                name: "IX_CampaignPrices_TenantId_ApprovalEvidenceId",
                table: "CampaignPrices");

            migrationBuilder.DropIndex(
                name: "IX_CampaignPrices_TenantId_RetirementEvidenceId",
                table: "CampaignPrices");

            migrationBuilder.DropIndex(
                name: "IX_CampaignPrices_TenantId_SpeciesRuleId",
                table: "CampaignPrices");

            migrationBuilder.DropIndex(
                name: "IX_CampaignOrderLines_TenantId_SpeciesRuleId",
                table: "CampaignOrderLines");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderLine_RuleSnapshot",
                table: "CampaignOrderLines");

            migrationBuilder.DropColumn(
                name: "SpeciesRuleId",
                table: "CampaignProducts");

            migrationBuilder.DropColumn(
                name: "ApprovalEvidenceId",
                table: "CampaignPrices");

            migrationBuilder.DropColumn(
                name: "RetiredAtUtc",
                table: "CampaignPrices");

            migrationBuilder.DropColumn(
                name: "RetiredBy",
                table: "CampaignPrices");

            migrationBuilder.DropColumn(
                name: "RetirementEvidenceId",
                table: "CampaignPrices");

            migrationBuilder.DropColumn(
                name: "SpeciesRuleId",
                table: "CampaignPrices");

            migrationBuilder.DropColumn(
                name: "FundingIssue",
                table: "CampaignOrders");

            migrationBuilder.DropColumn(
                name: "RuleCapacitySnapshot",
                table: "CampaignOrderLines");

            migrationBuilder.DropColumn(
                name: "SpeciesRuleId",
                table: "CampaignOrderLines");
        }
    }
}
