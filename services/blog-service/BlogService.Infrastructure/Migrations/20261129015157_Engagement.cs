using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Engagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "bookmarks",
                schema: "blog",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bookmarks", x => new { x.user_id, x.post_id });
                });

            migrationBuilder.CreateTable(
                name: "follows",
                schema: "blog",
                columns: table => new
                {
                    follower_id = table.Column<Guid>(type: "uuid", nullable: false),
                    followee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_follows", x => new { x.follower_id, x.followee_id });
                    table.CheckConstraint("chk_follows_not_self", "follower_id <> followee_id");
                });

            migrationBuilder.CreateTable(
                name: "post_reactions",
                schema: "blog",
                columns: table => new
                {
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "varchar(10)", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_post_reactions", x => new { x.post_id, x.user_id });
                    table.CheckConstraint("chk_reactions_type", "type IN ('like','dislike')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_bookmarks_post",
                schema: "blog",
                table: "bookmarks",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "ix_follows_followee",
                schema: "blog",
                table: "follows",
                column: "followee_id");

            migrationBuilder.CreateIndex(
                name: "ix_reactions_user",
                schema: "blog",
                table: "post_reactions",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bookmarks",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "follows",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "post_reactions",
                schema: "blog");
        }
    }
}
