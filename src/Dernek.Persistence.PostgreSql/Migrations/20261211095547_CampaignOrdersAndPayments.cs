using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignOrdersAndPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CampaignProducts_TenantId_OperationId",
                table: "CampaignProducts");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Donations_TenantId_Id",
                table: "Donations",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CashflowEntries_TenantId_Id",
                table: "CashflowEntries",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignProducts_TenantId_OperationId_Id",
                table: "CampaignProducts",
                columns: new[] { "TenantId", "OperationId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignPrices_TenantId_ProductId_Id",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "ProductId", "Id" });

            migrationBuilder.CreateTable(
                name: "CampaignOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    DonorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Currency = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignOrders", x => x.Id);
                    table.UniqueConstraint("AK_CampaignOrders_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_CampaignOrders_TenantId_OperationId_Id", x => new { x.TenantId, x.OperationId, x.Id });
                    table.CheckConstraint("CK_CampaignOrders_Total", "CAST(\"TotalAmount\" AS numeric) > 0");
                    table.ForeignKey(
                        name: "FK_CampaignOrders_CampaignOperations_TenantId_OperationId",
                        columns: x => new { x.TenantId, x.OperationId },
                        principalTable: "CampaignOperations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignOrders_Donors_TenantId_DonorId",
                        columns: x => new { x.TenantId, x.DonorId },
                        principalTable: "Donors",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignOrderLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    PriceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductTitle = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProductKind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignOrderLines", x => x.Id);
                    table.CheckConstraint("CK_CampaignOrderLines_Amount", "\"Quantity\" > 0 AND CAST(\"UnitAmount\" AS numeric) > 0 AND CAST(\"LineTotal\" AS numeric) = ROUND(\"Quantity\" * CAST(\"UnitAmount\" AS numeric),2)");
                    table.ForeignKey(
                        name: "FK_CampaignOrderLines_CampaignOrders_TenantId_OperationId_Orde~",
                        columns: x => new { x.TenantId, x.OperationId, x.OrderId },
                        principalTable: "CampaignOrders",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignOrderLines_CampaignPrices_TenantId_ProductId_PriceId",
                        columns: x => new { x.TenantId, x.ProductId, x.PriceId },
                        principalTable: "CampaignPrices",
                        principalColumns: new[] { "TenantId", "ProductId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignOrderLines_CampaignProducts_TenantId_OperationId_Pr~",
                        columns: x => new { x.TenantId, x.OperationId, x.ProductId },
                        principalTable: "CampaignProducts",
                        principalColumns: new[] { "TenantId", "OperationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignOrderPayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    DonationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignOrderPayments", x => x.Id);
                    table.UniqueConstraint("AK_CampaignOrderPayments_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_CampaignOrderPayments_CampaignOrders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalTable: "CampaignOrders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignOrderPayments_Donations_TenantId_DonationId",
                        columns: x => new { x.TenantId, x.DonationId },
                        principalTable: "Donations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignOrderRefunds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    CashflowEntryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignOrderRefunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignOrderRefunds_CampaignOrderPayments_TenantId_Payment~",
                        columns: x => new { x.TenantId, x.PaymentId },
                        principalTable: "CampaignOrderPayments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignOrderRefunds_CashflowEntries_TenantId_CashflowEntry~",
                        columns: x => new { x.TenantId, x.CashflowEntryId },
                        principalTable: "CashflowEntries",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderLines_TenantId",
                table: "CampaignOrderLines",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderLines_TenantId_CreatedAtUtc",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderLines_TenantId_OperationId_OrderId",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "OperationId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderLines_TenantId_OperationId_ProductId",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "OperationId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderLines_TenantId_ProductId_PriceId",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "ProductId", "PriceId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderPayments_TenantId",
                table: "CampaignOrderPayments",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderPayments_TenantId_CreatedAtUtc",
                table: "CampaignOrderPayments",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderPayments_TenantId_DonationId",
                table: "CampaignOrderPayments",
                columns: new[] { "TenantId", "DonationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderPayments_TenantId_OrderId",
                table: "CampaignOrderPayments",
                columns: new[] { "TenantId", "OrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderRefunds_TenantId",
                table: "CampaignOrderRefunds",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderRefunds_TenantId_CashflowEntryId",
                table: "CampaignOrderRefunds",
                columns: new[] { "TenantId", "CashflowEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderRefunds_TenantId_CreatedAtUtc",
                table: "CampaignOrderRefunds",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrderRefunds_TenantId_PaymentId",
                table: "CampaignOrderRefunds",
                columns: new[] { "TenantId", "PaymentId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrders_TenantId",
                table: "CampaignOrders",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrders_TenantId_CreatedAtUtc",
                table: "CampaignOrders",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOrders_TenantId_DonorId",
                table: "CampaignOrders",
                columns: new[] { "TenantId", "DonorId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignOrderLines");

            migrationBuilder.DropTable(
                name: "CampaignOrderRefunds");

            migrationBuilder.DropTable(
                name: "CampaignOrderPayments");

            migrationBuilder.DropTable(
                name: "CampaignOrders");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Donations_TenantId_Id",
                table: "Donations");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CashflowEntries_TenantId_Id",
                table: "CashflowEntries");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignProducts_TenantId_OperationId_Id",
                table: "CampaignProducts");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignPrices_TenantId_ProductId_Id",
                table: "CampaignPrices");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignProducts_TenantId_OperationId",
                table: "CampaignProducts",
                columns: new[] { "TenantId", "OperationId" });
        }
    }
}
