using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace SearchService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPostgreSQLFullTextSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.CreateTable(
                name: "RecentSearches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    NormalizedQuery = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    LastSearchedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecentSearches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SearchContentTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ServiceName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TypeLabel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IconKey = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    UrlPattern = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchContentTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SearchDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityType = table.Column<string>(type: "text", nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    ContentText = table.Column<string>(type: "text", nullable: true),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TypeLabel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    UrlPath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Keywords = table.Column<string[]>(type: "text[]", nullable: true),
                    Tags = table.Column<string[]>(type: "text[]", nullable: true),
                    IconKey = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Visibility = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PopularityScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    SearchVector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true),
                    SourceUpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IndexedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SearchEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    NormalizedQuery = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CategoryFilter = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ResultCount = table.Column<int>(type: "integer", nullable: true),
                    SearchDurationMs = table.Column<int>(type: "integer", nullable: true),
                    FuzzyFallbackUsed = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SearchIndexOutbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Operation = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PayloadVersion = table.Column<int>(type: "integer", nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RetryCount = table.Column<int>(type: "integer", nullable: false),
                    MaxRetries = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchIndexOutbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SearchSynonyms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Term = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Synonyms = table.Column<string[]>(type: "text[]", nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchSynonyms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecentlyViewed",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SessionId = table.Column<string>(type: "text", nullable: true),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ViewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecentlyViewed", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecentlyViewed_SearchDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "SearchDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SearchClickEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SearchEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResultPosition = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SearchClickEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SearchClickEvents_SearchDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "SearchDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SearchClickEvents_SearchEvents_SearchEventId",
                        column: x => x.SearchEventId,
                        principalTable: "SearchEvents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecentlyViewed_DocumentId",
                table: "RecentlyViewed",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_RecentlyViewed_SessionId_ViewedAt",
                table: "RecentlyViewed",
                columns: new[] { "SessionId", "ViewedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RecentlyViewed_UserId_ViewedAt",
                table: "RecentlyViewed",
                columns: new[] { "UserId", "ViewedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RecentSearches_UserId_LastSearchedAt",
                table: "RecentSearches",
                columns: new[] { "UserId", "LastSearchedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_RecentSearches_UserId_NormalizedQuery",
                table: "RecentSearches",
                columns: new[] { "UserId", "NormalizedQuery" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SearchClickEvents_DocumentId",
                table: "SearchClickEvents",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchClickEvents_SearchEventId",
                table: "SearchClickEvents",
                column: "SearchEventId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchContentTypes_Category",
                table: "SearchContentTypes",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_SearchContentTypes_IsActive",
                table: "SearchContentTypes",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_SearchContentTypes_ServiceName",
                table: "SearchContentTypes",
                column: "ServiceName");

            migrationBuilder.CreateIndex(
                name: "IX_SearchContentTypes_ServiceName_EntityType",
                table: "SearchContentTypes",
                columns: new[] { "ServiceName", "EntityType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_Category",
                table: "SearchDocuments",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_Description",
                table: "SearchDocuments",
                column: "Description")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_EntityType_EntityId",
                table: "SearchDocuments",
                columns: new[] { "EntityType", "EntityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_PublishedAt",
                table: "SearchDocuments",
                column: "PublishedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_SearchVector",
                table: "SearchDocuments",
                column: "SearchVector")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_Title",
                table: "SearchDocuments",
                column: "Title")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchDocuments_Visibility",
                table: "SearchDocuments",
                column: "Visibility");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEvents_CreatedAt",
                table: "SearchEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEvents_NormalizedQuery",
                table: "SearchEvents",
                column: "NormalizedQuery");

            migrationBuilder.CreateIndex(
                name: "IX_SearchEvents_UserId",
                table: "SearchEvents",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_SearchIndexOutbox_EntityType_EntityId",
                table: "SearchIndexOutbox",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_SearchIndexOutbox_Status",
                table: "SearchIndexOutbox",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SearchSynonyms_IsActive",
                table: "SearchSynonyms",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_SearchSynonyms_Term",
                table: "SearchSynonyms",
                column: "Term");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecentlyViewed");

            migrationBuilder.DropTable(
                name: "RecentSearches");

            migrationBuilder.DropTable(
                name: "SearchClickEvents");

            migrationBuilder.DropTable(
                name: "SearchContentTypes");

            migrationBuilder.DropTable(
                name: "SearchIndexOutbox");

            migrationBuilder.DropTable(
                name: "SearchSynonyms");

            migrationBuilder.DropTable(
                name: "SearchDocuments");

            migrationBuilder.DropTable(
                name: "SearchEvents");
        }
    }
}
