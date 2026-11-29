using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RiskService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SecurityIncidentsAndReviewCases : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "review_cases",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    incident_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    service = table.Column<string>(type: "varchar(50)", nullable: true),
                    reason = table.Column<string>(type: "varchar(500)", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", nullable: false),
                    resolution = table.Column<string>(type: "varchar(500)", nullable: true),
                    assigned_to = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_review_cases", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "security_incidents",
                schema: "risk",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    service = table.Column<string>(type: "varchar(50)", nullable: false),
                    action = table.Column<string>(type: "varchar(100)", nullable: true),
                    severity = table.Column<string>(type: "varchar(20)", nullable: false),
                    summary = table.Column<string>(type: "varchar(500)", nullable: false),
                    details_json = table.Column<string>(type: "jsonb", nullable: true),
                    status = table.Column<string>(type: "varchar(20)", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamptz", nullable: false, defaultValueSql: "now()"),
                    resolved_at = table.Column<DateTime>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_security_incidents", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_review_cases_status",
                schema: "risk",
                table: "review_cases",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_security_incidents_status",
                schema: "risk",
                table: "security_incidents",
                columns: new[] { "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "review_cases",
                schema: "risk");

            migrationBuilder.DropTable(
                name: "security_incidents",
                schema: "risk");
        }
    }
}
