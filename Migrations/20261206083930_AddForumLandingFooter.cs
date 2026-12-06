using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// F18 — /forum looks exactly like the reference landing. No schema change. Data (AddForumLandingFooter.Data.cs): the
    /// landing footer's content keys (ar + en, each inserted only where missing), the reference footer's email and two extra
    /// phones in the forum contact keys F13a seeded empty (only where still empty), and the three legacy sections that F13a left
    /// visible on /forum (patronage, editions, contact) hidden there — each changed row logged, so Down shows again only the
    /// rows this migration hid and still hidden. Their data and the other forum pages are not touched.
    /// </summary>
    public partial class AddForumLandingFooter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var sql in UpSql()) migrationBuilder.Sql(sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var sql in DownSql()) migrationBuilder.Sql(sql);
        }
    }
}
