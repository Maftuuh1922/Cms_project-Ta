using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestCaseMS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTaskCategoryFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Tasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EstimatedDuration",
                table: "Tasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReferenceLink",
                table: "Tasks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TechnicalInstructions",
                table: "Tasks",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "EstimatedDuration",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "ReferenceLink",
                table: "Tasks");

            migrationBuilder.DropColumn(
                name: "TechnicalInstructions",
                table: "Tasks");
        }
    }
}
