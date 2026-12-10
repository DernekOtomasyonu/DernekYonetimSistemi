using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class GovernanceMembershipRegistersAndPrivacy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EvidenceDocumentId",
                table: "PrivacyEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CollectionMethod",
                table: "PrivacyDocuments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ConsentScope",
                table: "PrivacyDocuments",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Controller",
                table: "PrivacyDocuments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DataCategories",
                table: "PrivacyDocuments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Recipients",
                table: "PrivacyDocuments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RightsAndApplicationChannel",
                table: "PrivacyDocuments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ApplicationDateUtc",
                table: "Members",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationDocumentId",
                table: "Members",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationRecordedByUserId",
                table: "Members",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DecisionByUserId",
                table: "Members",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DecisionDocumentId",
                table: "Members",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndedAtUtc",
                table: "Members",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LifecycleReason",
                table: "Members",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MembershipStatus",
                table: "Members",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<DateTime>(
                name: "NoticeDateUtc",
                table: "Members",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "NoticeDocumentId",
                table: "Members",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TerminationDocumentId",
                table: "Members",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ForeignAidNoticeId",
                table: "Donations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceCountry",
                table: "Donations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RelatedRecordId",
                table: "ComplianceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNotes",
                table: "ComplianceRecords",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewOutcome",
                table: "ComplianceRecords",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAtUtc",
                table: "Campaigns",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CloseoutEvidenceId",
                table: "Campaigns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PermitEndUtc",
                table: "Campaigns",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PermitEvidenceId",
                table: "Campaigns",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PermitNumber",
                table: "Campaigns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PermitStartUtc",
                table: "Campaigns",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresCollectionPermit",
                table: "Campaigns",
                type: "bit",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GovernanceDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MeetingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionNumber = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    VotesFor = table.Column<int>(type: "int", nullable: false),
                    VotesAgainst = table.Column<int>(type: "int", nullable: false),
                    Abstained = table.Column<int>(type: "int", nullable: false),
                    Adopted = table.Column<bool>(type: "bit", nullable: false),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceDecisions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GovernanceMeetings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    MeetingDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InvitationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Location = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Agenda = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    InvitationEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EligibleCount = table.Column<int>(type: "int", nullable: false),
                    AttendeeCount = table.Column<int>(type: "int", nullable: false),
                    RequiredQuorum = table.Column<int>(type: "int", nullable: false),
                    Chair = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AttendanceEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MinutesEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NoticeEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NoticeDateUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GovernanceMeetings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegisterBooks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    CertificationNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CertificationDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CertificationEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ClosingEvidenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegisterBooks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RegisterEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    EntryDateUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EvidenceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegisterEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_TenantId",
                table: "GovernanceDecisions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_TenantId_CreatedAtUtc",
                table: "GovernanceDecisions",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceDecisions_TenantId_MeetingId_DecisionNumber",
                table: "GovernanceDecisions",
                columns: new[] { "TenantId", "MeetingId", "DecisionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceMeetings_TenantId",
                table: "GovernanceMeetings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_GovernanceMeetings_TenantId_CreatedAtUtc",
                table: "GovernanceMeetings",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RegisterBooks_TenantId",
                table: "RegisterBooks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RegisterBooks_TenantId_CreatedAtUtc",
                table: "RegisterBooks",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RegisterEntries_TenantId",
                table: "RegisterEntries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RegisterEntries_TenantId_BookId_Sequence",
                table: "RegisterEntries",
                columns: new[] { "TenantId", "BookId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegisterEntries_TenantId_CreatedAtUtc",
                table: "RegisterEntries",
                columns: new[] { "TenantId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GovernanceDecisions");

            migrationBuilder.DropTable(
                name: "GovernanceMeetings");

            migrationBuilder.DropTable(
                name: "RegisterBooks");

            migrationBuilder.DropTable(
                name: "RegisterEntries");

            migrationBuilder.DropColumn(
                name: "EvidenceDocumentId",
                table: "PrivacyEvents");

            migrationBuilder.DropColumn(
                name: "CollectionMethod",
                table: "PrivacyDocuments");

            migrationBuilder.DropColumn(
                name: "ConsentScope",
                table: "PrivacyDocuments");

            migrationBuilder.DropColumn(
                name: "Controller",
                table: "PrivacyDocuments");

            migrationBuilder.DropColumn(
                name: "DataCategories",
                table: "PrivacyDocuments");

            migrationBuilder.DropColumn(
                name: "Recipients",
                table: "PrivacyDocuments");

            migrationBuilder.DropColumn(
                name: "RightsAndApplicationChannel",
                table: "PrivacyDocuments");

            migrationBuilder.DropColumn(
                name: "ApplicationDateUtc",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "ApplicationDocumentId",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "ApplicationRecordedByUserId",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "DecisionByUserId",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "DecisionDocumentId",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "EndedAtUtc",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "LifecycleReason",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "MembershipStatus",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "NoticeDateUtc",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "NoticeDocumentId",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "TerminationDocumentId",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "ForeignAidNoticeId",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "SourceCountry",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "RelatedRecordId",
                table: "ComplianceRecords");

            migrationBuilder.DropColumn(
                name: "ReviewNotes",
                table: "ComplianceRecords");

            migrationBuilder.DropColumn(
                name: "ReviewOutcome",
                table: "ComplianceRecords");

            migrationBuilder.DropColumn(
                name: "ClosedAtUtc",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "CloseoutEvidenceId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "PermitEndUtc",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "PermitEvidenceId",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "PermitNumber",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "PermitStartUtc",
                table: "Campaigns");

            migrationBuilder.DropColumn(
                name: "RequiresCollectionPermit",
                table: "Campaigns");
        }
    }
}
