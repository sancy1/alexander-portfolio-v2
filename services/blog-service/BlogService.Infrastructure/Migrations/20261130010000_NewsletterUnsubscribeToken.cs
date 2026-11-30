using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlogService.Infrastructure.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(BlogService.Infrastructure.Persistence.AppDbContext))]
    [Migration("20261130010000_NewsletterUnsubscribeToken")]
    public partial class NewsletterUnsubscribeToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "unsubscribe_token",
                schema: "blog",
                table: "newsletter_subscriptions",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_newsletter_unsub_token",
                schema: "blog",
                table: "newsletter_subscriptions",
                column: "unsubscribe_token");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_newsletter_unsub_token",
                schema: "blog",
                table: "newsletter_subscriptions");

            migrationBuilder.DropColumn(
                name: "unsubscribe_token",
                schema: "blog",
                table: "newsletter_subscriptions");
        }
    }
}
