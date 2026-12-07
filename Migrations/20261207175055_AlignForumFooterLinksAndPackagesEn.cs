using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InnovestHolding.Migrations
{
    /// <summary>
    /// F20 (Anas: all content from the admin, add/remove/reorder) — data only, no schema change.
    /// Part A: the forum landing footer's quick links become the admin list forum_footer_links («صفحة المنتدى — الفوتر —
    /// الروابط السريعة»): Up COPIES what the fixed keys forum_footer_link_{attend, package, exhibit, partner, startup} (page order),
    /// forum_footer_link_volunteer and forum_footer_link_videos hold at migration time (trimmed; only a non-blank Arabic label;
    /// only while the list has no row); the keys stay in SiteContents, unread (RetiredKeys). Part B: the English bullets of the five
    /// packages (forum_packages.DescriptionEn) take the client guide's wording; a row is changed only while it still holds
    /// AddForumLandingV2's text exactly (an admin's edit is never overwritten). Data steps: AlignForumFooterLinksAndPackagesEn.Data.cs.
    /// Down: the package bullets go back only where they still hold Up's text; the footer rows Up inserted (logged by Id)
    /// are deleted — with any admin edit made to them. Rows the admin ADDED to the list are not deleted: they stay in
    /// ContentItems, unread by the earlier code (the old keys, never touched, are read again), so they are lost from the page;
    /// and because the list is then not empty, a later Up does not copy the keys again (the list keeps only those rows).
    /// </summary>
    public partial class AlignForumFooterLinksAndPackagesEn : Migration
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
