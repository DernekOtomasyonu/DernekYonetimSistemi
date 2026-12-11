using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignRegistryRegionScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RegistryRegionId",
                table: "TenantAccessProfiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantAccessProfiles_TenantId_RegistryRegionId",
                table: "TenantAccessProfiles",
                columns: new[] { "TenantId", "RegistryRegionId" });

            migrationBuilder.AddForeignKey(
                name: "FK_TenantAccessProfiles_OperationRegions_TenantId_RegistryRegi~",
                table: "TenantAccessProfiles",
                columns: new[] { "TenantId", "RegistryRegionId" },
                principalTable: "OperationRegions",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantAccessProfiles_OperationRegions_TenantId_RegistryRegi~",
                table: "TenantAccessProfiles");

            migrationBuilder.DropIndex(
                name: "IX_TenantAccessProfiles_TenantId_RegistryRegionId",
                table: "TenantAccessProfiles");

            migrationBuilder.DropColumn(
                name: "RegistryRegionId",
                table: "TenantAccessProfiles");
        }
    }
}
