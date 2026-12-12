using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dernek.Persistence.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class InternationalBankDirectory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Banks_NameKey",
                table: "Banks");

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClearingCode",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Banks",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Digital",
                table: "Banks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Fax",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegistryNote",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "Banks",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_CountryCode_NameKey",
                table: "Banks",
                columns: new[] { "CountryCode", "NameKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Banks_NameKey",
                table: "Banks",
                column: "NameKey",
                unique: true,
                filter: "\"CountryCode\" IS NULL");
            // A versioned snapshot makes the reference data available on offline installations.
            using var stream = typeof(InternationalBankDirectory).Assembly.GetManifestResourceStream("Banks.TR.Bddk.20261211")
                ?? throw new InvalidOperationException("BDDK banka sicili kaynağı eksik.");
            using var reader = new System.IO.StreamReader(stream);
            var snapshot = reader.ReadToEnd().Replace("'", "''");
            migrationBuilder.Sql($"""
                WITH snapshot AS (SELECT '{snapshot}'::jsonb AS data)
                INSERT INTO "Banks" ("Id","Revision","Name","NameKey","CountryCode","Category","ClearingCode","Digital","Website",
                                     "Phone","Fax","Address","RegistryNote","SourceUrl","Active")
                SELECT b."Id",b."Id",b."Name",b."NameKey",'TR',b."Category",b."ClearingCode",b."Digital",b."Website",
                       b."Phone",b."Fax",b."Address",b."RegistryNote",snapshot.data->>'source',true
                FROM snapshot, jsonb_to_recordset(snapshot.data->'banks') AS b(
                    "Id" uuid,"Name" text,"NameKey" text,"Category" text,"ClearingCode" text,"Digital" boolean,
                    "Website" text,"Phone" text,"Fax" text,"Address" text,"RegistryNote" text)
                ON CONFLICT ("CountryCode","NameKey") DO NOTHING
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Banks_CountryCode_NameKey",
                table: "Banks");

            migrationBuilder.DropIndex(
                name: "IX_Banks_NameKey",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "ClearingCode",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "Digital",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "Fax",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "RegistryNote",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "Banks");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "Banks");

            migrationBuilder.CreateIndex(
                name: "IX_Banks_NameKey",
                table: "Banks",
                column: "NameKey",
                unique: true);
        }
    }
}
