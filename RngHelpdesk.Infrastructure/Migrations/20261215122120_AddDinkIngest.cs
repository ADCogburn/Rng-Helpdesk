using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDinkIngest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "account_bindings",
                schema: "dink",
                columns: table => new
                {
                    Rsn = table.Column<string>(type: "text", nullable: false),
                    AccountHash = table.Column<string>(type: "text", nullable: false),
                    BoundUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_bindings", x => x.Rsn);
                });

            migrationBuilder.CreateTable(
                name: "channels",
                schema: "dink",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    WebhookUrl = table.Column<string>(type: "text", nullable: false),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_channels", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ingest_token",
                schema: "dink",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    TokenHash = table.Column<string>(type: "text", nullable: false),
                    RotatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RotatedBy = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ingest_token", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "request_log",
                schema: "dink",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReceivedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Type = table.Column<string>(type: "text", nullable: true),
                    Rsn = table.Column<string>(type: "text", nullable: true),
                    AccountHash = table.Column<string>(type: "text", nullable: true),
                    Accepted = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    DiscordOutcome = table.Column<string>(type: "text", nullable: true),
                    PayloadJson = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_request_log", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "type_routes",
                schema: "dink",
                columns: table => new
                {
                    Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ChannelId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_type_routes", x => x.Type);
                    table.ForeignKey(
                        name: "FK_type_routes_channels_ChannelId",
                        column: x => x.ChannelId,
                        principalSchema: "dink",
                        principalTable: "channels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_channels_IsPrimary",
                schema: "dink",
                table: "channels",
                column: "IsPrimary",
                unique: true,
                filter: "\"IsPrimary\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_channels_Name",
                schema: "dink",
                table: "channels",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_request_log_ReceivedUtc",
                schema: "dink",
                table: "request_log",
                column: "ReceivedUtc");

            migrationBuilder.CreateIndex(
                name: "IX_type_routes_ChannelId",
                schema: "dink",
                table: "type_routes",
                column: "ChannelId");

            // Seed the starting channels (webhook URLs are filled in by staff) and routes. Ids come from the
            // identity column, so Primary is 1. Types with no row fall back to Primary.
            migrationBuilder.Sql("""
                INSERT INTO dink.channels ("Name", "WebhookUrl", "IsPrimary") VALUES
                    ('Primary', '', true),
                    ('Collection Log', '', false),
                    ('Deaths', '', false),
                    ('Clues', '', false),
                    ('Speedruns', '', false),
                    ('Player Kill', '', false);
                INSERT INTO dink.type_routes ("Type", "ChannelId") VALUES
                    ('COLLECTION', (SELECT "Id" FROM dink.channels WHERE "Name" = 'Collection Log')),
                    ('DEATH', (SELECT "Id" FROM dink.channels WHERE "Name" = 'Deaths')),
                    ('CLUE', (SELECT "Id" FROM dink.channels WHERE "Name" = 'Clues')),
                    ('SPEEDRUN', (SELECT "Id" FROM dink.channels WHERE "Name" = 'Speedruns')),
                    ('PLAYER_KILL', (SELECT "Id" FROM dink.channels WHERE "Name" = 'Player Kill'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_bindings",
                schema: "dink");

            migrationBuilder.DropTable(
                name: "ingest_token",
                schema: "dink");

            migrationBuilder.DropTable(
                name: "request_log",
                schema: "dink");

            migrationBuilder.DropTable(
                name: "type_routes",
                schema: "dink");

            migrationBuilder.DropTable(
                name: "channels",
                schema: "dink");
        }
    }
}
