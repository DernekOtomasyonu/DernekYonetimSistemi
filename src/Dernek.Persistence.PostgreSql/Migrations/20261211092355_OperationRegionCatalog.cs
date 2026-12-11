using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class OperationRegionCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RegionId",
                table: "CampaignOperations",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OperationRegions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    NormalizedPath = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationRegions", x => x.Id);
                    table.UniqueConstraint("AK_OperationRegions_TenantId_CountryCode_Id", x => new { x.TenantId, x.CountryCode, x.Id });
                    table.UniqueConstraint("AK_OperationRegions_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_OperationRegions_OperationRegions_TenantId_CountryCode_Pare~",
                        columns: x => new { x.TenantId, x.CountryCode, x.ParentId },
                        principalTable: "OperationRegions",
                        principalColumns: new[] { "TenantId", "CountryCode", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignOperations_TenantId_RegionId",
                table: "CampaignOperations",
                columns: new[] { "TenantId", "RegionId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationRegions_TenantId",
                table: "OperationRegions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OperationRegions_TenantId_CountryCode_NormalizedPath",
                table: "OperationRegions",
                columns: new[] { "TenantId", "CountryCode", "NormalizedPath" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationRegions_TenantId_CountryCode_ParentId",
                table: "OperationRegions",
                columns: new[] { "TenantId", "CountryCode", "ParentId" });

            migrationBuilder.CreateIndex(
                name: "IX_OperationRegions_TenantId_CreatedAtUtc",
                table: "OperationRegions",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_CampaignOperations_OperationRegions_TenantId_RegionId",
                table: "CampaignOperations",
                columns: new[] { "TenantId", "RegionId" },
                principalTable: "OperationRegions",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CampaignOperations_OperationRegions_TenantId_RegionId",
                table: "CampaignOperations");

            migrationBuilder.DropTable(
                name: "OperationRegions");

            migrationBuilder.DropIndex(
                name: "IX_CampaignOperations_TenantId_RegionId",
                table: "CampaignOperations");

            migrationBuilder.DropColumn(
                name: "RegionId",
                table: "CampaignOperations");
        }
    }
}
