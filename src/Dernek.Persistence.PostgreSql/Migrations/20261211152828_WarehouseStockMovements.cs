using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class WarehouseStockMovements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_InKindInventory_TenantId_Id",
                table: "InKindInventory",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "InventoryMovements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ItemName = table.Column<string>(type: "text", nullable: false),
                    Warehouse = table.Column<string>(type: "text", nullable: false),
                    LotCode = table.Column<string>(type: "text", nullable: false),
                    Unit = table.Column<string>(type: "text", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    PreviousStock = table.Column<int>(type: "integer", nullable: false),
                    RemainingStock = table.Column<int>(type: "integer", nullable: false),
                    Destination = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryMovements", x => x.Id);
                    table.CheckConstraint("CK_InventoryMovement_Amounts", "\"Quantity\" >= 0 AND \"PreviousStock\" >= 0 AND \"RemainingStock\" >= 0 AND ((\"Kind\" = 'Dispatch' AND \"Quantity\" > 0 AND \"PreviousStock\" - \"Quantity\" = \"RemainingStock\") OR (\"Kind\" IN ('OpeningBalance', 'Receipt') AND \"PreviousStock\" + \"Quantity\" = \"RemainingStock\"))");
                    table.ForeignKey(
                        name: "FK_InventoryMovements_InKindInventory_TenantId_InventoryId",
                        columns: x => new { x.TenantId, x.InventoryId },
                        principalTable: "InKindInventory",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Record the actual stock on hand at activation, not invented past dispatches.
            migrationBuilder.Sql("""
                INSERT INTO "InventoryMovements" ("Id", "InventoryId", "Kind", "ItemName", "Warehouse", "LotCode", "Unit", "Quantity", "PreviousStock", "RemainingStock", "Destination", "Code", "CreatedAtUtc", "TenantId")
                SELECT gen_random_uuid(), "Id", 'OpeningBalance', "ItemName", "Warehouse", "LotCode", "Unit", "StockQty", 0, "StockQty", left("Warehouse", 200), 'STM-OPEN-' || "Id"::text, now(), "TenantId"
                FROM "InKindInventory" WHERE "StockQty" >= 0;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_TenantId",
                table: "InventoryMovements",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_TenantId_CreatedAtUtc",
                table: "InventoryMovements",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_TenantId_InventoryId_CreatedAtUtc",
                table: "InventoryMovements",
                columns: new[] { "TenantId", "InventoryId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InventoryMovements");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_InKindInventory_TenantId_Id",
                table: "InKindInventory");
        }
    }
}
