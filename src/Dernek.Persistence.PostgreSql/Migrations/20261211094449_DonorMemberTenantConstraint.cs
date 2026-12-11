using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class DonorMemberTenantConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                DECLARE invalid_links bigint;
                BEGIN
                    SELECT count(*) INTO invalid_links FROM "Donors" d
                    WHERE d."MemberId" IS NOT NULL AND NOT EXISTS (
                        SELECT 1 FROM "Members" m WHERE m."TenantId"=d."TenantId" AND m."Id"=d."MemberId");
                    IF invalid_links > 0 THEN
                        RAISE EXCEPTION 'Donor member link review required: % invalid links', invalid_links;
                    END IF;
                END $$;
                """);
            migrationBuilder.AddForeignKey(
                name: "FK_Donors_Members_TenantId_MemberId",
                table: "Donors",
                columns: new[] { "TenantId", "MemberId" },
                principalTable: "Members",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Donors_Members_TenantId_MemberId",
                table: "Donors");
        }
    }
}
