using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RiskService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialRiskSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "risk");

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(100)", nullable: false),
                    routing_key = table.Column<string>(type: "varchar(100)", nullable: false),
                    broker = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "api"),
                    source_service = table.Column<string>(type: "varchar(50)", nullable: false, defaultValue: "risk-service"),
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
                    table.CheckConstraint("chk_outbox_source_service", "source_service = 'risk-service'");
                });

            migrationBuilder.CreateTable(
                name: "risk_decisions",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    service = table.Column<string>(type: "varchar(50)", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "varchar(100)", nullable: false),
                    resource_id = table.Column<string>(type: "varchar(200)", nullable: true),
                    decision = table.Column<string>(type: "varchar(20)", nullable: false),
                    risk_score = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    reason_codes_json = table.Column<string>(type: "jsonb", nullable: true),
                    policy_version = table.Column<string>(type: "varchar(20)", nullable: true),
                    retry_after_seconds = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_risk_decisions", x => x.id);
                    table.CheckConstraint("chk_risk_decisions_decision", "decision IN ('allow','throttle','challenge','quarantine','deny')");
                });

            migrationBuilder.CreateTable(
                name: "risk_events",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    service = table.Column<string>(type: "varchar(50)", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "varchar(100)", nullable: false),
                    resource_id = table.Column<string>(type: "varchar(200)", nullable: true),
                    ip_address = table.Column<string>(type: "varchar(45)", nullable: true),
                    request_id = table.Column<string>(type: "varchar(100)", nullable: true),
                    signals_json = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_risk_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "risk_rules",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "varchar(100)", nullable: false),
                    scope = table.Column<string>(type: "varchar(50)", nullable: false),
                    action = table.Column<string>(type: "varchar(100)", nullable: false),
                    threshold = table.Column<int>(type: "integer", nullable: false),
                    window_seconds = table.Column<int>(type: "integer", nullable: false),
                    decision = table.Column<string>(type: "varchar(20)", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_risk_rules", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "suspensions",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    service = table.Column<string>(type: "varchar(50)", nullable: true),
                    reason = table.Column<string>(type: "text", nullable: false),
                    starts_at = table.Column<DateTime>(type: "timestamptz", nullable: false),
                    ends_at = table.Column<DateTime>(type: "timestamptz", nullable: true),
                    lifted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_suspensions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_message_consumers",
                schema: "risk",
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
                        principalSchema: "risk",
                        principalTable: "outbox_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "idx_outbox_consumers_consumer_id",
                schema: "risk",
                table: "outbox_message_consumers",
                column: "consumer_id");

            migrationBuilder.CreateIndex(
                name: "idx_outbox_consumers_message_id",
                schema: "risk",
                table: "outbox_message_consumers",
                column: "outbox_message_id");

            migrationBuilder.CreateIndex(
                name: "ux_outbox_consumers_message_consumer",
                schema: "risk",
                table: "outbox_message_consumers",
                columns: new[] { "outbox_message_id", "consumer_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_causation",
                schema: "risk",
                table: "outbox_messages",
                column: "causation_id",
                filter: "causation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_correlation",
                schema: "risk",
                table: "outbox_messages",
                column: "correlation_id",
                filter: "correlation_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_event_type",
                schema: "risk",
                table: "outbox_messages",
                columns: new[] { "event_type", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_failed",
                schema: "risk",
                table: "outbox_messages",
                columns: new[] { "retry_count", "created_at" },
                filter: "is_processed = false AND retry_count > max_retries");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_pending",
                schema: "risk",
                table: "outbox_messages",
                column: "created_at",
                filter: "is_processed = false");

            migrationBuilder.CreateIndex(
                name: "idx_blog_outbox_retry",
                schema: "risk",
                table: "outbox_messages",
                columns: new[] { "next_retry_at", "created_at" },
                filter: "is_processed = false AND next_retry_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_outbox_event_id",
                schema: "risk",
                table: "outbox_messages",
                column: "event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_risk_decisions_actor",
                schema: "risk",
                table: "risk_decisions",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_risk_decisions_service_created",
                schema: "risk",
                table: "risk_decisions",
                columns: new[] { "service", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_risk_events_actor",
                schema: "risk",
                table: "risk_events",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_risk_events_service_created",
                schema: "risk",
                table: "risk_events",
                columns: new[] { "service", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_suspensions_actor",
                schema: "risk",
                table: "suspensions",
                column: "actor_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "outbox_message_consumers",
                schema: "risk");

            migrationBuilder.DropTable(
                name: "risk_decisions",
                schema: "risk");

            migrationBuilder.DropTable(
                name: "risk_events",
                schema: "risk");

            migrationBuilder.DropTable(
                name: "risk_rules",
                schema: "risk");

            migrationBuilder.DropTable(
                name: "suspensions",
                schema: "risk");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "risk");
        }
    }
}
