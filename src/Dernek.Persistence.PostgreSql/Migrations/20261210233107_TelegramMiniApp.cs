using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class TelegramMiniApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "TelegramUserId",
                table: "CrmContacts",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TelegramUsername",
                table: "CrmContacts",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TelegramSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProtectedBotToken = table.Column<string>(type: "text", nullable: false),
                    BotId = table.Column<long>(type: "bigint", nullable: false),
                    BotUsername = table.Column<string>(type: "text", nullable: false),
                    MiniAppUrl = table.Column<string>(type: "text", nullable: false),
                    MenuText = table.Column<string>(type: "text", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MenuConfiguredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TelegramVideos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CrmContactId = table.Column<Guid>(type: "uuid", nullable: false),
                    TelegramUserId = table.Column<long>(type: "bigint", nullable: false),
                    SenderName = table.Column<string>(type: "text", nullable: false),
                    SenderUsername = table.Column<string>(type: "text", nullable: true),
                    FileName = table.Column<string>(type: "text", nullable: false),
                    ContentType = table.Column<string>(type: "text", nullable: false),
                    Content = table.Column<byte[]>(type: "bytea", nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramVideos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CrmContacts_TenantId_TelegramUserId",
                table: "CrmContacts",
                columns: new[] { "TenantId", "TelegramUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TelegramSettings_BotId",
                table: "TelegramSettings",
                column: "BotId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TelegramSettings_TenantId",
                table: "TelegramSettings",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TelegramSettings_TenantId_CreatedAtUtc",
                table: "TelegramSettings",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TelegramVideos_TenantId",
                table: "TelegramVideos",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TelegramVideos_TenantId_CreatedAtUtc",
                table: "TelegramVideos",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TelegramVideos_TenantId_TelegramUserId_Sha256",
                table: "TelegramVideos",
                columns: new[] { "TenantId", "TelegramUserId", "Sha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TelegramSettings");

            migrationBuilder.DropTable(
                name: "TelegramVideos");

            migrationBuilder.DropIndex(
                name: "IX_CrmContacts_TenantId_TelegramUserId",
                table: "CrmContacts");

            migrationBuilder.DropColumn(
                name: "TelegramUserId",
                table: "CrmContacts");

            migrationBuilder.DropColumn(
                name: "TelegramUsername",
                table: "CrmContacts");
        }
    }
}
