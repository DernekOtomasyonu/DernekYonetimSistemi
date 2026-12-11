using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class OperationFieldTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_FieldStaffGrant_TenantId_OperationId_SiteId_Id",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "OperationId", "SiteId", "Id" });

            migrationBuilder.CreateTable(
                name: "OperationFieldTask",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: false),
                    AnimalId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    DueUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    State = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationFieldTask", x => x.Id);
                    table.UniqueConstraint("AK_OperationFieldTask_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_OperationFieldTask_CampaignAllocationPlan_TenantId_Operatio~",
                        columns: x => new { x.TenantId, x.OperationId, x.PlanId },
                        principalTable: "CampaignAllocationPlan",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationFieldTask_CampaignAnimals_TenantId_OperationId_Sit~",
                        columns: x => new { x.TenantId, x.OperationId, x.SiteId, x.AnimalId },
                        principalTable: "CampaignAnimals",
                        principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationFieldTask_FieldStaffGrant_TenantId_OperationId_Sit~",
                        columns: x => new { x.TenantId, x.OperationId, x.SiteId, x.GrantId },
                        principalTable: "FieldStaffGrant",
                        principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OperationTaskEvent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    State = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    InputRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Note = table.Column<string>(type: "text", nullable: false),
                    ClientUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationTaskEvent", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OperationTaskEvent_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OperationTaskEvent_OperationFieldTask_TenantId_TaskId",
                        columns: x => new { x.TenantId, x.TaskId },
                        principalTable: "OperationFieldTask",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId",
                table: "OperationFieldTask",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_CreatedAtUtc",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_OperationId_PlanId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "OperationId", "PlanId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_OperationId_SiteId_AnimalId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "OperationId", "SiteId", "AnimalId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_OperationId_SiteId_GrantId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "OperationId", "SiteId", "GrantId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_PlanId_AnimalId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "PlanId", "AnimalId" },
                unique: true,
                filter: " \"State\" <> 'Cancelled' ");

            migrationBuilder.CreateIndex(
                name: "IX_OperationTaskEvent_TenantId",
                table: "OperationTaskEvent",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationTaskEvent_TenantId_CreatedAtUtc",
                table: "OperationTaskEvent",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTaskEvent_TenantId_EvidenceId",
                table: "OperationTaskEvent",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationTaskEvent_TenantId_TaskId_CreatedAtUtc",
                table: "OperationTaskEvent",
                columns: new[] { "TenantId", "TaskId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationTaskEvent");

            migrationBuilder.DropTable(
                name: "OperationFieldTask");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_FieldStaffGrant_TenantId_OperationId_SiteId_Id",
                table: "FieldStaffGrant");
        }
    }
}
