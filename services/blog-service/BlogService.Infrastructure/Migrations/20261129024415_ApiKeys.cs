using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ApiKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "api_key_audit_logs",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    user_agent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    metadata = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_key_audit_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "api_key_usage_daily",
                schema: "blog",
                columns: table => new
                {
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    request_count = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_key_usage_daily", x => new { x.api_key_id, x.date });
                });

            migrationBuilder.CreateTable(
                name: "api_keys",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    environment = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    public_key_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    key_prefix = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    key_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    rate_limit_tier = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_used_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    suspended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    suspension_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    revoked_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revocation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    rotated_from_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_keys", x => x.id);
                    table.CheckConstraint("ck_api_keys_env", "environment IN ('live','test')");
                    table.CheckConstraint("ck_api_keys_status", "status IN ('active','suspended','revoked')");
                    table.CheckConstraint("ck_api_keys_tier", "rate_limit_tier IN ('free','standard','trusted')");
                });

            migrationBuilder.CreateTable(
                name: "idempotency_records",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    route = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    response_status = table.Column<int>(type: "integer", nullable: false),
                    response_body = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_records", x => x.id);
                });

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

            migrationBuilder.CreateTable(
                name: "api_key_ip_rules",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cidr = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_key_ip_rules", x => x.id);
                    table.ForeignKey(
                        name: "FK_api_key_ip_rules_api_keys_api_key_id",
                        column: x => x.api_key_id,
                        principalSchema: "blog",
                        principalTable: "api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "api_key_scopes",
                schema: "blog",
                columns: table => new
                {
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scope = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_api_key_scopes", x => new { x.api_key_id, x.scope });
                    table.ForeignKey(
                        name: "FK_api_key_scopes_api_keys_api_key_id",
                        column: x => x.api_key_id,
                        principalSchema: "blog",
                        principalTable: "api_keys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_api_key_audit_logs_action",
                schema: "blog",
                table: "api_key_audit_logs",
                column: "action");

            migrationBuilder.CreateIndex(
                name: "IX_api_key_audit_logs_api_key_id_created_at",
                schema: "blog",
                table: "api_key_audit_logs",
                columns: new[] { "api_key_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_api_key_ip_rules_api_key_id",
                schema: "blog",
                table: "api_key_ip_rules",
                column: "api_key_id");

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_public_key_id",
                schema: "blog",
                table: "api_keys",
                column: "public_key_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_status",
                schema: "blog",
                table: "api_keys",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_user_id",
                schema: "blog",
                table: "api_keys",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_idempotency_records_expires_at",
                schema: "blog",
                table: "idempotency_records",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_idempotency_records_user_id_idempotency_key_route",
                schema: "blog",
                table: "idempotency_records",
                columns: new[] { "user_id", "idempotency_key", "route" },
                unique: true,
                filter: "expires_at > now()");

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
                name: "api_key_audit_logs",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "api_key_ip_rules",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "api_key_scopes",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "api_key_usage_daily",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "idempotency_records",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "newsletter_subscriptions",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "reports",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "user_settings",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "api_keys",
                schema: "blog");
        }
    }
}
