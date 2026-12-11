using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace RngHelpdesk.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SignInNameChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_auth_users",
                schema: "identity",
                table: "auth_users");

            migrationBuilder.AddColumn<string>(
                name: "NormalizedUsername",
                schema: "identity",
                table: "auth_users",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Backfill before the unique index below is created. Matches SignInNameRules.Normalize
            // (trim + upper-case); existing names were already unique ignoring case.
            migrationBuilder.Sql(
                """UPDATE identity.auth_users SET "NormalizedUsername" = upper(btrim("Username"));""");

            migrationBuilder.AddPrimaryKey(
                name: "PK_auth_users",
                schema: "identity",
                table: "auth_users",
                column: "UserId");

            migrationBuilder.CreateTable(
                name: "sign_in_name_changes",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<long>(type: "bigint", nullable: false),
                    OldUsername = table.Column<string>(type: "text", nullable: false),
                    NormalizedOldUsername = table.Column<string>(type: "text", nullable: false),
                    NewUsername = table.Column<string>(type: "text", nullable: false),
                    ChangedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    ChangedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sign_in_name_changes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_auth_users_NormalizedUsername",
                schema: "identity",
                table: "auth_users",
                column: "NormalizedUsername",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sign_in_name_changes_NormalizedOldUsername_ChangedUtc",
                schema: "identity",
                table: "sign_in_name_changes",
                columns: new[] { "NormalizedOldUsername", "ChangedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_sign_in_name_changes_UserId",
                schema: "identity",
                table: "sign_in_name_changes",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sign_in_name_changes",
                schema: "identity");

            migrationBuilder.DropPrimaryKey(
                name: "PK_auth_users",
                schema: "identity",
                table: "auth_users");

            migrationBuilder.DropIndex(
                name: "IX_auth_users_NormalizedUsername",
                schema: "identity",
                table: "auth_users");

            migrationBuilder.DropColumn(
                name: "NormalizedUsername",
                schema: "identity",
                table: "auth_users");

            migrationBuilder.AddPrimaryKey(
                name: "PK_auth_users",
                schema: "identity",
                table: "auth_users",
                column: "Username");
        }
    }
}
