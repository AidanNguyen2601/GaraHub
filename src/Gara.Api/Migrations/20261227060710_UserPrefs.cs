using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gara.Api.Migrations
{
    /// <inheritdoc />
    public partial class UserPrefs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Prefs",
                table: "Users",
                type: "jsonb",
                maxLength: 300,
                nullable: false,
                defaultValue: "{}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Prefs",
                table: "Users");
        }
    }
}
