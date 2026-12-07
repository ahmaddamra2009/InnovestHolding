using System.Net;
using System.Text.RegularExpressions;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Migrations;
using Microsoft.EntityFrameworkCore;
using static InnovestHolding.Tests.TestHelpers;

namespace InnovestHolding.Tests;

/// <summary>
/// F18 — /forum and /en/forum have the reference landing's own header and footer: the site header, breadcrumb, unit tabs,
/// section sub-nav and site footer are gone there (and only there); the footer's texts, contacts and quick links come from
/// SiteContents (AddForumLandingFooter; F20: the quick links from the list forum_footer_links) in the page language and are
/// admin-editable; the legacy blocks are not rendered.
/// Tests that change shared content restore it in <c>finally</c> (the App collection shares one database).
/// </summary>
[Collection("App")]
public class ForumLandingShellTests(TestAppFactory f)
{
    private static readonly System.Text.Encodings.Web.HtmlEncoder Encoder =
        System.Text.Encodings.Web.HtmlEncoder.Create(System.Text.Unicode.UnicodeRanges.All);

    private static string Enc(string value) => Encoder.Encode(value);

    private async Task<string> PageAsync(string path)
    {
        var r = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    private static string Between(string html, string start, string end)
    {
        var i = html.IndexOf(start, StringComparison.Ordinal);
        Assert.True(i >= 0, $"missing {start}");
        return html[i..html.IndexOf(end, i, StringComparison.Ordinal)];
    }

    private Task<(string Ar, string? En)> RowAsync(string key) =>
        f.DbAsync(db => db.SiteContents.AsNoTracking().Where(s => s.SectionKey == key).Select(s => new ValueTuple<string, string?>(s.ContentAr, s.ContentEn)).SingleAsync());

    private Task SetAsync(string key, string ar, string? en) => f.DbAsync(async db =>
    {
        var row = await db.SiteContents.SingleAsync(s => s.SectionKey == key);
        row.ContentAr = ar;
        row.ContentEn = en;
        return await db.SaveChangesAsync();
    });

    [Theory]
    [InlineData("/forum", "/en/forum")]
    [InlineData("/en/forum", "/forum")]
    public async Task Landing_has_its_own_header_and_footer_and_none_of_the_site_shell(string path, string other)
    {
        var html = await PageAsync(path);
        Assert.Contains("<header class=\"fl-header\" id=\"fl-header\">", html);
        Assert.Contains("<footer class=\"fl-footer\">", html);
        Assert.Contains("class=\"skip-link\" href=\"#main\"", html);
        Assert.Contains("/css/forum-shell.css", html);
        Assert.Matches("<noscript><link rel=\"stylesheet\" href=\"/css/forum-shell-nojs\\.css\\?v=[^\"]+\"></noscript>", html);
        Assert.Contains("https://fonts.googleapis.com/css2?family=Cairo:wght@900&display=swap", html); // this page only
        Assert.DoesNotContain("id=\"main-header\"", html);
        Assert.DoesNotContain("id=\"mobile-nav-drawer\"", html);
        Assert.DoesNotContain("class=\"breadcrumb\"", html);
        Assert.DoesNotContain("unit-tabs", html);
        Assert.DoesNotContain("fl-subnav", html);
        Assert.DoesNotContain("class=\"site-footer\"", html);
        Assert.Contains("class=\"has-own-header theme-forum\"", html);

        var header = Between(html, "<header class=\"fl-header\"", "</header>");
        // The section links (sub-nav labels from the DB), the button to the register section, the language switch, the menu button.
        foreach (var anchor in new[] { "about", "program", "exhibit", "startups", "partners", "faq" })
            Assert.Contains($"href=\"#{anchor}\"", header);
        Assert.Contains("class=\"fl-btn fl-btn--red fl-nav-cta\" href=\"#register\"", header);
        Assert.Contains($"class=\"fl-lang\" id=\"lang-switch\" href=\"{other}\"", header);
        Assert.Contains("class=\"fl-menu-btn\"", header);
        Assert.Contains("aria-expanded=\"false\" aria-controls=\"fl-menu\"", header);
        Assert.Contains("id=\"fl-menu\"", header);
        Assert.Contains("<a class=\"fl-brand\" href=\"#top\">", header); // the brand returns to the hero; its name is its text
        Assert.Matches("<img src=\"[^\"]+\\?v=[^\"]+\" alt=\"\"", header);           // the bundled mark, versioned
        var english = path.StartsWith("/en", StringComparison.Ordinal);
        var kicker = await RowAsync(ContentKeys.Landing.HeroKicker);
        Assert.Contains(Enc(english ? kicker.En! : kicker.Ar), header);
        var cta = await RowAsync(ContentKeys.Landing.NavCtaLabel);
        Assert.Contains(Enc(english && !string.IsNullOrEmpty(cta.En) ? cta.En : cta.Ar), header);
    }

    [Theory] // F18 QA: the hero's forum mark is the header's versioned URL, one download, not a second unversioned one
    [InlineData("/forum")]
    [InlineData("/en/forum")]
    public async Task Hero_logo_uses_the_versioned_symbol_like_the_header(string path)
    {
        var html = await PageAsync(path);
        var hero = Regex.Match(html, "<img class=\"fl-hero-logo\" src=\"([^\"]+)\"");
        Assert.True(hero.Success, "hero logo not found");
        Assert.Matches("^/assets/forum/forum-symbol-80h\\.png\\?v=[^\"]+$", hero.Groups[1].Value);
        Assert.Contains("src=\"" + hero.Groups[1].Value + "\"", Between(html, "<header class=\"fl-header\"", "</header>"));
    }

    [Theory]
    [InlineData("/forum/events")]
    [InlineData("/en/forum/partners")]
    [InlineData("/")]
    public async Task Other_pages_keep_the_site_shell(string path)
    {
        var html = await PageAsync(path);
        Assert.Contains("<header id=\"main-header\"", html);
        Assert.Contains("<footer class=\"site-footer\">", html);
        Assert.DoesNotContain("fl-header", html);
        Assert.DoesNotContain("fl-footer", html);
        Assert.DoesNotContain("forum-shell.css", html);
        Assert.DoesNotContain("wght@900", html);   // Cairo 900 is the landing's alone
        if (path.Contains("/forum/", StringComparison.Ordinal))
        {
            Assert.Contains("class=\"unit-tabs\"", html);
            Assert.Contains("class=\"breadcrumb\"", html);
        }
    }

    [Theory]
    [InlineData("/forum", false)]
    [InlineData("/en/forum", true)]
    public async Task Footer_renders_its_database_texts_in_the_page_language(string path, bool english)
    {
        var footer = Between(await PageAsync(path), "<footer class=\"fl-footer\">", "</footer>");
        foreach (var row in AddForumLandingFooter.NewKeys)
        {
            var text = AfterV2(row[0], english, english ? row[2] : row[1]);
            Assert.Contains(Enc(text.Replace("{year}", DateTime.UtcNow.Year.ToString(System.Globalization.CultureInfo.InvariantCulture))), footer);
        }
        foreach (var tab in new[] { "attend", "exhibit", "partner", "startup" })
            Assert.Contains($"href=\"#register-{tab}\"", footer);
        // The forum's contact keys, as SetForumLandingContacts set them: the reference footer's email, then its three phones
        // in its order.
        Assert.Contains("href=\"mailto:info@innovest-arab.com\"", footer);
        var order = new[] { "mailto:info@innovest-arab.com", "tel:&#x2B;201000820029", "tel:&#x2B;201141410808", "tel:&#x2B;201515204475" }
            .Select(h => footer.IndexOf("href=\"" + h + "\"", StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.Order(), order);
        Assert.Contains("href=\"https://www.innovest-arab.com\" rel=\"noopener noreferrer\"", footer);
        var address = await RowAsync(ContentKeys.Forum.ContactAddress);
        Assert.Contains(Enc(english ? address.En! : address.Ar), footer);
        var landing = SetForumLandingContacts.Contacts.Single(r => r[0] == ContentKeys.Forum.ContactAddress);
        Assert.Contains(Enc(english ? landing[2] : landing[1]), footer);                     // the reference landing's address
    }

    private Task SetLinkActiveAsync(string target, bool active) => f.DbAsync(async db =>
    {
        var row = await db.ContentItems.SingleAsync(i => i.Group == ContentItemGroups.ForumFooterLinks && i.LinkUrl == target);
        row.IsActive = active;
        return await db.SaveChangesAsync();
    });

    [Fact] // the footer follows the admin's edits: a changed text shows, a hidden quick link leaves (F20: a list row), English falls back
    public async Task Footer_follows_the_database()
    {
        var text = await RowAsync(ContentKeys.Landing.FooterText);
        var phone = await RowAsync(ContentKeys.Landing.ContactPhone3);
        var phone2 = await RowAsync(ContentKeys.Landing.ContactPhone2);
        try
        {
            await SetAsync(ContentKeys.Landing.ContactPhone3, "not a phone F18", null);   // invalid: left out, like an empty one
            await SetAsync(ContentKeys.Landing.ContactPhone2, "0100 082 0029", null);         // valid, no country code: text, no tel: link
            await SetAsync(ContentKeys.Landing.FooterText, "نص تجريبي للفوتر F18", null);
            await SetLinkActiveAsync("#register-exhibit", false);
            var ar = Between(await PageAsync("/forum"), "<footer class=\"fl-footer\">", "</footer>");
            var en = Between(await PageAsync("/en/forum"), "<footer class=\"fl-footer\">", "</footer>");
            Assert.Contains("نص تجريبي للفوتر F18", ar);
            Assert.Contains("lang=\"ar\" dir=\"rtl\">نص تجريبي للفوتر F18", en); // English empty → the Arabic, marked
            Assert.DoesNotContain("#register-exhibit", ar);
            Assert.DoesNotContain("#register-exhibit", en);
            Assert.Contains("#register-attend", ar);
            Assert.DoesNotContain("not a phone F18", ar);
            Assert.Contains("href=\"tel:&#x2B;201000820029\"", ar);                    // the valid first phone stays
            Assert.Contains("<bdi dir=\"ltr\">0100 082 0029</bdi>", ar);
            Assert.DoesNotContain("tel:01000820029", ar);
        }
        finally
        {
            await SetAsync(ContentKeys.Landing.ContactPhone3, phone.Ar, phone.En);
            await SetAsync(ContentKeys.Landing.ContactPhone2, phone2.Ar, phone2.En);
            await SetAsync(ContentKeys.Landing.FooterText, text.Ar, text.En);
            await SetLinkActiveAsync("#register-exhibit", true);
        }
        Assert.Contains("#register-exhibit", Between(await PageAsync("/forum"), "<footer class=\"fl-footer\">", "</footer>")); // restored (negative control of the assertion above)
    }

    [Fact] // a switched-off register tab loses its quick link (the link would point to nothing)
    public async Task Footer_quick_link_follows_its_register_tab()
    {
        var key = ContentKeys.Register.Switch("partner");
        var on = await RowAsync(key);
        try
        {
            await SetAsync(key, ContentKeys.Register.Off, on.En);
            Assert.DoesNotContain("#register-partner", Between(await PageAsync("/forum"), "<footer class=\"fl-footer\">", "</footer>"));
        }
        finally { await SetAsync(key, on.Ar, on.En); }
        Assert.Contains("#register-partner", Between(await PageAsync("/forum"), "<footer class=\"fl-footer\">", "</footer>"));
    }

    [Fact] // every footer key is in the admin's landing editor, and the editor needs a signed-in admin
    public async Task Footer_keys_are_admin_editable()
    {
        // F20 (AlignForumFooterLinksAndPackagesEn): the quick-link keys are retired into the list forum_footer_links.
        var kept = AddForumLandingFooter.NewKeys.Where(r => !AlignForumFooterLinksAndPackagesEn.RetiredKeys.Contains(r[0])).ToList();
        Assert.All(kept, row => Assert.Equal(ContentKeys.Landing.FooterGroup, ContentKeys.Find(row[0])?.Group));
        Assert.All(AlignForumFooterLinksAndPackagesEn.RetiredKeys, k => Assert.Null(ContentKeys.Find(k)));
        Assert.Contains(ContentKeys.Groups, g => g.Id == ContentKeys.Landing.FooterGroup);
        var admin = await f.SignedInClientAsync();
        var page = await admin.GetStringAsync("/Admin/Content/Edit?group=forum_landing");
        foreach (var row in kept) Assert.Contains(row[0], page);
        Assert.DoesNotContain("forum_footer_link_attend", page);
        var anonymous = await f.NewClient().GetAsync("/Admin/Content/Edit?group=forum_landing");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/Account/Login", anonymous.Headers.Location!.ToString());
    }

    /// <summary>A value as F19 (AddForumLandingV2, the later migration) leaves it: its edits of that key applied.</summary>
    private static string AfterV2(string key, bool english, string value)
    {
        foreach (var e in AddForumLandingV2.Edits.Where(e => e.Table == "SiteContents" && e.Filter == $"SectionKey = N'{key}'"
                                                             && e.Column == (english ? "ContentEn" : "ContentAr")))
            value = e.Whole ? (value == e.Old ? e.New : value) : (value.Contains(e.New) ? value : value.Replace(e.Old, e.New));
        return value;
    }

    [Fact] // the migration's data: keys with both languages, the three contact values, the legacy sections hidden
    public async Task Migration_inserted_the_keys_and_hid_the_legacy_sections()
    {
        foreach (var row in AddForumLandingFooter.NewKeys)
        {
            var stored = await RowAsync(row[0]);
            Assert.Equal((AfterV2(row[0], false, row[1]), AfterV2(row[0], true, row[2])), (stored.Ar, stored.En));
        }
        // The contact keys end as SetForumLandingContacts (the next migration) sets them: the reference landing's values.
        foreach (var row in SetForumLandingContacts.Contacts)
        {
            var stored = await RowAsync(row[0]);
            Assert.Equal((AfterV2(row[0], false, row[1]), AfterV2(row[0], true, row[2])), (stored.Ar, stored.En));
        }
        var visible = await f.DbAsync(db => db.PageSections.AsNoTracking()
            .Where(s => s.PageKey == "forum" && AddForumLandingFooter.HiddenSections.Contains(s.SectionKey)).Select(s => s.IsVisible).ToListAsync());
        Assert.Equal(3, visible.Count);
        Assert.All(visible, Assert.False);
        Assert.All(AddForumLandingFooter.UpSql().Concat(AddForumLandingFooter.DownSql()), sql => Assert.DoesNotMatch("Users|Registrations|Messages", sql));
    }
}
