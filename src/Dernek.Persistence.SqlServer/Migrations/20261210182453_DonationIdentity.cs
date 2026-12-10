using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class DonationIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {


            migrationBuilder.AddColumn<Guid>(
                name: "MemberId",
                table: "Donors",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CampaignId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DonorId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DonorType",
                table: "Donations",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MemberId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "QurbaniRecordId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecordedByName",
                table: "Donations",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecordedByUserId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DonationId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            // Eski kayıtlar yalnızca aynı dernekte tekil ve açık eşleşme varsa bağlanır.
            migrationBuilder.Sql("""
                UPDATE d SET [DonorId] = s.[Id], [DonorType] = LEFT(s.[Type], 64)
                FROM [Donations] d JOIN [Donors] s ON s.[TenantId] = d.[TenantId] AND s.[Name] = d.[DonorName]
                WHERE d.[DonorName] NOT IN (N'Proje Destekçisi', N'Sabit Fon Destekçisi', N'Esnek Fon Destekçisi') AND (SELECT COUNT(*) FROM [Donors] x WHERE x.[TenantId] = d.[TenantId] AND x.[Name] = d.[DonorName]) = 1;
                """);

            migrationBuilder.Sql("""
                UPDATE d SET [ProjectId] = p.[Id]
                FROM [Donations] d JOIN [ProjectEvents] p ON p.[TenantId] = d.[TenantId] AND p.[Title] = d.[Campaign]
                WHERE (SELECT COUNT(*) FROM [ProjectEvents] x WHERE x.[TenantId] = d.[TenantId] AND x.[Title] = d.[Campaign]) = 1
                AND NOT EXISTS (SELECT 1 FROM [Campaigns] c WHERE c.[TenantId] = d.[TenantId] AND c.[Title] = d.[Campaign]);
                """);

            migrationBuilder.Sql("""
                UPDATE d SET [CampaignId] = c.[Id]
                FROM [Donations] d JOIN [Campaigns] c ON c.[TenantId] = d.[TenantId] AND c.[Title] = d.[Campaign]
                WHERE (SELECT COUNT(*) FROM [Campaigns] x WHERE x.[TenantId] = d.[TenantId] AND x.[Title] = d.[Campaign]) = 1
                AND NOT EXISTS (SELECT 1 FROM [ProjectEvents] p WHERE p.[TenantId] = d.[TenantId] AND p.[Title] = d.[Campaign]);
                """);

            migrationBuilder.Sql("""
                UPDATE d SET [RecordedByName] = LEFT(a.[Actor], 256)
                FROM [Donations] d JOIN [AuditLogs] a ON a.[TenantId] = d.[TenantId] AND a.[Action] = CONCAT(d.[DonorName], N' için ', d.[ReceiptNo], N' makbuzu oluşturuldu')
                WHERE (SELECT COUNT(*) FROM [AuditLogs] x WHERE x.[TenantId] = d.[TenantId] AND x.[Action] = CONCAT(d.[DonorName], N' için ', d.[ReceiptNo], N' makbuzu oluşturuldu')) = 1;
                """);

            migrationBuilder.Sql("""
                UPDATE c SET [DonationId] = d.[Id]
                FROM [CashflowEntries] c JOIN [Donations] d ON d.[TenantId] = c.[TenantId] AND c.[Description] = CONCAT(d.[DonorName], N' — ', d.[Campaign]) AND c.[Amount] = d.[Amount] AND c.[Currency] = d.[Currency] AND c.[Date] = d.[Date]
                WHERE c.[Category] = 'DonationIncome'
                AND (SELECT COUNT(*) FROM [Donations] x WHERE x.[TenantId] = c.[TenantId] AND c.[Description] = CONCAT(x.[DonorName], N' — ', x.[Campaign]) AND x.[Amount] = c.[Amount] AND x.[Currency] = c.[Currency] AND x.[Date] = c.[Date]) = 1
                AND (SELECT COUNT(*) FROM [CashflowEntries] x WHERE x.[TenantId] = d.[TenantId] AND x.[Category] = 'DonationIncome' AND x.[Description] = CONCAT(d.[DonorName], N' — ', d.[Campaign]) AND x.[Amount] = d.[Amount] AND x.[Currency] = d.[Currency] AND x.[Date] = d.[Date]) = 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Donors_TenantId_MemberId",
                table: "Donors",
                columns: new[] { "TenantId", "MemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_Donations_TenantId_CampaignId",
                table: "Donations",
                columns: new[] { "TenantId", "CampaignId" });

            migrationBuilder.CreateIndex(
                name: "IX_Donations_TenantId_DonorId",
                table: "Donations",
                columns: new[] { "TenantId", "DonorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Donations_TenantId_MemberId",
                table: "Donations",
                columns: new[] { "TenantId", "MemberId" });

            migrationBuilder.CreateIndex(
                name: "IX_Donations_TenantId_ProjectId",
                table: "Donations",
                columns: new[] { "TenantId", "ProjectId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Donors_TenantId_MemberId",
                table: "Donors");

            migrationBuilder.DropIndex(
                name: "IX_Donations_TenantId_CampaignId",
                table: "Donations");

            migrationBuilder.DropIndex(
                name: "IX_Donations_TenantId_DonorId",
                table: "Donations");

            migrationBuilder.DropIndex(
                name: "IX_Donations_TenantId_MemberId",
                table: "Donations");

            migrationBuilder.DropIndex(
                name: "IX_Donations_TenantId_ProjectId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "MemberId",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "CampaignId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "DonorId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "DonorType",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "MemberId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "QurbaniRecordId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "RecordedByName",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "RecordedByUserId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "DonationId",
                table: "CashflowEntries");


        }
    }
}
