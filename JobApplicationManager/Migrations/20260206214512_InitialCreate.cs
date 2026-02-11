using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobApplicationManager.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CategoryName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    CreatedDateTime = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            //migrationBuilder.CreateTable(
            //    name: "JobApplications",
            //    columns: table => new
            //    {
            //        Id = table.Column<int>(type: "INTEGER", nullable: false)
            //            .Annotation("Sqlite:Autoincrement", true),
            //        CompanyName = table.Column<string>(type: "TEXT", nullable: false),
            //        CompanyWebsite = table.Column<string>(type: "TEXT", nullable: true),
            //        HiringManager = table.Column<string>(type: "TEXT", nullable: true),
            //        AppliedVia = table.Column<string>(type: "TEXT", nullable: true),
            //        SalaryBracket = table.Column<string>(type: "TEXT", nullable: true),
            //        AppliedDate = table.Column<DateTime>(type: "TEXT", nullable: false),
            //        CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
            //        Status = table.Column<int>(type: "INTEGER", nullable: false),
            //        WorkMode = table.Column<int>(type: "INTEGER", nullable: true),
            //        Notes = table.Column<string>(type: "TEXT", nullable: true)
            //    },
            //    constraints: table =>
            //    {
            //        table.PrimaryKey("PK_JobApplications", x => x.Id);
            //    });

            migrationBuilder.CreateTable(
                name: "Notes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedDateTime = table.Column<DateTime>(type: "TEXT", nullable: false),
                    CategoryId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notes_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            //migrationBuilder.CreateTable(
            //    name: "ApplicationUpdates",
            //    columns: table => new
            //    {
            //        Id = table.Column<int>(type: "INTEGER", nullable: false)
            //            .Annotation("Sqlite:Autoincrement", true),
            //        JobApplicationId = table.Column<int>(type: "INTEGER", nullable: false),
            //        Note = table.Column<string>(type: "TEXT", nullable: false),
            //        CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
            //        SortOrder = table.Column<int>(type: "INTEGER", nullable: false)
            //    },
            //    constraints: table =>
            //    {
            //        table.PrimaryKey("PK_ApplicationUpdates", x => x.Id);
            //        table.ForeignKey(
            //            name: "FK_ApplicationUpdates_JobApplications_JobApplicationId",
            //            column: x => x.JobApplicationId,
            //            principalTable: "JobApplications",
            //            principalColumn: "Id",
            //            onDelete: ReferentialAction.Cascade);
            //    });

            migrationBuilder.CreateTable(
                name: "LinkedNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceNoteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TargetNoteId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedDateTime = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LinkedNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LinkedNotes_Notes_SourceNoteId",
                        column: x => x.SourceNoteId,
                        principalTable: "Notes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LinkedNotes_Notes_TargetNoteId",
                        column: x => x.TargetNoteId,
                        principalTable: "Notes",
                        principalColumn: "Id");
                });

            //migrationBuilder.CreateIndex(
            //    name: "IX_ApplicationUpdates_JobApplicationId",
            //    table: "ApplicationUpdates",
            //    column: "JobApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_LinkedNotes_SourceNoteId",
                table: "LinkedNotes",
                column: "SourceNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_LinkedNotes_TargetNoteId",
                table: "LinkedNotes",
                column: "TargetNoteId");

            migrationBuilder.CreateIndex(
                name: "IX_Notes_CategoryId",
                table: "Notes",
                column: "CategoryId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationUpdates");

            migrationBuilder.DropTable(
                name: "LinkedNotes");

            migrationBuilder.DropTable(
                name: "JobApplications");

            migrationBuilder.DropTable(
                name: "Notes");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
