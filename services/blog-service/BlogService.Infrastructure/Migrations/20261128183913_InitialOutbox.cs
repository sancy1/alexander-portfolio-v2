using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "blog");

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "blog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(100)", nullable: false),
                    routing_key = table.Column<string>(type: "varchar(100)", nullable: false),
                    broker = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "api"),
                    source_service = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "blog-service"),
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
                    table.CheckConstraint("chk_outbox_source_service", "source_service = 'blog-service'");
                });

            migrationBuilder.CreateTable(
                name: "outbox_message_consumers",
                schema: "blog",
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
                        principalSchema: "blog",
                        principalTable: "outbox_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "idx_outbox_consumers_consumer_id",
                schema: "blog",
                table: "outbox_message_consumers",
                column: "consumer_id");

            migrationBuilder.CreateIndex(
                name: "idx_outbox_consumers_message_id",
                schema: "blog",
                table: "outbox_message_consumers",
                column: "outbox_message_id");

            migrationBuilder.CreateIndex(
                name: "ux_outbox_consumers_message_consumer",
                schema: "blog",
                table: "outbox_message_consumers",
                columns: new[] { "outbox_message_id", "consumer_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_causation",
                schema: "blog",
                table: "outbox_messages",
                column: "causation_id",
                filter: "causation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_correlation",
                schema: "blog",
                table: "outbox_messages",
                column: "correlation_id",
                filter: "correlation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_event_type",
                schema: "blog",
                table: "outbox_messages",
                columns: new[] { "event_type", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_failed",
                schema: "blog",
                table: "outbox_messages",
                columns: new[] { "retry_count", "created_at" },
                filter: "is_processed = false AND retry_count > max_retries");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_pending",
                schema: "blog",
                table: "outbox_messages",
                column: "created_at",
                filter: "is_processed = false");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_retry",
                schema: "blog",
                table: "outbox_messages",
                columns: new[] { "next_retry_at", "created_at" },
                filter: "is_processed = false AND next_retry_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_outbox_event_id",
                schema: "blog",
                table: "outbox_messages",
                column: "event_id",
                unique: true);

            // ---- Raw SQL parity additions (not expressible in the EF model) ----
            // 1. idx_blog_outbox_created: created_at DESC, unfiltered. EF merges indexes
            //    on the same property set, so this cannot coexist with idx_blog_outbox_pending
            //    in the fluent model. Mirrors landing_page.idx_lp_outbox_created.
            // 2. updated_at trigger: mirrors landing_page.trg_outbox_updated_at.
            migrationBuilder.Sql(@"
CREATE INDEX IF NOT EXISTS idx_blog_outbox_created
    ON blog.outbox_messages (created_at DESC);

CREATE OR REPLACE FUNCTION blog.set_updated_at()
RETURNS TRIGGER AS $func$
BEGIN
    NEW.updated_at = now();
    RETURN NEW;
END;
$func$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_blog_outbox_updated_at ON blog.outbox_messages;
CREATE TRIGGER trg_blog_outbox_updated_at
    BEFORE UPDATE ON blog.outbox_messages
    FOR EACH ROW EXECUTE FUNCTION blog.set_updated_at();
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_blog_outbox_updated_at ON blog.outbox_messages;
DROP FUNCTION IF EXISTS blog.set_updated_at();
DROP INDEX IF EXISTS blog.idx_blog_outbox_created;
");

            migrationBuilder.DropTable(
                name: "outbox_message_consumers",
                schema: "blog");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "blog");
        }
    }
}
