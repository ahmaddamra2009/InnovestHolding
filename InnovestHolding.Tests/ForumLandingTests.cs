using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Migrations;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static InnovestHolding.Tests.TestHelpers;

namespace InnovestHolding.Tests;

/// <summary>
/// F13a — /forum as the INNOVEST 2027 landing (AddForumLanding): rendering ar + en, the countdown and hide-after logic,
/// FAQ scope, JSON-LD Event, sitemap lastmod, and the admin's new fields (validation, whitelists, auth both ways).
/// Every test that changes shared content restores it in <c>finally</c> (the App collection shares one database).
/// </summary>
[Collection("App")]
public class ForumLandingTests(TestAppFactory f)
{
    private static readonly string[] LandingAnchors = ["top", "stats", "about", "angel", "program", "dates", "exhibit", "startups", "partners", "venues", "faq", "final"];

    private async Task<(HttpClient Client, string Token)> AdminAsync(string page = "/Admin/Content/Edit?group=forum_landing")
    {
        var client = await f.SignedInClientAsync();
        return (client, await client.GetTokenAsync(page));
    }

    private Task<string?> StoredAsync(string key) =>
        f.DbAsync(db => db.SiteContents.Where(s => s.SectionKey == key).Select(s => (string?)s.ContentAr).SingleOrDefaultAsync());

    /// <summary>Sets SiteContents values through the app's context (the save interceptor drops the snapshot).</summary>
    private Task SetAsync(params (string Key, string? Value)[] values) =>
        f.DbAsync(async db =>
        {
            foreach (var (key, value) in values)
                (await db.SiteContents.SingleAsync(s => s.SectionKey == key)).ContentAr = value ?? "";
            return await db.SaveChangesAsync();
        });

    private static string Stored(DateTimeOffset t) => t.UtcDateTime.ToString(CairoTime.StoredFormat, System.Globalization.CultureInfo.InvariantCulture);

    private async Task<SiteViews> ViewsAsync(bool english = false) =>
        new(await f.Services.GetRequiredService<ISiteContentCache>().GetAsync(CancellationToken.None), english);

    // ── Pure logic: countdown, hide-after, Cairo time ──

    [Fact] // 6 — every state, the boundaries, never a negative number
    public void Countdown_states_and_boundaries()
    {
        var start = new DateTime(2027, 1, 11, 7, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2027, 1, 13, 16, 0, 0, DateTimeKind.Utc);
        DateTimeOffset At(DateTime t) => new(t, TimeSpan.Zero);

        var before = ForumLanding.Countdown(start, end, At(start.AddDays(-2).AddHours(-3).AddMinutes(-4).AddSeconds(-5)));
        Assert.Equal((CountdownState.Before, 2, 3, 4, 5), (before.State, before.Days, before.Hours, before.Minutes, before.Seconds));
        // Half a second before the start rounds UP to 1 s (the display reaches 0 at the start, never before).
        var last = ForumLanding.Countdown(start, end, At(start.AddMilliseconds(-500)));
        Assert.Equal((CountdownState.Before, 0, 0, 0, 1), (last.State, last.Days, last.Hours, last.Minutes, last.Seconds));
        Assert.Equal(CountdownState.Live, ForumLanding.Countdown(start, end, At(start)).State);
        Assert.Equal(CountdownState.Live, ForumLanding.Countdown(start, end, At(end)).State);
        Assert.Equal(CountdownState.After, ForumLanding.Countdown(start, end, At(end.AddSeconds(1))).State);
        Assert.Equal(CountdownState.Off, ForumLanding.Countdown(null, end, At(start)).State);
        Assert.Equal(CountdownState.Off, ForumLanding.Countdown(start, null, At(start)).State);
        Assert.Equal(CountdownState.Off, ForumLanding.Countdown(end, start, At(start)).State); // end before start
        for (var s = -3; s <= 3; s++)
        {
            var t = ForumLanding.Countdown(start, end, At(start.AddSeconds(s)));
            Assert.True(t.Days >= 0 && t.Hours >= 0 && t.Minutes >= 0 && t.Seconds >= 0, $"{s}: {t}");
        }
    }

    [Fact] // 7 — an item is shown until its hide-after instant, gone AT it
    public void Hide_after_is_exclusive_at_the_instant()
    {
        var t = new DateTime(2026, 12, 17, 22, 0, 0, DateTimeKind.Utc);
        var row = new ItemRow("x", null, null, null, null, HideAfterUtc: t);
        Assert.True(row.VisibleAt(new DateTimeOffset(t.AddSeconds(-1), TimeSpan.Zero)));
        Assert.False(row.VisibleAt(new DateTimeOffset(t, TimeSpan.Zero)));
        Assert.True(new ItemRow("x", null, null, null, null).VisibleAt(DateTimeOffset.MaxValue));
    }

    [Fact] // 6 — Cairo wall-clock time converts by the zone's rules (winter +2; a summer date by the zone, not a constant)
    public void Cairo_time_converts_by_zone()
    {
        Assert.NotNull(CairoTime.Zone);
        Assert.Equal(new DateTime(2027, 1, 11, 7, 0, 0, DateTimeKind.Utc), CairoTime.ParseLocalInput("2027-01-11T09:00"));
        var summer = new DateTime(2027, 7, 1, 9, 0, 0);
        Assert.Equal(summer - CairoTime.Zone!.GetUtcOffset(summer), CairoTime.ParseLocalInput("2027-07-01T09:00"));
        Assert.Equal("2027-01-11T09:00", CairoTime.ToLocalInput(new DateTime(2027, 1, 11, 7, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("2027-01-11T09:00:00+02:00", CairoTime.IsoWithOffset(new DateTime(2027, 1, 11, 7, 0, 0, DateTimeKind.Utc)));
        Assert.Null(CairoTime.ParseLocalInput("11/01/2027 09:00"));
        Assert.Null(CairoTime.ParseStored("2027-01-11T09:00"));
        // A time that does not exist in Cairo (the spring-forward hour), when the zone has one: refused, never guessed.
        var gap = Enumerable.Range(0, 366 * 24).Select(h => new DateTime(2027, 1, 1).AddHours(h)).FirstOrDefault(CairoTime.Zone.IsInvalidTime);
        if (gap != default) Assert.Null(CairoTime.ToUtc(gap));
    }

    // ── Rendering ──

    [Theory] // 4 — one h1, every landing section, the landing's own CSS/JS, no title band while the hero shows
    [InlineData("/forum", "ar")]
    [InlineData("/en/forum", "en")]
    public async Task Landing_renders_every_section_in_both_languages(string path, string lang)
    {
        var html = await f.NewClient().GetStringAsync(path);
        Assert.Single(Regex.Matches(html, "<h1[ >]"));
        foreach (var id in LandingAnchors) Assert.Contains($"id=\"{id}\"", html);
        Assert.Contains("class=\"fl-header\"", html); // F18: the landing's own header (replaces the sub-nav)
        Assert.Contains("/css/forum-landing.css", html);
        Assert.Contains("/js/forum-landing.js", html);
        Assert.DoesNotContain("class=\"page-hero\"", html);
        Assert.Contains("class=\"fl-sticky\"", html);
        Assert.Contains($"<html lang=\"{lang}\"", html);
        // The countdown is rendered by the server for the request (state + numbers), the script only continues it.
        Assert.Matches("data-state=\"(before|live|after)\"", html);
        // Legacy blocks hidden by the migrations are gone (F18: patronage, editions and contact too).
        Assert.DoesNotContain("id=\"components\"", html);
        Assert.DoesNotContain("sec-forum-patronage", html);
    }

    [Fact] // the landing's CSS and JS load on /forum only
    public async Task Landing_assets_are_not_loaded_elsewhere()
    {
        foreach (var path in new[] { "/", "/en", "/about", "/forum/partners" })
        {
            var html = await f.NewClient().GetStringAsync(path);
            Assert.DoesNotContain("forum-landing.css", html);
            Assert.DoesNotContain("forum-landing.js", html);
        }
    }

    [Fact] // 4 — hidden hero → the title band (negative control of "no page-hero"); hidden section → no section, no sub-nav item
    public async Task Hidden_sections_leave_the_page_and_the_sub_nav()
    {
        async Task Toggle(string section, bool visible) => await f.DbAsync(async db =>
        {
            (await db.PageSections.SingleAsync(s => s.PageKey == PageKeys.Forum && s.SectionKey == section)).IsVisible = visible;
            return await db.SaveChangesAsync();
        });
        try
        {
            await Toggle("hero", false);
            await Toggle("program", false);
            var html = await f.NewClient().GetStringAsync("/forum");
            Assert.Contains("class=\"page-hero\"", html);
            Assert.Single(Regex.Matches(html, "<h1[ >]"));
            Assert.DoesNotContain("id=\"program\"", html);
            Assert.DoesNotContain("href=\"#program\"", html);
            Assert.Contains("href=\"#exhibit\"", html);
        }
        finally
        {
            await Toggle("hero", true);
            await Toggle("program", true);
        }
        var back = await f.NewClient().GetStringAsync("/forum");
        Assert.DoesNotContain("class=\"page-hero\"", back);
        Assert.Contains("href=\"#program\"", back);
    }

    [Fact] // 4 — an empty English value falls back to the Arabic text, marked lang="ar"
    public async Task Empty_english_falls_back_to_arabic_with_its_lang()
    {
        var original = await f.DbAsync(db => db.SiteContents.Where(s => s.SectionKey == ContentKeys.Landing.HeroTagline).Select(s => s.ContentEn).SingleAsync());
        try
        {
            await f.DbAsync(async db => { (await db.SiteContents.SingleAsync(s => s.SectionKey == ContentKeys.Landing.HeroTagline)).ContentEn = null; return await db.SaveChangesAsync(); });
            var ar = await StoredAsync(ContentKeys.Landing.HeroTagline);
            var html = WebUtility.HtmlDecode(await f.NewClient().GetStringAsync("/en/forum"));
            Assert.Matches($"lang=\"ar\" dir=\"rtl\"[^>]*>{Regex.Escape(ar!)}<", html);
        }
        finally
        {
            await f.DbAsync(async db => { (await db.SiteContents.SingleAsync(s => s.SectionKey == ContentKeys.Landing.HeroTagline)).ContentEn = original; return await db.SaveChangesAsync(); });
        }
    }

    [Fact] // 6 — the server renders the state of the request's instant (fake clock): live, after, off (no countdown markup)
    public async Task Countdown_state_follows_the_clock_and_the_stored_instants()
    {
        var start = await StoredAsync(ContentKeys.Landing.CountdownStart);
        var end = await StoredAsync(ContentKeys.Landing.CountdownEnd);
        var now = f.Time.GetUtcNow();
        try
        {
            await SetAsync((ContentKeys.Landing.CountdownStart, Stored(now.AddHours(-1))), (ContentKeys.Landing.CountdownEnd, Stored(now.AddHours(1))));
            var live = await f.NewClient().GetStringAsync("/forum");
            Assert.Contains("data-state=\"live\"", live);
            // Fix round 1 (Hassan 🟠): live/after mark the cells hidden and show only their own line. The CSS side
            // (.forum-landing [hidden] beats .fl-count-cells' display:grid) is Countdown_hidden_parts_stay_hidden_in_css.
            Assert.Contains("class=\"fl-count-cells\" hidden=\"hidden\"", live);
            Assert.Matches("class=\"fl-count-live\"(?! hidden)", live);
            Assert.Contains("class=\"fl-count-after\" hidden=\"hidden\"", live);
            await SetAsync((ContentKeys.Landing.CountdownStart, Stored(now.AddHours(-3))), (ContentKeys.Landing.CountdownEnd, Stored(now.AddHours(-2))));
            var after = await f.NewClient().GetStringAsync("/forum");
            Assert.Contains("data-state=\"after\"", after);
            Assert.Contains("class=\"fl-count-cells\" hidden=\"hidden\"", after);
            Assert.Contains("class=\"fl-count-live\" hidden=\"hidden\"", after);
            Assert.Matches("class=\"fl-count-after\"(?! hidden)", after);
            await SetAsync((ContentKeys.Landing.CountdownStart, Stored(now.AddDays(2).AddHours(3).AddMinutes(1))), (ContentKeys.Landing.CountdownEnd, Stored(now.AddDays(3))));
            var before = await f.NewClient().GetStringAsync("/forum");
            Assert.Contains("data-state=\"before\"", before);
            Assert.Matches("data-cd=\"d\"[^>]*>2<", before);
            Assert.Matches("data-cd=\"h\"[^>]*>03<", before);
            await SetAsync((ContentKeys.Landing.CountdownStart, ""), (ContentKeys.Landing.CountdownEnd, ""));
            var off = await f.NewClient().GetStringAsync("/forum");
            Assert.Contains("data-state=\"off\"", off);
            Assert.DoesNotContain("role=\"timer\"", off);
            Assert.DoesNotContain("data-cd=", off);
            Assert.DoesNotContain("\"@type\":\"Event\"", off); // 10 — no Event without the countdown (negative control)
        }
        finally
        {
            await SetAsync((ContentKeys.Landing.CountdownStart, start), (ContentKeys.Landing.CountdownEnd, end));
        }
    }

    [Fact] // Fix round 1 (Hassan 🟠) — an element marked hidden stays hidden whatever display its component rule sets
    public void Countdown_hidden_parts_stay_hidden_in_css()
    {
        var css = File.ReadAllText(Path.Combine(ForumIdentityUnitTests.ProjectDir(), "wwwroot", "css", "forum-landing.css"));
        Assert.Matches(@"\.forum-landing \[hidden\]\s*\{\s*display:\s*none\s*!important;\s*\}", css);
        Assert.Matches(@"\.fl-count-cells\s*\{[^}]*display:\s*grid", css); // the rule the [hidden] rule must beat
    }

    [Theory] // Hassan R1 — forum_contact_email: an invalid address is refused and nothing is saved
    [InlineData("not an email")]
    [InlineData("a@b@c")]
    [InlineData("info@example.com x")]
    public async Task Forum_contact_email_refuses_an_invalid_address(string value)
    {
        var before = await StoredAsync(ContentKeys.Landing.ContactEmail);
        var (c, t) = await AdminAsync();
        var r = await c.PostAsync("/Admin/Content/Edit", Form(t, ($"content[{ContentKeys.Landing.ContactEmail}].Ar", value), ("group", "forum_landing")));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(Msg.Ar(MessageKeys.ContentEmail, ContentKeys.Find(ContentKeys.Landing.ContactEmail)!.Label),
            WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
        Assert.Equal(before, await StoredAsync(ContentKeys.Landing.ContactEmail));
    }

    [Fact] // Hassan R1 — positive control: a valid address is saved and shown as mailto: in both languages
    public async Task Forum_contact_email_valid_address_is_saved_and_rendered()
    {
        var before = await StoredAsync(ContentKeys.Landing.ContactEmail);
        var email = $"forum-{Guid.NewGuid():N}"[..20] + "@example.com";
        try
        {
            var (c, t) = await AdminAsync();
            var r = await c.PostAsync("/Admin/Content/Edit", Form(t, ($"content[{ContentKeys.Landing.ContactEmail}].Ar", email), ("group", "forum_landing")));
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.Equal(email, await StoredAsync(ContentKeys.Landing.ContactEmail));
            Assert.Contains($"href=\"mailto:{email}\"", await f.NewClient().GetStringAsync("/forum"));
            Assert.Contains($"href=\"mailto:{email}\"", await f.NewClient().GetStringAsync("/en/forum"));
        }
        finally
        {
            await SetAsync((ContentKeys.Landing.ContactEmail, before));
        }
    }

    [Fact] // QA-F13a-1 — html and body clip sideways with "clip" (no scroll container), so position:sticky can stick
    public void Page_root_clips_without_a_scroll_container()
    {
        var css = File.ReadAllText(Path.Combine(ForumIdentityUnitTests.ProjectDir(), "wwwroot", "css", "style.css"));
        foreach (var selector in new[] { "html", "body" })
        {
            var rule = Regex.Match(css, $@"(?m)^{selector}\s*\{{([^}}]*)\}}").Groups[1].Value;
            // The last overflow-x declaration wins (the "hidden" before it is only for browsers without "clip").
            Assert.Equal("clip", Regex.Matches(rule, @"overflow-x:\s*([a-z]+)").Last().Groups[1].Value);
            Assert.DoesNotMatch(@"(?<!-)overflow:\s*(hidden|auto|scroll)", rule);
        }
    }

    [Fact] // QA N1 + QA-F13a-2 — a toned tier keeps its colour in ANY position: the even-position rule excludes the tones
    public void Tier_tones_are_visually_distinct()
    {
        var css = File.ReadAllText(Path.Combine(ForumIdentityUnitTests.ProjectDir(), "wwwroot", "css", "forum-landing.css"));
        // Every rule that recolours a tier's top bar by position must exclude both toned classes (it out-ranks them).
        var positional = Regex.Matches(css, @"(?m)^([^{}\n]*\.fl-tier[^{}\n]*:nth-child[^{}\n]*)\{[^}]*border-block-start-color").Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(positional);
        Assert.All(positional, selector =>
        {
            var excluded = Regex.Match(selector, @":not\(([^)]*)\)").Groups[1].Value;
            Assert.Contains(".fl-tier--strategic", excluded);
            Assert.Contains(".fl-tier--gold", excluded);
        });
        // F20: as in the reference, the gold tier has a red top bar and a gold dot (the dot and the badge carry the tone).
        Assert.Matches(@"\.fl-tier\.fl-tier--gold\s*\{\s*border-block-start-color:\s*var\(--forum-primary\)", css);
        Assert.Matches(@"\.fl-tier--gold \.fl-dot\s*\{\s*background:\s*var\(--forum-gold\)", css);
        Assert.Matches(@"\.fl-tier--strategic\s*\{[^}]*border:\s*2px solid var\(--forum-gold\)", css);
    }

    [Fact] // Hassan (round 3) — the interest form's anchor clears the sticky unit tabs on pages that have them; Nader N4-2 —
           // one offset: html's scroll-padding-top clears the header, the element's scroll-margin-top only the 56px bar
           // (the two add up; header + 56px in the margin landed the heading a header's height too low).
    public void Anchors_clear_the_sticky_bars_exactly_once()
    {
        string Css(string file) => File.ReadAllText(Path.Combine(ForumIdentityUnitTests.ProjectDir(), "wwwroot", "css", file));
        Assert.Matches(@"html\s*\{[^}]*scroll-padding-top:\s*var\(--header-height\);", Css("style.css"));
        Assert.Matches(@"body:has\(\.unit-tabs\) \.lead-section\s*\{\s*scroll-margin-top:\s*56px;\s*\}", Css("pages.css"));
        // F18: the landing has no sub-nav — its sections clear only the forum header (the padding alone, --header-height 72px
        // while #fl-header is on the page); the register box and the form intros get 16px of air. No other section margin.
        Assert.Matches(@":root:has\(#fl-header\)\s*\{\s*--header-height:\s*72px;\s*\}", Css("forum-shell.css"));
        Assert.Matches(@"\.forum-landing \.fl-reg-box, \.forum-landing \.fl-reg-intro\s*\{\s*scroll-margin-top:\s*16px;\s*\}", Css("forum-shell.css"));
        foreach (var file in new[] { "forum-landing.css", "forum-shell.css" })
            Assert.DoesNotMatch(@"section\[id\]\s*\{[^}]*scroll-margin", Css(file));
        Assert.Single(Regex.Matches(Css("forum-landing.css") + Css("forum-shell.css"), @"scroll-margin-top"));
        Assert.Matches(@"\.section-anchor\s*\{\s*display:\s*block;\s*\}", Css("pages.css")); // home anchors: the padding alone
        foreach (var file in new[] { "pages.css", "forum-landing.css", "forum-shell.css", "sections.css", "style.css" })
            Assert.DoesNotMatch(@"scroll-margin-top:\s*[^;]*--header-height", Css(file));
    }

    // ── Yasser L-F13a-1/2: instants bounded to 2000–2100; out of range = validation error / "off", never a 500 ──

    [Fact]
    public void Cairo_time_refuses_instants_outside_2000_to_2100()
    {
        Assert.Null(CairoTime.ParseStored("0001-01-01T00:00:00Z"));
        Assert.Null(CairoTime.ParseStored("9999-12-31T23:59:59Z"));
        Assert.Null(CairoTime.ParseStored("1999-12-31T23:59:59Z"));
        Assert.Null(CairoTime.ParseStored("2101-01-01T00:00:00Z"));
        Assert.NotNull(CairoTime.ParseStored("2000-01-01T00:00:00Z"));
        Assert.NotNull(CairoTime.ParseStored("2100-12-31T20:00:00Z"));
        Assert.Null(CairoTime.ParseLocalInput("0001-01-01T00:00"));
        Assert.Null(CairoTime.ParseLocalInput("9999-12-31T23:59"));
        // Hassan R2: the bound is on the UTC instant, on save as on read — 00:30 Cairo on 2000-01-01 is 1999 in UTC.
        Assert.Null(CairoTime.ParseLocalInput("2000-01-01T00:30"));
        Assert.Equal(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), CairoTime.ParseLocalInput("2000-01-01T02:00"));
        Assert.Equal(CairoTime.ParseLocalInput("2000-01-01T02:00"), CairoTime.ParseStored("2000-01-01T00:00:00Z"));
        Assert.Null(CairoTime.ToUtc(DateTime.MinValue));
        Assert.Null(CairoTime.ToUtc(DateTime.MaxValue));
        Assert.Null(CairoTime.ToLocal(DateTime.MaxValue));
        Assert.Equal("", CairoTime.ToLocalInput(DateTime.MinValue));
        Assert.Equal("", CairoTime.ToLocalInput(DateTime.MaxValue));
        _ = CairoTime.IsoWithOffset(DateTime.MaxValue); // no exception
        _ = CairoTime.IsoWithOffset(DateTime.MinValue);
        var now = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(CountdownState.Off, ForumLanding.Countdown(DateTime.MinValue, new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc), now).State);
        Assert.Equal(CountdownState.Off, ForumLanding.Countdown(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc), DateTime.MaxValue, now).State);
    }

    [Theory]
    [InlineData("0001-01-01T00:00:00Z", "0001-01-02T00:00:00Z")]
    [InlineData("9999-12-30T00:00:00Z", "9999-12-31T23:59:59Z")]
    [InlineData("2027-01-11T07:00:00Z", "9999-12-31T23:59:59Z")]
    public async Task Out_of_range_stored_countdown_renders_off_not_500(string start, string end)
    {
        var s0 = await StoredAsync(ContentKeys.Landing.CountdownStart);
        var e0 = await StoredAsync(ContentKeys.Landing.CountdownEnd);
        try
        {
            await SetAsync((ContentKeys.Landing.CountdownStart, start), (ContentKeys.Landing.CountdownEnd, end));
            foreach (var path in new[] { "/forum", "/en/forum" })
            {
                var r = await f.NewClient().GetAsync(path);
                Assert.Equal(HttpStatusCode.OK, r.StatusCode);
                var html = await r.Content.ReadAsStringAsync();
                Assert.Contains("data-state=\"off\"", html);
                Assert.DoesNotContain("\"@type\":\"Event\"", html);
            }
            var (c, _) = await AdminAsync(); // the editor shows the bad stored value without throwing
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Admin/Content/Edit?group=forum_landing")).StatusCode);
        }
        finally
        {
            await SetAsync((ContentKeys.Landing.CountdownStart, s0), (ContentKeys.Landing.CountdownEnd, e0));
        }
    }

    [Theory]
    [InlineData("0001-01-01T00:00")]
    [InlineData("9999-12-31T23:59")]
    [InlineData("2000-01-01T00:30")] // Cairo time; 1999 in UTC (Hassan R2)
    public async Task Out_of_range_typed_times_are_validation_errors(string typed)
    {
        var s0 = await StoredAsync(ContentKeys.Landing.CountdownStart);
        var (c, t) = await AdminAsync();
        var s = $"content[{ContentKeys.Landing.CountdownStart}].Ar";
        var e = $"content[{ContentKeys.Landing.CountdownEnd}].Ar";
        var r = await c.PostAsync("/Admin/Content/Edit", Form(t, (s, typed), (e, "2027-02-02T18:30"), ("group", "forum_landing")));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        // QA N3: the refused page's form posts back to the filtered editor (the URL keeps ?group=forum_landing).
        Assert.Contains("action=\"/Admin/Content/Edit?group=forum_landing\"", await r.Content.ReadAsStringAsync());
        // QA N2: the message names the real reason (the allowed years), not "bad format / summer-time gap".
        Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.CairoTimeOutOfRange, ContentKeys.Find(ContentKeys.Landing.CountdownStart)!.Label, 2000, 2100),
            WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
        Assert.Equal(s0, await StoredAsync(ContentKeys.Landing.CountdownStart));

        var title = Unique("oor")[..24];
        var item = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumKeyDates), ("TextAr", title), ("DescriptionAr", "x"), ("HideAfterLocal", typed)));
        Assert.Equal(HttpStatusCode.Redirect, item.StatusCode);
        Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.CairoTimeOutOfRange, Msg.Ar(MessageKeys.Fields.HideAfter), 2000, 2100),
            WebUtility.HtmlDecode(await c.GetStringAsync(item.Headers.Location!.OriginalString)));
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
    }

    [Theory] // a hide-after stored out of range (written outside the admin) is treated as none: the row shows, no 500
    [InlineData(1)]
    [InlineData(9999)]
    public async Task Out_of_range_stored_hide_after_fails_to_shown(int year)
    {
        var text = Unique("oor")[..20];
        var at = year == 1 ? DateTime.MinValue : DateTime.MaxValue.AddTicks(-(DateTime.MaxValue.Ticks % TimeSpan.TicksPerSecond));
        var id = await f.DbAsync(async db =>
        {
            var row = new ContentItem { Group = ContentItemGroups.ForumKeyDates, TextAr = text, DescriptionAr = "x", IsActive = true, SortOrder = 99, CreatedAt = DateTime.UtcNow, HideAfterUtc = at };
            db.ContentItems.Add(row);
            await db.SaveChangesAsync();
            return row.Id;
        });
        try
        {
            Assert.Contains(text, await f.NewClient().GetStringAsync("/forum"));
            Assert.Contains(text, await f.NewClient().GetStringAsync("/en/forum"));
            var (c, _) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumKeyDates);
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumKeyDates)).StatusCode);
        }
        finally
        {
            await f.DbAsync(async db => { db.ContentItems.Remove(await db.ContentItems.SingleAsync(i => i.Id == id)); return await db.SaveChangesAsync(); });
        }
    }

    [Fact] // 7 — a key date is on the page until its hide-after instant, at render time (no cache flush between)
    public async Task Key_date_disappears_at_its_hide_after_instant()
    {
        var now = f.Time.GetUtcNow();
        var text = Unique("date")[..20];
        var id = await f.DbAsync(async db =>
        {
            var row = new ContentItem { Group = ContentItemGroups.ForumKeyDates, TextAr = text, DescriptionAr = "x", IsActive = true, SortOrder = 99, CreatedAt = DateTime.UtcNow, HideAfterUtc = now.UtcDateTime.AddSeconds(1) };
            db.ContentItems.Add(row);
            await db.SaveChangesAsync();
            return row.Id;
        });
        try
        {
            var v = await ViewsAsync();
            bool Shown(DateTimeOffset at) => v.ForumLandingBlocks(at).Select(b => b.Block).OfType<ViewModels.LandingFiguresBlock>()
                .Any(b => b.Figures.Any(x => x.Figure.Value == text));
            Assert.True(Shown(now));                // T − 1 s
            Assert.False(Shown(now.AddSeconds(1))); // T
            Assert.Contains(text, await f.NewClient().GetStringAsync("/forum")); // the request's clock is before T
        }
        finally
        {
            await f.DbAsync(async db => { db.ContentItems.Remove(await db.ContentItems.SingleAsync(i => i.Id == id)); return await db.SaveChangesAsync(); });
        }
    }

    [Fact] // 5 — forum FAQs on /forum only; general FAQs on home and contact, not on the landing
    public async Task Faq_scope_decides_the_page()
    {
        var forumQ = AddForumLanding.ForumFaqs[0].QuestionAr;
        var general = await f.DbAsync(db => db.Faqs.Where(q => q.IsActive && q.Scope == FaqScopes.General).Select(q => q.QuestionAr).FirstAsync());
        var forum = WebUtility.HtmlDecode(await f.NewClient().GetStringAsync("/forum"));
        var home = WebUtility.HtmlDecode(await f.NewClient().GetStringAsync("/"));
        var contact = WebUtility.HtmlDecode(await f.NewClient().GetStringAsync("/contact"));
        Assert.Contains(forumQ, forum);
        Assert.DoesNotContain(general, forum);
        Assert.DoesNotContain(forumQ, home);
        Assert.DoesNotContain(forumQ, contact);
        Assert.Contains(general, home + contact);
    }

    [Fact] // 9 — an in-page target whose section is not on the page gives no button; a page target keeps the C5 rules
    public async Task Landing_link_to_a_missing_section_gives_no_button()
    {
        var v = await ViewsAsync();
        var present = new HashSet<string>(["about"], StringComparer.Ordinal);
        Assert.Null(v.LandingTarget("#register-attend", new LText("x", false), present));
        Assert.NotNull(v.LandingTarget("#about", new LText("x", false), present));
        Assert.Null(v.LandingTarget("#about", LText.Empty, present));   // an anchor needs its text
        Assert.Null(v.LandingTarget("javascript:alert(1)", new LText("x", false), present));
        Assert.NotNull(v.LandingTarget(PageKeys.ForumRegistration, LText.Empty, present)); // page title as text
    }

    [Fact] // 10 — JSON-LD: the graph parses; the Event has date-only dates, the venues, an organizer that resolves, mainEntity
    public async Task Json_ld_holds_the_forum_event()
    {
        var html = await f.NewClient().GetStringAsync("/forum");
        var json = Regex.Match(html, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        using var doc = JsonDocument.Parse(json);
        var graph = doc.RootElement.GetProperty("@graph").EnumerateArray().ToList();
        var ev = graph.Single(n => n.TryGetProperty("@type", out var t) && t.GetString() == "Event");
        Assert.Matches("^\\d{4}-\\d{2}-\\d{2}$", ev.GetProperty("startDate").GetString()!);
        Assert.Matches("^\\d{4}-\\d{2}-\\d{2}$", ev.GetProperty("endDate").GetString()!);
        Assert.True(ev.GetProperty("location").GetArrayLength() >= 2);
        var organizer = ev.GetProperty("organizer").GetProperty("@id").GetString();
        Assert.Contains(graph, n => n.TryGetProperty("@id", out var id) && id.GetString() == organizer);
        var page = graph.Single(n => n.TryGetProperty("mainEntity", out _));
        Assert.Equal(ev.GetProperty("@id").GetString(), page.GetProperty("mainEntity").GetProperty("@id").GetString());
    }

    [Theory] // Noor (fix round 1) — each venue's address is its own row's city and country (seeded Cairo / EG), in the page language
    [InlineData("/forum", "القاهرة")]
    [InlineData("/en/forum", "Cairo")]
    public async Task Json_ld_venue_address_is_per_venue(string path, string locality)
    {
        var html = await f.NewClient().GetStringAsync(path);
        var json = Regex.Match(html, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value;
        using var doc = JsonDocument.Parse(json);
        var ev = doc.RootElement.GetProperty("@graph").EnumerateArray().Single(n => n.TryGetProperty("@type", out var t) && t.GetString() == "Event");
        var addresses = ev.GetProperty("location").EnumerateArray().Select(l => l.GetProperty("address")).ToList();
        Assert.Equal(2, addresses.Count);
        Assert.All(addresses, a =>
        {
            Assert.Equal(locality, a.GetProperty("addressLocality").GetString());
            Assert.Equal("EG", a.GetProperty("addressCountry").GetString());
        });
    }

    // ── Admin ──

    public static TheoryData<string> NewPosts =>
    [
        "/Admin/Content/Edit", "/Admin/ContentItems/Create", "/Admin/ContentItems/Update", "/Admin/Faq/Create", "/Admin/Faq/Edit",
        "/Admin/SponsorshipPackages/Create", "/Admin/SponsorshipPackages/Edit",
    ];

    [Theory] // Check #5 — anonymous → login; signed in without a token → 400 (nothing written either way)
    [MemberData(nameof(NewPosts))]
    public async Task Admin_posts_need_an_admin_and_a_token(string path)
    {
        var start = await StoredAsync(ContentKeys.Landing.CountdownStart);
        var anon = f.NewClient();
        var token = await anon.GetTokenAsync("/Account/Login");
        var fields = new[] { ("content[forum_countdown_start_utc].Ar", "2027-02-01T09:00"), ("content[forum_countdown_end_utc].Ar", "2027-02-02T09:00"),
            ("Group", ContentItemGroups.ForumKeyDates), ("TextAr", "x"), ("QuestionAr", "x"), ("AnswerAr", "x"), ("Scope", "forum"), ("Unit", "forum"), ("TitleAr", "x"), ("Tone", "gold") };
        var r = await anon.PostAsync(path, Form(token, fields));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Login", r.Headers.Location!.OriginalString);
        var (admin, _) = await AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(path, Form(fields))).StatusCode);
        Assert.Equal(start, await StoredAsync(ContentKeys.Landing.CountdownStart));
        Assert.Equal(HttpStatusCode.Redirect, (await anon.GetAsync("/Admin/Content/Edit?group=forum_landing")).StatusCode);
    }

    [Fact] // the filtered editor shows the landing's cards only, with Cairo-time inputs
    public async Task Filtered_editor_shows_only_the_landing()
    {
        var (c, _) = await AdminAsync();
        var html = await c.GetStringAsync("/Admin/Content/Edit?group=forum_landing");
        Assert.Contains("id=\"group-forum_landing_hero\"", html);
        Assert.Contains("id=\"group-forum_landing_sections\"", html);
        Assert.DoesNotContain("id=\"group-links\"", html);
        Assert.Contains("type=\"datetime-local\"", html);
        Assert.Contains("value=\"2027-01-11T09:00\"", html); // stored 07:00Z shown in Cairo time
        Assert.Contains("name=\"group\" value=\"forum_landing\"", html);
        var all = await c.GetStringAsync("/Admin/Content/Edit?group=bogus"); // anything else: every card
        Assert.Contains("id=\"group-links\"", all);
        Assert.Contains("id=\"group-forum_landing_hero\"", all);
    }

    [Fact] // 8 — CairoDateTime: Cairo time stored as UTC; malformed, one-sided and reversed values refused (nothing saved)
    public async Task Countdown_fields_validate_and_store_utc()
    {
        var (c, t) = await AdminAsync();
        var start = await StoredAsync(ContentKeys.Landing.CountdownStart);
        var end = await StoredAsync(ContentKeys.Landing.CountdownEnd);
        const string s = "content[forum_countdown_start_utc].Ar", e = "content[forum_countdown_end_utc].Ar";
        try
        {
            foreach (var (fields, message) in new[]
                     {
                         (new[] { (s, "2027-02-01 09:00"), (e, "2027-02-02T09:00") }, Msg.Ar(MessageKeys.AdminLanding.CairoTimeInvalid, ContentKeys.Find(ContentKeys.Landing.CountdownStart)!.Label)),
                         (new[] { (s, "2027-02-01T09:00"), (e, "") }, Msg.Ar(MessageKeys.AdminLanding.CountdownBoth)),
                         (new[] { (s, "2027-02-02T09:00"), (e, "2027-02-01T09:00") }, Msg.Ar(MessageKeys.AdminLanding.CountdownOrder)),
                     })
            {
                var bad = await c.PostAsync("/Admin/Content/Edit", Form(t, [.. fields, ("group", "forum_landing")]));
                Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
                Assert.Contains(message, WebUtility.HtmlDecode(await bad.Content.ReadAsStringAsync()));
                Assert.Equal(start, await StoredAsync(ContentKeys.Landing.CountdownStart));
            }
            var ok = await c.PostAsync("/Admin/Content/Edit", Form(t, (s, "2027-02-01T09:00"), (e, "2027-02-02T18:30"), ("group", "forum_landing")));
            Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
            Assert.Equal("/Admin/Content/Edit?group=forum_landing", ok.Headers.Location!.OriginalString);
            Assert.Equal("2027-02-01T07:00:00Z", await StoredAsync(ContentKeys.Landing.CountdownStart));
            Assert.Equal("2027-02-02T16:30:00Z", await StoredAsync(ContentKeys.Landing.CountdownEnd));
            // Both empty = no countdown: accepted.
            Assert.Equal(HttpStatusCode.Redirect, (await c.PostAsync("/Admin/Content/Edit", Form(t, (s, ""), (e, "")))).StatusCode);
            Assert.Equal("", await StoredAsync(ContentKeys.Landing.CountdownStart));
        }
        finally
        {
            await SetAsync((ContentKeys.Landing.CountdownStart, start), (ContentKeys.Landing.CountdownEnd, end));
        }
    }

    [Theory] // 8 — LandingLink refuses unsafe and unknown targets; an anchor needs its text
    [InlineData("javascript:alert(1)", true)]
    [InlineData("http://example.com", true)]
    [InlineData("#unknown", true)]
    [InlineData("#program", false)]
    public async Task Landing_link_validation(string target, bool invalid)
    {
        var (c, t) = await AdminAsync();
        var key = ContentKeys.Landing.TiersCta;   // F19: the hero's buttons are a list (ForumLandingListsTests); same LandingLink rule
        var before = await StoredAsync(key + "_link");
        var label = await StoredAsync(key + "_label");
        var r = await c.PostAsync("/Admin/Content/Edit", Form(t, ($"content[{key}_link].Ar", target), ($"content[{key}_label].Ar", "")));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
        Assert.Contains(invalid
            ? Msg.Ar(MessageKeys.AdminLanding.LinkInvalid, ContentKeys.Find(key + "_link")!.Label)
            : Msg.Ar(MessageKeys.AdminLanding.ButtonLabelRequired), html);
        Assert.Equal(before, await StoredAsync(key + "_link"));
        Assert.Equal(label, await StoredAsync(key + "_label"));
    }

    [Fact] // 8 + 11 — landing list fields: http map link refused; Cairo hide-after stored as UTC; the page shows the new row
    public async Task Landing_list_fields_validate_and_save()
    {
        var (c, t) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumVenues);
        var title = Unique("venue")[..24];
        var bad = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumVenues), ("TextAr", title), ("LinkUrl", "http://maps.example.com/x")));
        Assert.Equal(HttpStatusCode.Redirect, bad.StatusCode);
        // Refused for THIS reason: the list page it redirects to shows the map-link message (TempData).
        Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.MapLinkInvalid), WebUtility.HtmlDecode(await c.GetStringAsync(bad.Headers.Location!.OriginalString)));
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
        // An unknown country code is refused too.
        var badCountry = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumVenues), ("TextAr", title), ("CountryCode", "XX")));
        Assert.Contains(Msg.Ar(MessageKeys.ContentCountryCode, Msg.Ar(MessageKeys.Fields.CountryCode)),
            WebUtility.HtmlDecode(await c.GetStringAsync(badCountry.Headers.Location!.OriginalString)));
        Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
        // Positive control: the same row with an https map link and an address is written (country upper-cased).
        try
        {
            var good = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumVenues), ("TextAr", title),
                ("LinkUrl", "https://maps.example.com/x"), ("LocalityAr", "الجيزة"), ("LocalityEn", "Giza"), ("CountryCode", "eg")));
            Assert.Equal(HttpStatusCode.Redirect, good.StatusCode);
            var venue = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.TextAr == title));
            Assert.Equal(("https://maps.example.com/x", "الجيزة", "Giza", "EG"), (venue.LinkUrl, venue.LocalityAr, venue.LocalityEn, venue.CountryCode));
        }
        finally
        {
            await f.DbAsync(async db => { db.ContentItems.RemoveRange(db.ContentItems.Where(i => i.TextAr == title)); return await db.SaveChangesAsync(); });
        }
        // Hassan R3: the locality's 100-character limit comes from ContentItemInput ([StringLength] + the resx label).
        try
        {
            var longCity = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumVenues), ("TextAr", title),
                ("LocalityAr", new string('م', 101))));
            Assert.Equal(HttpStatusCode.Redirect, longCity.StatusCode);
            Assert.Contains(Msg.Ar(MessageKeys.MaxLength, Msg.Ar(MessageKeys.Fields.Locality), 100),
                WebUtility.HtmlDecode(await c.GetStringAsync(longCity.Headers.Location!.OriginalString)));
            Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
        }
        finally
        {
            await f.DbAsync(async db => { db.ContentItems.RemoveRange(db.ContentItems.Where(i => i.TextAr == title)); return await db.SaveChangesAsync(); });
        }

        var stampBefore = await f.DbAsync(db => db.Pages.Where(p => p.Key == PageKeys.Forum).Select(p => p.UpdatedAt).SingleAsync());
        var ok = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumKeyDates), ("TextAr", title), ("DescriptionAr", "x"),
            ("HideAfterLocal", "2030-01-02T00:00"), ("LinkUrl", "https://ignored.example.com"), ("KickerAr", "ignored")));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        try
        {
            var row = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.TextAr == title));
            Assert.Equal(new DateTime(2030, 1, 1, 22, 0, 0), row.HideAfterUtc);
            Assert.Null(row.LinkUrl);   // a field the group does not use is never written
            Assert.Null(row.KickerAr);
            Assert.Contains(title, await f.NewClient().GetStringAsync("/forum"));
            // Sitemap lastmod source: the forum page's stamp moved with the list save.
            Assert.True(await f.DbAsync(db => db.Pages.Where(p => p.Key == PageKeys.Forum).Select(p => p.UpdatedAt).SingleAsync()) > stampBefore);
            // The stored stamp's date, not the wall clock (no flake at UTC midnight; Hassan 🔵6).
            var stamp = await f.DbAsync(db => db.Pages.Where(p => p.Key == PageKeys.Forum).Select(p => p.UpdatedAt).SingleAsync());
            Assert.Contains(stamp.ToString("yyyy-MM-dd"), Regex.Match(await f.NewClient().GetStringAsync("/sitemap.xml"),
                "<loc>[^<]*/forum</loc>\\s*<lastmod>([^<]+)</lastmod>").Groups[1].Value);
        }
        finally
        {
            await f.DbAsync(async db => { db.ContentItems.RemoveRange(db.ContentItems.Where(i => i.TextAr == title)); return await db.SaveChangesAsync(); });
        }
    }

    [Fact] // 8 — FAQ scope and package tone are whitelists
    public async Task Faq_scope_and_package_tone_are_whitelisted()
    {
        var (c, t) = await AdminAsync("/Admin/Faq/Create");
        var q = Unique("faq")[..24];
        var bad = await c.PostAsync("/Admin/Faq/Create", Form(t, ("QuestionAr", q), ("AnswerAr", "a"), ("Scope", "x"), ("IsActive", "false")));
        Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
        Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.FaqScopeInvalid), WebUtility.HtmlDecode(await bad.Content.ReadAsStringAsync()));
        Assert.False(await f.DbAsync(db => db.Faqs.AnyAsync(x => x.QuestionAr == q)));
        try
        {
            Assert.Equal(HttpStatusCode.Redirect, (await c.PostAsync("/Admin/Faq/Create", Form(t, ("QuestionAr", q), ("AnswerAr", "a"), ("Scope", "forum"), ("IsActive", "false")))).StatusCode);
            Assert.Equal(FaqScopes.Forum, await f.DbAsync(db => db.Faqs.Where(x => x.QuestionAr == q).Select(x => x.Scope).SingleAsync()));
            var list = await c.GetStringAsync("/Admin/Faq?scope=forum");
            Assert.Contains(q, list);
        }
        finally
        {
            await f.DbAsync(async db => { db.Faqs.RemoveRange(db.Faqs.Where(x => x.QuestionAr == q)); return await db.SaveChangesAsync(); });
        }

        var title = Unique("pkg")[..24];
        var badTone = await c.PostAsync("/Admin/SponsorshipPackages/Create", Form(t, ("Unit", "forum"), ("TitleAr", title), ("Tone", "x"), ("IsActive", "false")));
        Assert.Equal(HttpStatusCode.OK, badTone.StatusCode);
        Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.ToneInvalid), WebUtility.HtmlDecode(await badTone.Content.ReadAsStringAsync()));
        Assert.False(await f.DbAsync(db => db.SponsorshipPackages.AnyAsync(p => p.TitleAr == title)));
        try
        {
            // The badge's limit comes from PackageInput ([StringLength] with the resx label), not the controller.
            var longBadge = await c.PostAsync("/Admin/SponsorshipPackages/Create",
                Form(t, ("Unit", "forum"), ("TitleAr", title), ("BadgeAr", new string('ب', 101)), ("IsActive", "false")));
            Assert.Equal(HttpStatusCode.OK, longBadge.StatusCode);
            Assert.Contains(Msg.Ar(MessageKeys.MaxLength, Msg.Ar(MessageKeys.Fields.Badge), 100), WebUtility.HtmlDecode(await longBadge.Content.ReadAsStringAsync()));
            Assert.Equal(HttpStatusCode.Redirect, (await c.PostAsync("/Admin/SponsorshipPackages/Create",
                Form(t, ("Unit", "forum"), ("TitleAr", title), ("Tone", "gold"), ("BadgeAr", "شارة"), ("IsActive", "false")))).StatusCode);
            var p = await f.DbAsync(db => db.SponsorshipPackages.AsNoTracking().SingleAsync(x => x.TitleAr == title));
            Assert.Equal(("gold", "شارة"), (p.Tone, p.BadgeAr));
        }
        finally
        {
            await f.DbAsync(async db => { db.SponsorshipPackages.RemoveRange(db.SponsorshipPackages.Where(x => x.TitleAr == title)); return await db.SaveChangesAsync(); });
        }
    }
}
