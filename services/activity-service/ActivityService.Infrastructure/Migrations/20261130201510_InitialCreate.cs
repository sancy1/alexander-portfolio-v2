using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ActivityService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "activity");

            migrationBuilder.CreateTable(
                name: "activity_events",
                schema: "activity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "varchar(20)", nullable: false),
                    subtype = table.Column<string>(type: "varchar(60)", nullable: false),
                    title = table.Column<string>(type: "varchar(300)", nullable: false),
                    meta = table.Column<string>(type: "varchar(500)", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_type = table.Column<string>(type: "varchar(30)", nullable: true),
                    target_id = table.Column<string>(type: "varchar(100)", nullable: true),
                    target_label = table.Column<string>(type: "varchar(300)", nullable: true),
                    source_service = table.Column<string>(type: "varchar(50)", nullable: false),
                    source_event_id = table.Column<string>(type: "varchar(100)", nullable: false),
                    source_event_type = table.Column<string>(type: "varchar(150)", nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activity_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "activity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "varchar(150)", nullable: false),
                    routing_key = table.Column<string>(type: "varchar(150)", nullable: true),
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
                name: "ix_activity_user_cat",
                schema: "activity",
                table: "activity_events",
                columns: new[] { "user_id", "category", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_activity_user_time",
                schema: "activity",
                table: "activity_events",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_activity_source_event",
                schema: "activity",
                table: "activity_events",
                columns: new[] { "source_service", "source_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_activity_inbox_unprocessed",
                schema: "activity",
                table: "inbox_messages",
                columns: new[] { "processed", "received_at" },
                filter: "processed = false");

            migrationBuilder.CreateIndex(
                name: "ux_inbox_source_event",
                schema: "activity",
                table: "inbox_messages",
                columns: new[] { "source_service", "event_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activity_events",
                schema: "activity");

            migrationBuilder.DropTable(
                name: "inbox_messages",
                schema: "activity");
        }
    }
}
