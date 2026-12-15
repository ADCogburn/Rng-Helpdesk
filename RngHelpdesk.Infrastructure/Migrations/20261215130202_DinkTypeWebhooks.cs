using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DinkTypeWebhooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Outcome",
                schema: "dink",
                table: "request_log",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "type_webhooks",
                schema: "dink",
                columns: table => new
                {
                    Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    WebhookUrl = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_type_webhooks", x => x.Type);
                });

            migrationBuilder.CreateIndex(
                name: "IX_request_log_Outcome",
                schema: "dink",
                table: "request_log",
                column: "Outcome");

            // Carry the old routing over: a type with a route uses that channel's webhook (a dropped type
            // becomes blank); a type with no route used Primary.
            migrationBuilder.Sql("""
                INSERT INTO dink.type_webhooks ("Type", "WebhookUrl")
                SELECT t.k,
                       CASE WHEN r."Type" IS NOT NULL THEN COALESCE(c."WebhookUrl", '')
                            ELSE COALESCE((SELECT "WebhookUrl" FROM dink.channels WHERE "IsPrimary"), '') END
                FROM (VALUES ('LOOT'), ('COLLECTION'), ('DEATH'), ('PLAYER_KILL'), ('CLUE'), ('SPEEDRUN'), ('PET'), ('LEVEL'), ('XP_MILESTONE'), ('QUEST'), ('SLAYER'), ('KILL_COUNT'), ('COMBAT_ACHIEVEMENT'), ('ACHIEVEMENT_DIARY'), ('BARBARIAN_ASSAULT_GAMBLE'), ('TOA_UNIQUE'), ('GROUP_STORAGE'), ('GROUP_BANK_CONTENTS'), ('GRAND_EXCHANGE'), ('TRADE'), ('CHAT'), ('LOGIN'), ('LOGOUT'), ('EXTERNAL_PLUGIN'), ('LEAGUES_AREA'), ('LEAGUES_MASTERY'), ('LEAGUES_RELIC'), ('LEAGUES_TASK')) AS t(k)
                LEFT JOIN dink.type_routes r ON r."Type" = t.k
                LEFT JOIN dink.channels c ON c."Id" = r."ChannelId";
                """);

            // Backfill Outcome on existing log rows from the old Reason text.
            migrationBuilder.Sql("""
                UPDATE dink.request_log SET "Outcome" = CASE
                    WHEN "Accepted" AND "DiscordOutcome" = 'dropped' THEN 'Dropped'
                    WHEN "Accepted" THEN 'Relayed'
                    WHEN "Reason" = 'Invalid token.' THEN 'InvalidToken'
                    WHEN "Reason" LIKE 'Payload is not JSON%' THEN 'InvalidPayload'
                    WHEN "Reason" = 'RSN is not linked to a member.' THEN 'UnknownPlayer'
                    WHEN "Reason" = 'Member is deactivated.' THEN 'InactiveMember'
                    WHEN "Reason" LIKE 'dinkAccountHash does not match%' THEN 'HashMismatch'
                    WHEN "Reason" LIKE 'Rate limit exceeded%' THEN 'RateLimited'
                    ELSE 'RelayFailed' END;
                """);

            migrationBuilder.DropTable(
                name: "type_routes",
                schema: "dink");

            migrationBuilder.DropTable(
                name: "channels",
                schema: "dink");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "type_webhooks",
                schema: "dink");

            migrationBuilder.DropIndex(
                name: "IX_request_log_Outcome",
                schema: "dink",
                table: "request_log");

            migrationBuilder.DropColumn(
                name: "Outcome",
                schema: "dink",
                table: "request_log");

            migrationBuilder.CreateTable(
                name: "channels",
                schema: "dink",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    WebhookUrl = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_channels", x => x.Id);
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
                name: "IX_type_routes_ChannelId",
                schema: "dink",
                table: "type_routes",
                column: "ChannelId");
        }
    }
}
