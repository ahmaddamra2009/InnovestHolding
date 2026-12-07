using System.Net;
using System.Text.RegularExpressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Migrations;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static InnovestHolding.Tests.TestHelpers;
using C = InnovestHolding.Infrastructure.Content.ContentItemGroups;

namespace InnovestHolding.Tests;

/// <summary>
/// F20 (AlignForumFooterLinksAndPackagesEn) over HTTP, ar + en: the forum landing footer's quick links are the admin list
/// forum_footer_links — after the migration they are the same links as the fixed keys gave (labels and targets); a link added
/// in the admin shows and leaves when deleted; a link to a section not on the page is hidden; an invalid target is refused;
/// the list is admin-only. Every test that changes shared content restores it in <c>finally</c> (one shared database).
/// </summary>
[Collection("App")]
public class ForumFooterLinksTests(TestAppFactory f)
{
    private static readonly string[] Paths = ["/forum", "/en/forum"];

    private async Task<string> PageAsync(string path)
    {
        var r = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    /// <summary>The footer's quick links (href, text): the last list of the footer grid (the contact list comes before it).</summary>
    private static List<(string Href, string Text)> QuickLinks(string html)
    {
        var start = html.IndexOf("<footer class=\"fl-footer\">", StringComparison.Ordinal);
        Assert.True(start >= 0, "no landing footer");
        var end = html.IndexOf("<div class=\"fl-copy\">", start, StringComparison.Ordinal);
        var grid = html[start..end];
        var title = grid.LastIndexOf("<h2 class=\"fl-foot-title\"", StringComparison.Ordinal);
        var ul = grid.LastIndexOf("<ul>", StringComparison.Ordinal);
        if (title < 0 || ul < title) return []; // no quick-links column (its <ul> follows its title)
        return Regex.Matches(grid[ul..], "<li><a href=\"([^\"]*)\"[^>]*>([^<]*)").Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();
    }

    private static string Pick(string? ar, string? en, bool english) => Bilingual.Pick(ar, en, english).Value;

    private Task<List<ContentItem>> RowsAsync() =>
        f.DbAsync(db => db.ContentItems.AsNoTracking().Where(i => i.Group == C.ForumFooterLinks).OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync());

    private Task<(string Ar, string? En)> KeyAsync(string key) =>
        f.DbAsync(async db =>
        {
            var row = await db.SiteContents.AsNoTracking().SingleAsync(s => s.SectionKey == key);
            return (row.ContentAr, row.ContentEn);
        });

    private Task EditAsync(Action<AppDbContext> change) =>
        f.DbAsync(async db => { change(db); return await db.SaveChangesAsync(); });

    private async Task<(HttpClient Client, string Token)> AdminAsync()
    {
        var client = await f.SignedInClientAsync();
        return (client, await client.GetTokenAsync("/Admin/ContentItems?group=" + C.ForumFooterLinks));
    }

    // ── 1. The migration copied the old keys; the footer shows the same links as before ──

    [Fact] // the list holds what the retired keys hold, in the footer's old order; the keys are out of the registry, still in the DB
    public async Task The_list_holds_the_values_of_the_retired_keys()
    {
        var expected = new List<(string, string?, string)>();
        foreach (var (key, target) in AlignForumFooterLinksAndPackagesEn.Links)
        {
            var (ar, en) = await KeyAsync(key);
            Assert.Null(ContentKeys.Find(key));
            if (ar.Trim() != "") expected.Add((ar.Trim(), string.IsNullOrWhiteSpace(en) ? null : en.Trim(), target)); // copied trimmed
        }
        var rows = await RowsAsync();
        Assert.Equal(expected, rows.Select(r => (r.TextAr, r.TextEn, r.LinkUrl!)).ToList());
        // The test database holds the migrations' values: four register tabs (page order; package: empty), the volunteers
        // and the videos.
        Assert.Equal(["#register-attend", "#register-exhibit", "#register-partner", "#register-startup", "#volunteer", "#videos"],
            rows.Select(r => r.LinkUrl!).ToArray());
        Assert.All(rows, r => Assert.True(r.IsActive));
        Assert.All(rows, r => Assert.True(ContentKeys.IsLandingLink(r.LinkUrl), r.LinkUrl));
    }

    [Theory] // ar + en: the footer shows each row whose own anchor is on the page, in order, with its text (English falls back)
    [InlineData("/forum")]
    [InlineData("/en/forum")]
    public async Task Footer_shows_the_same_quick_links_as_before(string path)
    {
        var english = path.StartsWith("/en", StringComparison.Ordinal);
        var html = await PageAsync(path);
        var expected = new List<(string, string)>();
        // The old footer's order: the register tabs in page order (ForumRegisterTabs.All), then the volunteers, the videos.
        var order = ForumRegisterTabs.All.Select(t => ($"forum_footer_link_{t.Key}", $"#register-{t.Key}"))
            .Append(("forum_footer_link_volunteer", "#volunteer")).Append(("forum_footer_link_videos", "#videos")).ToList();
        Assert.Equal(order, AlignForumFooterLinksAndPackagesEn.Links.ToList());
        foreach (var (key, target) in order)
        {
            var (ar, en) = await KeyAsync(key);
            // The old footer's rule: a register tab's link while that tab is on the page, #volunteer while its section is,
            // #videos while the editions show videos.
            if (ar.Trim() != "" && html.Contains($"id=\"{target[1..]}\"", StringComparison.Ordinal)) expected.Add((target, Pick(ar.Trim(), en?.Trim(), english)));
        }
        Assert.Equal(6, expected.Count); // every copied link is on the test page (the negative controls are in the tests below)
        Assert.Equal(expected, QuickLinks(html));
        if (english) Assert.Contains(("#register-attend", "Register to attend"), QuickLinks(html));
        else Assert.Contains(("#register-attend", "تسجيل الحضور"), QuickLinks(html));
    }

    // ── 2. Admin: add, delete, hidden targets, invalid targets ──

    [Fact] // a link added in the admin shows last in ar + en; an external one opens in a new tab; deleting it removes it
    public async Task A_link_added_in_the_admin_shows_and_deleting_it_removes_it()
    {
        var tag = Unique("fl")[..10];
        var (c, t) = await AdminAsync();
        var before = (await RowsAsync()).Count;
        var ids = new List<int>();
        try
        {
            foreach (var (ar, en, target) in new[] { ("أسئلة " + tag, "FAQ " + tag, "#faq"), ("خارجي " + tag, "Out " + tag, "https://example.com/" + tag) })
            {
                var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", C.ForumFooterLinks), ("TextAr", ar), ("TextEn", en), ("LinkUrl", target)));
                Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            }
            ids.AddRange(await f.DbAsync(db => db.ContentItems.Where(i => i.Group == C.ForumFooterLinks && i.TextAr.EndsWith(tag)).OrderBy(i => i.Id).Select(i => i.Id).ToListAsync()));
            Assert.Equal(2, ids.Count);

            foreach (var path in Paths)
            {
                var english = path.StartsWith("/en", StringComparison.Ordinal);
                var html = await PageAsync(path);
                var links = QuickLinks(html);
                Assert.Equal(before + 2, links.Count);
                Assert.Equal(("#faq", english ? "FAQ " + tag : "أسئلة " + tag), links[^2]);
                Assert.Equal(("https://example.com/" + tag, english ? "Out " + tag : "خارجي " + tag), links[^1]);
                Assert.Contains($"href=\"https://example.com/{tag}\" rel=\"noopener noreferrer\" target=\"_blank\"", html);
            }

            // Deleted through the admin: gone from both pages.
            foreach (var id in ids)
                Assert.Equal(HttpStatusCode.Redirect, (await c.PostAsync("/Admin/ContentItems/Delete", Form(t, ("id", id.ToString())))).StatusCode);
            foreach (var path in Paths)
            {
                var links = QuickLinks(await PageAsync(path));
                Assert.Equal(before, links.Count);
                Assert.DoesNotContain(links, l => l.Href == "#faq" || l.Text.EndsWith(tag, StringComparison.Ordinal));
            }
        }
        finally
        {
            await EditAsync(db => db.ContentItems.RemoveRange(db.ContentItems.Where(i => ids.Contains(i.Id))));
        }
    }

    [Fact] // a link to a hidden section, to a switched-off register tab (no fallback to #register) or a hidden row is not shown
    public async Task A_link_whose_target_is_not_on_the_page_is_hidden()
    {
        var row = new ContentItem { Group = C.ForumFooterLinks, TextAr = "الأسئلة QA", TextEn = "FAQ QA", LinkUrl = "#faq", SortOrder = 90, IsActive = true };
        await EditAsync(db => db.ContentItems.Add(row));
        var partner = ContentKeys.Register.Switch("partner");
        var on = await KeyAsync(partner);
        try
        {
            Assert.Contains(("#faq", "FAQ QA"), QuickLinks(await PageAsync("/en/forum")));   // positive control

            await EditAsync(db => db.PageSections.Single(s => s.PageKey == "forum" && s.SectionKey == "faq").IsVisible = false);
            await EditAsync(db => db.SiteContents.Single(s => s.SectionKey == partner).ContentAr = ContentKeys.Register.Off);
            await EditAsync(db => db.ContentItems.Single(i => i.Group == C.ForumFooterLinks && i.LinkUrl == "#volunteer").IsActive = false);
            foreach (var path in Paths)
            {
                var links = QuickLinks(await PageAsync(path));
                Assert.DoesNotContain(links, l => l.Href is "#faq" or "#register-partner" or "#register" or "#volunteer");
                Assert.Contains(links, l => l.Href == "#register-attend");
            }
        }
        finally
        {
            await EditAsync(db =>
            {
                db.PageSections.Single(s => s.PageKey == "forum" && s.SectionKey == "faq").IsVisible = true;
                db.SiteContents.Single(s => s.SectionKey == partner).ContentAr = on.Ar;
                db.ContentItems.Single(i => i.Group == C.ForumFooterLinks && i.LinkUrl == "#volunteer").IsActive = true;
                db.ContentItems.Remove(db.ContentItems.Single(i => i.Id == row.Id));
            });
        }
        var back = QuickLinks(await PageAsync("/forum"));
        Assert.Contains(back, l => l.Href == "#register-partner");
        Assert.Contains(back, l => l.Href == "#volunteer");
        Assert.DoesNotContain(back, l => l.Href == "#faq");
    }

    [Theory] // an unsafe or unknown target, or none, is refused; nothing is written
    [InlineData("javascript:alert(1)")]
    [InlineData("http://example.com")]
    [InlineData("#unknown")]
    [InlineData("")]
    public async Task An_invalid_target_is_refused(string target)
    {
        var (c, t) = await AdminAsync();
        var text = Unique("bad")[..16];
        var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", C.ForumFooterLinks), ("TextAr", text), ("LinkUrl", target)));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var page = WebUtility.HtmlDecode(await c.GetStringAsync(r.Headers.Location!.OriginalString));
        var field = Msg.Ar(MessageKeys.Fields.Target);
        Assert.Contains(target == "" ? Msg.Ar(MessageKeys.Required, field) : Msg.Ar(MessageKeys.AdminLanding.LinkInvalid, field), page);
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == text)));
    }

    [Fact] // admin both ways: anonymous is sent to the login page; a POST without the antiforgery token is refused
    public async Task The_list_is_admin_only()
    {
        var anon = await f.NewClient().GetAsync("/Admin/ContentItems?group=" + C.ForumFooterLinks);
        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.Contains("/Account/Login", anon.Headers.Location!.OriginalString);
        var text = Unique("anon")[..16];
        var post = await f.NewClient().PostAsync("/Admin/ContentItems/Create", Form(("Group", C.ForumFooterLinks), ("TextAr", text), ("LinkUrl", "#faq")));
        Assert.NotEqual(HttpStatusCode.OK, post.StatusCode);
        var signed = await f.SignedInClientAsync();
        var noToken = await signed.PostAsync("/Admin/ContentItems/Create", Form(("Group", C.ForumFooterLinks), ("TextAr", text), ("LinkUrl", "#faq")));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == text)));

        var page = WebUtility.HtmlDecode(await signed.GetStringAsync("/Admin/ContentItems?group=" + C.ForumFooterLinks));
        Assert.Contains("صفحة المنتدى — الفوتر — الروابط السريعة", page);
        Assert.Contains("الوجهة (#قسم أو مفتاح صفحة أو https://)", page);
        var editor = await signed.GetStringAsync("/Admin/Content/Edit?group=forum_landing");
        Assert.DoesNotContain("forum_footer_link_attend", editor);
        Assert.Contains(ContentKeys.Landing.FooterLinksTitle, editor);
    }
}

/// <summary>
/// F20 AlignForumFooterLinksAndPackagesEn on the local migration test database (MigrationTests.Database; the pattern of
/// ForumLandingV2MigrationTests): Up copies the footer keys and rewrites the English package bullets; a re-run changes
/// nothing; Down gives back the exact earlier state; Up again reaches the same state; an admin's edit survives both ways.
/// </summary>
[Collection("App")]
public class ForumFooterLinksMigrationTests
{
    private const string Bin = "COLLATE Latin1_General_100_BIN2";

    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_AlignForumFooterLinksAndPackagesEn", StringComparison.Ordinal));
        Assert.True(i > 0, "AlignForumFooterLinksAndPackagesEn not found");
        Assert.EndsWith("_AddForumLandingV2", all[i - 1]);
        return (all[i - 1], all[i]);
    }

    private static async Task<AppDbContext> AtBeforeAsync()
    {
        var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        await db.GetService<IMigrator>().MigrateAsync(Ids(db).Before);
        return db;
    }

    private static Task<int> Count(AppDbContext db, string sql, params object[] args) => db.Database.SqlQueryRaw<int>(sql, args).SingleAsync();

    private static Task<List<string>> Links(AppDbContext db) =>
        db.Database.SqlQueryRaw<string>(
            "SELECT CONCAT(SortOrder, N'|', TextAr, N'|', ISNULL(TextEn, N'-'), N'|', LinkUrl, N'|', IsActive) AS [Value] " +
            $"FROM ContentItems WHERE [Group] = '{AlignForumFooterLinksAndPackagesEn.Group}' ORDER BY SortOrder, Id").ToListAsync();

    private static Task<string?> Bullets(AppDbContext db, string textEn) =>
        db.Database.SqlQueryRaw<string?>("SELECT DescriptionEn AS [Value] FROM ContentItems WHERE [Group] = 'forum_packages' AND TextEn = {0}", textEn)
            .SingleAsync();

    private static Task<int> TableExists(AppDbContext db, string table) =>
        Count(db, "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name = {0}", table);

    private static readonly string[] FreshLinks =
    [
        "1|تسجيل الحضور|Register to attend|#register-attend|1",
        "2|حجز جناح|Book a booth|#register-exhibit|1",
        "3|الشراكات والرعاية|Partnerships & sponsorship|#register-partner|1",
        "4|مسابقة INNOVEST|INNOVEST Competition|#register-startup|1",
        "5|التطوع|Volunteering|#volunteer|1",
        "6|فيديوهات النسخ السابقة|Videos of past editions|#videos|1",
    ];

    [Fact] // fresh Up → the six links and the five English bullets; re-run → no change; Down → exact; Up again → the same
    public async Task Up_copies_and_rewrites_down_restores_exactly_and_up_again_is_the_same()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        foreach (var e in AlignForumFooterLinksAndPackagesEn.PackageEdits) Assert.Equal(e.Old, await Bullets(db, e.TextEn)); // V2's text, LF only
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var dumpBefore = await AdminControlMigrationTests.DumpAsync(db, columns);

        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(FreshLinks, await Links(db));
        foreach (var e in AlignForumFooterLinksAndPackagesEn.PackageEdits)
        {
            Assert.Equal(e.New, await Bullets(db, e.TextEn));
            Assert.Equal(e.Old.Contains("{(general admission)}"), e.New.Contains("{(general admission)}")); // the muted part kept
        }
        Assert.Equal(6, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AlignForumFooterLinksAndPackagesEn.LogTable}] WHERE [Step] = 'link'"));
        Assert.Equal(5, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AlignForumFooterLinksAndPackagesEn.LogTable}] WHERE [Step] LIKE 'package%'"));
        // The retired keys are untouched (still in the table, same values).
        foreach (var key in AlignForumFooterLinksAndPackagesEn.RetiredKeys)
            Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = {0}", key));

        var upColumns = await AdminControlMigrationTests.ColumnsAsync(db);
        var firstUp = await AdminControlMigrationTests.DumpAsync(db, upColumns, withoutIdsAndTimes: true);
        var exact = await AdminControlMigrationTests.DumpAsync(db, upColumns);
        foreach (var sql in AlignForumFooterLinksAndPackagesEn.UpSql()) await db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
        Assert.Equal(exact, await AdminControlMigrationTests.DumpAsync(db, upColumns));

        await db.GetService<IMigrator>().MigrateAsync(before);
        var dumpAfter = await AdminControlMigrationTests.DumpAsync(db, columns);
        foreach (var table in dumpBefore.Keys) Assert.True(dumpBefore[table] == dumpAfter[table], $"{table} differs after Down");
        Assert.Equal(0, await TableExists(db, AlignForumFooterLinksAndPackagesEn.LogTable));

        await db.GetService<IMigrator>().MigrateAsync(target);
        var secondUp = await AdminControlMigrationTests.DumpAsync(db, upColumns, withoutIdsAndTimes: true);
        // The log's RowId points at the re-inserted link rows, whose identity values are new: compare the log by its steps.
        foreach (var table in firstUp.Keys.Where(t => t != AlignForumFooterLinksAndPackagesEn.LogTable))
            Assert.True(firstUp[table] == secondUp[table], $"{table} differs after Up again");
        Assert.Equal(6, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AlignForumFooterLinksAndPackagesEn.LogTable}] WHERE [Step] = 'link'"));
        Assert.Equal(5, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AlignForumFooterLinksAndPackagesEn.LogTable}] WHERE [Step] LIKE 'package%'"));
    }

    [Fact] // admin edits: an edited bullet text is never overwritten (Up) nor reverted (Down); an empty label is not copied;
           // Down deletes only the copied rows; a non-empty list is not copied into again
    public async Task Admin_edits_survive_up_and_down()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var silver = AlignForumFooterLinksAndPackagesEn.PackageEdits.Single(e => e.TextEn == "Silver participation");
        var gold = AlignForumFooterLinksAndPackagesEn.PackageEdits.Single(e => e.TextEn == "Gold participation");
        var premium = AlignForumFooterLinksAndPackagesEn.PackageEdits.Single(e => e.TextEn == "Premium participation");
        // Before Up: the admin rewrote the silver bullets, emptied the exhibit link label, blanked the attend link's English
        // and padded the partner label with spaces (copied trimmed).
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE ContentItems SET DescriptionEn = N'Admin silver' WHERE [Group] = 'forum_packages' AND TextEn = N'Silver participation';" +
            "UPDATE SiteContents SET ContentAr = N'' WHERE SectionKey = 'forum_footer_link_exhibit';" +
            "UPDATE SiteContents SET ContentEn = N'   ' WHERE SectionKey = 'forum_footer_link_attend';" +
            "UPDATE SiteContents SET ContentAr = N'  الشراكات والرعاية ' WHERE SectionKey = 'forum_footer_link_partner';");

        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal("Admin silver", await Bullets(db, silver.TextEn));
        Assert.Equal(gold.New, await Bullets(db, gold.TextEn));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AlignForumFooterLinksAndPackagesEn.LogTable}] WHERE [Step] = 'package2'"));
        Assert.Equal(
            ["1|تسجيل الحضور|-|#register-attend|1", "2|الشراكات والرعاية|Partnerships & sponsorship|#register-partner|1",
             "3|مسابقة INNOVEST|INNOVEST Competition|#register-startup|1", "4|التطوع|Volunteering|#volunteer|1",
             "5|فيديوهات النسخ السابقة|Videos of past editions|#videos|1"],
            await Links(db));

        // After Up: the admin edits the gold bullets and adds a link.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE ContentItems SET DescriptionEn = N'Admin gold' WHERE [Group] = 'forum_packages' AND TextEn = N'Gold participation';" +
            $"INSERT INTO ContentItems ([Group], SortOrder, TextAr, LinkUrl, IsActive, CreatedAt) VALUES ('{AlignForumFooterLinksAndPackagesEn.Group}', 9, N'مضاف', N'#faq', 1, SYSUTCDATETIME());");

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal("Admin gold", await Bullets(db, gold.TextEn));          // an edited cell is not reverted
        Assert.Equal("Admin silver", await Bullets(db, silver.TextEn));
        Assert.Equal(premium.Old, await Bullets(db, premium.TextEn));        // an untouched one is
        Assert.Equal(["9|مضاف|-|#faq|1"], await Links(db));                   // only the copied rows leave (documented)
        Assert.Equal("", await db.Database.SqlQueryRaw<string>("SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = 'forum_footer_link_exhibit'").SingleAsync());
        Assert.Equal(1, await Count(db, $"SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = 'forum_footer_link_attend' AND ContentEn {Bin} = N'   '"));

        // Up again: the list is not empty, so nothing is copied; the bullets edit applies only to the untouched rows.
        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(["9|مضاف|-|#faq|1"], await Links(db));
        Assert.Equal("Admin gold", await Bullets(db, gold.TextEn));
        Assert.Equal(premium.New, await Bullets(db, premium.TextEn));
    }
}
