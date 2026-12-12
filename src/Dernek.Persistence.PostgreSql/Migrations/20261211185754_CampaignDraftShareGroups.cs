using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class CampaignDraftShareGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DraftGroupNumber",
                table: "CampaignAllocationItem",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DraftGroupNumber",
                table: "CampaignAllocationItem");
        }
    }
}
