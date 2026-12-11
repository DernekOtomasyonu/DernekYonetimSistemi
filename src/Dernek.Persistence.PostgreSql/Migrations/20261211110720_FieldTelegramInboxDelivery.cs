using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class FieldTelegramInboxDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FieldNotificationsSinceUtc",
                table: "TelegramSettings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WebhookSecretHash",
                table: "TelegramSettings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryStatus",
                table: "OperationEvents",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextAttemptUtc",
                table: "OperationEvents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ProviderMessageId",
                table: "OperationEvents",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TelegramFieldUpdate",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BotId = table.Column<long>(type: "bigint", nullable: false),
                    UpdateNumber = table.Column<long>(type: "bigint", nullable: false),
                    StaffId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ProtectedFileReference = table.Column<string>(type: "text", nullable: true),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TelegramFieldUpdate", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldUpdate_TenantId",
                table: "TelegramFieldUpdate",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldUpdate_TenantId_BotId_UpdateNumber",
                table: "TelegramFieldUpdate",
                columns: new[] { "TenantId", "BotId", "UpdateNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TelegramFieldUpdate_TenantId_CreatedAtUtc",
                table: "TelegramFieldUpdate",
                columns: new[] { "TenantId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TelegramFieldUpdate");

            migrationBuilder.DropColumn(
                name: "FieldNotificationsSinceUtc",
                table: "TelegramSettings");

            migrationBuilder.DropColumn(
                name: "WebhookSecretHash",
                table: "TelegramSettings");

            migrationBuilder.DropColumn(
                name: "DeliveryStatus",
                table: "OperationEvents");

            migrationBuilder.DropColumn(
                name: "NextAttemptUtc",
                table: "OperationEvents");

            migrationBuilder.DropColumn(
                name: "ProviderMessageId",
                table: "OperationEvents");
        }
    }
}
