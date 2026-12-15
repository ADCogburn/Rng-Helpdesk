using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DinkPrimaryWebhook : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Drop",
                schema: "dink",
                table: "type_webhooks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "primary_webhook",
                schema: "dink",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    WebhookUrl = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_primary_webhook", x => x.Id);
                });

            // Rows that were blank meant "dropped"; keep that. Primary becomes the LOOT webhook (else the most
            // common one), and any type webhook equal to Primary is blanked so it falls back to it.
            migrationBuilder.Sql("""
                UPDATE dink.type_webhooks SET "Drop" = true WHERE "WebhookUrl" = '';
                INSERT INTO dink.primary_webhook ("Id", "WebhookUrl")
                SELECT 1, "WebhookUrl" FROM dink.type_webhooks WHERE "WebhookUrl" <> ''
                GROUP BY "WebhookUrl" ORDER BY BOOL_OR("Type" = 'LOOT') DESC, COUNT(*) DESC LIMIT 1;
                UPDATE dink.type_webhooks t SET "WebhookUrl" = '' FROM dink.primary_webhook p WHERE t."WebhookUrl" = p."WebhookUrl";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "primary_webhook",
                schema: "dink");

            migrationBuilder.DropColumn(
                name: "Drop",
                schema: "dink",
                table: "type_webhooks");
        }
    }
}
