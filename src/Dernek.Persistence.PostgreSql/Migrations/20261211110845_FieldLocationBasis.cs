using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class FieldLocationBasis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LatitudeE5",
                table: "OperationTaskEvent",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LongitudeE5",
                table: "OperationTaskEvent",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LocationBasisId",
                table: "OperationFieldTask",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperationFieldTask_TenantId_LocationBasisId",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "LocationBasisId" });

            migrationBuilder.AddForeignKey(
                name: "FK_OperationFieldTask_EvidenceDocuments_TenantId_LocationBasis~",
                table: "OperationFieldTask",
                columns: new[] { "TenantId", "LocationBasisId" },
                principalTable: "EvidenceDocuments",
                principalColumns: new[] { "TenantId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OperationFieldTask_EvidenceDocuments_TenantId_LocationBasis~",
                table: "OperationFieldTask");

            migrationBuilder.DropIndex(
                name: "IX_OperationFieldTask_TenantId_LocationBasisId",
                table: "OperationFieldTask");

            migrationBuilder.DropColumn(
                name: "LatitudeE5",
                table: "OperationTaskEvent");

            migrationBuilder.DropColumn(
                name: "LongitudeE5",
                table: "OperationTaskEvent");

            migrationBuilder.DropColumn(
                name: "LocationBasisId",
                table: "OperationFieldTask");
        }
    }
}
