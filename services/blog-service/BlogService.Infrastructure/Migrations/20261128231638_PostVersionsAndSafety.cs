using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PostVersionsAndSafety : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "body_text",
                schema: "blog",
                table: "posts",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "version",
                schema: "blog",
                table: "posts",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "post_versions",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    title = table.Column<string>(type: "varchar(300)", nullable: false),
                    body_html = table.Column<string>(type: "text", nullable: false),
                    body_markdown = table.Column<string>(type: "text", nullable: true),
                    excerpt = table.Column<string>(type: "text", nullable: true),
                    actor = table.Column<string>(type: "varchar(10)", nullable: false, defaultValue: "user"),
                    change_summary = table.Column<string>(type: "varchar(500)", nullable: true),
                    job_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_post_versions", x => x.id);
                    table.CheckConstraint("chk_post_versions_actor", "actor IN ('user','ai','system')");
                    table.CheckConstraint("chk_post_versions_number", "version_number >= 1");
                    table.ForeignKey(
                        name: "FK_post_versions_posts_post_id",
                        column: x => x.post_id,
                        principalSchema: "blog",
                        principalTable: "posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_post_versions_post_created",
                schema: "blog",
                table: "post_versions",
                columns: new[] { "post_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_post_versions_post_number",
                schema: "blog",
                table: "post_versions",
                columns: new[] { "post_id", "version_number" },
                unique: true);

            // Append-only guard: post_versions rows may never be updated or deleted
            // (BLOG_SCHEMA_MERGED.md 4.3 — the one immutability trigger we keep).
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION blog.post_versions_immutable()
                RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'post_versions is append-only';
                END;
                $$;
                CREATE TRIGGER trg_post_versions_immutable
                    BEFORE UPDATE OR DELETE ON blog.post_versions
                    FOR EACH ROW EXECUTE FUNCTION blog.post_versions_immutable();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_post_versions_immutable ON blog.post_versions;
                DROP FUNCTION IF EXISTS blog.post_versions_immutable();
                """);

            migrationBuilder.DropTable(
                name: "post_versions",
                schema: "blog");

            migrationBuilder.DropColumn(
                name: "body_text",
                schema: "blog",
                table: "posts");

            migrationBuilder.DropColumn(
                name: "version",
                schema: "blog",
                table: "posts");
        }
    }
}
