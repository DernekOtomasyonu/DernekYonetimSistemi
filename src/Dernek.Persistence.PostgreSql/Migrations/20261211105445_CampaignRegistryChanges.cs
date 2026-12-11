using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignRegistryChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Unavailable",
                table: "CampaignAnimals",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Cancelled",
                table: "CampaignAnimalGroup",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CampaignRegistryChange",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    AggregateId = table.Column<Guid>(type: "uuid", nullable: false),
                    PreviousRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    ResultRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "text", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    RequestHash = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignRegistryChange", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CampaignRegistryChange_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignRegistryChange_TenantId",
                table: "CampaignRegistryChange",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignRegistryChange_TenantId_AggregateId_CreatedAtUtc",
                table: "CampaignRegistryChange",
                columns: new[] { "TenantId", "AggregateId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignRegistryChange_TenantId_CreatedAtUtc",
                table: "CampaignRegistryChange",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignRegistryChange_TenantId_EvidenceId",
                table: "CampaignRegistryChange",
                columns: new[] { "TenantId", "EvidenceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CampaignRegistryChange");

            migrationBuilder.DropColumn(
                name: "Unavailable",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "Cancelled",
                table: "CampaignAnimalGroup");
        }
    }
}
