using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignRegistryIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreationHash",
                table: "CampaignAnimals",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreationHash",
                table: "CampaignAnimalGroup",
                type: "text",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_AnimalSlot_Number",
                table: "CampaignAnimalSlot",
                sql: "\"Number\" BETWEEN 1 AND 10000");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Animal_Review",
                table: "CampaignAnimals",
                sql: "(\"ApprovedBy\" IS NULL AND \"ApprovedAtUtc\" IS NULL AND \"ReviewEvidenceId\" IS NULL AND \"ReviewerMandateId\" IS NULL AND \"CapacitySnapshot\" IS NULL) OR (\"ApprovedBy\" IS NOT NULL AND \"ApprovedBy\" <> \"CreatedBy\" AND \"ApprovedAtUtc\" IS NOT NULL AND \"ReviewEvidenceId\" IS NOT NULL AND \"ReviewerMandateId\" IS NOT NULL AND \"CapacitySnapshot\" IS NOT NULL AND \"CapacitySnapshot\" BETWEEN 1 AND 10000)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AnimalGroup_Review",
                table: "CampaignAnimalGroup",
                sql: "(\"ApprovedBy\" IS NULL AND \"ApprovedAtUtc\" IS NULL) OR (\"ApprovedBy\" IS NOT NULL AND \"ApprovedBy\" <> \"CreatedBy\" AND \"ApprovedAtUtc\" IS NOT NULL AND NOT \"Cancelled\")");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AnimalSlot_Number",
                table: "CampaignAnimalSlot");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Animal_Review",
                table: "CampaignAnimals");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AnimalGroup_Review",
                table: "CampaignAnimalGroup");

            migrationBuilder.DropColumn(
                name: "CreationHash",
                table: "CampaignAnimals");

            migrationBuilder.DropColumn(
                name: "CreationHash",
                table: "CampaignAnimalGroup");
        }
    }
}
