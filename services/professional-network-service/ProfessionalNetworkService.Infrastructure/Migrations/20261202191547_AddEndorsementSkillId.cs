using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProfessionalNetworkService.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEndorsementSkillId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SkillId",
                table: "Endorsements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Endorsements_SkillId",
                table: "Endorsements",
                column: "SkillId");

            migrationBuilder.AddForeignKey(
                name: "FK_Endorsements_Skills_SkillId",
                table: "Endorsements",
                column: "SkillId",
                principalTable: "Skills",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Endorsements_Skills_SkillId",
                table: "Endorsements");

            migrationBuilder.DropIndex(
                name: "IX_Endorsements_SkillId",
                table: "Endorsements");

            migrationBuilder.DropColumn(
                name: "SkillId",
                table: "Endorsements");
        }
    }
}
