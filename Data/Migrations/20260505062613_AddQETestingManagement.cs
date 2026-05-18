using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestCaseMS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddQETestingManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TestingTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Instructions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    GoogleSheetsUrl = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SubModuleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ParentModuleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AssignedToId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    AssignedById = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Deadline = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestingTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestingTasks_AspNetUsers_AssignedById",
                        column: x => x.AssignedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestingTasks_AspNetUsers_AssignedToId",
                        column: x => x.AssignedToId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TestingProgresses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestingTaskId = table.Column<int>(type: "int", nullable: false),
                    SubModuleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TotalTestCase = table.Column<int>(type: "int", nullable: false),
                    OkCount = table.Column<int>(type: "int", nullable: false),
                    NotOkCount = table.Column<int>(type: "int", nullable: false),
                    BelumDitestCount = table.Column<int>(type: "int", nullable: false),
                    ProgressPercent = table.Column<double>(type: "float", nullable: false),
                    LastSyncAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestingProgresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestingProgresses_TestingTasks_TestingTaskId",
                        column: x => x.TestingTaskId,
                        principalTable: "TestingTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestingProgresses_TestingTaskId",
                table: "TestingProgresses",
                column: "TestingTaskId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TestingTasks_AssignedById",
                table: "TestingTasks",
                column: "AssignedById");

            migrationBuilder.CreateIndex(
                name: "IX_TestingTasks_AssignedToId",
                table: "TestingTasks",
                column: "AssignedToId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TestingProgresses");

            migrationBuilder.DropTable(
                name: "TestingTasks");
        }
    }
}
