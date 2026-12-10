using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class TeamManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Bio",
                table: "HrStaff",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "HrStaff",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "HrStaff",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PhotoContentType",
                table: "HrStaff",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "PhotoData",
                table: "HrStaff",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartDate",
                table: "HrStaff",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TeamId",
                table: "HrStaff",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrganizationTeams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationTeams", x => x.Id);
                    table.UniqueConstraint("AK_OrganizationTeams_TenantId_Id", x => new { x.TenantId, x.Id });
                });

            migrationBuilder.CreateIndex(
                name: "IX_HrStaff_TenantId_TeamId",
                table: "HrStaff",
                columns: new[] { "TenantId", "TeamId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationTeams_TenantId",
                table: "OrganizationTeams",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationTeams_TenantId_Code",
                table: "OrganizationTeams",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationTeams_TenantId_CreatedAtUtc",
                table: "OrganizationTeams",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_HrStaff_OrganizationTeams_TenantId_TeamId",
                table: "HrStaff",
                columns: new[] { "TenantId", "TeamId" },
                principalTable: "OrganizationTeams",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HrStaff_OrganizationTeams_TenantId_TeamId",
                table: "HrStaff");

            migrationBuilder.DropTable(
                name: "OrganizationTeams");

            migrationBuilder.DropIndex(
                name: "IX_HrStaff_TenantId_TeamId",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "Bio",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "PhotoContentType",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "PhotoData",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "HrStaff");

            migrationBuilder.DropColumn(
                name: "TeamId",
                table: "HrStaff");
        }
    }
}
