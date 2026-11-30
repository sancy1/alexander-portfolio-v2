using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GapClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_reactions_type",
                schema: "blog",
                table: "post_reactions");

            migrationBuilder.AddColumn<bool>(
                name: "hide_analytics",
                schema: "blog",
                table: "user_settings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "progress",
                schema: "blog",
                table: "reading_history",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "edited_at",
                schema: "blog",
                table: "comments",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_pinned",
                schema: "blog",
                table: "comments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "like_count",
                schema: "blog",
                table: "comments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_moderator",
                schema: "blog",
                table: "blog_members",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "achievements",
                schema: "blog",
                columns: table => new
                {
                    key = table.Column<string>(type: "varchar(50)", nullable: false),
                    name = table.Column<string>(type: "varchar(120)", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    metric = table.Column<string>(type: "varchar(20)", nullable: false),
                    threshold = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_achievements", x => x.key);
                    table.CheckConstraint("chk_achievements_metric", "metric IN ('posts','followers','reads','comments','likes','shares')");
                });

            migrationBuilder.CreateTable(
                name: "blocked_users",
                schema: "blog",
                columns: table => new
                {
                    blocker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    blocked_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blocked_users", x => new { x.blocker_id, x.blocked_id });
                    table.CheckConstraint("chk_blocked_not_self", "blocker_id <> blocked_id");
                });

            migrationBuilder.CreateTable(
                name: "comment_reactions",
                schema: "blog",
                columns: table => new
                {
                    comment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "varchar(10)", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comment_reactions", x => new { x.comment_id, x.user_id });
                    table.CheckConstraint("chk_comment_reactions_type", "type IN ('like','dislike')");
                });

            migrationBuilder.CreateTable(
                name: "moderation_actions",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    target_type = table.Column<string>(type: "varchar(20)", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "varchar(20)", nullable: false),
                    moderator_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "varchar(500)", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_moderation_actions", x => x.id);
                    table.CheckConstraint("chk_moderation_action", "action IN ('remove','restore','warn','suspend','unsuspend','hide','unhide')");
                    table.CheckConstraint("chk_moderation_target_type", "target_type IN ('post','comment','user')");
                });

            migrationBuilder.CreateTable(
                name: "shares",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    post_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    platform = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "link"),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shares", x => x.id);
                    table.CheckConstraint("chk_shares_platform", "platform IN ('link','twitter','facebook','linkedin','copy')");
                });

            migrationBuilder.CreateTable(
                name: "user_achievements",
                schema: "blog",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    achievement_key = table.Column<string>(type: "varchar(50)", nullable: false),
                    earned_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_achievements", x => new { x.user_id, x.achievement_key });
                });

            migrationBuilder.AddCheckConstraint(
                name: "chk_reactions_type",
                schema: "blog",
                table: "post_reactions",
                sql: "type IN ('like','dislike','love','helpful','not_helpful')");

            migrationBuilder.CreateIndex(
                name: "ix_blocked_users_blocked",
                schema: "blog",
                table: "blocked_users",
                column: "blocked_id");

            migrationBuilder.CreateIndex(
                name: "ix_comment_reactions_user",
                schema: "blog",
                table: "comment_reactions",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_moderation_actions_target",
                schema: "blog",
                table: "moderation_actions",
                columns: new[] { "target_type", "target_id" });

            migrationBuilder.CreateIndex(
                name: "ix_moderation_actions_time",
                schema: "blog",
                table: "moderation_actions",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_shares_post",
                schema: "blog",
                table: "shares",
                column: "post_id");

            migrationBuilder.CreateIndex(
                name: "ix_shares_user",
                schema: "blog",
                table: "shares",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_user_achievements_key",
                schema: "blog",
                table: "user_achievements",
                column: "achievement_key");

            // S20: full-text search (tsvector) + trigram fuzzy matching (pg_trgm)
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql(@"
ALTER TABLE blog.posts ADD COLUMN IF NOT EXISTS search_vector tsvector
GENERATED ALWAYS AS (
  to_tsvector('english',
    coalesce(title,'') || ' ' || coalesce(excerpt,'') || ' ' || coalesce(body_text,''))
) STORED;");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_posts_search_vector ON blog.posts USING gin (search_vector);");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_posts_title_trgm ON blog.posts USING gin (title gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_posts_slug_trgm ON blog.posts USING gin (slug gin_trgm_ops);");
            migrationBuilder.Sql(@"
ALTER TABLE blog.comments ADD COLUMN IF NOT EXISTS search_vector tsvector
GENERATED ALWAYS AS (to_tsvector('english', coalesce(body_text,''))) STORED;");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_comments_search_vector ON blog.comments USING gin (search_vector);");
            migrationBuilder.Sql("CREATE INDEX IF NOT EXISTS ix_comments_body_trgm ON blog.comments USING gin (body_text gin_trgm_ops);");

            // S26: seed achievement definitions (idempotent)
            migrationBuilder.Sql(@"
INSERT INTO blog.achievements (key, name, description, metric, threshold) VALUES
 ('first_post','First Post','Published your first post','posts',1),
 ('posts_10','Prolific Author','Published 10 posts','posts',10),
 ('posts_50','Veteran Author','Published 50 posts','posts',50),
 ('followers_10','Rising Star','Gained 10 followers','followers',10),
 ('followers_100','Influencer','Gained 100 followers','followers',100),
 ('reads_100','Reader Favorite','Posts reached 100 total reads','reads',100),
 ('reads_1000','Crowd Pleaser','Posts reached 1000 total reads','reads',1000),
 ('comments_50','Conversation Starter','Received 50 comments','comments',50),
 ('likes_100','Well Liked','Received 100 likes','likes',100),
 ('shares_50','Shared Author','Posts shared 50 times','shares',50)
ON CONFLICT (key) DO NOTHING;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "achievements",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "blocked_users",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "comment_reactions",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "moderation_actions",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "shares",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "user_achievements",
                schema: "blog");

            migrationBuilder.DropCheckConstraint(
                name: "chk_reactions_type",
                schema: "blog",
                table: "post_reactions");

            migrationBuilder.DropColumn(
                name: "hide_analytics",
                schema: "blog",
                table: "user_settings");

            migrationBuilder.DropColumn(
                name: "progress",
                schema: "blog",
                table: "reading_history");

            migrationBuilder.DropColumn(
                name: "edited_at",
                schema: "blog",
                table: "comments");

            migrationBuilder.DropColumn(
                name: "is_pinned",
                schema: "blog",
                table: "comments");

            migrationBuilder.DropColumn(
                name: "like_count",
                schema: "blog",
                table: "comments");

            migrationBuilder.DropColumn(
                name: "is_moderator",
                schema: "blog",
                table: "blog_members");

            migrationBuilder.Sql("DROP INDEX IF EXISTS blog.ix_posts_search_vector;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS blog.ix_posts_title_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS blog.ix_posts_slug_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS blog.ix_comments_search_vector;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS blog.ix_comments_body_trgm;");
            migrationBuilder.Sql("ALTER TABLE blog.posts DROP COLUMN IF EXISTS search_vector;");
            migrationBuilder.Sql("ALTER TABLE blog.comments DROP COLUMN IF EXISTS search_vector;");

            migrationBuilder.AddCheckConstraint(
                name: "chk_reactions_type",
                schema: "blog",
                table: "post_reactions",
                sql: "type IN ('like','dislike')");
        }
    }
}
