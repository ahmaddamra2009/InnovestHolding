using System.Net;
using System.Text.RegularExpressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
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
/// F19 (Anas): the forum landing's hero chips, hero buttons and header links are admin lists (forum_hero_chips,
/// forum_hero_buttons, forum_nav_links) instead of fixed SiteContents slots. Over HTTP, ar + en: the copied rows equal the old
/// keys and render as before (text, order, targets, the first button's style, the mobile bar, the final band); a row added
/// in the admin shows; a hidden or deleted row leaves; an empty chip is not drawn; an invalid target is refused; the register
/// forms' placeholders. Every test that changes shared content restores it in <c>finally</c> (one shared database).
/// </summary>
[Collection("App")]
public class ForumLandingListsTests(TestAppFactory f)
{
    private static readonly string[] Paths = ["/forum", "/en/forum"];

    private async Task<string> PageAsync(string path)
    {
        var r = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    private static string Between(string html, string start, string end)
    {
        var i = html.IndexOf(start, StringComparison.Ordinal);
        Assert.True(i >= 0, $"missing {start}");
        return html[i..html.IndexOf(end, i, StringComparison.Ordinal)];
    }

    private static List<(string Date, string Place)> Chips(string html) =>
        Regex.Matches(Between(html, "<section id=\"top\"", "</section>"),
                "<li class=\"fl-chip\">\\s*(?:<b[^>]*>([^<]*)</b>)?\\s*(?:<span[^>]*>([^<]*)</span>)?\\s*</li>")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList();

    /// <summary>The hero's buttons: (style, href, text).</summary>
    private static List<(string Style, string Href, string Text)> Buttons(string html) =>
        Regex.Matches(Between(html, "<section id=\"top\"", "</section>"), "<a class=\"fl-btn (fl-btn--[a-z]+)\" href=\"([^\"]*)\"[^>]*>([^<]*)")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value)).ToList();

    private static List<(string Href, string Text)> NavLinks(string html) =>
        html.Contains("<nav class=\"fl-nav-menu\"", StringComparison.Ordinal)
            ? Regex.Matches(Between(html, "<nav class=\"fl-nav-menu\"", "</nav>"), "<li><a href=\"([^\"]*)\"[^>]*>([^<]*)")
                .Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToList()
            : [];

    private static List<string> Hrefs(string fragment) =>
        Regex.Matches(fragment, "href=\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToList();

    private static string Pick(string? ar, string? en, bool english) => Bilingual.Pick(ar, en, english).Value;

    private Task<List<ContentItem>> RowsAsync(string group) =>
        f.DbAsync(db => db.ContentItems.AsNoTracking().Where(i => i.Group == group).OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync());

    private Task<(string Ar, string? En)> KeyAsync(string key) =>
        f.DbAsync(async db =>
        {
            var row = await db.SiteContents.AsNoTracking().SingleAsync(s => s.SectionKey == key);
            return (row.ContentAr, row.ContentEn);
        });

    private async Task<(HttpClient Client, string Token)> AdminAsync(string group)
    {
        var client = await f.SignedInClientAsync();
        return (client, await client.GetTokenAsync("/Admin/ContentItems?group=" + group));
    }

    /// <summary>Changes rows through the app's context (the save interceptor drops the snapshot).</summary>
    private Task EditAsync(Action<AppDbContext> change) =>
        f.DbAsync(async db => { change(db); return await db.SaveChangesAsync(); });

    private Task DeleteAsync(params int[] ids) =>
        f.DbAsync(async db => { db.ContentItems.RemoveRange(await db.ContentItems.Where(i => ids.Contains(i.Id)).ToListAsync()); return await db.SaveChangesAsync(); });

    // ── 1. The migration copied the old slots; the page renders them as before ──

    [Fact] // the three lists hold exactly what the retired keys held (after AddForumLandingV2's text edits)
    public async Task The_lists_hold_the_values_of_the_retired_keys()
    {
        var chips = await RowsAsync(C.ForumHeroChips);
        var expectedChips = new List<(string, string?, string?, string?)>();
        for (var n = 1; n <= 2; n++)
        {
            var (dateAr, dateEn) = await KeyAsync($"forum_hero_chip{n}_date");
            var (placeAr, placeEn) = await KeyAsync($"forum_hero_chip{n}_place");
            Assert.NotEqual("", dateAr); // the test database holds the migrations' values: both chips have a date
            expectedChips.Add((dateAr, dateEn, placeAr, placeEn));
        }
        Assert.Equal(expectedChips, chips.Select(c => (c.TextAr, c.TextEn, c.KickerAr, c.KickerEn)).ToList());

        var buttons = await RowsAsync(C.ForumHeroButtons);
        var expectedButtons = new List<(string, string?, string?)>();
        for (var n = 1; n <= 3; n++)
        {
            var (labelAr, labelEn) = await KeyAsync($"forum_hero_cta{n}_label");
            expectedButtons.Add((labelAr, labelEn, (await KeyAsync($"forum_hero_cta{n}_link")).Ar));
        }
        Assert.Equal(expectedButtons, buttons.Select(b => (b.TextAr, b.TextEn, b.LinkUrl)).ToList());
        Assert.Equal(["#register-attend", "#register-exhibit", "#register-partner"], buttons.Select(b => b.LinkUrl!).ToArray());

        var links = await RowsAsync(C.ForumNavLinks);
        Assert.Equal(["#about", "#editions", "#program", "#packages", "#exhibit", "#startups", "#partners", "#faq"], links.Select(l => l.LinkUrl!).ToArray());
        foreach (var l in links.Where(l => l.LinkUrl is not ("#editions" or "#packages")))
        {
            var (ar, en) = await KeyAsync("forum_nav_label_" + l.LinkUrl![1..]);
            Assert.Equal((ar, en), (l.TextAr, l.TextEn));
        }
        Assert.Equal(("النسخ السابقة", "Past editions"), links.Where(l => l.LinkUrl == "#editions").Select(l => (l.TextAr, l.TextEn)).Single());
        Assert.Equal(("الباقات", "Packages"), links.Where(l => l.LinkUrl == "#packages").Select(l => (l.TextAr, l.TextEn)).Single());
        Assert.Equal("المسابقة", links.Single(l => l.LinkUrl == "#startups").TextAr); // the V2 text edit ran before the copy
        Assert.All(chips.Concat(buttons).Concat(links), r => Assert.True(r.IsActive));

        // The retired keys are out of the registry (no admin field) but still in the database.
        foreach (var key in AddForumLandingV2.RetiredKeys)
        {
            Assert.Null(ContentKeys.Find(key));
            await KeyAsync(key);
        }
    }

    [Theory]
    [InlineData("/forum")]
    [InlineData("/en/forum")]
    public async Task Default_render_shows_the_rows_in_order_with_the_old_texts_targets_and_styles(string path)
    {
        var english = path.StartsWith("/en", StringComparison.Ordinal);
        var html = await PageAsync(path);

        var chips = await RowsAsync(C.ForumHeroChips);
        Assert.Equal(chips.Select(c => (Pick(c.TextAr, c.TextEn, english), Pick(c.KickerAr, c.KickerEn, english))).ToList(), Chips(html));

        var buttons = await RowsAsync(C.ForumHeroButtons);
        var shown = Buttons(html);
        Assert.Equal(buttons.Select(b => (b.LinkUrl!, Pick(b.TextAr, b.TextEn, english))).ToList(), shown.Select(b => (b.Href, b.Text)).ToList());
        Assert.Equal(["fl-btn--gold", "fl-btn--ghost", "fl-btn--ghost"], shown.Select(b => b.Style).ToArray()); // the first is the primary
        // The mobile bar: the first two buttons; the final band: all of them.
        Assert.Equal(buttons.Take(2).Select(b => b.LinkUrl!).ToList(), Hrefs(Between(html, "<div class=\"fl-sticky\"", "</div>")));
        Assert.Equal(buttons.Select(b => b.LinkUrl!).ToList(), Hrefs(Between(html, "<section id=\"final\"", "</section>")));

        // The header: every row whose section is on the page, in the list's order.
        var links = await RowsAsync(C.ForumNavLinks);
        var expected = links.Where(l => html.Contains($"<section id=\"{l.LinkUrl![1..]}\"", StringComparison.Ordinal))
            .Select(l => (l.LinkUrl!, Pick(l.TextAr, l.TextEn, english))).ToList();
        Assert.True(expected.Count >= 6, string.Join(" ", expected));
        Assert.Equal(expected, NavLinks(html));
    }

    // ── 2. Adding rows ──

    [Fact] // a 3rd chip, a 4th button (external) and a 9th header link added in the admin show in ar + en, last
    public async Task Rows_added_in_the_admin_show_in_both_languages()
    {
        var tag = Unique("l")[..10];
        var ids = new List<int>();
        try
        {
            var (c, t) = await AdminAsync(C.ForumHeroChips);
            async Task Create(params (string, string)[] fields)
            {
                var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, fields));
                Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            }
            await Create(("Group", C.ForumHeroChips), ("TextAr", "شارة " + tag), ("TextEn", "Chip " + tag), ("KickerAr", "مكان " + tag), ("KickerEn", "Place " + tag));
            await Create(("Group", C.ForumHeroButtons), ("TextAr", "زر " + tag), ("TextEn", "Button " + tag), ("LinkUrl", "https://example.com/" + tag));
            await Create(("Group", C.ForumNavLinks), ("TextAr", "رابط " + tag), ("TextEn", "Link " + tag), ("LinkUrl", "#venues"));
            ids.AddRange(await f.DbAsync(db => db.ContentItems.Where(i => i.TextAr.EndsWith(tag)).Select(i => i.Id).ToListAsync()));
            Assert.Equal(3, ids.Count);

            foreach (var path in Paths)
            {
                var english = path.StartsWith("/en", StringComparison.Ordinal);
                var html = await PageAsync(path);
                Assert.Equal(3, Chips(html).Count);
                Assert.Equal(english ? ("Chip " + tag, "Place " + tag) : ("شارة " + tag, "مكان " + tag), Chips(html)[^1]);
                var buttons = Buttons(html);
                Assert.Equal(4, buttons.Count);
                Assert.Equal(("fl-btn--ghost", "https://example.com/" + tag, english ? "Button " + tag : "زر " + tag), buttons[^1]);
                Assert.Matches($"href=\"https://example.com/{tag}\" rel=\"noopener noreferrer\" target=\"_blank\"", html);
                Assert.Equal(4, Hrefs(Between(html, "<section id=\"final\"", "</section>")).Count);   // the final band repeats them
                Assert.Equal(2, Hrefs(Between(html, "<div class=\"fl-sticky\"", "</div>")).Count);   // the mobile bar keeps two
                Assert.Equal(("#venues", english ? "Link " + tag : "رابط " + tag), NavLinks(html)[^1]);
            }
        }
        finally
        {
            await DeleteAsync([.. ids]);
        }
        Assert.Equal(2, Chips(await PageAsync("/forum")).Count);
    }

    // ── 3. Hiding and removing ──

    [Fact] // a hidden button / link leaves (the next button becomes the primary and the mobile bar's first); a deleted chip
           // leaves; a chip with no text is not drawn; a link to a hidden section is not shown
    public async Task Hidden_deleted_and_empty_rows_leave_the_page()
    {
        var buttons = await RowsAsync(C.ForumHeroButtons);
        var links = await RowsAsync(C.ForumNavLinks);
        var chips = await RowsAsync(C.ForumHeroChips);
        var first = buttons[0];
        var faq = links.Single(l => l.LinkUrl == "#faq");
        // The deleted chip is one this test adds: deleting a seeded row and re-adding it would give it a new Id, and the
        // fresh-vs-upgraded comparison (MigrationTests) orders rows by Id.
        var deleted = new ContentItem { Group = C.ForumHeroChips, TextAr = "شارة QA", TextEn = "QA chip", SortOrder = 98, IsActive = true };
        await EditAsync(db => db.ContentItems.Add(deleted));
        int? emptyId = null;
        try
        {
            // Hide the first button through the admin's Update form (IsActive not posted = hidden).
            var (c, t) = await AdminAsync(C.ForumHeroButtons);
            var r = await c.PostAsync("/Admin/ContentItems/Update", Form(t, ("Id", first.Id.ToString()), ("Group", C.ForumHeroButtons),
                ("TextAr", first.TextAr), ("TextEn", first.TextEn ?? ""), ("LinkUrl", first.LinkUrl!), ("SortOrder", first.SortOrder.ToString())));
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.False(await f.DbAsync(db => db.ContentItems.Where(i => i.Id == first.Id).Select(i => i.IsActive).SingleAsync()));
            // Delete the first chip through the admin.
            Assert.Equal(HttpStatusCode.Redirect, (await c.PostAsync("/Admin/ContentItems/Delete", Form(t, ("id", deleted.Id.ToString())))).StatusCode);
            // Hide the FAQ link; add a chip with no text in either language (only the database can hold one).
            await EditAsync(db => db.ContentItems.Single(i => i.Id == faq.Id).IsActive = false);
            var empty = new ContentItem { Group = C.ForumHeroChips, TextAr = "", SortOrder = 99, IsActive = true };
            await EditAsync(db => db.ContentItems.Add(empty));
            emptyId = empty.Id;

            foreach (var path in Paths)
            {
                var html = await PageAsync(path);
                var shown = Buttons(html);
                Assert.Equal(buttons.Skip(1).Select(b => b.LinkUrl!).ToList(), shown.Select(b => b.Href).ToList());
                Assert.Equal("fl-btn--gold", shown[0].Style);                                   // the second is now the primary
                Assert.Equal(buttons.Skip(1).Take(2).Select(b => b.LinkUrl!).ToList(), Hrefs(Between(html, "<div class=\"fl-sticky\"", "</div>")));
                Assert.Equal(chips.Count, Chips(html).Count);                                  // the added chip deleted, empty not drawn
                Assert.DoesNotContain(NavLinks(html), l => l.Href == "#faq");
                Assert.Contains("<section id=\"faq\"", html);                                   // the section itself stays
            }

            // A link to a hidden section is not shown (and comes back with it).
            await EditAsync(db => db.PageSections.Single(s => s.PageKey == "forum" && s.SectionKey == "exhibit").IsVisible = false);
            try
            {
                Assert.DoesNotContain(NavLinks(await PageAsync("/en/forum")), l => l.Href == "#exhibit");
            }
            finally
            {
                await EditAsync(db => db.PageSections.Single(s => s.PageKey == "forum" && s.SectionKey == "exhibit").IsVisible = true);
            }
            Assert.Contains(NavLinks(await PageAsync("/en/forum")), l => l.Href == "#exhibit");
        }
        finally
        {
            await EditAsync(db =>
            {
                db.ContentItems.Single(i => i.Id == first.Id).IsActive = true;
                db.ContentItems.Single(i => i.Id == faq.Id).IsActive = true;
                if (emptyId is { } id) db.ContentItems.Remove(db.ContentItems.Single(i => i.Id == id));
                if (db.ContentItems.SingleOrDefault(i => i.Id == deleted.Id) is { } left) db.ContentItems.Remove(left);
            });
        }
        var back = await PageAsync("/forum");
        Assert.Equal(chips.Count, Chips(back).Count);
        Assert.Equal(buttons.Count, Buttons(back).Count);
        Assert.Contains(NavLinks(back), l => l.Href == "#faq");
    }

    // ── 4. Validation and authorization ──

    [Theory] // an unsafe or unknown target, or none, is refused; nothing is written
    [InlineData(C.ForumHeroButtons, "javascript:alert(1)")]
    [InlineData(C.ForumHeroButtons, "http://example.com")]
    [InlineData(C.ForumHeroButtons, "#unknown")]
    [InlineData(C.ForumHeroButtons, "")]
    [InlineData(C.ForumNavLinks, "https://exa mple.com")]
    [InlineData(C.ForumNavLinks, "no.such.page")]
    [InlineData(C.ForumNavLinks, "")]
    public async Task An_invalid_target_is_refused(string group, string target)
    {
        var (c, t) = await AdminAsync(group);
        var text = Unique("bad")[..16];
        var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", group), ("TextAr", text), ("LinkUrl", target)));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var page = WebUtility.HtmlDecode(await c.GetStringAsync(r.Headers.Location!.OriginalString));
        var field = Msg.Ar(MessageKeys.Fields.Target);
        Assert.Contains(target == "" ? Msg.Ar(MessageKeys.Required, field) : Msg.Ar(MessageKeys.AdminLanding.LinkInvalid, field), page);
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == text)));
    }

    /// <summary>The value attribute of the input with that id (null: no such input).</summary>
    private static string? InputValue(string html, string id) =>
        Regex.Match(html, $"<input[^>]*\\bid=\"{Regex.Escape(id)}\"[^>]*>") is { Success: true } tag
            ? WebUtility.HtmlDecode(Regex.Match(tag.Value, "\\bvalue=\"([^\"]*)\"").Groups[1].Value) : null;

    [Fact] // F19 QA: a refused add or update comes back with what was typed (once; through the PRG redirect), nothing saved
    public async Task A_refused_form_keeps_the_typed_values()
    {
        var (c, t) = await AdminAsync(C.ForumNavLinks);
        var text = Unique("keep")[..16];
        const string bad = "javascript:alert(1)";
        var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", C.ForumNavLinks), ("TextAr", text), ("TextEn", "Kept EN"),
            ("LinkUrl", bad)));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var page = await c.GetStringAsync(r.Headers.Location!.OriginalString);
        Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.LinkInvalid, Msg.Ar(MessageKeys.Fields.Target)), WebUtility.HtmlDecode(page));
        Assert.Equal((text, "Kept EN", bad), (InputValue(page, "new-TextAr"), InputValue(page, "new-TextEn"), InputValue(page, "new-target")));
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == text)));
        // Shown once: the next visit has an empty add form again.
        var again = await c.GetStringAsync(r.Headers.Location!.OriginalString);
        Assert.Equal(("", ""), (InputValue(again, "new-TextAr"), InputValue(again, "new-target")));

        // An update of a row: that row's form shows the typed values, the stored row is unchanged.
        var row = await f.DbAsync(db => db.ContentItems.AsNoTracking().Where(i => i.Group == C.ForumNavLinks).OrderBy(i => i.Id).FirstAsync());
        var u = await c.PostAsync("/Admin/ContentItems/Update", Form(t, ("Id", row.Id.ToString()), ("Group", C.ForumNavLinks),
            ("TextAr", text), ("LinkUrl", bad), ("SortOrder", "7"), ("IsActive", "true")));
        Assert.Equal(HttpStatusCode.Redirect, u.StatusCode);
        var edited = await c.GetStringAsync(u.Headers.Location!.OriginalString);
        Assert.Equal((text, bad, "7"), (InputValue(edited, $"i{row.Id}-TextAr"), InputValue(edited, $"i{row.Id}-target"), InputValue(edited, $"i{row.Id}-order")));
        Assert.Equal("", InputValue(edited, "new-TextAr"));
        var stored = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.Id == row.Id));
        Assert.Equal((row.TextAr, row.LinkUrl, row.SortOrder), (stored.TextAr, stored.LinkUrl, stored.SortOrder));
        Assert.Equal(row.TextAr, InputValue(await c.GetStringAsync(u.Headers.Location!.OriginalString), $"i{row.Id}-TextAr"));
    }

    [Fact] // a button's text: required with a section or an https address, optional with a page key (the page's title shows)
    public async Task A_button_text_may_be_empty_only_with_a_page_key()
    {
        var (c, t) = await AdminAsync(C.ForumHeroButtons);
        var before = await f.DbAsync(db => db.ContentItems.CountAsync(i => i.Group == C.ForumHeroButtons));
        foreach (var target in new[] { "#venues", "https://example.com/x" })
        {
            var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", C.ForumHeroButtons), ("TextAr", ""), ("LinkUrl", target)));
            Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.LinkTextRequired), WebUtility.HtmlDecode(await c.GetStringAsync(r.Headers.Location!.OriginalString)));
        }
        Assert.Equal(before, await f.DbAsync(db => db.ContentItems.CountAsync(i => i.Group == C.ForumHeroButtons)));
        // A header link always needs its text.
        var links = await f.DbAsync(db => db.ContentItems.CountAsync(i => i.Group == C.ForumNavLinks));
        await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", C.ForumNavLinks), ("TextAr", ""), ("LinkUrl", "forum.partners")));
        Assert.Equal(links, await f.DbAsync(db => db.ContentItems.CountAsync(i => i.Group == C.ForumNavLinks)));

        // Positive control: a page key with no text is saved and shows the page's title in each language.
        var ok = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", C.ForumHeroButtons), ("TextAr", ""), ("LinkUrl", "forum")));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        var row = await f.DbAsync(db => db.ContentItems.AsNoTracking().Where(i => i.Group == C.ForumHeroButtons).OrderByDescending(i => i.Id).FirstAsync());
        try
        {
            Assert.Equal(("", "forum"), (row.TextAr, row.LinkUrl));
            var page = await f.DbAsync(db => db.Pages.AsNoTracking().SingleAsync(p => p.Key == "forum"));
            var ar = Buttons(await PageAsync("/forum"))[^1];
            Assert.Equal(("/forum", page.TitleAr), (ar.Href, ar.Text));
            var en = Buttons(await PageAsync("/en/forum"))[^1];
            Assert.Equal(("/en/forum", Pick(page.TitleAr, page.TitleEn, true)), (en.Href, en.Text));
        }
        finally
        {
            await DeleteAsync(row.Id);
        }
    }

    [Fact] // admin both ways: anonymous is sent to the login page; a POST without the antiforgery token is refused
    public async Task The_lists_are_admin_only()
    {
        var anon = await f.NewClient().GetAsync("/Admin/ContentItems?group=" + C.ForumNavLinks);
        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.Contains("/Account/Login", anon.Headers.Location!.OriginalString);
        var text = Unique("anon")[..16];
        var post = await f.NewClient().PostAsync("/Admin/ContentItems/Create", Form(("Group", C.ForumNavLinks), ("TextAr", text), ("LinkUrl", "#faq")));
        Assert.NotEqual(HttpStatusCode.OK, post.StatusCode);
        var signed = await f.SignedInClientAsync();
        var noToken = await signed.PostAsync("/Admin/ContentItems/Create", Form(("Group", C.ForumNavLinks), ("TextAr", text), ("LinkUrl", "#faq")));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == text)));

        // Signed in: the three lists under «القوائم», with the target field and its hint; the old fields are gone.
        var page = WebUtility.HtmlDecode(await signed.GetStringAsync("/Admin/ContentItems?group=" + C.ForumHeroButtons));
        Assert.Contains("صفحة المنتدى — شارات الواجهة", page);
        Assert.Contains("صفحة المنتدى — أزرار الواجهة", page);
        Assert.Contains("صفحة المنتدى — روابط القائمة العلوية", page);
        Assert.Contains("الوجهة (#قسم أو مفتاح صفحة أو https://)", page);
        var editor = await signed.GetStringAsync("/Admin/Content/Edit?group=forum_landing");
        Assert.DoesNotContain("forum_hero_cta1_link", editor);
        Assert.DoesNotContain("forum_hero_chip1_date", editor);
        Assert.DoesNotContain("forum_nav_label_about", editor);
        Assert.Contains(ContentKeys.Register.PhonePlaceholder, editor);
    }

    // ── 5. The register forms' placeholders ──

    [Fact] // empty = "+20" / "https://"; an admin value replaces it in both languages
    public async Task Register_placeholders_come_from_the_register_card()
    {
        var html = await PageAsync("/forum");
        Assert.Contains("placeholder=\"+20\"", html);
        Assert.Contains("placeholder=\"https://\"", html);
        try
        {
            await EditAsync(db =>
            {
                db.SiteContents.Single(s => s.SectionKey == ContentKeys.Register.PhonePlaceholder).ContentAr = "+971 50";
                db.SiteContents.Single(s => s.SectionKey == ContentKeys.Register.UrlPlaceholder).ContentAr = "https://example.org";
            });
            foreach (var path in Paths)
            {
                var page = await PageAsync(path);
                Assert.Contains("placeholder=\"+971 50\"", page);
                Assert.DoesNotContain("placeholder=\"+20\"", page);
                Assert.Contains("placeholder=\"https://example.org\"", page);
            }
        }
        finally
        {
            await EditAsync(db =>
            {
                db.SiteContents.Single(s => s.SectionKey == ContentKeys.Register.PhonePlaceholder).ContentAr = "";
                db.SiteContents.Single(s => s.SectionKey == ContentKeys.Register.UrlPlaceholder).ContentAr = "";
            });
        }
    }
}

/// <summary>
/// F19: AddForumLandingV2's copy of the hero/header slots on the local migration test database (MigrationTests.Database):
/// the values an admin had saved are what is copied, an empty slot is skipped, the header follows the page order, a re-run
/// adds nothing, Down removes the rows and leaves the old keys as they were, Up again copies the same rows.
/// </summary>
[Collection("App")]
public class ForumLandingListsMigrationTests
{
    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_AddForumLandingV2", StringComparison.Ordinal));
        Assert.True(i > 0, "AddForumLandingV2 not found");
        return (all[i - 1], all[i]);
    }

    private static Task<string?> Content(AppDbContext db, string key) =>
        db.Database.SqlQueryRaw<string?>("SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = {0}", key).SingleOrDefaultAsync();

    private static Task<List<string>> Rows(AppDbContext db, string group) =>
        db.Database.SqlQueryRaw<string>(
            "SELECT CONCAT(TextAr, N'|', ISNULL(TextEn, N'-'), N'|', ISNULL(KickerAr, N'-'), N'|', ISNULL(LinkUrl, N'-'), N'|', IsActive) AS [Value] " +
            "FROM ContentItems WHERE [Group] = {0} ORDER BY SortOrder, Id", group).ToListAsync();

    [Fact]
    public async Task Up_copies_the_admins_values_skips_empty_slots_and_down_leaves_the_old_keys()
    {
        await using var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        var (before, target) = Ids(db);
        await db.GetService<IMigrator>().MigrateAsync(before);

        // The admin's state before the deploy: edited texts, an emptied button target and FAQ label, a chip with a place
        // but no date, and the programme moved before the overview.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE SiteContents SET ContentAr = N'تاريخ المشرف', ContentEn = N'Admin date' WHERE SectionKey = 'forum_hero_chip1_date';" +
            "UPDATE SiteContents SET ContentAr = N'' WHERE SectionKey = 'forum_hero_chip2_date';" +
            "UPDATE SiteContents SET ContentAr = N'زر المشرف', ContentEn = NULL WHERE SectionKey = 'forum_hero_cta2_label';" +
            "UPDATE SiteContents SET ContentAr = N'  forum.partners ' WHERE SectionKey = 'forum_hero_cta2_link';" +
            "UPDATE SiteContents SET ContentAr = N'' WHERE SectionKey = 'forum_hero_cta3_link';" +
            "UPDATE SiteContents SET ContentAr = N'' WHERE SectionKey = 'forum_nav_label_faq';" +
            "UPDATE SiteContents SET ContentEn = N'About us' WHERE SectionKey = 'forum_nav_label_about';" +
            "UPDATE PageSections SET SortOrder = 119 WHERE PageKey = 'forum' AND SectionKey = 'program';");
        var place2 = await Content(db, "forum_hero_chip2_place");
        var place1 = await Content(db, "forum_hero_chip1_place");
        var label1 = await Content(db, "forum_hero_cta1_label");

        await db.GetService<IMigrator>().MigrateAsync(target);
        var chips = await Rows(db, C.ForumHeroChips);
        // Chip 2 had no date: its place (after V2's venue edit) is its text.
        var edited = AddForumLandingV2.Edits.Single(e => e.Filter == "SectionKey = N'forum_hero_chip2_place'" && e.Column == "ContentAr");
        Assert.Equal(edited.Old, place2);
        Assert.Equal([$"تاريخ المشرف|Admin date|{place1}|-|1", $"{edited.New}|Cairo International Exhibition & Convention Centre|-|-|1"], chips);
        Assert.Equal([$"{label1}|Register to attend|-|#register-attend|1", "زر المشرف|-|-|forum.partners|1"], await Rows(db, C.ForumHeroButtons));
        var links = await Rows(db, C.ForumNavLinks);
        Assert.Equal(["#program", "#about", "#editions", "#packages", "#exhibit", "#startups", "#partners"], links.Select(l => l.Split('|')[3]).ToArray());
        Assert.Equal("عن المنتدى|About us|-|#about|1", links[1]);
        Assert.Equal("المسابقة|Competition|-|#startups|1", links[5]);

        // A re-run of the data steps adds nothing.
        foreach (var sql in AddForumLandingV2.CopySql()) await db.Database.ExecuteSqlRawAsync(sql);
        Assert.Equal(chips, await Rows(db, C.ForumHeroChips));
        Assert.Equal(7, (await Rows(db, C.ForumNavLinks)).Count);

        // Down: the rows (and an admin-added one) leave; the old keys keep the admin's values.
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO ContentItems ([Group], SortOrder, TextAr, LinkUrl, IsActive, CreatedAt) VALUES ('forum_nav_links', 50, N'مضاف', N'#venues', 1, SYSUTCDATETIME());");
        await db.GetService<IMigrator>().MigrateAsync(before);
        foreach (var group in AddForumLandingV2.CopiedLists) Assert.Empty(await Rows(db, group));
        Assert.Equal("تاريخ المشرف", await Content(db, "forum_hero_chip1_date"));
        Assert.Equal("زر المشرف", await Content(db, "forum_hero_cta2_label"));
        Assert.Equal("", await Content(db, "forum_nav_label_faq"));
        Assert.Equal(place2, await Content(db, "forum_hero_chip2_place"));   // V2's edit undone

        // Up again: the same rows.
        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal(chips, await Rows(db, C.ForumHeroChips));
        Assert.Equal(links, await Rows(db, C.ForumNavLinks));
    }
}
