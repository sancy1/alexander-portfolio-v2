using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RecordService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "record");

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
                schema: "record",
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
                    source_service = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "record-service"),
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
                    table.CheckConstraint("chk_outbox_source_service", "source_service = 'record-service'");
                });

            migrationBuilder.CreateTable(
                name: "portfolio_entries",
                schema: "record",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    section = table.Column<string>(type: "varchar(30)", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    title = table.Column<string>(type: "varchar(160)", nullable: false),
                    subtitle = table.Column<string>(type: "varchar(180)", nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    tags = table.Column<string>(type: "varchar(500)", nullable: true),
                    url = table.Column<string>(type: "varchar(1000)", nullable: true),
                    extra = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_portfolio_entries", x => x.id);
                    table.CheckConstraint("chk_portfolio_entries_section", "section IN ('about','projects','interest','resume','experience','technology','awards','certifications','contact','now')");
                });

            migrationBuilder.CreateTable(
                name: "record_members",
                schema: "record",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    username = table.Column<string>(type: "varchar(80)", nullable: false),
                    normalized_username = table.Column<string>(type: "varchar(80)", nullable: false),
                    email = table.Column<string>(type: "varchar(320)", nullable: true),
                    contact_email = table.Column<string>(type: "varchar(320)", nullable: true),
                    avatar_url = table.Column<string>(type: "text", nullable: true),
                    display_name = table.Column<string>(type: "varchar(120)", nullable: true),
                    full_name = table.Column<string>(type: "varchar(200)", nullable: true),
                    job_title = table.Column<string>(type: "varchar(200)", nullable: true),
                    headline = table.Column<string>(type: "varchar(300)", nullable: true),
                    tagline = table.Column<string>(type: "varchar(300)", nullable: true),
                    bio = table.Column<string>(type: "text", nullable: true),
                    phone = table.Column<string>(type: "varchar(50)", nullable: true),
                    location = table.Column<string>(type: "varchar(200)", nullable: true),
                    website = table.Column<string>(type: "varchar(500)", nullable: true),
                    social_links = table.Column<string>(type: "jsonb", nullable: true),
                    is_available = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    role = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "reader"),
                    status = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "active"),
                    synced_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    auth_provider = table.Column<string>(type: "varchar(20)", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_record_members", x => x.id);
                    table.CheckConstraint("chk_record_members_role", "role IN ('reader','author','admin')");
                    table.CheckConstraint("chk_record_members_status", "status IN ('active','suspended','deleted')");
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
                schema: "record",
                table: "media_assets",
                column: "imagekit_file_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_assets_owner_id",
                schema: "record",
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
                name: "idx_portfolio_entries_member_section",
                schema: "record",
                table: "portfolio_entries",
                columns: new[] { "member_id", "section", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "idx_record_members_created",
                schema: "record",
                table: "record_members",
                column: "created_at",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "ux_record_members_normalized_username",
                schema: "record",
                table: "record_members",
                column: "normalized_username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_record_members_username",
                schema: "record",
                table: "record_members",
                column: "username",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "record");

            migrationBuilder.DropTable(
                name: "media_assets",
                schema: "record");

            migrationBuilder.DropTable(
                name: "outbox_message_consumers",
                schema: "record");

            migrationBuilder.DropTable(
                name: "portfolio_entries",
                schema: "record");

            migrationBuilder.DropTable(
                name: "record_members",
                schema: "record");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "record");
        }
    }
}
