using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linksy.Data.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261213174000_User_BackfillEmptyDisplayName")]
    public partial class User_BackfillEmptyDisplayName : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE AspNetUsers SET DisplayName = LEFT(COALESCE(UserName, 'user'), 50) WHERE DisplayName IS NULL OR LTRIM(RTRIM(DisplayName)) = ''");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
