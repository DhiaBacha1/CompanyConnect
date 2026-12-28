using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyConnect.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPhotoStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BlobName",
                table: "UserAvatars",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlobName",
                table: "PostImages",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlobName",
                table: "ChatImages",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BlobName",
                table: "UserAvatars");

            migrationBuilder.DropColumn(
                name: "BlobName",
                table: "PostImages");

            migrationBuilder.DropColumn(
                name: "BlobName",
                table: "ChatImages");
        }
    }
}
