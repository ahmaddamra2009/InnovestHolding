using InnovestHolding.Data;
using InnovestHolding.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InnovestHolding.Tests;

/// <summary>
/// F18 AddForumLandingFooter (the T14 pattern of ForumRegisterFormsMigrationTests): Up fills only empty contact cells and hides
/// only visible sections, logging each; a second Up changes nothing; Down restores the database exactly — a contact value
/// that was there before Up (even one equal to Up's value) and a section the admin had already hidden are never touched —
/// and keeps what the admin changed after Up. Own local migration test database (MigrationTests.Database).
/// </summary>
[Collection("App")]
public class ForumLandingFooterMigrationTests
{
    private const string AdminPhone = "+20 12 3456 7890";

    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_AddForumLandingFooter", StringComparison.Ordinal));
        Assert.True(i > 0, "AddForumLandingFooter not found");
        return (all[i - 1], all[i]);
    }

    /// <summary>
    /// The admin's state before Up: an email already equal to Up's value (Up must not log it, so Down must not erase it), an
    /// own second phone, a blank third phone (Up fills it; Down must give the blank back byte for byte), and the editions
    /// section already hidden on /forum.
    /// </summary>
    private static readonly string[] Fixture =
    [
        "UPDATE SiteContents SET ContentAr = N'info@innovest-arab.com' WHERE SectionKey = 'forum_contact_email';",
        $"UPDATE SiteContents SET ContentAr = N'{AdminPhone}' WHERE SectionKey = 'forum_contact_phone_2';",
        "UPDATE SiteContents SET ContentAr = N'  ' WHERE SectionKey = 'forum_contact_phone_3';",
        "UPDATE PageSections SET IsVisible = 0 WHERE PageKey = 'forum' AND SectionKey = 'editions';",
    ];

    private static async Task<AppDbContext> AtBeforeAsync()
    {
        var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Ids(db).Before);
        // The fixture needs the rows the earlier migrations created.
        foreach (var key in new[] { "forum_contact_email", "forum_contact_phone_2", "forum_contact_phone_3" })
            Assert.Equal(1, await Count(db, $"SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = '{key}'"));
        Assert.Equal(3, await Count(db, "SELECT COUNT(*) AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SectionKey IN ('patronage', 'editions', 'contact') AND IsVisible = 1"));
        foreach (var sql in Fixture) await db.Database.ExecuteSqlRawAsync(sql);
        return db;
    }

    private static Task<int> Count(AppDbContext db, string sql) => db.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static Task<string> Content(AppDbContext db, string key)
    {
        var sql = $"SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = '{key}'";   // fixed keys of this class
        return db.Database.SqlQueryRaw<string>(sql).SingleAsync();
    }

    private static Task<int> Visible(AppDbContext db, string section) =>
        Count(db, $"SELECT CAST(IsVisible AS int) AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SectionKey = '{section}'");

    private static Task<int> Logged(AppDbContext db, string table) =>
        Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLandingFooter.LogTable}] WHERE TableName = '{table}'");

    [Fact] // Up fills / hides only what is empty / visible (logged); Up again changes nothing; Down restores exactly
    public async Task Up_touches_only_empty_cells_and_visible_sections_and_down_restores_exactly()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var dumpBefore = await AdminControlMigrationTests.DumpAsync(db, columns);

        await db.GetService<IMigrator>().MigrateAsync(target);

        // The keys, both languages.
        foreach (var row in AddForumLandingFooter.NewKeys)
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = {0} AND ContentAr = {1} AND ContentEn = {2}", row[0], row[1], row[2]).SingleAsync());
        // The contacts: the admin's phone kept, the blank phone filled, the email (already Up's value) not logged.
        Assert.Equal(AdminPhone, await Content(db, "forum_contact_phone_2"));
        Assert.Equal("+20 11 4141 0808", await Content(db, "forum_contact_phone_3"));
        Assert.Equal("info@innovest-arab.com", await Content(db, "forum_contact_email"));
        Assert.Equal(1, await Logged(db, "SiteContents"));
        // The sections: all three hidden; only the two Up hid are logged.
        foreach (var section in AddForumLandingFooter.HiddenSections) Assert.Equal(0, await Visible(db, section));
        Assert.Equal(2, await Logged(db, "PageSections"));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLandingFooter.LogTable}] l JOIN PageSections s ON s.Id = l.RowId WHERE l.TableName = 'PageSections' AND s.SectionKey = 'editions'"));

        // A second Up changes nothing (log included).
        var afterColumns = await AdminControlMigrationTests.ColumnsAsync(db);
        var afterUp = await AdminControlMigrationTests.DumpAsync(db, afterColumns);
        foreach (var sql in AddForumLandingFooter.UpSql()) await db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
        Assert.Equal(afterUp, await AdminControlMigrationTests.DumpAsync(db, afterColumns));

        // Down: exactly the pre-Up state (the email kept, the blank back, editions still hidden, keys and log gone).
        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(columns.Keys.Order(), (await AdminControlMigrationTests.ColumnsAsync(db)).Keys.Order());
        var dumpAfter = await AdminControlMigrationTests.DumpAsync(db, columns);
        foreach (var table in dumpBefore.Keys) Assert.True(dumpBefore[table] == dumpAfter[table], $"{table} differs after Down");
        Assert.Equal("info@innovest-arab.com", await Content(db, "forum_contact_email"));
        Assert.Equal("  ", await Content(db, "forum_contact_phone_3"));
        Assert.Equal(0, await Visible(db, "editions"));
    }

    [Fact] // what the admin changed after Up survives Down; the rest is undone
    public async Task Admin_edits_after_up_survive_down()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        await db.GetService<IMigrator>().MigrateAsync(target);
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE SiteContents SET ContentAr = N'+20 12 0000 0000' WHERE SectionKey = 'forum_contact_phone_3';" +
            "UPDATE SiteContents SET ContentAr = N'راسلونا' WHERE SectionKey = 'forum_footer_contact_title';" +
            "UPDATE PageSections SET IsVisible = 1 WHERE PageKey = 'forum' AND SectionKey = 'patronage';");

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal("+20 12 0000 0000", await Content(db, "forum_contact_phone_3"));                  // the admin's phone kept
        Assert.Equal("راسلونا", await Content(db, "forum_footer_contact_title"));                     // the edited key kept
        Assert.Equal(0, await Count(db, "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = 'forum_footer_links_title'")); // untouched key removed
        Assert.Equal(1, await Visible(db, "patronage"));
        Assert.Equal(1, await Visible(db, "contact"));                                                  // the logged one shown again
        Assert.Equal(0, await Visible(db, "editions"));                                                 // the admin's own hide kept
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name = '{AddForumLandingFooter.LogTable}'"));
    }
}
