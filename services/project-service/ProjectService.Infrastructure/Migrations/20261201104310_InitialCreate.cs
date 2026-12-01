using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "project");

            migrationBuilder.EnsureSchema(
                name: "record");

            migrationBuilder.CreateTable(
                name: "demo_sessions",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visitor_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    target_url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    demo_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    query_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    user_agent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_active_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    closed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_demo_sessions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "record",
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

            migrationBuilder.CreateTable(
                name: "media_assets",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    file_size = table.Column<long>(type: "bigint", nullable: false),
                    imagekit_file_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    url = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    thumbnail_url = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    folder = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    alt_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_media_assets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "record",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(100)", nullable: false),
                    routing_key = table.Column<string>(type: "varchar(100)", nullable: false),
                    broker = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "api"),
                    source_service = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "project-service"),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    causation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    payload_size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    is_processed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    processed_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    published_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    retry_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    max_retries = table.Column<int>(type: "integer", nullable: false, defaultValue: 5),
                    next_retry_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    last_error = table.Column<string>(type: "text", nullable: true),
                    error_details = table.Column<string>(type: "jsonb", nullable: true),
                    headers = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    delivery_guarantee = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "at_least_once"),
                    version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                    table.CheckConstraint("chk_outbox_broker", "broker = 'api'");
                    table.CheckConstraint("chk_outbox_delivery_guarantee", "delivery_guarantee IN ('at_least_once','at_most_once','exactly_once')");
                    table.CheckConstraint("chk_outbox_max_retries", "max_retries >= 0");
                    table.CheckConstraint("chk_outbox_payload_size", "payload_size_bytes IS NULL OR payload_size_bytes >= 0");
                    table.CheckConstraint("chk_outbox_processed_consistency", "(is_processed = false AND processed_at IS NULL) OR (is_processed = true AND processed_at IS NOT NULL)");
                    table.CheckConstraint("chk_outbox_retry_ceiling", "retry_count <= max_retries + 5");
                    table.CheckConstraint("chk_outbox_retry_count", "retry_count >= 0");
                    table.CheckConstraint("chk_outbox_source_service", "source_service = 'project-service'");
                });

            migrationBuilder.CreateTable(
                name: "project_audit_log",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    details = table.Column<string>(type: "jsonb", nullable: true),
                    ip_address = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_audit_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "project_categories",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    icon_key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_categories", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "project_versions",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_project_versions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "projects",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    tags = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tab = table.Column<int>(type: "integer", nullable: false),
                    year = table.Column<int>(type: "integer", nullable: false),
                    is_featured = table.Column<bool>(type: "boolean", nullable: false),
                    icon_key = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    hue_from = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    hue_to = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    published_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    content = table.Column<string>(type: "jsonb", nullable: true),
                    seo = table.Column<string>(type: "jsonb", nullable: true),
                    links = table.Column<string>(type: "jsonb", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_projects", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_message_consumers",
                schema: "record",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    outbox_message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    consumer_id = table.Column<string>(type: "varchar(100)", nullable: false),
                    processed_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_message_consumers", x => x.id);
                    table.ForeignKey(
                        name: "FK_outbox_message_consumers_outbox_messages_outbox_message_id",
                        column: x => x.outbox_message_id,
                        principalSchema: "record",
                        principalTable: "outbox_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_demo_sessions_created_at",
                schema: "project",
                table: "demo_sessions",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "IX_demo_sessions_project_id_visitor_id_status",
                schema: "project",
                table: "demo_sessions",
                columns: new[] { "project_id", "visitor_id", "status" });

            migrationBuilder.CreateIndex(
                name: "idx_record_inbox_unprocessed",
                schema: "record",
                table: "inbox_messages",
                columns: new[] { "processed", "received_at" },
                filter: "processed = false");

            migrationBuilder.CreateIndex(
                name: "ux_inbox_event_id",
                schema: "record",
                table: "inbox_messages",
                column: "event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_assets_imagekit_file_id",
                schema: "project",
                table: "media_assets",
                column: "imagekit_file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_assets_owner_id",
                schema: "project",
                table: "media_assets",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "idx_outbox_consumers_consumer_id",
                schema: "record",
                table: "outbox_message_consumers",
                column: "consumer_id");

            migrationBuilder.CreateIndex(
                name: "idx_outbox_consumers_message_id",
                schema: "record",
                table: "outbox_message_consumers",
                column: "outbox_message_id");

            migrationBuilder.CreateIndex(
                name: "ux_outbox_consumers_message_consumer",
                schema: "record",
                table: "outbox_message_consumers",
                columns: new[] { "outbox_message_id", "consumer_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_record_outbox_causation",
                schema: "record",
                table: "outbox_messages",
                column: "causation_id",
                filter: "causation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "idx_record_outbox_correlation",
                schema: "record",
                table: "outbox_messages",
                column: "correlation_id",
                filter: "correlation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "idx_record_outbox_event_type",
                schema: "record",
                table: "outbox_messages",
                columns: new[] { "event_type", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "idx_record_outbox_failed",
                schema: "record",
                table: "outbox_messages",
                columns: new[] { "retry_count", "created_at" },
                filter: "is_processed = false AND retry_count > max_retries");

            migrationBuilder.CreateIndex(
                name: "idx_record_outbox_pending",
                schema: "record",
                table: "outbox_messages",
                column: "created_at",
                filter: "is_processed = false");

            migrationBuilder.CreateIndex(
                name: "idx_record_outbox_retry",
                schema: "record",
                table: "outbox_messages",
                columns: new[] { "next_retry_at", "created_at" },
                filter: "is_processed = false AND next_retry_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_outbox_event_id",
                schema: "record",
                table: "outbox_messages",
                column: "event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_audit_log_actor_id",
                schema: "project",
                table: "project_audit_log",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_project_audit_log_entity_type_entity_id_created_at",
                schema: "project",
                table: "project_audit_log",
                columns: new[] { "entity_type", "entity_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_project_categories_is_active_sort_order",
                schema: "project",
                table: "project_categories",
                columns: new[] { "is_active", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "IX_project_categories_name",
                schema: "project",
                table: "project_categories",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_project_versions_project_id_version_number",
                schema: "project",
                table: "project_versions",
                columns: new[] { "project_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_projects_category_id",
                schema: "project",
                table: "projects",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "IX_projects_published_at",
                schema: "project",
                table: "projects",
                column: "published_at");

            migrationBuilder.CreateIndex(
                name: "IX_projects_slug",
                schema: "project",
                table: "projects",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_projects_status_tab_sort_order",
                schema: "project",
                table: "projects",
                columns: new[] { "status", "tab", "sort_order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "demo_sessions",
                schema: "project");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "record");

            migrationBuilder.DropTable(
                name: "media_assets",
                schema: "project");

            migrationBuilder.DropTable(
                name: "outbox_message_consumers",
                schema: "record");

            migrationBuilder.DropTable(
                name: "project_audit_log",
                schema: "project");

            migrationBuilder.DropTable(
                name: "project_categories",
                schema: "project");

            migrationBuilder.DropTable(
                name: "project_versions",
                schema: "project");

            migrationBuilder.DropTable(
                name: "projects",
                schema: "project");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "record");
        }
    }
}
