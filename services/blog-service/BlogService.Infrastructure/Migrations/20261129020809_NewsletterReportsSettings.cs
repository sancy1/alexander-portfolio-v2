using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NewsletterReportsSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "newsletter_subscriptions",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    email = table.Column<string>(type: "varchar(320)", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    confirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    confirm_token = table.Column<string>(type: "varchar(100)", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    unsubscribed_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_newsletter_subscriptions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reports",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    target_type = table.Column<string>(type: "varchar(20)", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "varchar(500)", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "open"),
                    resolved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    resolved_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reports", x => x.id);
                    table.CheckConstraint("chk_reports_status", "status IN ('open','resolved','dismissed')");
                    table.CheckConstraint("chk_reports_target", "target_type IN ('post','comment')");
                });

            migrationBuilder.CreateTable(
                name: "user_settings",
                schema: "blog",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    default_sort = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "newest"),
                    show_reading_time = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    newsletter_opt_in = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_settings", x => x.user_id);
                    table.CheckConstraint("chk_settings_sort", "default_sort IN ('newest','popular','trending','oldest')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_newsletter_token",
                schema: "blog",
                table: "newsletter_subscriptions",
                column: "confirm_token");

            migrationBuilder.CreateIndex(
                name: "ux_newsletter_email",
                schema: "blog",
                table: "newsletter_subscriptions",
                column: "email",
                unique: true,
                filter: "unsubscribed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_reports_status",
                schema: "blog",
                table: "reports",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_target",
                schema: "blog",
                table: "reports",
                columns: new[] { "target_type", "target_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "newsletter_subscriptions",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "reports",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "user_settings",
                schema: "blog");
        }
    }
}
