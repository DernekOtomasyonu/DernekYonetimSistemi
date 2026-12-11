using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class ProxyAuthorizationAndShareIdentities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "AK_CampaignOrderLines_TenantId_OrderId_Id",
                table: "CampaignOrderLines",
                columns: new[] { "TenantId", "OrderId", "Id" });

            migrationBuilder.CreateTable(
                name: "ProxyAuthorizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvidenceId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantorReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ScopeText = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ValidUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReviewEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RevokedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevocationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RevocationEvidenceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProxyAuthorizations", x => x.Id);
                    table.UniqueConstraint("AK_ProxyAuthorizations_TenantId_OrderId_Id", x => new { x.TenantId, x.OrderId, x.Id });
                    table.CheckConstraint("CK_ProxyAuthorization_Dates", "\"ValidUntilUtc\" IS NULL OR \"ValidUntilUtc\" > \"GrantedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_ProxyAuthorizations_CampaignOrders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalTable: "CampaignOrders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProxyAuthorizations_EvidenceDocuments_TenantId_EvidenceId",
                        columns: x => new { x.TenantId, x.EvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProxyAuthorizations_EvidenceDocuments_TenantId_ReviewEviden~",
                        columns: x => new { x.TenantId, x.ReviewEvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProxyAuthorizations_EvidenceDocuments_TenantId_RevocationEv~",
                        columns: x => new { x.TenantId, x.RevocationEvidenceId },
                        principalTable: "EvidenceDocuments",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CampaignShares",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderLineId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitNumber = table.Column<int>(type: "integer", nullable: false),
                    ActiveProxyId = table.Column<Guid>(type: "uuid", nullable: true),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CampaignShares", x => x.Id);
                    table.UniqueConstraint("AK_CampaignShares_TenantId_OrderId_Id", x => new { x.TenantId, x.OrderId, x.Id });
                    table.CheckConstraint("CK_CampaignShare_Number", "\"UnitNumber\" > 0");
                    table.ForeignKey(
                        name: "FK_CampaignShares_CampaignOrderLines_TenantId_OrderId_OrderLin~",
                        columns: x => new { x.TenantId, x.OrderId, x.OrderLineId },
                        principalTable: "CampaignOrderLines",
                        principalColumns: new[] { "TenantId", "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignShares_CampaignOrders_TenantId_OrderId",
                        columns: x => new { x.TenantId, x.OrderId },
                        principalTable: "CampaignOrders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CampaignShares_ProxyAuthorizations_TenantId_OrderId_ActiveP~",
                        columns: x => new { x.TenantId, x.OrderId, x.ActiveProxyId },
                        principalTable: "ProxyAuthorizations",
                        principalColumns: new[] { "TenantId", "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProxyShares",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProxyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShareId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProxyShares", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProxyShares_CampaignShares_TenantId_OrderId_ShareId",
                        columns: x => new { x.TenantId, x.OrderId, x.ShareId },
                        principalTable: "CampaignShares",
                        principalColumns: new[] { "TenantId", "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProxyShares_ProxyAuthorizations_TenantId_OrderId_ProxyId",
                        columns: x => new { x.TenantId, x.OrderId, x.ProxyId },
                        principalTable: "ProxyAuthorizations",
                        principalColumns: new[] { "TenantId", "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShares_TenantId",
                table: "CampaignShares",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShares_TenantId_CreatedAtUtc",
                table: "CampaignShares",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShares_TenantId_OrderId_ActiveProxyId",
                table: "CampaignShares",
                columns: new[] { "TenantId", "OrderId", "ActiveProxyId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShares_TenantId_OrderId_OrderLineId",
                table: "CampaignShares",
                columns: new[] { "TenantId", "OrderId", "OrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_CampaignShares_TenantId_OrderLineId_UnitNumber",
                table: "CampaignShares",
                columns: new[] { "TenantId", "OrderLineId", "UnitNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProxyAuthorizations_TenantId",
                table: "ProxyAuthorizations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProxyAuthorizations_TenantId_CreatedAtUtc",
                table: "ProxyAuthorizations",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyAuthorizations_TenantId_EvidenceId",
                table: "ProxyAuthorizations",
                columns: new[] { "TenantId", "EvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyAuthorizations_TenantId_ReviewEvidenceId",
                table: "ProxyAuthorizations",
                columns: new[] { "TenantId", "ReviewEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyAuthorizations_TenantId_RevocationEvidenceId",
                table: "ProxyAuthorizations",
                columns: new[] { "TenantId", "RevocationEvidenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyShares_TenantId",
                table: "ProxyShares",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProxyShares_TenantId_CreatedAtUtc",
                table: "ProxyShares",
                columns: new[] { "TenantId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyShares_TenantId_OrderId_ProxyId",
                table: "ProxyShares",
                columns: new[] { "TenantId", "OrderId", "ProxyId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyShares_TenantId_OrderId_ShareId",
                table: "ProxyShares",
                columns: new[] { "TenantId", "OrderId", "ShareId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProxyShares_TenantId_ProxyId_ShareId",
                table: "ProxyShares",
                columns: new[] { "TenantId", "ProxyId", "ShareId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProxyShares");

            migrationBuilder.DropTable(
                name: "CampaignShares");

            migrationBuilder.DropTable(
                name: "ProxyAuthorizations");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_CampaignOrderLines_TenantId_OrderId_Id",
                table: "CampaignOrderLines");
        }
    }
}
