using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DinkRemoveMetadataTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // These types are no longer routable (Dink sends them through its metadata handler), so their rows go.
            migrationBuilder.Sql("""DELETE FROM dink.type_webhooks WHERE "Type" IN ('LOGIN', 'LOGOUT', 'TOA_UNIQUE', 'GROUP_BANK_CONTENTS');""");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
