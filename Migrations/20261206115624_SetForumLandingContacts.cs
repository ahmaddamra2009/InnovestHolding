using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// F18 follow-up (Anas, 2026-12-06: "all the information from the new landing") — the forum's contact keys take the
    /// reference landing footer's values: its address, its three phones in its order, its email and website. No schema change.
    /// Data (SetForumLandingContacts.Data.cs): each cell that differs is set and its earlier value logged, so Down gives back
    /// only the cells this migration changed and that still hold its value.
    /// </summary>
    public partial class SetForumLandingContacts : Migration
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
