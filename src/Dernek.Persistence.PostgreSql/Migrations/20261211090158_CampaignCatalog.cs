using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SeasonId",
                table: "CampaignOperations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignOperations_TenantId_Id",
                table: "CampaignOperations",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "CampaignProducts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignProducts", x => x.Id);
                    table.UniqueConstraint("AK_CampaignProducts_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_CampaignProducts_CampaignOperations_TenantId_OperationId",
                        columns: x => new { x.TenantId, x.OperationId },
                        principalTable: "CampaignOperations",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignSeasons",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    StartUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignSeasons", x => x.Id);
                    table.UniqueConstraint("AK_CampaignSeasons_TenantId_Id", x => new { x.TenantId, x.Id });
                });

            migrationBuilder.CreateTable(
                name: "CampaignPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    Currency = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    StartUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignPrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignPrices_CampaignProducts_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalTable: "CampaignProducts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOperations_TenantId_SeasonId",
                table: "CampaignOperations",
                columns: new[] { "TenantId", "SeasonId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignPrices_TenantId",
                table: "CampaignPrices",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignPrices_TenantId_CreatedAtUtc",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignPrices_TenantId_ProductId_Currency_StartUtc",
                table: "CampaignPrices",
                columns: new[] { "TenantId", "ProductId", "Currency", "StartUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignProducts_TenantId",
                table: "CampaignProducts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignProducts_TenantId_CreatedAtUtc",
                table: "CampaignProducts",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignProducts_TenantId_OperationId",
                table: "CampaignProducts",
                columns: new[] { "TenantId", "OperationId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSeasons_TenantId",
                table: "CampaignSeasons",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignSeasons_TenantId_CreatedAtUtc",
                table: "CampaignSeasons",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignOperations_CampaignSeasons_TenantId_SeasonId",
                table: "CampaignOperations",
                columns: new[] { "TenantId", "SeasonId" },
                principalTable: "CampaignSeasons",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampaignOperations_CampaignSeasons_TenantId_SeasonId",
                table: "CampaignOperations");

            migrationBuilder.DropTable(
                name: "CampaignPrices");

            migrationBuilder.DropTable(
                name: "CampaignSeasons");

            migrationBuilder.DropTable(
                name: "CampaignProducts");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignOperations_TenantId_Id",
                table: "CampaignOperations");

            migrationBuilder.DropIndex(
                name: "IX_CampaignOperations_TenantId_SeasonId",
                table: "CampaignOperations");

            migrationBuilder.DropColumn(
                name: "SeasonId",
                table: "CampaignOperations");
        }
    }
}
