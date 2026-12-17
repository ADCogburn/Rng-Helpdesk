using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RankIcons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IconName",
                schema: "points",
                table: "rank_thresholds",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IconName",
                schema: "points",
                table: "rank_thresholds");
        }
    }
}
