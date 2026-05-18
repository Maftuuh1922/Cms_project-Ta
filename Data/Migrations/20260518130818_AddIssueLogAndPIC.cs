using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestCaseMS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIssueLogAndPIC : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PICId",
                table: "TestingTasks",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReadyAt",
                table: "TestingTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReadyStatus",
                table: "TestingTasks",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "IssueLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TestingTaskId = table.Column<int>(type: "int", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    StepsToReproduce = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ExpectedResult = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ActualResult = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IssueType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Priority = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ReportedById = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    AssignedToId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Resolution = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssueLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IssueLogs_AspNetUsers_AssignedToId",
                        column: x => x.AssignedToId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_IssueLogs_AspNetUsers_ReportedById",
                        column: x => x.ReportedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IssueLogs_TestingTasks_TestingTaskId",
                        column: x => x.TestingTaskId,
                        principalTable: "TestingTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IssueLogScreens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IssueLogId = table.Column<int>(type: "int", nullable: false),
                    FilePath = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OriginalFileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UploadedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UploadedById = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssueLogScreens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IssueLogScreens_AspNetUsers_UploadedById",
                        column: x => x.UploadedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_IssueLogScreens_IssueLogs_IssueLogId",
                        column: x => x.IssueLogId,
                        principalTable: "IssueLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestingTasks_PICId",
                table: "TestingTasks",
                column: "PICId");

            migrationBuilder.CreateIndex(
                name: "IX_IssueLogs_AssignedToId",
                table: "IssueLogs",
                column: "AssignedToId");

            migrationBuilder.CreateIndex(
                name: "IX_IssueLogs_ReportedById",
                table: "IssueLogs",
                column: "ReportedById");

            migrationBuilder.CreateIndex(
                name: "IX_IssueLogs_TestingTaskId",
                table: "IssueLogs",
                column: "TestingTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_IssueLogScreens_IssueLogId",
                table: "IssueLogScreens",
                column: "IssueLogId");

            migrationBuilder.CreateIndex(
                name: "IX_IssueLogScreens_UploadedById",
                table: "IssueLogScreens",
                column: "UploadedById");

            migrationBuilder.AddForeignKey(
                name: "FK_TestingTasks_AspNetUsers_PICId",
                table: "TestingTasks",
                column: "PICId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TestingTasks_AspNetUsers_PICId",
                table: "TestingTasks");

            migrationBuilder.DropTable(
                name: "IssueLogScreens");

            migrationBuilder.DropTable(
                name: "IssueLogs");

            migrationBuilder.DropIndex(
                name: "IX_TestingTasks_PICId",
                table: "TestingTasks");

            migrationBuilder.DropColumn(
                name: "PICId",
                table: "TestingTasks");

            migrationBuilder.DropColumn(
                name: "ReadyAt",
                table: "TestingTasks");

            migrationBuilder.DropColumn(
                name: "ReadyStatus",
                table: "TestingTasks");
        }
    }
}
