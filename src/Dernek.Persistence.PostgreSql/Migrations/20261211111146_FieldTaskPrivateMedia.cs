using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class FieldTaskPrivateMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_FieldStaffGrant_TenantId_Id",
                table: "FieldStaffGrant",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "FieldMedia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TaskId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpectedBytes = table.Column<long>(type: "bigint", nullable: false),
                    ExpectedHash = table.Column<string>(type: "text", nullable: false),
                    Mime = table.Column<string>(type: "text", nullable: false),
                    ExpiryUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    State = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LeaseId = table.Column<Guid>(type: "uuid", nullable: true),
                    LeaseUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Issue = table.Column<string>(type: "text", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldMedia", x => x.Id);
                    table.UniqueConstraint("AK_FieldMedia_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.ForeignKey(
                        name: "FK_FieldMedia_EvidenceDocuments_TenantId_ReviewEvidenceId",
                        columns: x => new { x.TenantId, x.ReviewEvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldMedia_FieldStaffGrant_TenantId_GrantId",
                        columns: x => new { x.TenantId, x.GrantId },
                        principalTable: "FieldStaffGrant",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldMedia_OperationFieldTask_TenantId_TaskId",
                        columns: x => new { x.TenantId, x.TaskId },
                        principalTable: "OperationFieldTask",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FieldMediaFile",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MediaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Mime = table.Column<string>(type: "text", nullable: false),
                    Hash = table.Column<string>(type: "text", nullable: false),
                    Bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldMediaFile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldMediaFile_FieldMedia_TenantId_MediaId",
                        columns: x => new { x.TenantId, x.MediaId },
                        principalTable: "FieldMedia",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FieldMediaPart",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MediaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Hash = table.Column<string>(type: "text", nullable: false),
                    Bytes = table.Column<byte[]>(type: "bytea", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldMediaPart", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldMediaPart_FieldMedia_TenantId_MediaId",
                        columns: x => new { x.TenantId, x.MediaId },
                        principalTable: "FieldMedia",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FieldMediaShare",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MediaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldMediaShare", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FieldMediaShare_CampaignShares_TenantId_ShareId",
                        columns: x => new { x.TenantId, x.ShareId },
                        principalTable: "CampaignShares",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FieldMediaShare_FieldMedia_TenantId_MediaId",
                        columns: x => new { x.TenantId, x.MediaId },
                        principalTable: "FieldMedia",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMedia_TenantId",
                table: "FieldMedia",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldMedia_TenantId_CreatedAtUtc",
                table: "FieldMedia",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMedia_TenantId_GrantId",
                table: "FieldMedia",
                columns: new[] { "TenantId", "GrantId" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMedia_TenantId_ReviewEvidenceId",
                table: "FieldMedia",
                columns: new[] { "TenantId", "ReviewEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMedia_TenantId_TaskId_GrantId_ExpectedHash",
                table: "FieldMedia",
                columns: new[] { "TenantId", "TaskId", "GrantId", "ExpectedHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaFile_TenantId",
                table: "FieldMediaFile",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaFile_TenantId_CreatedAtUtc",
                table: "FieldMediaFile",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaFile_TenantId_MediaId",
                table: "FieldMediaFile",
                columns: new[] { "TenantId", "MediaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaPart_TenantId",
                table: "FieldMediaPart",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaPart_TenantId_CreatedAtUtc",
                table: "FieldMediaPart",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaPart_TenantId_MediaId_Number",
                table: "FieldMediaPart",
                columns: new[] { "TenantId", "MediaId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaShare_TenantId",
                table: "FieldMediaShare",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaShare_TenantId_CreatedAtUtc",
                table: "FieldMediaShare",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaShare_TenantId_MediaId_ShareId",
                table: "FieldMediaShare",
                columns: new[] { "TenantId", "MediaId", "ShareId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FieldMediaShare_TenantId_ShareId",
                table: "FieldMediaShare",
                columns: new[] { "TenantId", "ShareId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FieldMediaFile");

            migrationBuilder.DropTable(
                name: "FieldMediaPart");

            migrationBuilder.DropTable(
                name: "FieldMediaShare");

            migrationBuilder.DropTable(
                name: "FieldMedia");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_FieldStaffGrant_TenantId_Id",
                table: "FieldStaffGrant");
        }
    }
}
