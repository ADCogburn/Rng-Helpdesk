using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DiscordEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "discord_events",
                schema: "events",
                columns: table => new
                {
                    EventId = table.Column<long>(type: "bigint", nullable: false),
                    ScheduledEventId = table.Column<string>(type: "text", nullable: true),
                    SyncedHash = table.Column<string>(type: "text", nullable: true),
                    StartPostedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ResultsPostedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastError = table.Column<string>(type: "text", nullable: true),
                    LastAttemptUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_discord_events", x => x.EventId);
                    table.ForeignKey(
                        name: "FK_discord_events_events_EventId",
                        column: x => x.EventId,
                        principalSchema: "events",
                        principalTable: "events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "discord_events",
                schema: "events");
        }
    }
}
