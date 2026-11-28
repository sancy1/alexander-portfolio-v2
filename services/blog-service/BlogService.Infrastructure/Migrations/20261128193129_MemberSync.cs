using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MemberSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "blog_members",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    username = table.Column<string>(type: "varchar(80)", nullable: false),
                    normalized_username = table.Column<string>(type: "varchar(80)", nullable: false),
                    email = table.Column<string>(type: "varchar(320)", nullable: true),
                    avatar_url = table.Column<string>(type: "text", nullable: true),
                    display_name = table.Column<string>(type: "varchar(120)", nullable: true),
                    bio = table.Column<string>(type: "text", nullable: true),
                    website = table.Column<string>(type: "varchar(500)", nullable: true),
                    role = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "reader"),
                    status = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "active"),
                    is_author = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    synced_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    auth_provider = table.Column<string>(type: "varchar(20)", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blog_members", x => x.id);
                    table.CheckConstraint("chk_blog_members_role", "role IN ('reader','author','admin')");
                    table.CheckConstraint("chk_blog_members_status", "status IN ('active','suspended','deleted')");
                });

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(100)", nullable: false),
                    routing_key = table.Column<string>(type: "varchar(100)", nullable: true),
                    source_service = table.Column<string>(type: "varchar(50)", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    received_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    processed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    processed_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    error = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => x.id);
                    table.CheckConstraint("chk_inbox_processed_consistency", "(processed = false AND processed_at IS NULL) OR (processed = true AND processed_at IS NOT NULL)");
                    table.CheckConstraint("chk_inbox_retry_count", "retry_count >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "idx_blog_members_created",
                schema: "blog",
                table: "blog_members",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "idx_blog_members_status_author",
                schema: "blog",
                table: "blog_members",
                columns: new[] { "status", "is_author" });

            migrationBuilder.CreateIndex(
                name: "ux_blog_members_normalized_username",
                schema: "blog",
                table: "blog_members",
                column: "normalized_username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_blog_members_username",
                schema: "blog",
                table: "blog_members",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_blog_inbox_unprocessed",
                schema: "blog",
                table: "inbox_messages",
                columns: new[] { "processed", "received_at" },
                filter: "processed = false");

            migrationBuilder.CreateIndex(
                name: "ux_inbox_event_id",
                schema: "blog",
                table: "inbox_messages",
                column: "event_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blog_members",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "blog");
        }
    }
}
