using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class ShareReservationsAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "CampaignShares",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "Draft");

            migrationBuilder.AddColumn<int>(
                name: "CapacityUnits",
                table: "CampaignProducts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignOrderLines_TenantId_OrderId_OperationId_ProductId_Id",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "OrderId", "OperationId", "ProductId", "Id" });

            migrationBuilder.CreateTable(
                name: "CampaignShareEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangeId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousStatus = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    NewStatus = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignShareEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignShareEvents_CampaignShares_TenantId_OrderId_ShareId",
                        columns: x => new { x.TenantId, x.OrderId, x.ShareId },
                        principalTable: "CampaignShares",
                        principalColumns: new[] { "TenantId", "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CapacityReservations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    CommandId = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedTtlMinutes = table.Column<int>(type: "integer", nullable: false),
                    Units = table.Column<int>(type: "integer", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ReleasedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReleaseReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapacityReservations", x => x.Id);
                    table.CheckConstraint("CK_CapacityReservation_Units", "\"Units\" > 0 AND \"RequestedTtlMinutes\" BETWEEN 5 AND 1440");
                    table.ForeignKey(
                        name: "FK_CapacityReservations_CampaignOrderLines_TenantId_OrderId_Op~",
                        columns: x => new { x.TenantId, x.OrderId, x.OperationId, x.ProductId, x.OrderLineId },
                        principalTable: "CampaignOrderLines",
                        principalColumns: new[] { "TenantId", "OrderId", "OperationId", "ProductId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CapacityReservations_CampaignProducts_TenantId_OperationId_~",
                        columns: x => new { x.TenantId, x.OperationId, x.ProductId },
                        principalTable: "CampaignProducts",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_CampaignProduct_Capacity",
                table: "CampaignProducts",
                sql: "\"CapacityUnits\" IS NULL OR \"CapacityUnits\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShareEvents_TenantId",
                table: "CampaignShareEvents",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShareEvents_TenantId_CreatedAtUtc",
                table: "CampaignShareEvents",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShareEvents_TenantId_OrderId_ShareId",
                table: "CampaignShareEvents",
                columns: new[] { "TenantId", "OrderId", "ShareId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShareEvents_TenantId_ShareId_ChangeId",
                table: "CampaignShareEvents",
                columns: new[] { "TenantId", "ShareId", "ChangeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId",
                table: "CapacityReservations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId_CreatedAtUtc",
                table: "CapacityReservations",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId_OperationId_ProductId",
                table: "CapacityReservations",
                columns: new[] { "TenantId", "OperationId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId_OperationId_Status_ExpiresAtU~",
                table: "CapacityReservations",
                columns: new[] { "TenantId", "OperationId", "Status", "ExpiresAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId_OrderId_OperationId_ProductId~",
                table: "CapacityReservations",
                columns: new[] { "TenantId", "OrderId", "OperationId", "ProductId", "OrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId_OrderLineId",
                table: "CapacityReservations",
                columns: new[] { "TenantId", "OrderLineId" },
                unique: true,
                filter: "\"Status\" IN ('Active','Converted')");

            migrationBuilder.CreateIndex(
                name: "IX_CapacityReservations_TenantId_OrderLineId_CommandId",
                table: "CapacityReservations",
                columns: new[] { "TenantId", "OrderLineId", "CommandId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignShareEvents");

            migrationBuilder.DropTable(
                name: "CapacityReservations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CampaignProduct_Capacity",
                table: "CampaignProducts");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignOrderLines_TenantId_OrderId_OperationId_ProductId_Id",
                table: "CampaignOrderLines");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "CampaignShares");

            migrationBuilder.DropColumn(
                name: "CapacityUnits",
                table: "CampaignProducts");
        }
    }
}
