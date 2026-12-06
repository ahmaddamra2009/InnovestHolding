using InnovestHolding.Data;
using InnovestHolding.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InnovestHolding.Tests;

/// <summary>
/// SetForumLandingContacts (the pattern of ForumLandingFooterMigrationTests): Up sets the forum's six contact keys to the
/// reference landing's values, logging only the cells that differed; a second Up changes nothing; Down restores the database
/// exactly and keeps what the admin changed after Up. Own local migration test database (MigrationTests.Database).
/// </summary>
[Collection("App")]
public class SetForumLandingContactsMigrationTests
{
    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_SetForumLandingContacts", StringComparison.Ordinal));
        Assert.True(i > 0, "SetForumLandingContacts not found");
        return (all[i - 1], all[i]);
    }

    private static async Task<AppDbContext> AtBeforeAsync()
    {
        var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Ids(db).Before);
        foreach (var r in SetForumLandingContacts.Contacts)
            Assert.Equal(1, await Count(db, $"SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = '{r[0]}'"));
        return db;
    }

    private static Task<int> Count(AppDbContext db, string sql) => db.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static Task<int> Exact(AppDbContext db, string[] r) => db.Database.SqlQueryRaw<int>(
        "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = {0} AND ContentAr = {1} AND " +
        (r[2] is null ? "ContentEn IS NULL" : "ContentEn = {2}"), r[0], r[1], r[2] ?? "").SingleAsync();

    private static Task<string> Ar(AppDbContext db, string key)
    {
        var sql = $"SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = '{key}'";   // fixed keys of this class
        return db.Database.SqlQueryRaw<string>(sql).SingleAsync();
    }

    [Fact] // Up sets every key to the landing's value (only differing cells logged); Up again changes nothing; Down restores exactly
    public async Task Up_sets_the_landing_contacts_and_down_restores_exactly()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var dumpBefore = await AdminControlMigrationTests.DumpAsync(db, columns);
        Assert.StartsWith("55 ", await Ar(db, "forum_contact_address"));                // the old address is there before Up

        await db.GetService<IMigrator>().MigrateAsync(target);

        foreach (var r in SetForumLandingContacts.Contacts) Assert.Equal(1, await Exact(db, r));
        // The email and website already held the landing's values: not logged. The three phones and the address: logged.
        Assert.Equal(4, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{SetForumLandingContacts.LogTable}]"));

        var afterColumns = await AdminControlMigrationTests.ColumnsAsync(db);
        var afterUp = await AdminControlMigrationTests.DumpAsync(db, afterColumns);
        foreach (var sql in SetForumLandingContacts.UpSql()) await db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
        Assert.Equal(afterUp, await AdminControlMigrationTests.DumpAsync(db, afterColumns));

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(columns.Keys.Order(), (await AdminControlMigrationTests.ColumnsAsync(db)).Keys.Order());
        var dumpAfter = await AdminControlMigrationTests.DumpAsync(db, columns);
        foreach (var table in dumpBefore.Keys) Assert.True(dumpBefore[table] == dumpAfter[table], $"{table} differs after Down");
    }

    [Fact] // an address already in Arabic with no English (NULL) still gets the English, and Down gives the NULL back
    public async Task A_null_english_cell_is_set_and_restored()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var address = SetForumLandingContacts.Contacts.Single(r => r[0] == "forum_contact_address");
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE SiteContents SET ContentAr = {0}, ContentEn = NULL WHERE SectionKey = 'forum_contact_address'", address[1]);

        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(1, await Exact(db, address));

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = 'forum_contact_address' AND ContentEn IS NULL"));
    }

    [Fact] // a value the admin changed after Up survives Down; the rest is undone
    public async Task Admin_edits_after_up_survive_down()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var oldPhone2 = await Ar(db, "forum_contact_phone_2");
        await db.GetService<IMigrator>().MigrateAsync(target);
        await db.Database.ExecuteSqlRawAsync("UPDATE SiteContents SET ContentAr = N'+20 12 0000 0000' WHERE SectionKey = 'forum_contact_phone';");

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal("+20 12 0000 0000", await Ar(db, "forum_contact_phone"));   // the admin's phone kept
        Assert.Equal(oldPhone2, await Ar(db, "forum_contact_phone_2"));         // Up's value given back
        Assert.StartsWith("55 ", await Ar(db, "forum_contact_address"));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name = '{SetForumLandingContacts.LogTable}'"));
    }
}
