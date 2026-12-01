using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPreviewTokenAndDemoField : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "demo",
                schema: "project",
                table: "projects",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "preview_tokens",
                schema: "project",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    use_count = table.Column<int>(type: "integer", nullable: false),
                    max_uses = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_preview_tokens", x => x.id);
                });

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("1c8b7bc4-0cfc-4b32-8b48-15d4faec2e07"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("372b2567-11cd-41e9-81a4-051403a4c93f"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("41ea3de2-d8b2-4e4b-9dc9-7c32a582ec27"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("50b28c55-c8a1-4111-b4a4-9b88a4aebad6"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("584c4935-6503-417f-a535-198ff11de931"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("7d75c631-d04e-423f-ac2b-e74db4bbe1e1"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("8d4ed8d3-6e68-4664-9336-67dbcce0e261"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("8d787a6b-b5dc-405f-a012-3b06ea647305"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("b19d270a-3928-4116-b5a9-6f270dce04af"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("c6bae2d6-9c3b-46c8-9aee-9ddfeef4ab02"),
                column: "demo",
                value: null);

            migrationBuilder.UpdateData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("dd3d51b8-e5d6-45e5-bd81-877a5e0f8d0c"),
                column: "demo",
                value: null);

            migrationBuilder.CreateIndex(
                name: "IX_preview_tokens_expires_at",
                schema: "project",
                table: "preview_tokens",
                column: "expires_at");

            migrationBuilder.CreateIndex(
                name: "IX_preview_tokens_project_id",
                schema: "project",
                table: "preview_tokens",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "IX_preview_tokens_token",
                schema: "project",
                table: "preview_tokens",
                column: "token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "preview_tokens",
                schema: "project");

            migrationBuilder.DropColumn(
                name: "demo",
                schema: "project",
                table: "projects");
        }
    }
}
