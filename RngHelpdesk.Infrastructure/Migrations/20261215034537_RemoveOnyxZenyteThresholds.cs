using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOnyxZenyteThresholds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Onyx and Zenyte are staff ranks now, assigned rather than earned.
            migrationBuilder.Sql("""DELETE FROM points.rank_thresholds WHERE "Rank" IN ('Onyx', 'Zenyte');""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                INSERT INTO points.rank_thresholds ("Rank", "PointsRequired", "SortOrder")
                VALUES ('Onyx', 4000, 12), ('Zenyte', 5000, 13)
                ON CONFLICT DO NOTHING;
                """);
        }
    }
}
