using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Migrations;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InnovestHolding.Tests;

/// <summary>
/// F13b AddForumRegisterForms (ARCHITECTURE-F13b §8 T12, T14): Up inserts once (a second run changes nothing) and swaps a
/// landing button only where it still holds F13a's seed; Down refuses while any of the four tables holds a submission and
/// otherwise restores the database exactly; the frozen literals and registries agree.
/// Own local migration test database (MigrationTests.Database).
/// </summary>
[Collection("App")]
public class ForumRegisterFormsMigrationTests
{
    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_AddForumRegisterForms", StringComparison.Ordinal));
        Assert.True(i > 0, "AddForumRegisterForms not found");
        return (all[i - 1], all[i]);
    }

    /// <summary>An admin who already pointed the tiers button elsewhere (Up must keep that choice).</summary>
    private const string Fixture = "UPDATE SiteContents SET ContentAr = N'#faq' WHERE SectionKey = 'forum_tiers_cta_link';";

    private static async Task<AppDbContext> AtBeforeAsync()
    {
        var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Ids(db).Before);
        await db.Database.ExecuteSqlRawAsync(Fixture);
        return db;
    }

    private static Task<string> One(AppDbContext db, string sql) => db.Database.SqlQueryRaw<string>(sql).SingleAsync();

    private static Task<int> Count(AppDbContext db, string sql) => db.Database.SqlQueryRaw<int>(sql).SingleAsync();

    private static Task<string> Content(AppDbContext db, string key) => One(db, $"SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = '{key}'");

    private static Task<int> Applied(AppDbContext db, string id) =>
        Count(db, $"SELECT COUNT(*) AS [Value] FROM __EFMigrationsHistory WHERE MigrationId = '{id}'");

    [Fact] // T14 — Up once, idempotent, admin edit kept, Down exact
    public async Task Up_is_idempotent_keeps_admin_links_and_down_restores_exactly()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var dumpBefore = await AdminControlMigrationTests.DumpAsync(db, columns);
        var seeds = new Dictionary<string, string>();
        foreach (var (key, _, _) in AddForumRegisterForms.ButtonSwaps) seeds[key] = await Content(db, key);

        await db.GetService<IMigrator>().MigrateAsync(target);

        // The buttons: swapped where the seed was unchanged; the admin's #faq kept.
        foreach (var (key, seed, swapTarget) in AddForumRegisterForms.ButtonSwaps)
            Assert.Equal(seeds[key] == seed ? swapTarget : seeds[key], await Content(db, key));
        Assert.Equal("#faq", await Content(db, "forum_tiers_cta_link"));
        Assert.Equal(4, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumRegisterForms.LogTable}] WHERE Step = 'swap' AND TableName = 'SiteContents'"));
        foreach (var (tag, _, swapTarget) in AddForumRegisterForms.CardSwaps)
            Assert.Equal(swapTarget, await One(db, $"SELECT LinkUrl AS [Value] FROM ContentItems WHERE [Group] = 'forum_exhibit_cards' AND TagAr = N'{tag}'"));
        // The lists, in the source order, and the section row.
        foreach (var (group, rows) in AddForumRegisterForms.OptionGroups)
        {
            var listSql = $"SELECT TextAr AS [Value] FROM ContentItems WHERE [Group] = '{group}' ORDER BY SortOrder";   // fixed identifiers from the frozen list
            var texts = await db.Database.SqlQueryRaw<string>(listSql).ToListAsync();
            Assert.Equal(rows.Select(r => r.Ar), texts);
        }
        Assert.Equal(AddForumRegisterForms.SectionOrder, await Count(db, "SELECT SortOrder AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SectionKey = 'register'"));
        Assert.Equal(AddForumRegisterForms.NewKeys.Length, await Count(db,
            "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey IN (" + string.Join(",", AddForumRegisterForms.NewKeys.Select(k => "'" + k[0] + "'")) + ")"));

        // A second Up changes nothing.
        var afterColumns = await AdminControlMigrationTests.ColumnsAsync(db);
        var afterUp = await AdminControlMigrationTests.DumpAsync(db, afterColumns, withoutIdsAndTimes: true);
        foreach (var sql in AddForumRegisterForms.UpSql()) await db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
        Assert.Equal(afterUp, await AdminControlMigrationTests.DumpAsync(db, afterColumns, withoutIdsAndTimes: true));

        // Down: exactly as before (tables and log gone, buttons back, nothing left behind).
        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(columns.Keys.Order(), (await AdminControlMigrationTests.ColumnsAsync(db)).Keys.Order());
        var dumpAfter = await AdminControlMigrationTests.DumpAsync(db, columns);
        foreach (var table in dumpBefore.Keys) Assert.True(dumpBefore[table] == dumpAfter[table], $"{table} differs after Down");
    }

    [Fact] // T14 — Up keeps an admin's own list; Down keeps a button the admin changed after Up
    public async Task Admin_lists_and_later_button_edits_survive()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO ContentItems ([Group], TextAr, SortOrder, IsActive, CreatedAt) VALUES ('forum_attend_roles', N'صفة المشرف', 1, 1, SYSUTCDATETIME());");
        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = 'forum_attend_roles'"));
        await db.Database.ExecuteSqlRawAsync("UPDATE SiteContents SET ContentAr = N'#venues' WHERE SectionKey = 'forum_hero_cta1_link';");

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal("#venues", await Content(db, "forum_hero_cta1_link"));
        Assert.Equal("forum.partners", await Content(db, "forum_hero_cta2_link"));   // the untouched swap is reversed
        Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = 'forum_attend_roles'"));
    }

    public static readonly TheoryData<string> Tables = new(AddForumRegisterForms.FormTables);

    [Theory] // T14 — Down refuses while a table holds a submission (personal data is never dropped silently)
    [MemberData(nameof(Tables))]
    public async Task Down_refuses_while_a_table_holds_a_row(string table)
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        await db.GetService<IMigrator>().MigrateAsync(target);
        var extra = table switch
        {
            "ForumAttendRegistrations" => "Role, Days", "ForumExhibitBookings" => "Organization, Sector, BoothType",
            "ForumPartnerRequests" => "Organization, PartnershipType", _ => "StartupName, Sector, Stage, Pitch",
        };
        var values = string.Join(", ", extra.Split(", ").Select(_ => "N'x'"));
        var insert = $"INSERT INTO [{table}] (FullName, Email, Phone, Culture, IsRead, Status, ConsentAt, CreatedAt, {extra}) VALUES (N'QA', N'qa@example.com', N'1', 'ar', 0, 0, SYSUTCDATETIME(), SYSUTCDATETIME(), {values});";
        await db.Database.ExecuteSqlRawAsync(insert);

        var ex = await Assert.ThrowsAsync<SqlException>(() => db.GetService<IMigrator>().MigrateAsync(before));
        Assert.Contains(AddForumRegisterForms.RefuseDownMessage, ex.Message);
        Assert.Equal(1, await Applied(db, target));                                        // still applied
        Assert.Equal(1, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{table}]"));    // the row is kept
        Assert.Equal("#register-attend", await Content(db, "forum_hero_cta1_link"));       // nothing half-undone

        // Negative control: without the row, Down succeeds.
        var delete = $"DELETE FROM [{table}];";
        await db.Database.ExecuteSqlRawAsync(delete);
        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(0, await Applied(db, target));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name IN ('{table}', '{AddForumRegisterForms.LogTable}')"));
    }

    // ── T12: frozen literals and registries ──

    [Fact]
    public void Literals_use_the_official_names_fit_their_keys_and_match_the_registries()
    {
        var literals = AddForumRegisterForms.NewKeys.SelectMany(k => new[] { k[1], k[2] })
            .Concat(AddForumRegisterForms.OptionGroups.SelectMany(g => g.Rows).SelectMany(r => new[] { r.Ar, r.En }))
            .Where(s => s is not null).Select(s => s!).ToList();
        Assert.True(literals.Count > 100, $"{literals.Count} literals searched");
        static bool Indic(char c) => c is >= '٠' and <= '٩' or >= '۰' and <= '۹';
        Assert.DoesNotContain(literals, s => s.Any(Indic));
        string[] old = ["هولدينغ", "منتدى إنوفست", AddForumLanding.OldForumNameAr, "إستثمار", "إبتكار"];
        Assert.DoesNotContain(literals, s => old.Any(o => s.Contains(o, StringComparison.Ordinal)));
        Assert.All(literals, s => Assert.Equal(s.Count(c => c == '{'), s.Count(c => c == '}')));

        // The dates of the intros, as the source states them (source/index.html 527/545/556/607).
        Assert.Contains("12 و13 يناير في قاعة نفرتيتي", AddForumRegisterForms.AttendIntroAr);
        Assert.Contains("يوم 11 يناير في الجامعة العربية", AddForumRegisterForms.AttendIntroAr);
        Assert.Contains("خصم 20% للحجز حتى 14 ديسمبر", AddForumRegisterForms.ExhibitIntroAr);
        Assert.Contains("آخر موعد للحجز 31 ديسمبر", AddForumRegisterForms.ExhibitIntroAr);
        Assert.Contains("من 4 إلى 17 ديسمبر 2026", AddForumRegisterForms.StartupIntroAr);
        Assert.Contains("يوم 13 يناير", AddForumRegisterForms.StartupIntroAr);

        // Every key is in the registry, fits its limit, and the registry has no register key the migration does not insert.
        foreach (var k in AddForumRegisterForms.NewKeys)
        {
            var key = ContentKeys.Find(k[0]);
            Assert.True(key is not null, k[0] + " is not in the registry");
            Assert.True(k[1].Length <= key!.MaxLength && (k[2]?.Length ?? 0) <= key.MaxLength, k[0] + " is longer than its limit");
            if (key.Rule == ContentRule.Switch) Assert.Equal(ContentKeys.Register.On, k[1]);
            if (key.Format == ContentFormat.Highlight)
                Assert.True(ContentText.TryParseHighlight(k[1], out _, out _, out _) && ContentText.TryParseHighlight(k[2], out _, out _, out _), k[0]);
        }
        // F19 (AddForumLandingV2, later) adds the package tab, its list and every tab's closing time: not part of this frozen list.
        var v2Keys = AddForumLandingV2.NewKeys.Select(k => k[0]).ToHashSet();
        var v2Groups = AddForumLandingV2.Lists.Select(l => l.Group).ToHashSet();
        Assert.Equal(ContentKeys.All.Where(k => k.Group == ContentKeys.Register.Group && !v2Keys.Contains(k.Key)).Select(k => k.Key).Order(StringComparer.Ordinal),
            AddForumRegisterForms.NewKeys.Select(k => k[0]).Order(StringComparer.Ordinal));
        // The seven lists: one per form-own group, every group a FormOptions group of the registry.
        Assert.Equal(ForumRegisterTabs.All.SelectMany(t => t.Groups).Where(g => !v2Groups.Contains(g)).Order(StringComparer.Ordinal),
            AddForumRegisterForms.OptionGroups.Select(g => g.Group).Order(StringComparer.Ordinal));
        Assert.Equal(8, ForumRegisterTabs.All.SelectMany(t => t.Groups).Distinct().Count());   // + forum_packages (F19)   // no group shared by two forms
        Assert.All(AddForumRegisterForms.OptionGroups, g => Assert.True(ContentItemGroups.Find(g.Group)?.FormOptions == true, g.Group));
        Assert.All(AddForumRegisterForms.OptionGroups.SelectMany(g => g.Rows), r => Assert.True(r.Ar.Length <= 100, r.Ar)); // snapshot columns
        // The swaps target an anchor the landing renders and start from F13a's seeds.
        Assert.All(AddForumRegisterForms.ButtonSwaps.Select(s => s.Target).Concat(AddForumRegisterForms.CardSwaps.Select(s => s.Target)),
            t => Assert.True(ContentKeys.IsLandingLink(t), t));
        Assert.NotNull(PageSectionRegistry.Find(PageKeys.Forum, AddForumRegisterForms.Section));
    }
}
