using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Migrations;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InnovestHolding.Tests;

/// <summary>
/// F13a AddForumLanding: Up inserts once (a second run changes nothing), Down restores the database exactly, an admin's
/// edits survive Down, an admin's forum FAQ is deactivated by Down (it would otherwise show on Home once Scope is gone),
/// the forum-name rename is logged and reversed, and the frozen literals / registries agree.
/// Own local migration test database (MigrationTests.Database).
/// </summary>
[Collection("App")]
public class ForumLandingMigrationTests
{
    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_AddForumLanding", StringComparison.Ordinal));
        Assert.True(i > 0, "AddForumLanding not found");
        return (all[i - 1], all[i]);
    }

    /// <summary>Admin rows of a pre-F13 database that hold the hamza spelling of the forum name, and an admin's TV package.</summary>
    private const string Fixture = $"""
        UPDATE SiteContents SET ContentAr = N'نص المشرف عن {AddForumLanding.OldForumNameAr} 2026',
            ContentEn = N'Admin text on the {AddForumLanding.OldForumNameEn} for Investment 2026 and the {AddForumLanding.OldForumNameEn}' WHERE SectionKey = 'forum_tagline';
        INSERT INTO SocialLinks (Network, Url, SortOrder, IsActive, CreatedAt, Label) VALUES (N'custom', N'https://example.com/x', 90, 0, '2026-11-01T10:00:00', N'{SocialPacked}');
        INSERT INTO Faqs (QuestionAr, QuestionEn, AnswerAr, AnswerEn, SortOrder, IsActive) VALUES (N'سؤال عام عن {AddForumLanding.OldForumNameAr}', NULL, N'جواب', NULL, 50, 1);
        INSERT INTO SponsorshipPackages (Unit, TitleAr, PriceTextAr, BenefitsAr, SortOrder, IsActive, CreatedAt, UpdatedAt) VALUES ('tv', N'باقة المشرف', N'', N'', 9, 1, '2026-11-01T10:00:00', '2026-11-01T10:00:00');
        """;

    /// <summary>A 99-character label (the column holds 100) packed with the old English name: renamed it would be 174
    /// characters, so the rename skips it (never a truncation error that would stop the migration) and logs the skip.</summary>
    private const string SocialPacked = "Innovest Arab Forum Innovest Arab Forum Innovest Arab Forum Innovest Arab Forum Innovest Arab Forum";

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

    [Fact] // 1 — Up once, idempotent, Down exact; rename logged and reversed
    public async Task Up_is_idempotent_and_down_restores_exactly()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var dumpBefore = await AdminControlMigrationTests.DumpAsync(db, columns);

        await db.GetService<IMigrator>().MigrateAsync(target);
        // The rename: the admin's text now carries the official name; the general FAQ too (content text, logged).
        Assert.Equal($"نص المشرف عن {ForumNames.Ar} 2026", await One(db, "SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = 'forum_tagline'"));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM Faqs WHERE QuestionAr LIKE N'%{AddForumLanding.OldForumNameAr}%'"));
        Assert.True(await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLanding.LogTable}] WHERE Step = 'rename'") >= 2);
        // The English name (Anas 2026-12-05): the long "… for Investment" form and the plain one both become the new name,
        // logged as 'rename_en'; a cell that would overflow its column is skipped, not cut and not an error.
        Assert.Equal($"Admin text on the {ForumNames.En} 2026 and the {ForumNames.En}",
            await One(db, "SELECT ContentEn AS [Value] FROM SiteContents WHERE SectionKey = 'forum_tagline'"));
        Assert.True(await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLanding.LogTable}] WHERE Step = 'rename_en'") >= 1);
        Assert.Equal(SocialPacked, await One(db, "SELECT Label AS [Value] FROM SocialLinks WHERE SortOrder = 90"));
        const string skipped = "SELECT COUNT(*) AS [Value] FROM [" + AddForumLanding.LogTable + "] WHERE Step = 'rename_en_skip' " +
            "AND TableName = 'SocialLinks' AND ColumnName = 'Label' AND RowId = (SELECT Id FROM SocialLinks WHERE SortOrder = 90) AND NewValue IS NULL";
        Assert.Equal(1, await Count(db, skipped)); // R5-2: the skip is visible
        Assert.Equal(1, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLanding.LogTable}] WHERE Step = 'rename_en_skip'"));
        // R5-9: history keeps the name the forum carried then — only the Arabic half loses the hamza; the same cell's other
        // mention of the forum is renamed. The Arabic text holds the old English name only inside that phrase: not logged.
        var historical = $"under the name: (Innovest Arab Forum \u2013 {ForumNames.Ar})";
        var aboutEn = await One(db, "SELECT ContentEn AS [Value] FROM SiteContents WHERE SectionKey = 'forum_about_text'");
        Assert.Contains(historical, aboutEn);
        Assert.Contains($"The fifth edition of the {ForumNames.En} is launched", aboutEn);
        Assert.Contains($"تحت اسم: (Innovest Arab Forum \u2013 {ForumNames.Ar})",
            await One(db, "SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = 'forum_about_text'"));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLanding.LogTable}] WHERE Step = 'rename_en' " +
            "AND TableName = 'SiteContents' AND ColumnName = 'ContentAr' AND RowId = (SELECT Id FROM SiteContents WHERE SectionKey = 'forum_about_text')"));
        Assert.Equal(0, await Count(db, "SELECT COUNT(*) AS [Value] FROM Pages WHERE MetaTitleEn LIKE N'%Innovest Arab Forum%' OR TitleEn LIKE N'%Innovest Arab Forum%' OR IntroEn LIKE N'%Innovest Arab Forum%'"));
        // Inserted: 13 sections, the hidden / moved legacy rows, 6 forum FAQs, 3 tiers (the TV package does not count).
        Assert.Equal(AddForumLanding.SectionRows.Length, await Count(db,
            "SELECT COUNT(*) AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SortOrder >= 100 AND SectionKey NOT IN ('patronage', 'editions', 'contact')"));
        Assert.Equal(0, await Count(db, "SELECT COUNT(*) AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SortOrder < 100 AND IsVisible = 1"));
        Assert.Equal(AddForumLanding.ForumFaqs.Length, await Count(db, "SELECT COUNT(*) AS [Value] FROM Faqs WHERE Scope = 'forum'"));
        Assert.Equal(AddForumLanding.Packages.Length, await Count(db, "SELECT COUNT(*) AS [Value] FROM SponsorshipPackages WHERE Unit = 'forum'"));
        Assert.Equal("general", await One(db, "SELECT Scope AS [Value] FROM Faqs WHERE SortOrder = 50"));
        Assert.Equal(AddForumLanding.NewKeys.Length, await Count(db,
            "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey IN (" + string.Join(",", AddForumLanding.NewKeys.Select(k => "'" + k[0] + "'")) + ")"));

        // A second Up changes nothing.
        var afterColumns = await AdminControlMigrationTests.ColumnsAsync(db);
        var afterUp = await AdminControlMigrationTests.DumpAsync(db, afterColumns, withoutIdsAndTimes: true);
        foreach (var sql in AddForumLanding.UpSql()) await db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}")); // literal {highlight} braces
        Assert.Equal(afterUp, await AdminControlMigrationTests.DumpAsync(db, afterColumns, withoutIdsAndTimes: true));
        Assert.Equal(1, await Count(db, skipped)); // the skip is logged once, not once per Up
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLanding.LogTable}] WHERE Step = 'rename_en' " +
            "AND TableName = 'SiteContents' AND ColumnName = 'ContentEn' AND RowId = (SELECT Id FROM SiteContents WHERE SectionKey = 'forum_about_text') " +
            "AND OldValue NOT LIKE N'%The fifth edition of the Innovest Arab Forum%'")); // the second Up did not log the historical phrase again

        // Down: the database is exactly as before (log table gone, rename reversed, nothing left behind).
        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(columns.Keys.Order(), (await AdminControlMigrationTests.ColumnsAsync(db)).Keys.Order());
        var dumpAfter = await AdminControlMigrationTests.DumpAsync(db, columns);
        foreach (var table in dumpBefore.Keys) Assert.True(dumpBefore[table] == dumpAfter[table], $"{table} differs after Down");
    }

    [Fact] // 1 — an admin's edits survive Down; an admin's forum FAQ is deactivated (negative control: it is active before Down)
    public async Task Down_keeps_admin_edits_and_deactivates_forum_faqs()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        await db.GetService<IMigrator>().MigrateAsync(target);
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE SiteContents SET ContentAr = N'شعار عدّله المشرف' WHERE SectionKey = 'forum_hero_tagline';
            INSERT INTO Faqs (QuestionAr, AnswerAr, Scope, SortOrder, IsActive) VALUES (N'سؤال المشرف للمنتدى', N'جواب', N'forum', 60, 1);
            UPDATE PageSections SET IsVisible = 1 WHERE PageKey = 'forum' AND SectionKey = 'about';
            """);
        Assert.Equal(1, await Count(db, "SELECT CAST(IsActive AS int) AS [Value] FROM Faqs WHERE QuestionAr = N'سؤال المشرف للمنتدى'"));

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal("شعار عدّله المشرف", await One(db, "SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = 'forum_hero_tagline'"));
        Assert.Equal(0, await Count(db, "SELECT CAST(IsActive AS int) AS [Value] FROM Faqs WHERE QuestionAr = N'سؤال المشرف للمنتدى'"));
        Assert.Equal(1, await Count(db, "SELECT CAST(IsActive AS int) AS [Value] FROM Faqs WHERE SortOrder = 50")); // general FAQ untouched
        Assert.Equal(0, await Count(db, "SELECT COUNT(*) AS [Value] FROM Faqs WHERE QuestionAr = N'" + AddForumLanding.ForumFaqs[0].QuestionAr + "'"));
        // The admin's own change of a legacy section (made after Up) is kept: the log restores only values Up wrote.
        Assert.Equal(1, await Count(db, "SELECT CAST(IsVisible AS int) AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SectionKey = 'about'"));
    }

    [Fact] // 1 — the tiers are inserted only while the forum has no package (the admin's packages win)
    public async Task Tiers_are_not_inserted_over_an_admin_forum_package()
    {
        await using var db = await AtBeforeAsync();
        var (_, target) = Ids(db);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO SponsorshipPackages (Unit, TitleAr, PriceTextAr, BenefitsAr, SortOrder, IsActive, CreatedAt, UpdatedAt) VALUES ('forum', N'باقة منتدى المشرف', N'', N'', 1, 1, '2026-11-01T10:00:00', '2026-11-01T10:00:00');
            """);
        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM SponsorshipPackages WHERE Unit = 'forum'"));
    }

    // ── 2: frozen literals ──

    private static IEnumerable<string> Literals() =>
        AddForumLanding.NewKeys.SelectMany(k => new[] { k[1], k[2] })
            .Concat(AddForumLanding.ItemGroups.SelectMany(g => g.Rows).SelectMany(r => new[]
                { r.TextAr, r.TextEn, r.DescriptionAr, r.DescriptionEn, r.KickerAr, r.KickerEn, r.TagAr, r.TagEn, r.LinkLabelAr, r.LinkLabelEn }))
            .Concat(AddForumLanding.ForumFaqs.SelectMany(q => new[] { q.QuestionAr, q.QuestionEn, q.AnswerAr, q.AnswerEn }))
            .Concat(AddForumLanding.Packages.SelectMany(p => new[] { p.TitleAr, p.TitleEn, p.BadgeAr, p.BadgeEn, p.BenefitsAr, p.BenefitsEn }))
            .Concat(AddForumLanding.PageTexts.Select(p => p.Value))
            .Where(s => s is not null);

    /// <summary>Old names and hamza stems (Anas 2026-12-05: «منتدى الابتكار والاستثمار العربي» is official, without hamza).</summary>
    private static readonly string[] Old =
        ["هولدينغ", "منتدى إنوفست", AddForumLanding.OldForumNameAr, "المنتدى العربي", "Innovest Forum ", "INNOVEST FORUM", "إستثمار", "إبتكار", "إقتصاد"];

    private static List<string> Hits(IEnumerable<string> literals) =>
        literals.SelectMany(s => Old.Where(o => s.Contains(o, StringComparison.Ordinal)).Select(o => $"{o} in «{s[..Math.Min(40, s.Length)]}»")).ToList();

    [Fact] // 2 — no old name, no hamza stem, no Arabic-Indic digit, braces balanced, every key value within its registry limit
    public void Literals_use_the_official_names_and_fit()
    {
        var all = Literals().ToList();
        Assert.True(all.Count > 150, $"{all.Count} literals searched");
        var hits = Hits(all);
        Assert.True(hits.Count == 0, string.Join(" ‖ ", hits));
        Assert.NotEmpty(Hits([AddForumLanding.OldForumNameAr + " 2027"])); // negative control: the old spelling IS caught
        Assert.Contains(all, s => s.Contains(ForumNames.Ar, StringComparison.Ordinal));
        Assert.Equal(ForumNames.Ar, AddForumLanding.ForumNameAr);
        Assert.Equal(ForumNames.En, AddForumLanding.ForumNameEn);
        static bool Indic(char c) => c is >= '٠' and <= '٩' or >= '۰' and <= '۹';
        Assert.DoesNotContain(all, s => s.Any(Indic));
        Assert.All(all, s => Assert.Equal(s.Count(c => c == '{'), s.Count(c => c == '}')));
        // F19 (AddForumLandingV2) retires the hero chip/button and nav keys into lists: they stay in the database, not the registry.
        // F20: the stats/tracks intro keys left the registry too (AlignForumFooterLinksAndPackagesEn.RetiredIntroKeys).
        foreach (var k in AddForumLanding.NewKeys.Where(k => !AddForumLandingV2.RetiredKeys.Contains(k[0])
                                                              && !AlignForumFooterLinksAndPackagesEn.RetiredIntroKeys.Contains(k[0])))
        {
            var key = ContentKeys.Find(k[0]);
            Assert.True(key is not null, k[0] + " is not in the registry");
            Assert.True(k[1].Length <= key!.MaxLength && (k[2]?.Length ?? 0) <= key.MaxLength, k[0] + " is longer than its limit");
            if (key.Format == ContentFormat.Highlight)
                Assert.True(ContentText.TryParseHighlight(k[1], out _, out _, out _) && ContentText.TryParseHighlight(k[2], out _, out _, out _), k[0]);
            if (key.Rule == ContentRule.LandingLink && k[1].Length > 0) Assert.True(ContentKeys.IsLandingLink(k[1]), k[0]);
            if (key.Rule == ContentRule.CairoDateTime && k[1].Length > 0) Assert.NotNull(Infrastructure.CairoTime.ParseStored(k[1]));
        }
        Assert.All(AddForumLanding.Packages, p => Assert.True(PackageTones.IsValid(p.Tone), p.Tone));
        Assert.All(AddForumLanding.ItemGroups.SelectMany(g => g.Rows).Where(r => r.LinkUrl is not null),
            r => Assert.True(ContentKeys.IsLandingLink(r.LinkUrl) || ContentKeys.IsExternalLink(r.LinkUrl), r.LinkUrl));
    }

    [Fact] // 3 — registries: every landing key and list group is inserted by the migration, and nothing else
    public void Registries_equal_the_frozen_lists()
    {
        // F19 (AddForumLandingV2, later) adds its own groups, keys and sections: they are not part of this frozen list.
        var v2Groups = AddForumLandingV2.Lists.Select(l => l.Group).Concat(AddForumLandingV2.CopiedLists)
            .Append(AlignForumFooterLinksAndPackagesEn.Group).ToHashSet();   // F20: the footer's quick links (a later migration)
        var v2Keys = AddForumLandingV2.NewKeys.Select(k => k[0]).ToHashSet();
        var retired = AddForumLandingV2.RetiredKeys.Concat(AlignForumFooterLinksAndPackagesEn.RetiredIntroKeys).ToHashSet(); // + F20's two intro keys   // F19: the hero/header slots, now lists (keys left in the DB)
        var v2Sections = AddForumLandingV2.Sections.Select(s => s.Key).ToHashSet();
        var landingGroups = ContentItemGroups.All.Where(g => ContentKeys.IsLandingGroup(g.ContentGroup) && !v2Groups.Contains(g.Key)).ToList();
        Assert.Equal(landingGroups.Select(g => g.Key).Order(StringComparer.Ordinal), AddForumLanding.ItemGroups.Select(g => g.Group).Order(StringComparer.Ordinal));
        var registry = ContentKeys.All.Where(k => ContentKeys.IsLandingGroup(k.Group) && k.Group != ContentKeys.Register.Group // register: F13b (AddForumRegisterForms)
                                                             && k.Group != ContentKeys.Landing.FooterGroup // footer: F18 (AddForumLandingFooter)
                                                             && !v2Keys.Contains(k.Key))
           .Select(k => k.Key).Order(StringComparer.Ordinal);
        Assert.Equal(registry, AddForumLanding.NewKeys.Select(k => k[0]).Where(k => !retired.Contains(k)).Order(StringComparer.Ordinal));
        Assert.Equal(PageSectionRegistry.Of(PageKeys.Forum).SkipWhile(d => d.Key != "hero").Where(d => d.Key != "register" && !v2Sections.Contains(d.Key)).Select(d => d.Key), AddForumLanding.SectionRows.Select(r => r.Section));
        Assert.All(AddForumLanding.HiddenLegacy.Concat(AddForumLanding.MovedLegacy), s => Assert.NotNull(PageSectionRegistry.Find(PageKeys.Forum, s.Section)));
        Assert.All(ForumLanding.Anchors.Keys.Where(k => k != "register"), k => Assert.NotNull(PageSectionRegistry.Find(PageKeys.Forum, k))); // register: F13b
    }
}
