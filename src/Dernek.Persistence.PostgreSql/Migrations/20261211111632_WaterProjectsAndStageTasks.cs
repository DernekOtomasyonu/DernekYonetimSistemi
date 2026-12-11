using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class WaterProjectsAndStageTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "PlanId",
                table: "OperationFieldTask",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "AnimalId",
                table: "OperationFieldTask",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "WaterStageId",
                table: "OperationFieldTask",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WaterProjectId",
                table: "CampaignOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ProjectEvents_TenantId_Id",
                table: "ProjectEvents",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "FieldMediaWaterOrder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MediaId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldMediaWaterOrder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldMediaWaterOrder_CampaignOrders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalTable: "CampaignOrders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldMediaWaterOrder_FieldMedia_TenantId_MediaId",
                        columns: x => new { x.TenantId, x.MediaId },
                        principalTable: "FieldMedia",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WaterProject",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Model = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Currency = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Target = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FixedCapacity = table.Column<int>(type: "integer", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterProject", x => x.Id);
                    table.UniqueConstraint("AK_WaterProject_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_WaterProject_TenantId_OperationId_Id", x => new { x.TenantId, x.OperationId, x.Id });
                    table.UniqueConstraint("AK_WaterProject_TenantId_OperationId_SiteId_Id", x => new { x.TenantId, x.OperationId, x.SiteId, x.Id });
                    table.CheckConstraint("CK_WaterProject_Target", " \"Target\" > 0 AND (\"FixedCapacity\" IS NULL OR \"FixedCapacity\" > 0) ");
                    table.ForeignKey(
                        name: "FK_WaterProject_CampaignOperations_TenantId_OperationId",
                        columns: x => new { x.TenantId, x.OperationId },
                        principalTable: "CampaignOperations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WaterProject_OperationSites_TenantId_SiteId",
                        columns: x => new { x.TenantId, x.SiteId },
                        principalTable: "OperationSites",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WaterProject_ProjectEvents_TenantId_ProjectEventId",
                        columns: x => new { x.TenantId, x.ProjectEventId },
                        principalTable: "ProjectEvents",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WaterProjectDecision",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WaterProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterProjectDecision", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WaterProjectDecision_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WaterProjectDecision_WaterProject_TenantId_WaterProjectId",
                        columns: x => new { x.TenantId, x.WaterProjectId },
                        principalTable: "WaterProject",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WaterProjectProduct",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WaterProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterProjectProduct", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WaterProjectProduct_CampaignProducts_TenantId_OperationId_P~",
                        columns: x => new { x.TenantId, x.OperationId, x.ProductId },
                        principalTable: "CampaignProducts",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WaterProjectProduct_WaterProject_TenantId_OperationId_Water~",
                        columns: x => new { x.TenantId, x.OperationId, x.WaterProjectId },
                        principalTable: "WaterProject",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WaterStage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WaterProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    SiteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Weight = table.Column<int>(type: "integer", nullable: false),
                    PrerequisiteId = table.Column<Guid>(type: "uuid", nullable: true),
                    DueUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WaterStage", x => x.Id);
                    table.UniqueConstraint("AK_WaterStage_TenantId_OperationId_SiteId_Id", x => new { x.TenantId, x.OperationId, x.SiteId, x.Id });
                    table.UniqueConstraint("AK_WaterStage_TenantId_WaterProjectId_Id", x => new { x.TenantId, x.WaterProjectId, x.Id });
                    table.ForeignKey(
                        name: "FK_WaterStage_WaterProject_TenantId_OperationId_SiteId_WaterPr~",
                        columns: x => new { x.TenantId, x.OperationId, x.SiteId, x.WaterProjectId },
                        principalTable: "WaterProject",
                        principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WaterStage_WaterStage_TenantId_WaterProjectId_PrerequisiteId",
                        columns: x => new { x.TenantId, x.WaterProjectId, x.PrerequisiteId },
                        principalTable: "WaterStage",
                        principalColumns: new[] { "TenantId", "WaterProjectId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_OperationId_SiteId_WaterStageId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "OperationId", "SiteId", "WaterStageId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_WaterStageId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "WaterStageId" },
                unique: true,
                filter: " \"WaterStageId\" IS NOT NULL AND \"State\" <> 'Cancelled' ");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FieldTask_Target",
                table: "OperationFieldTask",
                sql: "(\"PlanId\" IS NOT NULL AND \"AnimalId\" IS NOT NULL AND \"WaterStageId\" IS NULL) OR (\"PlanId\" IS NULL AND \"AnimalId\" IS NULL AND \"WaterStageId\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrders_TenantId_OperationId_WaterProjectId",
                table: "CampaignOrders",
                columns: new[] { "TenantId", "OperationId", "WaterProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaWaterOrder_TenantId",
                table: "FieldMediaWaterOrder",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaWaterOrder_TenantId_CreatedAtUtc",
                table: "FieldMediaWaterOrder",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaWaterOrder_TenantId_MediaId_OrderId",
                table: "FieldMediaWaterOrder",
                columns: new[] { "TenantId", "MediaId", "OrderId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaWaterOrder_TenantId_OrderId",
                table: "FieldMediaWaterOrder",
                columns: new[] { "TenantId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProject_TenantId",
                table: "WaterProject",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WaterProject_TenantId_CreatedAtUtc",
                table: "WaterProject",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProject_TenantId_ProjectEventId",
                table: "WaterProject",
                columns: new[] { "TenantId", "ProjectEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaterProject_TenantId_SiteId",
                table: "WaterProject",
                columns: new[] { "TenantId", "SiteId" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectDecision_TenantId",
                table: "WaterProjectDecision",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectDecision_TenantId_CreatedAtUtc",
                table: "WaterProjectDecision",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectDecision_TenantId_EvidenceId",
                table: "WaterProjectDecision",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectDecision_TenantId_WaterProjectId_Status",
                table: "WaterProjectDecision",
                columns: new[] { "TenantId", "WaterProjectId", "Status" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectProduct_TenantId",
                table: "WaterProjectProduct",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectProduct_TenantId_CreatedAtUtc",
                table: "WaterProjectProduct",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectProduct_TenantId_OperationId_ProductId",
                table: "WaterProjectProduct",
                columns: new[] { "TenantId", "OperationId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectProduct_TenantId_OperationId_WaterProjectId",
                table: "WaterProjectProduct",
                columns: new[] { "TenantId", "OperationId", "WaterProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterProjectProduct_TenantId_ProductId",
                table: "WaterProjectProduct",
                columns: new[] { "TenantId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WaterStage_TenantId",
                table: "WaterStage",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_WaterStage_TenantId_CreatedAtUtc",
                table: "WaterStage",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterStage_TenantId_OperationId_SiteId_WaterProjectId",
                table: "WaterStage",
                columns: new[] { "TenantId", "OperationId", "SiteId", "WaterProjectId" });

            migrationBuilder.CreateIndex(
                name: "IX_WaterStage_TenantId_WaterProjectId_PrerequisiteId",
                table: "WaterStage",
                columns: new[] { "TenantId", "WaterProjectId", "PrerequisiteId" });

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignOrders_WaterProject_TenantId_OperationId_WaterProje~",
                table: "CampaignOrders",
                columns: new[] { "TenantId", "OperationId", "WaterProjectId" },
                principalTable: "WaterProject",
                principalColumns: new[] { "TenantId", "OperationId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OperationFieldTask_WaterStage_TenantId_OperationId_SiteId_W~",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "OperationId", "SiteId", "WaterStageId" },
                principalTable: "WaterStage",
                principalColumns: new[] { "TenantId", "OperationId", "SiteId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampaignOrders_WaterProject_TenantId_OperationId_WaterProje~",
                table: "CampaignOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_OperationFieldTask_WaterStage_TenantId_OperationId_SiteId_W~",
                table: "OperationFieldTask");

            migrationBuilder.DropTable(
                name: "FieldMediaWaterOrder");

            migrationBuilder.DropTable(
                name: "WaterProjectDecision");

            migrationBuilder.DropTable(
                name: "WaterProjectProduct");

            migrationBuilder.DropTable(
                name: "WaterStage");

            migrationBuilder.DropTable(
                name: "WaterProject");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ProjectEvents_TenantId_Id",
                table: "ProjectEvents");

            migrationBuilder.DropIndex(
                name: "IX_OperationFieldTask_TenantId_OperationId_SiteId_WaterStageId",
                table: "OperationFieldTask");

            migrationBuilder.DropIndex(
                name: "IX_OperationFieldTask_TenantId_WaterStageId",
                table: "OperationFieldTask");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FieldTask_Target",
                table: "OperationFieldTask");

            migrationBuilder.DropIndex(
                name: "IX_CampaignOrders_TenantId_OperationId_WaterProjectId",
                table: "CampaignOrders");

            migrationBuilder.DropColumn(
                name: "WaterStageId",
                table: "OperationFieldTask");

            migrationBuilder.DropColumn(
                name: "WaterProjectId",
                table: "CampaignOrders");

            migrationBuilder.AlterColumn<Guid>(
                name: "PlanId",
                table: "OperationFieldTask",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "AnimalId",
                table: "OperationFieldTask",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
