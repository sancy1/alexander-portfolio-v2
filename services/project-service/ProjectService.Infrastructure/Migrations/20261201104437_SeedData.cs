using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ProjectService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SeedData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                schema: "project",
                table: "project_categories",
                columns: new[] { "id", "created_at", "icon_key", "is_active", "name", "sort_order", "updated_at" },
                values: new object[,]
                {
                    { new Guid("7a5ace3c-adc0-4b1a-ab74-df6272358ad5"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "layers", true, "Full Stack", 4, null },
                    { new Guid("84e6741f-2f85-4fd7-80e5-38c483961ee9"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "server", true, "Backend", 3, null },
                    { new Guid("da4f41a4-3910-48c2-b398-0f8eda718f68"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "globe", true, "Web Application", 2, null },
                    { new Guid("e3e8da93-42fe-422c-a59b-ba098cd93d14"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "cpu", true, "AI / ML", 1, null }
                });

            migrationBuilder.InsertData(
                schema: "project",
                table: "projects",
                columns: new[] { "id", "category_id", "content", "created_at", "created_by", "description", "hue_from", "hue_to", "icon_key", "is_featured", "links", "name", "published_at", "seo", "slug", "sort_order", "status", "tab", "tags", "updated_at", "updated_by", "version", "year" },
                values: new object[,]
                {
                    { new Guid("1c8b7bc4-0cfc-4b32-8b48-15d4faec2e07"), new Guid("84e6741f-2f85-4fd7-80e5-38c483961ee9"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "Developer CLI utilities and scaffolding tools.", "#a855f7", "#6366f1", "terminal", false, null, "DevTools CLI", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "devtools-cli", 9, 1, 2, "Node.js,Commander.js", null, null, 1, 2022 },
                    { new Guid("372b2567-11cd-41e9-81a4-051403a4c93f"), new Guid("e3e8da93-42fe-422c-a59b-ba098cd93d14"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "Explain-any-codebase agent with streaming answers.", "#f59e0b", "#ef4444", "terminal", false, null, "Code Explain Agent", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "code-explain-agent", 4, 1, 2, "Python,OpenAI,Streamlit", null, null, 1, 2024 },
                    { new Guid("41ea3de2-d8b2-4e4b-9dc9-7c32a582ec27"), new Guid("da4f41a4-3910-48c2-b398-0f8eda718f68"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "E-commerce storefront with Stripe payments.", "#f97316", "#eab308", "globe", false, null, "ShopEase", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "shopease", 7, 1, 1, "Next.js,Stripe,PostgreSQL", null, null, 1, 2023 },
                    { new Guid("50b28c55-c8a1-4111-b4a4-9b88a4aebad6"), new Guid("e3e8da93-42fe-422c-a59b-ba098cd93d14"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "RAG-powered weather assistant with source citations.", "#6366f1", "#d946ef", "bot", true, null, "AI Weather RAG Agent", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "ai-weather-rag", 1, 1, 0, "Next.js,LangChain,PostgreSQL", null, null, 1, 2024 },
                    { new Guid("584c4935-6503-417f-a535-198ff11de931"), new Guid("da4f41a4-3910-48c2-b398-0f8eda718f68"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "First-generation personal portfolio site.", "#06b6d4", "#3b82f6", "globe", false, null, "Portfolio v1", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "portfolio-v1", 10, 1, 1, "Next.js,Tailwind CSS", null, null, 1, 2022 },
                    { new Guid("7d75c631-d04e-423f-ac2b-e74db4bbe1e1"), new Guid("84e6741f-2f85-4fd7-80e5-38c483961ee9"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "CLI toolkit for deployment and infrastructure tasks.", "#64748b", "#334155", "server", false, null, "DevOps Toolkit", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "devops-toolkit", 6, 1, 1, "Docker,Bash,Python", null, null, 1, 2023 },
                    { new Guid("8d4ed8d3-6e68-4664-9336-67dbcce0e261"), new Guid("e3e8da93-42fe-422c-a59b-ba098cd93d14"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "LLM-assisted blog drafting and editing.", "#8b5cf6", "#ec4899", "bot", false, null, "AI Blog Assistant", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "ai-blog-assistant", 3, 1, 1, "LangChain,OpenAI,PostgreSQL", null, null, 1, 2024 },
                    { new Guid("8d787a6b-b5dc-405f-a012-3b06ea647305"), new Guid("7a5ace3c-adc0-4b1a-ab74-df6272358ad5"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "Full-stack task management with real-time sync.", "#10b981", "#0ea5e9", "layers", false, null, "TaskFlow Pro", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "taskflow-pro", 5, 1, 1, "Next.js,Prisma,Tailwind", null, null, 1, 2024 },
                    { new Guid("b19d270a-3928-4116-b5a9-6f270dce04af"), new Guid("7a5ace3c-adc0-4b1a-ab74-df6272358ad5"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "Event-driven microservices portfolio platform.", "#0ea5e9", "#6366f1", "layers", true, null, "Microservice Portfolio", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "microservice-portfolio", 2, 1, 0, "React,Node.js,PostgreSQL", null, null, 1, 2024 },
                    { new Guid("c6bae2d6-9c3b-46c8-9aee-9ddfeef4ab02"), new Guid("e3e8da93-42fe-422c-a59b-ba098cd93d14"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "Neural network experimentation sandbox.", "#ec4899", "#8b5cf6", "cpu", false, null, "Neural Playground", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "neural-playground", 11, 1, 2, "Python,TensorFlow", null, null, 1, 2024 },
                    { new Guid("dd3d51b8-e5d6-45e5-bd81-877a5e0f8d0c"), new Guid("da4f41a4-3910-48c2-b398-0f8eda718f68"), null, new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), new Guid("00000000-0000-0000-0000-000000000001"), "Fitness tracking mobile app.", "#22c55e", "#84cc16", "activity", false, null, "FitTrack", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), null, "fittrack", 8, 1, 1, "React Native,Firebase,Redux", null, null, 1, 2023 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "project",
                table: "project_categories",
                keyColumn: "id",
                keyValue: new Guid("7a5ace3c-adc0-4b1a-ab74-df6272358ad5"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "project_categories",
                keyColumn: "id",
                keyValue: new Guid("84e6741f-2f85-4fd7-80e5-38c483961ee9"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "project_categories",
                keyColumn: "id",
                keyValue: new Guid("da4f41a4-3910-48c2-b398-0f8eda718f68"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "project_categories",
                keyColumn: "id",
                keyValue: new Guid("e3e8da93-42fe-422c-a59b-ba098cd93d14"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("1c8b7bc4-0cfc-4b32-8b48-15d4faec2e07"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("372b2567-11cd-41e9-81a4-051403a4c93f"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("41ea3de2-d8b2-4e4b-9dc9-7c32a582ec27"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("50b28c55-c8a1-4111-b4a4-9b88a4aebad6"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("584c4935-6503-417f-a535-198ff11de931"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("7d75c631-d04e-423f-ac2b-e74db4bbe1e1"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("8d4ed8d3-6e68-4664-9336-67dbcce0e261"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("8d787a6b-b5dc-405f-a012-3b06ea647305"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("b19d270a-3928-4116-b5a9-6f270dce04af"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("c6bae2d6-9c3b-46c8-9aee-9ddfeef4ab02"));

            migrationBuilder.DeleteData(
                schema: "project",
                table: "projects",
                keyColumn: "id",
                keyValue: new Guid("dd3d51b8-e5d6-45e5-bd81-877a5e0f8d0c"));
        }
    }
}
