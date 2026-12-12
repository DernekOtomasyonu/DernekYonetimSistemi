using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class QurbaniManualShareGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_QurbaniRecords_TenantId_Id",
                table: "QurbaniRecords",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateTable(
                name: "QurbaniShareGroup",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Species = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QurbaniShareGroup", x => x.Id);
                    table.UniqueConstraint("AK_QurbaniShareGroup_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.CheckConstraint("CK_QurbaniShareGroup_Capacity", "\"Capacity\" > 0");
                });

            migrationBuilder.CreateTable(
                name: "QurbaniShareGroupMember",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    QurbaniRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareNumber = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QurbaniShareGroupMember", x => x.Id);
                    table.CheckConstraint("CK_QurbaniShareGroupMember_Number", "\"ShareNumber\" > 0");
                    table.ForeignKey(
                        name: "FK_QurbaniShareGroupMember_QurbaniRecords_TenantId_QurbaniReco~",
                        columns: x => new { x.TenantId, x.QurbaniRecordId },
                        principalTable: "QurbaniRecords",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QurbaniShareGroupMember_QurbaniShareGroup_TenantId_GroupId",
                        columns: x => new { x.TenantId, x.GroupId },
                        principalTable: "QurbaniShareGroup",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QurbaniShareGroup_TenantId",
                table: "QurbaniShareGroup",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_QurbaniShareGroup_TenantId_CreatedAtUtc",
                table: "QurbaniShareGroup",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QurbaniShareGroupMember_TenantId",
                table: "QurbaniShareGroupMember",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_QurbaniShareGroupMember_TenantId_CreatedAtUtc",
                table: "QurbaniShareGroupMember",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QurbaniShareGroupMember_TenantId_GroupId",
                table: "QurbaniShareGroupMember",
                columns: new[] { "TenantId", "GroupId" });

            migrationBuilder.CreateIndex(
                name: "IX_QurbaniShareGroupMember_TenantId_QurbaniRecordId_ShareNumber",
                table: "QurbaniShareGroupMember",
                columns: new[] { "TenantId", "QurbaniRecordId", "ShareNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QurbaniShareGroupMember");

            migrationBuilder.DropTable(
                name: "QurbaniShareGroup");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_QurbaniRecords_TenantId_Id",
                table: "QurbaniRecords");
        }
    }
}
