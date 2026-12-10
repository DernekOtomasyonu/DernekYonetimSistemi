using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class DonorProfileDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Donors",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Donors",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CommunicationConsentMethod",
                table: "Donors",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CommunicationConsentReference",
                table: "Donors",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "Donors",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPerson",
                table: "Donors",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "Donors",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Donors",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "Donors",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EmailCommunicationConsent",
                table: "Donors",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "EmailConsentUpdatedAtUtc",
                table: "Donors",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdentityNumber",
                table: "Donors",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyNoticeMethod",
                table: "Donors",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PrivacyNoticeProvidedAtUtc",
                table: "Donors",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PrivacyNoticeReference",
                table: "Donors",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegisteredByName",
                table: "Donors",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RegisteredByUserId",
                table: "Donors",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SmsCommunicationConsent",
                table: "Donors",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SmsConsentUpdatedAtUtc",
                table: "Donors",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxOffice",
                table: "Donors",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Donors_TenantId_IdentityNumber",
                table: "Donors",
                columns: new[] { "TenantId", "IdentityNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Donors_TenantId_IdentityNumber",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "CommunicationConsentMethod",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "CommunicationConsentReference",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "ContactPerson",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "District",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "EmailCommunicationConsent",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "EmailConsentUpdatedAtUtc",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "IdentityNumber",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "PrivacyNoticeMethod",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "PrivacyNoticeProvidedAtUtc",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "PrivacyNoticeReference",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "RegisteredByName",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "RegisteredByUserId",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "SmsCommunicationConsent",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "SmsConsentUpdatedAtUtc",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "TaxOffice",
                table: "Donors");
        }
    }
}
