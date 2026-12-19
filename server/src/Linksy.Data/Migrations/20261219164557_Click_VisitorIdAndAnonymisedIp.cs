using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linksy.Data.Migrations
{
    /// <inheritdoc />
    public partial class Click_VisitorIdAndAnonymisedIp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clicks_LinkId",
                table: "Clicks");

            migrationBuilder.AddColumn<string>(
                name: "VisitorId",
                table: "Clicks",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clicks_LinkId_ClickedAt",
                table: "Clicks",
                columns: new[] { "LinkId", "ClickedAt" });

            migrationBuilder.Sql(
                "UPDATE Clicks SET VisitorId = LOWER(LEFT(CONVERT(varchar(64), HASHBYTES('SHA2_256', CONCAT(IpAddress, N'|', UserAgent)), 2), 32)) WHERE VisitorId IS NULL");

            migrationBuilder.Sql(
                "UPDATE Clicks SET IpAddress = LEFT(IpAddress, LEN(IpAddress) - CHARINDEX('.', REVERSE(IpAddress))) + '.0' WHERE IpAddress LIKE '%.%.%.%' AND IpAddress NOT LIKE '%:%'");

            migrationBuilder.Sql(
                "UPDATE Clicks SET IpAddress = 'unknown' WHERE IpAddress LIKE '%:%' OR IpAddress NOT LIKE '%.%.%.%'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Clicks_LinkId_ClickedAt",
                table: "Clicks");

            migrationBuilder.DropColumn(
                name: "VisitorId",
                table: "Clicks");

            migrationBuilder.CreateIndex(
                name: "IX_Clicks_LinkId",
                table: "Clicks",
                column: "LinkId");
        }
    }
}
