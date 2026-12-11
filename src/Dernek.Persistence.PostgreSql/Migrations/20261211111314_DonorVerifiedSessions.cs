using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class DonorVerifiedSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "InvitationExpiresUtc",
                table: "DonorAccessRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvitationHash",
                table: "DonorAccessRequests",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RedeemedAtUtc",
                table: "DonorAccessRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SessionExpiresUtc",
                table: "DonorAccessRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SessionHash",
                table: "DonorAccessRequests",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DonorAccessRequests_InvitationHash",
                table: "DonorAccessRequests",
                column: "InvitationHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DonorAccessRequests_SessionHash",
                table: "DonorAccessRequests",
                column: "SessionHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DonorAccessRequests_InvitationHash",
                table: "DonorAccessRequests");

            migrationBuilder.DropIndex(
                name: "IX_DonorAccessRequests_SessionHash",
                table: "DonorAccessRequests");

            migrationBuilder.DropColumn(
                name: "InvitationExpiresUtc",
                table: "DonorAccessRequests");

            migrationBuilder.DropColumn(
                name: "InvitationHash",
                table: "DonorAccessRequests");

            migrationBuilder.DropColumn(
                name: "RedeemedAtUtc",
                table: "DonorAccessRequests");

            migrationBuilder.DropColumn(
                name: "SessionExpiresUtc",
                table: "DonorAccessRequests");

            migrationBuilder.DropColumn(
                name: "SessionHash",
                table: "DonorAccessRequests");
        }
    }
}
