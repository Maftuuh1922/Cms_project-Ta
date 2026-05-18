using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestCaseMS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddQEProject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GoogleDocsUrl",
                table: "TestingTasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QEProjectId",
                table: "TestingTasks",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QEProjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Client = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Deadline = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DriveFolderUrl = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedById = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QEProjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QEProjects_AspNetUsers_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestingTasks_QEProjectId",
                table: "TestingTasks",
                column: "QEProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_QEProjects_CreatedById",
                table: "QEProjects",
                column: "CreatedById");

            migrationBuilder.AddForeignKey(
                name: "FK_TestingTasks_QEProjects_QEProjectId",
                table: "TestingTasks",
                column: "QEProjectId",
                principalTable: "QEProjects",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TestingTasks_QEProjects_QEProjectId",
                table: "TestingTasks");

            migrationBuilder.DropTable(
                name: "QEProjects");

            migrationBuilder.DropIndex(
                name: "IX_TestingTasks_QEProjectId",
                table: "TestingTasks");

            migrationBuilder.DropColumn(
                name: "GoogleDocsUrl",
                table: "TestingTasks");

            migrationBuilder.DropColumn(
                name: "QEProjectId",
                table: "TestingTasks");
        }
    }
}
