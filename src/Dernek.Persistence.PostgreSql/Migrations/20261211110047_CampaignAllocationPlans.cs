using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignAllocationPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignShares_TenantId_Id",
                table: "CampaignShares",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignAnimalSlot_TenantId_Id",
                table: "CampaignAnimalSlot",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "CampaignAllocationPlan",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversalRequestedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversalEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversalReason = table.Column<string>(type: "text", nullable: true),
                    ReversalRequestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReversedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReversedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CommittedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CommittedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignAllocationPlan", x => x.Id);
                    table.UniqueConstraint("AK_CampaignAllocationPlan_TenantId_OperationId_Id", x => new { x.TenantId, x.OperationId, x.Id });
                    table.ForeignKey(
                        name: "FK_CampaignAllocationPlan_CampaignOperations_TenantId_Operatio~",
                        columns: x => new { x.TenantId, x.OperationId },
                        principalTable: "CampaignOperations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAllocationPlan_EvidenceDocuments_TenantId_ReversalE~",
                        columns: x => new { x.TenantId, x.ReversalEvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignAllocationItem",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    SlotId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnimalRevision = table.Column<Guid>(type: "uuid", nullable: true),
                    Issue = table.Column<string>(type: "text", nullable: true),
                    EditReason = table.Column<string>(type: "text", nullable: true),
                    Committed = table.Column<bool>(type: "boolean", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignAllocationItem", x => x.Id);
                    table.CheckConstraint("CK_AllocationItem_Decision", "(\"SlotId\" IS NOT NULL AND \"AnimalRevision\" IS NOT NULL AND \"Issue\" IS NULL) OR (\"SlotId\" IS NULL AND \"Issue\" IS NOT NULL AND NOT \"Committed\")");
                    table.ForeignKey(
                        name: "FK_CampaignAllocationItem_CampaignAllocationPlan_TenantId_Oper~",
                        columns: x => new { x.TenantId, x.OperationId, x.PlanId },
                        principalTable: "CampaignAllocationPlan",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAllocationItem_CampaignAnimalSlot_TenantId_SlotId",
                        columns: x => new { x.TenantId, x.SlotId },
                        principalTable: "CampaignAnimalSlot",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignAllocationItem_CampaignShares_TenantId_ShareId",
                        columns: x => new { x.TenantId, x.ShareId },
                        principalTable: "CampaignShares",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId",
                table: "CampaignAllocationItem",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId_CreatedAtUtc",
                table: "CampaignAllocationItem",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId_OperationId_PlanId",
                table: "CampaignAllocationItem",
                columns: new[] { "TenantId", "OperationId", "PlanId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId_PlanId_ShareId",
                table: "CampaignAllocationItem",
                columns: new[] { "TenantId", "PlanId", "ShareId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId_PlanId_SlotId",
                table: "CampaignAllocationItem",
                columns: new[] { "TenantId", "PlanId", "SlotId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId_ShareId",
                table: "CampaignAllocationItem",
                columns: new[] { "TenantId", "ShareId" },
                unique: true,
                filter: "\"Committed\"");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationItem_TenantId_SlotId",
                table: "CampaignAllocationItem",
                columns: new[] { "TenantId", "SlotId" },
                unique: true,
                filter: "\"Committed\"");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationPlan_TenantId",
                table: "CampaignAllocationPlan",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationPlan_TenantId_CreatedAtUtc",
                table: "CampaignAllocationPlan",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignAllocationPlan_TenantId_ReversalEvidenceId",
                table: "CampaignAllocationPlan",
                columns: new[] { "TenantId", "ReversalEvidenceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignAllocationItem");

            migrationBuilder.DropTable(
                name: "CampaignAllocationPlan");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignShares_TenantId_Id",
                table: "CampaignShares");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignAnimalSlot_TenantId_Id",
                table: "CampaignAnimalSlot");
        }
    }
}
