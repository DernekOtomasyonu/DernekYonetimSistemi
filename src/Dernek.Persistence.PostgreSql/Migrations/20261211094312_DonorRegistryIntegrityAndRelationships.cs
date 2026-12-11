using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class DonorRegistryIntegrityAndRelationships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Belirsiz eski kayıtlar birleştirilmez; yalnız grup sayıları raporlanır.
            migrationBuilder.Sql("""
                DO $$
                DECLARE member_conflicts bigint; identity_conflicts bigint;
                BEGIN
                    SELECT count(*) INTO member_conflicts FROM (
                        SELECT "TenantId", "MemberId" FROM "Donors" WHERE "MemberId" IS NOT NULL
                        GROUP BY "TenantId", "MemberId" HAVING count(*) > 1) AS duplicates;
                    SELECT count(*) INTO identity_conflicts FROM (
                        SELECT "TenantId", "Country", "IdentityNumber" FROM "Donors"
                        WHERE "Country" IS NOT NULL AND "IdentityNumber" IS NOT NULL
                        GROUP BY "TenantId", "Country", "IdentityNumber" HAVING count(*) > 1) AS duplicates;
                    IF member_conflicts > 0 OR identity_conflicts > 0 THEN
                        RAISE EXCEPTION 'Donor registry review required: member groups %, identity groups %', member_conflicts, identity_conflicts;
                    END IF;
                END $$;
                """);
            migrationBuilder.DropIndex(
                name: "IX_Donors_TenantId_MemberId",
                table: "Donors");

            migrationBuilder.AddColumn<string>(
                name: "CreationHash",
                table: "Donors",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Revision",
                table: "Donors",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddUniqueConstraint(
                name: "AK_EvidenceDocuments_TenantId_Id",
                table: "EvidenceDocuments",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Donors_TenantId_Id",
                table: "Donors",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_CrmContacts_TenantId_Id",
                table: "CrmContacts",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "DonorAccessRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DonorId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Channel = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PreparedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    ContactRevision = table.Column<Guid>(type: "uuid", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonorAccessRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DonorAccessRequests_Donors_TenantId_DonorId",
                        columns: x => new { x.TenantId, x.DonorId },
                        principalTable: "Donors",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DonorAccessRequests_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DonorCrmLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DonorId = table.Column<Guid>(type: "uuid", nullable: false),
                    CrmContactId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    LinkedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonorCrmLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DonorCrmLinks_CrmContacts_TenantId_CrmContactId",
                        columns: x => new { x.TenantId, x.CrmContactId },
                        principalTable: "CrmContacts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DonorCrmLinks_Donors_TenantId_DonorId",
                        columns: x => new { x.TenantId, x.DonorId },
                        principalTable: "Donors",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DonorCrmLinks_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Donors_TenantId_Country_IdentityNumber",
                table: "Donors",
                columns: new[] { "TenantId", "Country", "IdentityNumber" },
                unique: true,
                filter: "\"Country\" IS NOT NULL AND \"IdentityNumber\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Donors_TenantId_MemberId",
                table: "Donors",
                columns: new[] { "TenantId", "MemberId" },
                unique: true,
                filter: "\"MemberId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DonorAccessRequests_TenantId",
                table: "DonorAccessRequests",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DonorAccessRequests_TenantId_CreatedAtUtc",
                table: "DonorAccessRequests",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DonorAccessRequests_TenantId_DonorId_Channel",
                table: "DonorAccessRequests",
                columns: new[] { "TenantId", "DonorId", "Channel" },
                unique: true,
                filter: "\"Status\" = 'Prepared'");

            migrationBuilder.CreateIndex(
                name: "IX_DonorAccessRequests_TenantId_EvidenceId",
                table: "DonorAccessRequests",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_DonorCrmLinks_TenantId",
                table: "DonorCrmLinks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DonorCrmLinks_TenantId_CreatedAtUtc",
                table: "DonorCrmLinks",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DonorCrmLinks_TenantId_CrmContactId",
                table: "DonorCrmLinks",
                columns: new[] { "TenantId", "CrmContactId" },
                unique: true,
                filter: "\"RevokedAtUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DonorCrmLinks_TenantId_DonorId",
                table: "DonorCrmLinks",
                columns: new[] { "TenantId", "DonorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DonorCrmLinks_TenantId_EvidenceId",
                table: "DonorCrmLinks",
                columns: new[] { "TenantId", "EvidenceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DonorAccessRequests");

            migrationBuilder.DropTable(
                name: "DonorCrmLinks");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_EvidenceDocuments_TenantId_Id",
                table: "EvidenceDocuments");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Donors_TenantId_Id",
                table: "Donors");

            migrationBuilder.DropIndex(
                name: "IX_Donors_TenantId_Country_IdentityNumber",
                table: "Donors");

            migrationBuilder.DropIndex(
                name: "IX_Donors_TenantId_MemberId",
                table: "Donors");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CrmContacts_TenantId_Id",
                table: "CrmContacts");

            migrationBuilder.DropColumn(
                name: "CreationHash",
                table: "Donors");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "Donors");

            migrationBuilder.CreateIndex(
                name: "IX_Donors_TenantId_MemberId",
                table: "Donors",
                columns: new[] { "TenantId", "MemberId" });
        }
    }
}
