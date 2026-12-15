using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffRankThresholds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Staff ranks carry a threshold as a promotion guide; points never earn them.
            migrationBuilder.Sql(
                """
                INSERT INTO points.rank_thresholds ("Rank", "PointsRequired", "SortOrder")
                VALUES ('Administrator', 9000, 12), ('Onyx', 13000, 13), ('Zenyte', 14000, 14),
                       ('DeputyOwner', 250000, 15), ('Owner', 1000000, 16)
                ON CONFLICT ("Rank") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """DELETE FROM points.rank_thresholds WHERE "Rank" IN ('Administrator', 'Onyx', 'Zenyte', 'DeputyOwner', 'Owner');""");
        }
    }
}
