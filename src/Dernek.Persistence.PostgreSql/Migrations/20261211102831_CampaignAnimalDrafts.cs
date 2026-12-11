using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignAnimalDrafts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CampaignAnimals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    SpeciesRuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Tag = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignAnimals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignAnimals_CampaignProducts_TenantId_OperationId_Produ~",
                        columns: x => new { x.TenantId, x.OperationId, x.ProductId },
                        principalTable: "CampaignProducts",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAnimals_CampaignSpeciesRules_TenantId_SpeciesRuleId",
                        columns: x => new { x.TenantId, x.SpeciesRuleId },
                        principalTable: "CampaignSpeciesRules",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAnimals_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAnimals_OperationSites_TenantId_SiteId",
                        columns: x => new { x.TenantId, x.SiteId },
                        principalTable: "OperationSites",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId",
                table: "CampaignAnimals",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_CreatedAtUtc",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_EvidenceId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_OperationId_ProductId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "OperationId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_OperationId_Tag",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "OperationId", "Tag" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_SiteId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "SiteId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAnimals_TenantId_SpeciesRuleId",
                table: "CampaignAnimals",
                columns: new[] { "TenantId", "SpeciesRuleId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignAnimals");
        }
    }
}
