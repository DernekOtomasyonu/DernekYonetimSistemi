using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class ConfirmedFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CashflowEntryId",
                table: "LedgerEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ConfirmedAmountTry",
                table: "Donations",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ConfirmedAmountTry",
                table: "CashflowEntries",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MemberId",
                table: "CashflowEntries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentAccount",
                table: "CashflowEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentReference",
                table: "CashflowEntries",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CashflowEntryId",
                table: "LedgerEntries");

            migrationBuilder.DropColumn(
                name: "ConfirmedAmountTry",
                table: "Donations");

            migrationBuilder.DropColumn(
                name: "ConfirmedAmountTry",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "MemberId",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "PaymentAccount",
                table: "CashflowEntries");

            migrationBuilder.DropColumn(
                name: "PaymentReference",
                table: "CashflowEntries");
        }
    }
}
