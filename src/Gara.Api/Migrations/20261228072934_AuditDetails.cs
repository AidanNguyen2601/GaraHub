using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gara.Api.Migrations
{
    /// <inheritdoc />
    public partial class AuditDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Audit_UserId",
                table: "Audit");

            migrationBuilder.AddColumn<string>(
                name: "Changes",
                table: "Audit",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Ip",
                table: "Audit",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Audit",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Ref",
                table: "Audit",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Audit_Ref",
                table: "Audit",
                column: "Ref");

            migrationBuilder.CreateIndex(
                name: "IX_Audit_UserId_At",
                table: "Audit",
                columns: new[] { "UserId", "At" });

            // Mã đối tượng của các dòng nhật ký cũ, lấy từ đầu phần chi tiết (ví dụ LS-TD26-00038).
            migrationBuilder.Sql("""UPDATE "Audit" SET "Ref" = substring("Detail" from '^([A-Z]{2,4}-[A-Z0-9]+-[0-9]+)') WHERE "Ref" = '' AND "Detail" ~ '^[A-Z]{2,4}-[A-Z0-9]+-[0-9]+';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Audit_Ref",
                table: "Audit");

            migrationBuilder.DropIndex(
                name: "IX_Audit_UserId_At",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "Changes",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "Ip",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Audit");

            migrationBuilder.DropColumn(
                name: "Ref",
                table: "Audit");

            migrationBuilder.CreateIndex(
                name: "IX_Audit_UserId",
                table: "Audit",
                column: "UserId");
        }
    }
}
