using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GuidePageLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "page_links",
                schema: "guides",
                columns: table => new
                {
                    PageId = table.Column<long>(type: "bigint", nullable: false),
                    TargetName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_page_links", x => new { x.PageId, x.TargetName });
                });

            migrationBuilder.CreateIndex(
                name: "IX_page_links_TargetName",
                schema: "guides",
                table: "page_links",
                column: "TargetName");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "page_links",
                schema: "guides");
        }
    }
}
