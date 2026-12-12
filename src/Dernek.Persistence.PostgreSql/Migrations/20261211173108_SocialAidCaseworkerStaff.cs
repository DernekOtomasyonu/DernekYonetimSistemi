using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class SocialAidCaseworkerStaff : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CaseworkerStaffId",
                table: "SocialAidTrackings",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SocialAidTrackings_TenantId_CaseworkerStaffId",
                table: "SocialAidTrackings",
                columns: new[] { "TenantId", "CaseworkerStaffId" });

            migrationBuilder.AddForeignKey(
                name: "FK_SocialAidTrackings_HrStaff_TenantId_CaseworkerStaffId",
                table: "SocialAidTrackings",
                columns: new[] { "TenantId", "CaseworkerStaffId" },
                principalTable: "HrStaff",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SocialAidTrackings_HrStaff_TenantId_CaseworkerStaffId",
                table: "SocialAidTrackings");

            migrationBuilder.DropIndex(
                name: "IX_SocialAidTrackings_TenantId_CaseworkerStaffId",
                table: "SocialAidTrackings");

            migrationBuilder.DropColumn(
                name: "CaseworkerStaffId",
                table: "SocialAidTrackings");
        }
    }
}
