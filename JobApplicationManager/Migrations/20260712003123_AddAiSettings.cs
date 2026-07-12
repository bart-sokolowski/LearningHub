using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobApplicationManager.Migrations
{
    /// <inheritdoc />
    public partial class AddAiSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AiSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: true),
                    ArticleSummaryLength = table.Column<int>(type: "INTEGER", nullable: false),
                    ConceptBodyLength = table.Column<int>(type: "INTEGER", nullable: false),
                    ResponseStyle = table.Column<int>(type: "INTEGER", nullable: false),
                    AudienceLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    IncludeCodeExamples = table.Column<bool>(type: "INTEGER", nullable: false),
                    DefaultCodeLanguage = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    IncludeRealWorldContext = table.Column<bool>(type: "INTEGER", nullable: false),
                    Temperature = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiSettings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiSettings_UserId",
                table: "AiSettings",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiSettings");
        }
    }
}
