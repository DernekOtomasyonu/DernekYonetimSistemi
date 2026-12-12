using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class SustainableProgramDonations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SustainableProgramId",
                table: "Donations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_SustainablePrograms_TenantId_Id",
                table: "SustainablePrograms",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Donations_TenantId_SustainableProgramId",
                table: "Donations",
                columns: new[] { "TenantId", "SustainableProgramId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Donations_SustainablePrograms_TenantId_SustainableProgramId",
                table: "Donations",
                columns: new[] { "TenantId", "SustainableProgramId" },
                principalTable: "SustainablePrograms",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Donations_SustainablePrograms_TenantId_SustainableProgramId",
                table: "Donations");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_SustainablePrograms_TenantId_Id",
                table: "SustainablePrograms");

            migrationBuilder.DropIndex(
                name: "IX_Donations_TenantId_SustainableProgramId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "SustainableProgramId",
                table: "Donations");
        }
    }
}
