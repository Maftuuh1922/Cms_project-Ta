using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestCaseMS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCommentAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "TaskComments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "TaskComments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkTitle",
                table: "TaskComments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkUrl",
                table: "TaskComments",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "TaskComments");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "TaskComments");

            migrationBuilder.DropColumn(
                name: "LinkTitle",
                table: "TaskComments");

            migrationBuilder.DropColumn(
                name: "LinkUrl",
                table: "TaskComments");
        }
    }
}
