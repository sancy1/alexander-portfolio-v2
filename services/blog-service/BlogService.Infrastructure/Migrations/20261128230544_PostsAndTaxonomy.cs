using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PostsAndTaxonomy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categories",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "varchar(100)", nullable: false),
                    slug = table.Column<string>(type: "varchar(120)", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    icon = table.Column<string>(type: "varchar(80)", nullable: true),
                    accent = table.Column<string>(type: "varchar(120)", nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    post_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categories", x => x.id);
                    table.CheckConstraint("chk_categories_post_count", "post_count >= 0");
                    table.CheckConstraint("chk_categories_slug", "slug ~ '^[a-z0-9]+(?:-[a-z0-9]+)*$'");
                    table.CheckConstraint("chk_categories_sort_order", "sort_order >= 0");
                });

            migrationBuilder.CreateTable(
                name: "tags",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "varchar(80)", nullable: false),
                    normalized_name = table.Column<string>(type: "varchar(80)", nullable: false),
                    slug = table.Column<string>(type: "varchar(100)", nullable: false),
                    post_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    description = table.Column<string>(type: "varchar(300)", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tags", x => x.id);
                    table.CheckConstraint("chk_tags_post_count", "post_count >= 0");
                    table.CheckConstraint("chk_tags_slug", "slug ~ '^[a-z0-9]+(?:-[a-z0-9]+)*$'");
                });

            migrationBuilder.CreateTable(
                name: "posts",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "varchar(300)", nullable: false),
                    slug = table.Column<string>(type: "varchar(350)", nullable: false),
                    excerpt = table.Column<string>(type: "text", nullable: true),
                    body_html = table.Column<string>(type: "text", nullable: false, defaultValue: ""),
                    body_markdown = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "draft"),
                    origin = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "manual"),
                    category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cover_image_url = table.Column<string>(type: "text", nullable: true),
                    cover_asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    badge = table.Column<string>(type: "varchar(50)", nullable: true),
                    accent = table.Column<string>(type: "varchar(120)", nullable: true),
                    meta_title = table.Column<string>(type: "varchar(200)", nullable: true),
                    meta_description = table.Column<string>(type: "varchar(500)", nullable: true),
                    focus_keyword = table.Column<string>(type: "varchar(100)", nullable: true),
                    word_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    read_minutes = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    featured = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    view_count = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    like_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    dislike_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    comment_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    share_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    bookmark_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    published_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    scheduled_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    deleted_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    deleted_reason = table.Column<string>(type: "text", nullable: true),
                    permanent_delete_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_posts", x => x.id);
                    table.CheckConstraint("chk_posts_counters", "view_count >= 0 AND like_count >= 0 AND dislike_count >= 0 AND comment_count >= 0 AND share_count >= 0 AND bookmark_count >= 0");
                    table.CheckConstraint("chk_posts_featured", "featured = false OR status = 'published'");
                    table.CheckConstraint("chk_posts_origin", "origin IN ('manual','ai_assisted','autonomous','imported')");
                    table.CheckConstraint("chk_posts_read_minutes", "read_minutes >= 1");
                    table.CheckConstraint("chk_posts_scheduled_at", "scheduled_at IS NULL OR status = 'scheduled' OR published_at IS NOT NULL");
                    table.CheckConstraint("chk_posts_status", "status IN ('draft','scheduled','published','archived')");
                    table.CheckConstraint("chk_posts_word_count", "word_count >= 0");
                    table.ForeignKey(
                        name: "FK_posts_categories_category_id",
                        column: x => x.category_id,
                        principalSchema: "blog",
                        principalTable: "categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "post_tags",
                schema: "blog",
                columns: table => new
                {
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tag_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_post_tags", x => new { x.post_id, x.tag_id });
                    table.ForeignKey(
                        name: "FK_post_tags_posts_post_id",
                        column: x => x.post_id,
                        principalSchema: "blog",
                        principalTable: "posts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_post_tags_tags_tag_id",
                        column: x => x.tag_id,
                        principalSchema: "blog",
                        principalTable: "tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_categories_name",
                schema: "blog",
                table: "categories",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "ux_categories_slug",
                schema: "blog",
                table: "categories",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_post_tags_tag_post",
                schema: "blog",
                table: "post_tags",
                columns: new[] { "tag_id", "post_id" });

            migrationBuilder.CreateIndex(
                name: "ix_posts_author",
                schema: "blog",
                table: "posts",
                column: "author_id",
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_posts_category_feed",
                schema: "blog",
                table: "posts",
                columns: new[] { "category_id", "published_at" },
                descending: new[] { false, true },
                filter: "status = 'published' AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_posts_featured",
                schema: "blog",
                table: "posts",
                columns: new[] { "featured", "published_at" },
                descending: new[] { false, true },
                filter: "featured AND status = 'published' AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_posts_feed",
                schema: "blog",
                table: "posts",
                columns: new[] { "status", "published_at" },
                descending: new[] { false, true },
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ix_posts_origin",
                schema: "blog",
                table: "posts",
                column: "origin");

            migrationBuilder.CreateIndex(
                name: "ix_posts_scheduled",
                schema: "blog",
                table: "posts",
                column: "scheduled_at",
                filter: "status = 'scheduled' AND is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ux_posts_author_title",
                schema: "blog",
                table: "posts",
                columns: new[] { "author_id", "title" },
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ux_posts_slug",
                schema: "blog",
                table: "posts",
                column: "slug",
                unique: true,
                filter: "is_deleted = false");

            migrationBuilder.CreateIndex(
                name: "ux_tags_normalized_name",
                schema: "blog",
                table: "tags",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tags_slug",
                schema: "blog",
                table: "tags",
                column: "slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "post_tags",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "posts",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "tags",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "categories",
                schema: "blog");
        }
    }
}
