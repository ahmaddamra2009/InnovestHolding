using System.Net;
using System.Text.RegularExpressions;
using InnovestHolding.Controllers.Admin;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Leads;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Migrations;
using InnovestHolding.Models;
using InnovestHolding.ViewModels.Public;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static InnovestHolding.Tests.TestHelpers;
using FF = InnovestHolding.Infrastructure.Localization.MessageKeys.ForumForms;

namespace InnovestHolding.Tests;

/// <summary>
/// F13b — the forum landing's four register forms (ARCHITECTURE-F13b §8, T1–T11, T13 link fallback, T15): each POST writes
/// to its OWN table only, refuses another form's option ids, keeps its own rate-limit bucket and volume window, closes with
/// its tab switch, and each form has its own admin screen that reads only its table. Every test that changes shared
/// content restores it in <c>finally</c> (the App collection shares one database).
/// </summary>
[Collection("App")]
public class ForumRegisterFormsTests(TestAppFactory f)
{
    public const string Attend = "attend", Exhibit = "exhibit", Partner = "partner", Startup = "startup";

    public static readonly TheoryData<string, bool> FormsByLanguage = new()
    {
        { Attend, false }, { Attend, true }, { Exhibit, false }, { Exhibit, true },
        { Partner, false }, { Partner, true }, { Startup, false }, { Startup, true },
    };

    public static readonly TheoryData<string> Forms = new() { Attend, Exhibit, Partner, Startup };

    private static string Endpoint(string tab, bool english = false) => (english ? "/en" : "") + "/forms/forum-" + tab;

    private static string Admin(string tab) => "/Admin/Forum" + char.ToUpperInvariant(tab[0]) + tab[1..];

    private async Task<(HttpClient Client, string Token)> ClientAsync(bool english = false, string? ip = null)
    {
        var client = f.NewClient(ip);
        return (client, await client.GetTokenAsync(english ? "/en/angel-network/join" : "/angel-network/join"));
    }

    /// <summary>The id of the n-th active option of a group (the order the page shows).</summary>
    private Task<int> Option(string group, int index = 0) => f.DbAsync(db => db.ContentItems.Where(i => i.Group == group && i.IsActive)
        .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Skip(index).Select(i => i.Id).FirstAsync());

    private Task<string> OptionText(int id) => f.DbAsync(db => db.ContentItems.Where(i => i.Id == id).Select(i => i.TextAr).SingleAsync());

    /// <summary>The select fields of each form with their own group.</summary>
    private static readonly Dictionary<string, (string Field, string Group)[]> Selects = new()
    {
        [Attend] = [("RoleId", ContentItemGroups.ForumAttendRoles), ("DaysId", ContentItemGroups.ForumAttendDays)],
        [Exhibit] = [("SectorId", ContentItemGroups.ForumExhibitSectors), ("BoothTypeId", ContentItemGroups.ForumBoothTypes)],
        [Partner] = [("PartnershipTypeId", ContentItemGroups.ForumPartnerTypes)],
        [Startup] = [("SectorId", ContentItemGroups.ForumStartupSectors), ("StageId", ContentItemGroups.ForumStartupStages)],
    };

    /// <summary>A complete valid body of the form (option ids = the first of the form's own groups).</summary>
    private async Task<List<(string, string)>> ValidAsync(string tab, string email, string name = "QA Forum Person")
    {
        List<(string, string)> body = [("FullName", name), ("Email", email), ("Phone", "+20 100 000"), ("Consent", "true")];
        foreach (var (field, group) in Selects[tab]) body.Add((field, (await Option(group)).ToString()));
        body.AddRange(tab switch
        {
            Attend => [("Organization", "QA Org"), ("JobTitle", "Tester"), ("Country", "Egypt")],
            Exhibit => [("Organization", "QA Exhibitor"), ("Notes", "Corner please")],
            Partner => [("Organization", "QA Partner"), ("JobTitle", "CMO"), ("Goals", "Visibility")],
            _ => [("StartupName", "QA Startup"), ("WebsiteUrl", "https://example.com/deck"), ("Country", "Jordan"), ("Pitch", "We test things")],
        });
        return body;
    }

    private static List<(string, string)> Without(List<(string, string)> body, string field) => body.Where(p => p.Item1 != field).ToList();

    private static List<(string, string)> With(List<(string, string)> body, string field, string value) => [.. Without(body, field), (field, value)];

    /// <summary>Rows with this email in each of the four tables, in tab order.</summary>
    private Task<int[]> CountsAsync(string email) => f.DbAsync(async db => new[]
    {
        await db.ForumAttendRegistrations.CountAsync(r => r.Email == email),
        await db.ForumExhibitBookings.CountAsync(r => r.Email == email),
        await db.ForumPartnerRequests.CountAsync(r => r.Email == email),
        await db.ForumStartupApplications.CountAsync(r => r.Email == email),
    });

    private static int Index(string tab) => Array.IndexOf([Attend, Exhibit, Partner, Startup], tab);

    private static int[] Only(string tab) { var c = new int[4]; c[Index(tab)] = 1; return c; }

    private Task<ForumFormEntry> RowAsync(string tab, string email) => f.DbAsync<ForumFormEntry>(async db => tab switch
    {
        Attend => await db.ForumAttendRegistrations.AsNoTracking().SingleAsync(r => r.Email == email),
        Exhibit => await db.ForumExhibitBookings.AsNoTracking().SingleAsync(r => r.Email == email),
        Partner => await db.ForumPartnerRequests.AsNoTracking().SingleAsync(r => r.Email == email),
        _ => await db.ForumStartupApplications.AsNoTracking().SingleAsync(r => r.Email == email),
    });

    private static async Task<string> Message(HttpResponseMessage r) => (await r.JsonAsync()).GetProperty("message").GetString()!;

    private Task SetContentAsync(string key, string value) => f.DbAsync(async db =>
    {
        (await db.SiteContents.SingleAsync(s => s.SectionKey == key)).ContentAr = value;
        return await db.SaveChangesAsync();
    });

    private Task<string> ContentAsync(string key) => f.DbAsync(db => db.SiteContents.Where(s => s.SectionKey == key).Select(s => s.ContentAr).SingleAsync());

    private async Task<string> SuccessTextAsync(string tab, bool english)
    {
        var row = await f.DbAsync(db => db.SiteContents.AsNoTracking().SingleAsync(s => s.SectionKey == ContentKeys.Register.Key(tab, "success")));
        return (english && !string.IsNullOrWhiteSpace(row.ContentEn) ? row.ContentEn : row.ContentAr).Trim();
    }

    // ── T1: one row in its own table, none in the other three; snapshots, culture, consent, UTM; the tab's success text ──

    [Theory]
    [MemberData(nameof(FormsByLanguage))]
    public async Task T1_a_valid_post_writes_one_row_in_its_own_table_only(string tab, bool english)
    {
        var (c, t) = await ClientAsync(english);
        var email = Unique("t1" + tab) + "@example.com";
        var body = await ValidAsync(tab, email);
        body.AddRange([("UtmSource", "newsletter"), ("UtmCampaign", "dec"), ("IsRead", "true"), ("Status", "closed"), ("AdminNote", "x")]);
        var before = DateTime.UtcNow.AddSeconds(-1);

        var r = await c.PostAsync(Endpoint(tab, english), Form(t, [.. body]));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var json = await r.JsonAsync();
        Assert.True(json.GetProperty("success").GetBoolean());
        Assert.Equal(await SuccessTextAsync(tab, english), json.GetProperty("message").GetString());

        Assert.Equal(Only(tab), await CountsAsync(email));   // R1: its own table, nothing in the other three
        var row = await RowAsync(tab, email);
        Assert.Equal(english ? "en" : "ar", row.Culture);
        Assert.NotEqual(default, row.ConsentAt);
        Assert.InRange(row.CreatedAt, before, DateTime.UtcNow.AddSeconds(1));
        Assert.Equal(("newsletter", (string?)null, "dec"), (row.UtmSource, row.UtmMedium, row.UtmCampaign));
        Assert.Equal((false, LeadStatus.New, (string?)null), (row.IsRead, row.Status, row.AdminNote));   // over-posting ignored
        Assert.Equal("+20 100 000", row.Phone);

        // The Arabic snapshot of every chosen option, whatever the page language.
        var texts = new List<string>();
        foreach (var (_, group) in Selects[tab]) texts.Add(await OptionText(await Option(group)));
        string[] stored = row switch
        {
            ForumAttendRegistration a => [a.Role, a.Days],
            ForumExhibitBooking e => [e.Sector, e.BoothType],
            ForumPartnerRequest p => [p.PartnershipType],
            ForumStartupApplication s => [s.Sector, s.Stage],
            _ => [],
        };
        Assert.Equal(texts, stored);
    }

    // ── T2: every missing required field (Phone included), in the form's field order, ar + en ──

    private static readonly Dictionary<string, (string[] Required, string[] Order, string FirstLabel)> Rules = new()
    {
        [Attend] = (["FullName", "RoleId", "Email", "Phone", "DaysId", "Consent"], ForumFieldOrder.Attend, FF.AttendName),
        [Exhibit] = (["Organization", "SectorId", "FullName", "BoothTypeId", "Email", "Phone", "Consent"], ForumFieldOrder.Exhibit, FF.ExhibitOrganization),
        [Partner] = (["Organization", "PartnershipTypeId", "FullName", "Email", "Phone", "Consent"], ForumFieldOrder.Partner, FF.PartnerOrganization),
        [Startup] = (["StartupName", "FullName", "SectorId", "StageId", "Email", "Phone", "Pitch", "Consent"], ForumFieldOrder.Startup, FF.StartupName),
    };

    [Theory]
    [MemberData(nameof(FormsByLanguage))]
    public async Task T2_missing_required_fields_are_listed_in_the_form_order(string tab, bool english)
    {
        var (c, t) = await ClientAsync(english);
        var (required, order, firstLabel) = Rules[tab];
        var r = await c.PostAsync(Endpoint(tab, english), Form(t, [("Website", "")]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var json = await r.JsonAsync();
        Assert.False(json.GetProperty("success").GetBoolean());
        var fields = json.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()!).ToList();
        Assert.Equal(order.Where(required.Contains), fields);
        Assert.Equal(fields[0], json.GetProperty("field").GetString());
        string L(string key) => english ? Msg.En(key) : Msg.Ar(key);
        var expected = english ? Msg.En(MessageKeys.Required, L(firstLabel)) : Msg.Ar(MessageKeys.Required, L(firstLabel));
        Assert.Equal(expected, json.GetProperty("message").GetString());

        // Each required field alone: missing it is the one error (Phone too — the source marks it required).
        var email = Unique("t2" + tab) + "@example.com";
        var valid = await ValidAsync(tab, email);
        foreach (var field in new[] { "Phone", required[0] })
        {
            var (c2, t2) = await ClientAsync(english);
            var one = await c2.PostAsync(Endpoint(tab, english), Form(t2, [.. Without(valid, field)]));
            Assert.Equal(HttpStatusCode.BadRequest, one.StatusCode);
            Assert.Equal([field], (await one.JsonAsync()).GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToList());
        }
        Assert.Equal(new int[4], await CountsAsync(email));
    }

    // ── T3: another form's option id, an inactive one, an unknown one → 400 BadChoice, nothing written ──

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task T3_option_ids_outside_the_forms_own_groups_are_refused(string tab)
    {
        var email = Unique("t3" + tab) + "@example.com";
        var valid = await ValidAsync(tab, email);
        var (field, ownGroup) = Selects[tab][0];
        // An id of every OTHER form's groups (the exhibit and startup sectors carry the same texts: their ids still differ).
        var foreign = Selects.Where(s => s.Key != tab).SelectMany(s => s.Value).Select(s => s.Group).ToList();
        var inactive = await f.DbAsync(async db =>
        {
            var item = new ContentItem { Group = ownGroup, TextAr = "خيار معطل", SortOrder = 99, IsActive = false, CreatedAt = DateTime.UtcNow };
            db.ContentItems.Add(item);
            await db.SaveChangesAsync();
            return item.Id;
        });
        try
        {
            var bad = new List<int> { inactive, int.MaxValue };
            foreach (var g in foreign) bad.Add(await Option(g));
            foreach (var id in bad)
            {
                var (c, t) = await ClientAsync(english: true);
                var r = await c.PostAsync(Endpoint(tab, true), Form(t, [.. With(valid, field, id.ToString())]));
                Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
                var json = await r.JsonAsync();
                Assert.Equal(field, json.GetProperty("field").GetString());
                Assert.Equal(Msg.En(MessageKeys.OptionInvalid, Msg.En(Rules[tab].Order.Contains(field) ? LabelOf(tab, field) : field)), json.GetProperty("message").GetString());
            }
            Assert.Equal(new int[4], await CountsAsync(email));

            // Negative control: the same post with the form's own active id writes exactly one row.
            var (c2, t2) = await ClientAsync(english: true);
            Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync(Endpoint(tab, true), Form(t2, [.. valid]))).StatusCode);
            Assert.Equal(Only(tab), await CountsAsync(email));
        }
        finally
        {
            await f.DbAsync(db => { db.ContentItems.Remove(db.ContentItems.Single(i => i.Id == inactive)); return db.SaveChangesAsync(); });
        }
    }

    private static string LabelOf(string tab, string field) => (tab, field) switch
    {
        (Attend, "RoleId") => FF.Role,
        (Exhibit, "SectorId") or (Startup, "SectorId") => FF.Sector,
        (Partner, "PartnershipTypeId") => FF.PartnershipType,
        _ => field,
    };

    // ── T4: the honeypot answers the success text and writes nothing ──

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task T4_honeypot_answers_success_and_writes_nothing(string tab)
    {
        var email = Unique("t4" + tab) + "@example.com";
        var valid = await ValidAsync(tab, email);
        var (c, t) = await ClientAsync();
        var r = await c.PostAsync(Endpoint(tab), Form(t, [.. valid, ("Website", "http://bot.example")]));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(await SuccessTextAsync(tab, false), await Message(r));
        Assert.Equal(new int[4], await CountsAsync(email));
        // Negative control: the same post with an empty Website writes one row.
        var (c2, t2) = await ClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync(Endpoint(tab), Form(t2, [.. valid, ("Website", "")]))).StatusCode);
        Assert.Equal(Only(tab), await CountsAsync(email));
    }

    // ── T5: antiforgery, section hidden, page unpublished, tab switch ──

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task T5_without_a_token_the_post_is_refused(string tab)
    {
        var email = Unique("t5" + tab) + "@example.com";
        var r = await f.NewClient().PostAsync(Endpoint(tab), Form([.. await ValidAsync(tab, email)]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(new int[4], await CountsAsync(email));
    }

    private async Task<HttpStatusCode[]> PostAllAsync(string email)
    {
        var codes = new List<HttpStatusCode>();
        foreach (var tab in new[] { Attend, Exhibit, Partner, Startup })
        {
            var (c, t) = await ClientAsync();
            codes.Add((await c.PostAsync(Endpoint(tab), Form(t, [.. await ValidAsync(tab, email)]))).StatusCode);
        }
        return [.. codes];
    }

    [Fact]
    public async Task T5_a_tab_switched_off_is_404_and_the_other_three_still_accept()
    {
        var key = ContentKeys.Register.Switch(Attend);
        var email = Unique("t5switch") + "@example.com";
        await SetContentAsync(key, ContentKeys.Register.Off);
        try
        {
            Assert.Equal([HttpStatusCode.NotFound, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK], await PostAllAsync(email));
            Assert.Equal(new[] { 0, 1, 1, 1 }, await CountsAsync(email));
            // Anything but "1" is off (a stray value never opens the form).
            await SetContentAsync(key, "yes");
            var (c, t) = await ClientAsync();
            Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync(Endpoint(Attend), Form(t, [.. await ValidAsync(Attend, email)]))).StatusCode);
        }
        finally
        {
            await SetContentAsync(key, ContentKeys.Register.On);
        }
        // Negative control: switched on again, the same post is accepted.
        var (c2, t2) = await ClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync(Endpoint(Attend), Form(t2, [.. await ValidAsync(Attend, email)]))).StatusCode);
        Assert.Equal(new[] { 1, 1, 1, 1 }, await CountsAsync(email));
    }

    [Fact]
    public async Task T5_a_hidden_register_section_or_an_unpublished_forum_closes_all_four()
    {
        var email = Unique("t5closed") + "@example.com";
        Task SetVisible(bool visible) => f.DbAsync(async db =>
        {
            (await db.PageSections.SingleAsync(s => s.PageKey == PageKeys.Forum && s.SectionKey == "register")).IsVisible = visible;
            return await db.SaveChangesAsync();
        });
        Task SetPublished(bool published) => f.DbAsync(async db =>
        {
            (await db.Pages.SingleAsync(p => p.Key == PageKeys.Forum)).IsPublished = published;
            return await db.SaveChangesAsync();
        });
        var notFound = Enumerable.Repeat(HttpStatusCode.NotFound, 4).ToArray();
        await SetVisible(false);
        try { Assert.Equal(notFound, await PostAllAsync(email)); }
        finally { await SetVisible(true); }
        await SetPublished(false);
        try { Assert.Equal(notFound, await PostAllAsync(email)); }
        finally { await SetPublished(true); }
        Assert.Equal(new int[4], await CountsAsync(email));
        Assert.Equal(Enumerable.Repeat(HttpStatusCode.OK, 4), await PostAllAsync(email));   // negative control
    }

    // ── T6: one rate-limit bucket per form; one volume window per form ──

    [Fact]
    public async Task T6_each_form_has_its_own_rate_limit_bucket()
    {
        var ip = NewIp();
        var email = Unique("t6rl") + "@example.com";
        var valid = await ValidAsync(Attend, email);
        var (ar, tAr) = await ClientAsync(ip: ip);
        var (en, tEn) = await ClientAsync(english: true, ip: ip);
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.OK, (await ar.PostAsync(Endpoint(Attend), Form(tAr, [.. valid]))).StatusCode);
        for (var i = 0; i < 2; i++) Assert.Equal(HttpStatusCode.OK, (await en.PostAsync(Endpoint(Attend, true), Form(tEn, [.. valid]))).StatusCode);
        var limited = await en.PostAsync(Endpoint(Attend, true), Form(tEn, [.. valid]));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(Msg.En(MessageKeys.TooManyRequests), await Message(limited));
        // The same address keeps its own bucket for each of the other three forms.
        foreach (var tab in new[] { Exhibit, Partner, Startup })
            Assert.Equal(HttpStatusCode.OK, (await ar.PostAsync(Endpoint(tab), Form(tAr, [.. await ValidAsync(tab, email)]))).StatusCode);
        Assert.Equal(new[] { 5, 1, 1, 1 }, await CountsAsync(email));
    }

    [Fact]
    public async Task T6_a_full_volume_window_names_the_contact_email_and_spares_the_other_forms()
    {
        var sink = new CapturingLoggerProvider();
        await using var app = f.WithWebHostBuilder(b => b.UseSetting("Security:RateLimit:LeadFormGlobalPermitLimit", "1")
            .ConfigureLogging(l => l.AddProvider(sink)));
        async Task<HttpResponseMessage> Post(string tab, bool english, List<(string, string)> body)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.Header, NewIp());
            var token = await client.GetTokenAsync(english ? "/en/angel-network/join" : "/angel-network/join");
            return await client.PostAsync(Endpoint(tab, english), Form(token, [.. body]));
        }
        var contact = (await ContentAsync("contact_email")).Trim();
        var email = Unique("t6vol") + "@example.com";
        var attend = await ValidAsync(Attend, email);
        Assert.Equal(HttpStatusCode.OK, (await Post(Attend, false, attend)).StatusCode);
        var full = await Post(Attend, true, attend);
        Assert.Equal(HttpStatusCode.TooManyRequests, full.StatusCode);
        Assert.Equal(Msg.En(MessageKeys.LeadFormFull, contact), await Message(full));
        foreach (var tab in new[] { Exhibit, Partner, Startup })
            Assert.Equal(HttpStatusCode.OK, (await Post(tab, false, await ValidAsync(tab, email))).StatusCode);
        Assert.Equal(new[] { 1, 1, 1, 1 }, await CountsAsync(email));
        var warning = Assert.Single(sink.Lines, l => l.StartsWith("InnovestHolding.Infrastructure.Forms.LeadVolumeGuard|"));
        Assert.Contains("ForumAttend", warning);
        Assert.DoesNotContain(sink.Lines, l => l.Contains(email));
    }

    // ── T7: UTM cleaning; the startup website must be https ──

    [Fact]
    public async Task T7_utm_values_are_cleaned_and_never_refuse_a_post()
    {
        var email = Unique("t7") + "@example.com";
        var (c, t) = await ClientAsync();
        var long101 = new string('u', 101);
        var r = await c.PostAsync(Endpoint(Partner), Form(t, [.. await ValidAsync(Partner, email),
            ("UtmSource", long101), ("UtmMedium", "  e\u0007ma\u200Bil\u202E  "), ("UtmCampaign", "   "), ("UtmContent", string.Concat(Enumerable.Repeat("\U0001F600", 60))), ("utm_foo", "x")]));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var row = await RowAsync(Partner, email);
        Assert.Equal(new string('u', 100), row.UtmSource);
        Assert.Equal("email", row.UtmMedium);            // control and format characters dropped, trimmed
        Assert.Null(row.UtmCampaign);                    // blank → NULL
        Assert.Null(row.UtmTerm);                        // absent → NULL
        Assert.Equal(100, row.UtmContent!.Length);       // cut at 100 UTF-16 units, never half a surrogate pair
        Assert.False(char.IsHighSurrogate(row.UtmContent[^1]));
        Assert.Equal(row.UtmContent, ForumUtm.Clean(string.Concat(Enumerable.Repeat("\U0001F600", 60))));

        Assert.Null(ForumUtm.Clean(null));
        Assert.Equal("a", ForumUtm.Clean("\ta\r\n"));
        Assert.Equal(99, ForumUtm.Clean("x" + string.Concat(Enumerable.Repeat("\U0001F600", 60)))!.Length);   // 1 + 49 pairs: the 50th pair would split
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://exa mple.com")]
    public async Task T7_the_startup_website_must_be_an_https_url(string url)
    {
        var email = Unique("t7url") + "@example.com";
        var (c, t) = await ClientAsync();
        var r = await c.PostAsync(Endpoint(Startup), Form(t, [.. With(await ValidAsync(Startup, email), "WebsiteUrl", url)]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("WebsiteUrl", (await r.JsonAsync()).GetProperty("field").GetString());
        Assert.Equal(new int[4], await CountsAsync(email));
    }

    // ── T9: a submission does not drop the content snapshot; a content save does ──

    [Fact]
    public async Task T9_a_submission_keeps_the_content_snapshot_and_a_content_save_drops_it()
    {
        Assert.False(ContentCacheInvalidationInterceptor.IsContent(new ForumAttendRegistration()));
        Assert.False(ContentCacheInvalidationInterceptor.IsContent(new ForumExhibitBooking()));
        Assert.False(ContentCacheInvalidationInterceptor.IsContent(new ForumPartnerRequest()));
        Assert.False(ContentCacheInvalidationInterceptor.IsContent(new ForumStartupApplication()));
        Assert.False(ContentCacheInvalidationInterceptor.IsContent(new Registration()));
        Assert.False(ContentCacheInvalidationInterceptor.IsContent(new ContactMessage()));
        Assert.True(ContentCacheInvalidationInterceptor.IsContent(new SiteContent()));
        Assert.True(ContentCacheInvalidationInterceptor.IsContent(new ContentItem()));

        var cache = f.Services.GetRequiredService<ISiteContentCache>();
        var email = Unique("t9") + "@example.com";
        var before = await cache.GetAsync(CancellationToken.None);
        var (c, t) = await ClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync(Endpoint(Exhibit), Form(t, [.. await ValidAsync(Exhibit, email)]))).StatusCode);
        Assert.Same(before, await cache.GetAsync(CancellationToken.None));
        // Negative control: an admin content save (same context type, same interceptor) drops it.
        var key = ContentKeys.Register.Key(Exhibit, "foot");
        var old = await ContentAsync(key);
        await SetContentAsync(key, old + " ");
        try { Assert.NotSame(before, await cache.GetAsync(CancellationToken.None)); }
        finally { await SetContentAsync(key, old); }
    }

    // ── T8: each admin screen reads only its own table ──

    private async Task<(int[] Ids, string Marker)> SeedOneInEachAsync(string formula = "QA")
    {
        var marker = Unique("t8");
        var now = DateTime.UtcNow;
        var ids = await f.DbAsync(async db =>
        {
            var a = new ForumAttendRegistration { FullName = formula + " Attend " + marker, Email = "a." + marker + "@example.com", Phone = "1", Role = "مستثمر", Days = "12 يناير فقط", Culture = "ar", ConsentAt = now, CreatedAt = now, UtmSource = "src-" + marker };
            var e = new ForumExhibitBooking { FullName = "Exhibit " + marker, Email = "e." + marker + "@example.com", Phone = "1", Organization = "Org", Sector = "صحة", BoothType = "جناح شركة ناشئة", Culture = "ar", ConsentAt = now, CreatedAt = now };
            var p = new ForumPartnerRequest { FullName = "Partner " + marker, Email = "p." + marker + "@example.com", Phone = "1", Organization = "Org", PartnershipType = "شريك ذهبي", Culture = "en", ConsentAt = now, CreatedAt = now };
            var s = new ForumStartupApplication { FullName = "Startup " + marker, Email = "s." + marker + "@example.com", Phone = "1", StartupName = "S", Sector = "صحة", Stage = "منتج في السوق", Pitch = "p", Culture = "ar", ConsentAt = now, CreatedAt = now };
            db.AddRange(a, e, p, s);
            await db.SaveChangesAsync();
            return new[] { a.Id, e.Id, p.Id, s.Id };
        });
        return (ids, marker);
    }

    private static readonly string[] Names = ["Attend", "Exhibit", "Partner", "Startup"];

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task T8_anonymous_is_sent_to_the_login_page(string tab)
    {
        foreach (var path in new[] { Admin(tab), Admin(tab) + "/Details/1", Admin(tab) + "/Export" })
        {
            var r = await f.NewClient().GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.Contains("/Account/Login", r.Headers.Location!.OriginalString);
        }
        var anon = f.NewClient();
        var token = await anon.GetTokenAsync("/Account/Login");
        var post = await anon.PostAsync(Admin(tab) + "/Delete", Form(token, ("id", "1")));
        Assert.Contains("/Account/Login", post.Headers.Location!.OriginalString);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task T8_each_screen_lists_details_and_changes_only_its_own_table(string tab)
    {
        var (ids, marker) = await SeedOneInEachAsync();
        var i = Index(tab);
        var id = ids[i];
        var client = await f.SignedInClientAsync();

        var list = await client.GetStringAsync(Admin(tab));
        Assert.Contains(Names[i] + " " + marker, list);
        foreach (var other in Names.Where((_, j) => j != i)) Assert.DoesNotContain(other + " " + marker, list);   // R2
        Assert.Contains("<title>" + FormInboxes.Title(Admin(tab)[7..]) + " - ", list);

        var detail = await client.GetStringAsync($"{Admin(tab)}/Details/{id}");
        Assert.Contains(Names[i] + " " + marker, detail);
        if (tab == Attend) { Assert.Contains("id=\"utm\"", detail); Assert.Contains("src-" + marker, detail); }
        else Assert.DoesNotContain("id=\"utm\"", detail);   // no empty UTM block
        var token = ExtractToken(detail);

        // Without a token nothing changes.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(Admin(tab) + "/ToggleRead", Form(("id", id.ToString())))).StatusCode);
        Assert.False((await RowByIdAsync(tab, id)).IsRead);

        var toggled = await client.PostAsync(Admin(tab) + "/ToggleRead", Form(token, ("id", id.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, toggled.StatusCode);
        Assert.True((await RowByIdAsync(tab, id)).IsRead);
        var updated = await client.PostAsync(Admin(tab) + "/Update", Form(token, ("Id", id.ToString()), ("Status", "contacted"), ("AdminNote", "Called <b>Monday</b>")));
        Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);
        var row = await RowByIdAsync(tab, id);
        Assert.Equal((LeadStatus.Contacted, "Called <b>Monday</b>"), (row.Status, row.AdminNote));
        Assert.Contains("Called &lt;b&gt;Monday&lt;/b&gt;", await client.GetStringAsync($"{Admin(tab)}/Details/{id}"));
        await client.PostAsync(Admin(tab) + "/Update", Form(token, ("Id", id.ToString()), ("Status", "Closed")));   // not a key: refused
        Assert.Equal(LeadStatus.Contacted, (await RowByIdAsync(tab, id)).Status);
        Assert.Contains(Names[i] + " " + marker, await client.GetStringAsync(Admin(tab) + "?status=contacted&read=read"));
        Assert.DoesNotContain(Names[i] + " " + marker, await client.GetStringAsync(Admin(tab) + "?read=unread"));

        // The other three rows are untouched by all of this.
        foreach (var (other, j) in new[] { Attend, Exhibit, Partner, Startup }.Select((o, j) => (o, j)).Where(x => x.j != i))
        {
            var o = await RowByIdAsync(other, ids[j]);
            Assert.Equal((false, LeadStatus.New, (string?)null), (o.IsRead, o.Status, o.AdminNote));
        }

        var deleted = await client.PostAsync(Admin(tab) + "/Delete", Form(token, ("id", id.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.False(await ExistsAsync(tab, id));
        Assert.Equal(3, await CountAllAsync(marker));
    }

    private Task<int> CountAllAsync(string marker) => f.DbAsync(async db =>
        await db.ForumAttendRegistrations.CountAsync(r => r.Email.Contains(marker)) + await db.ForumExhibitBookings.CountAsync(r => r.Email.Contains(marker))
        + await db.ForumPartnerRequests.CountAsync(r => r.Email.Contains(marker)) + await db.ForumStartupApplications.CountAsync(r => r.Email.Contains(marker)));

    private Task<bool> ExistsAsync(string tab, int id) => f.DbAsync(db => tab switch
    {
        Attend => db.ForumAttendRegistrations.AnyAsync(r => r.Id == id),
        Exhibit => db.ForumExhibitBookings.AnyAsync(r => r.Id == id),
        Partner => db.ForumPartnerRequests.AnyAsync(r => r.Id == id),
        _ => db.ForumStartupApplications.AnyAsync(r => r.Id == id),
    });

    private Task<ForumFormEntry> RowByIdAsync(string tab, int id) => f.DbAsync<ForumFormEntry>(async db => tab switch
    {
        Attend => await db.ForumAttendRegistrations.AsNoTracking().SingleAsync(r => r.Id == id),
        Exhibit => await db.ForumExhibitBookings.AsNoTracking().SingleAsync(r => r.Id == id),
        Partner => await db.ForumPartnerRequests.AsNoTracking().SingleAsync(r => r.Id == id),
        _ => await db.ForumStartupApplications.AsNoTracking().SingleAsync(r => r.Id == id),
    });

    [Fact] // an id present in one table only is 404 on another screen (ids are per table: pick one that only attend has)
    public async Task T8_an_id_of_another_forms_table_is_404()
    {
        var (ids, _) = await SeedOneInEachAsync();
        var max = await f.DbAsync(async db => new[]
        {
            await db.ForumExhibitBookings.MaxAsync(r => (int?)r.Id) ?? 0, await db.ForumPartnerRequests.MaxAsync(r => (int?)r.Id) ?? 0,
            await db.ForumStartupApplications.MaxAsync(r => (int?)r.Id) ?? 0,
        }.Max());
        var attendOnly = await f.DbAsync(async db =>
        {
            ForumAttendRegistration last = null!;
            do
            {
                last = new ForumAttendRegistration { FullName = "Only attend", Email = Unique("only") + "@example.com", Phone = "1", Culture = "ar", CreatedAt = DateTime.UtcNow };
                db.ForumAttendRegistrations.Add(last);
                await db.SaveChangesAsync();
            } while (last.Id <= max);
            return last.Id;
        });
        var client = await f.SignedInClientAsync();
        var token = await client.GetTokenAsync(Admin(Exhibit));
        foreach (var tab in new[] { Exhibit, Partner, Startup })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Admin(tab)}/Details/{attendOnly}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(Admin(tab) + "/ToggleRead", Form(token, ("id", attendOnly.ToString())))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(Admin(tab) + "/Update", Form(token, ("Id", attendOnly.ToString()), ("Status", "closed")))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(Admin(tab) + "/Delete", Form(token, ("id", attendOnly.ToString())))).StatusCode);
        }
        var row = await RowByIdAsync(Attend, attendOnly);
        Assert.Equal((false, LeadStatus.New), (row.IsRead, row.Status));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Admin(Attend)}/Details/{attendOnly}")).StatusCode);   // control
        Assert.NotEmpty(ids);
    }

    [Theory]
    [MemberData(nameof(Forms))]
    public async Task T8_export_has_the_forms_own_columns_and_rows_only(string tab)
    {
        var (_, marker) = await SeedOneInEachAsync(formula: "=1+1");
        var client = await f.SignedInClientAsync();
        var r = await client.GetAsync(Admin(tab) + "/Export");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("text/csv", r.Content.Headers.ContentType!.MediaType);
        Assert.Contains("forum-" + tab, r.Content.Headers.ContentDisposition!.ToString());
        Assert.Equal("no-store", r.Headers.CacheControl!.ToString());
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var header = text[..text.IndexOf("\r\n", StringComparison.Ordinal)];
        string H(string key) => "\"" + Msg.Ar(key) + "\"";
        Assert.StartsWith(H(MessageKeys.Admin.CsvId) + ",", header);
        Assert.EndsWith(H(MessageKeys.Admin.CsvUtmContent), header);
        var own = tab switch
        {
            Attend => new[] { MessageKeys.Admin.CsvRole, MessageKeys.Admin.CsvDays },
            Exhibit => [MessageKeys.Admin.CsvBoothType, MessageKeys.Admin.CsvNotes],
            Partner => [MessageKeys.Admin.CsvPartnershipType, MessageKeys.Admin.CsvGoals],
            _ => [MessageKeys.Admin.CsvStartupName, MessageKeys.Admin.CsvPitch],
        };
        string[] all = [MessageKeys.Admin.CsvRole, MessageKeys.Admin.CsvDays, MessageKeys.Admin.CsvBoothType, MessageKeys.Admin.CsvNotes,
            MessageKeys.Admin.CsvPartnershipType, MessageKeys.Admin.CsvGoals, MessageKeys.Admin.CsvStartupName, MessageKeys.Admin.CsvPitch];
        foreach (var k in all) Assert.Equal(own.Contains(k), header.Contains(H(k)));
        Assert.DoesNotContain("\"النوع\"", header);   // one form: no type column
        var i = Index(tab);
        Assert.Contains(Names[i] + " " + marker, text);
        foreach (var other in Names.Where((_, j) => j != i)) Assert.DoesNotContain(other + " " + marker, text);
        if (tab == Attend) Assert.Contains("\"'=1+1 Attend " + marker + "\"", text);   // formula neutralised
    }

    // ── T10/T11: no all-forms list; the sidebar group and a badge per form; the dashboard cards ──

    [Fact]
    public async Task T10_the_all_forms_list_is_gone_and_each_older_inbox_still_opens()
    {
        var client = await f.SignedInClientAsync();
        foreach (var path in new[] { "/Admin/Leads", "/Admin/Leads/Export", "/Admin/Leads?read=unread", "/Admin/Registrations" })
        {
            var r = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.Equal("/Admin", r.Headers.Location!.OriginalString);
        }
        // F14: every older form has its own screen (its own table).
        foreach (var form in FormInboxes.Leads)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/" + form.Controller)).StatusCode);
        var dashboard = await client.GetStringAsync("/Admin/Dashboard");
        Assert.DoesNotContain("كل الطلبات", dashboard);
        Assert.DoesNotContain("href=\"/Admin/Leads", dashboard);
    }

    [Fact]
    public async Task T11_each_forum_form_has_its_own_sidebar_link_badge_and_dashboard_card()
    {
        // 2 unread attend rows, nothing unread elsewhere.
        await f.DbAsync(async db =>
        {
            await db.ForumAttendRegistrations.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true));
            await db.ForumExhibitBookings.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true));
            await db.ForumPartnerRequests.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true));
            await db.ForumStartupApplications.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true));
            for (var n = 0; n < 2; n++)
                db.ForumAttendRegistrations.Add(new ForumAttendRegistration { FullName = "Badge", Email = Unique("badge") + "@example.com", Phone = "1", Culture = "ar", CreatedAt = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });
        var counts = await f.DbAsync(db => LeadInbox.UnreadAsync(db));
        Assert.Equal((2, 0, 0, 0), (counts.ForumAttend, counts.ForumExhibit, counts.ForumPartner, counts.ForumStartup));
        var client = await f.SignedInClientAsync();
        var html = await client.GetStringAsync("/Admin/Dashboard");
        Assert.Contains(FormInboxes.ForumGroupTitle, html);
        foreach (var (controller, title, _) in FormInboxes.Forum)
        {
            var link = Regex.Match(html, $"<a href=\"/Admin/{controller}\" class=\"sidebar-link( active)?\"[^>]*>(.*?)</a>", RegexOptions.Singleline);
            Assert.True(link.Success, controller);
            Assert.Contains(title, link.Groups[2].Value);
            if (controller == "ForumAttend") Assert.Contains("<span class=\"sidebar-badge\">2</span>", link.Groups[2].Value);
            else Assert.DoesNotContain("sidebar-badge", link.Groups[2].Value);
        }
        var card = html[html.IndexOf("id=\"forum-register-unread\"", StringComparison.Ordinal)..];
        Assert.Contains("href=\"/Admin/ForumAttend?read=unread\"", card);
        Assert.Contains("href=\"/Admin/ForumExhibit\"", card);
        // The own screen is the current sidebar link.
        var own = await client.GetStringAsync("/Admin/ForumAttend");
        Assert.Matches("<a href=\"/Admin/ForumAttend\" class=\"sidebar-link active\"", own);
        Assert.DoesNotMatch("<a href=\"/Admin/ForumExhibit\" class=\"sidebar-link active\"", own);
    }

    // ── T13 (backend part): the landing's buttons target the form, else #register, else nothing ──

    private static string Hrefs(string html) => string.Join(" ", Regex.Matches(html, "href=\"(#register[^\"]*)\"").Select(m => m.Groups[1].Value).Distinct().Order());

    [Theory]
    [InlineData("/forum")]
    [InlineData("/en/forum")]
    public async Task T13_buttons_fall_back_to_the_register_section_then_disappear(string path)
    {
        var keys = new[] { Attend, Exhibit, Partner, Startup, "package" }.Select(ContentKeys.Register.Switch).ToArray();   // + the package tab (F19)
        var all = await f.NewClient().GetStringAsync(path);
        Assert.Contains("href=\"#register-attend\"", all);
        Assert.Contains("href=\"#register-exhibit\"", all);
        Assert.Contains("href=\"#register-partner\"", all);
        Assert.Contains("href=\"#register-startup\"", all);
        try
        {
            await SetContentAsync(keys[0], ContentKeys.Register.Off);
            var noAttend = await f.NewClient().GetStringAsync(path);
            Assert.DoesNotContain("href=\"#register-attend\"", noAttend);
            Assert.Contains("href=\"#register\"", noAttend);           // the hero's first button falls back to the section
            Assert.Contains("href=\"#register-exhibit\"", noAttend);

            foreach (var k in keys) await SetContentAsync(k, ContentKeys.Register.Off);
            var none = await f.NewClient().GetStringAsync(path);
            Assert.Equal("", Hrefs(none));                              // no section: no button points at it
        }
        finally
        {
            foreach (var k in keys) await SetContentAsync(k, ContentKeys.Register.On);
        }
        Assert.Equal(Hrefs(all), Hrefs(await f.NewClient().GetStringAsync(path)));   // restored
    }

    // ── T15: the route constraint lists the four screens, not the generic base ──

    [Fact]
    public void T15_the_admin_route_constraint_lists_the_four_screens()   // five since F19 (+ ForumPackage)
    {
        foreach (var name in new[] { "ForumAttend", "ForumPackage", "ForumExhibit", "ForumPartner", "ForumStartup" })
            Assert.Contains(name, AdminControllerConstraint.Names);
        Assert.DoesNotContain(AdminControllerConstraint.Names, n => n.StartsWith("FormInbox", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(["ForumAttend", "ForumPackage", "ForumExhibit", "ForumPartner", "ForumStartup"], FormInboxes.Forum.Select(i => i.Controller));
    }

    [Theory] // pins: the two POST URLs of each form, with JSON-429, the rate limit and the 32 KB cap
    [InlineData("ForumAttend", "forum-attend")]
    [InlineData("ForumExhibit", "forum-exhibit")]
    [InlineData("ForumPartner", "forum-partner")]
    [InlineData("ForumStartup", "forum-startup")]
    public void Each_forum_form_action_has_exactly_its_two_pinned_routes(string action, string name)
    {
        var endpoints = f.Services.GetRequiredService<Microsoft.AspNetCore.Routing.EndpointDataSource>().Endpoints.OfType<Microsoft.AspNetCore.Routing.RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>() is { ControllerName: "Forms" } a && a.ActionName == action)
            .ToList();
        Assert.Equal(["/en/forms/" + name, "/forms/" + name], endpoints.Select(e => "/" + e.RoutePattern.RawText!.TrimStart('/')).Order());
        Assert.All(endpoints, e =>
        {
            Assert.Equal(["POST"], e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()!.HttpMethods);
            Assert.NotNull(e.Metadata.GetMetadata<JsonFormEndpointAttribute>());
            Assert.Equal(RateLimitPolicies.PublicForm, e.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName);
            Assert.Equal(InputLimits.PublicBodyBytes, e.Metadata.GetMetadata<Microsoft.AspNetCore.Http.Metadata.IRequestSizeLimitMetadata>()?.MaxRequestBodySize);
            Assert.Equal("forum_reg_" + name[6..] + "_on", e.Metadata.GetMetadata<PublishedFormPageAttribute>()?.SwitchKey);
        });
        Assert.Contains(name, CultureUrls.FormNames);
    }

    // ── Review round (F13b-REVIEW L1, F13b-SECURITY L1/L2) ──

    [Fact] // contract §2: a select is required only while its list has an active option
    public async Task A_select_whose_list_has_no_active_option_is_not_required()
    {
        var email = Unique("emptylist") + "@example.com";
        var body = Without(await ValidAsync(Partner, email), "PartnershipTypeId");
        var active = await f.DbAsync(db => db.ContentItems.Where(i => i.Group == ContentItemGroups.ForumPartnerTypes && i.IsActive).Select(i => i.Id).ToListAsync());
        Assert.NotEmpty(active);

        // Control first: while the list has active options, leaving it out is a missing field.
        var (c0, t0) = await ClientAsync();
        var refused = await c0.PostAsync(Endpoint(Partner), Form(t0, [.. body]));
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(["PartnershipTypeId"], (await refused.JsonAsync()).GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToList());
        Assert.Equal(new int[4], await CountsAsync(email));

        await f.DbAsync(async db =>
        {
            foreach (var item in db.ContentItems.Where(i => active.Contains(i.Id))) item.IsActive = false;
            return await db.SaveChangesAsync();
        });
        try
        {
            var (c, t) = await ClientAsync();
            var r = await c.PostAsync(Endpoint(Partner), Form(t, [.. body]));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal(Only(Partner), await CountsAsync(email));
            Assert.Equal("", ((ForumPartnerRequest)await RowAsync(Partner, email)).PartnershipType);
        }
        finally
        {
            await f.DbAsync(async db =>
            {
                foreach (var item in db.ContentItems.Where(i => active.Contains(i.Id))) item.IsActive = true;
                return await db.SaveChangesAsync();
            });
        }
    }

    [Fact] // Security L1: no control or bidi/zero-width character reaches a lead's free text (line feeds kept in multi-line fields)
    public async Task Free_text_fields_drop_control_and_format_characters()
    {
        const string rlo = "‮", zw = "​", iso = "⁦", bom = "﻿";
        var email = Unique("bidi") + "@example.com";
        var body = await ValidAsync(Startup, email);
        body = With(body, "StartupName", "QA" + rlo + " Start" + zw + "up\t");
        body = With(body, "FullName", bom + "QA\u0007 Founder" + iso);
        body = With(body, "Country", "Jor" + zw + "dan");
        body = With(body, "Pitch", "Line one" + rlo + "\r\nLine" + zw + " two");
        var (c, t) = await ClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync(Endpoint(Startup), Form(t, [.. body]))).StatusCode);
        var row = (ForumStartupApplication)await RowAsync(Startup, email);
        Assert.Equal(("QA Startup", "QA Founder", "Jordan", "Line one\nLine two"), (row.StartupName, row.FullName, row.Country, row.Pitch));

        var exhibitEmail = Unique("bidi-ex") + "@example.com";
        var ex = With(With(await ValidAsync(Exhibit, exhibitEmail), "Organization", rlo + "QA Org"), "Notes", "a\nb" + iso);
        var (c2, t2) = await ClientAsync();
        Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync(Endpoint(Exhibit), Form(t2, [.. ex]))).StatusCode);
        var booking = (ForumExhibitBooking)await RowAsync(Exhibit, exhibitEmail);
        Assert.Equal(("QA Org", "a\nb"), (booking.Organization, booking.Notes));

        // A required field made only of invisible characters is missing (the checks see the cleaned value).
        var emptyEmail = Unique("bidi-empty") + "@example.com";
        var (c3, t3) = await ClientAsync();
        var r = await c3.PostAsync(Endpoint(Attend), Form(t3, [.. With(await ValidAsync(Attend, emptyEmail), "FullName", rlo + zw + iso)]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(["FullName"], (await r.JsonAsync()).GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToList());
        Assert.Equal(new int[4], await CountsAsync(emptyEmail));
    }

    [Theory] // Security L2: the email is one address (ContactFormats.IsEmail), not "anything with one @"
    [InlineData("qa user@example.com")]
    [InlineData("<qa@example.com>")]
    [InlineData("QA <qa@example.com>")]
    [InlineData("qa@exam‮ple.com")]
    public async Task An_email_that_is_not_one_address_is_refused(string bad)
    {
        var marker = Unique("mail");
        var body = With(await ValidAsync(Attend, "unused@example.com", name: marker), "Email", bad);
        var (c, t) = await ClientAsync(english: true);
        var r = await c.PostAsync(Endpoint(Attend, true), Form(t, [.. body]));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var json = await r.JsonAsync();
        Assert.Equal("Email", json.GetProperty("field").GetString());
        Assert.Equal(Msg.En(MessageKeys.Email), json.GetProperty("message").GetString());
        Assert.Equal(0, await f.DbAsync(db => db.ForumAttendRegistrations.CountAsync(x => x.FullName == marker)));

        // Control: the same body with a plain address (spaces around it are trimmed) is stored.
        var good = Unique("mail-ok") + "@example.com";
        var (c2, t2) = await ClientAsync(english: true);
        Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync(Endpoint(Attend, true), Form(t2, [.. With(body, "Email", " " + good + " ")]))).StatusCode);
        Assert.Equal(1, await f.DbAsync(db => db.ForumAttendRegistrations.CountAsync(x => x.FullName == marker && x.Email == good)));
    }

    [Fact] // Review L6: the link targets and the rendered tabs come from one list
    public void Register_link_tabs_are_the_form_tabs()
    {
        Assert.Equal(ForumRegisterTabs.All.Select(t => t.Key), ForumLanding.RegisterTabs);
        Assert.Equal(ForumRegisterTabs.All.Select(t => "register-" + t.Key), ForumLanding.LinkAnchors.Where(a => a.StartsWith("register-")));
    }

    // ── QA round (F13b-QA B2): a body over 32 KB answers 413, not the antiforgery filter's empty 400 ──

    /// <summary>
    /// TestServer has no request-body limit. This installs what Kestrel does: an IHttpMaxRequestBodySizeFeature (the routing
    /// middleware writes the endpoint's [RequestSizeLimit] into it) and a body stream that throws Kestrel's
    /// BadHttpRequestException (413) at the read that crosses that limit.
    /// </summary>
    private sealed class KestrelBodyLimitStartupFilter : IStartupFilter
    {
        private sealed class Feature : Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature
        {
            public bool IsReadOnly => false;
            public long? MaxRequestBodySize { get; set; } = 30_000_000; // Kestrel's default
        }

        private sealed class LimitedStream(Stream inner, Feature feature) : Stream
        {
            private long _read;
            private int Count(int n)
            {
                _read += n;
                if (feature.MaxRequestBodySize is { } max && _read > max)
                    throw new Microsoft.AspNetCore.Http.BadHttpRequestException("Request body too large.", 413);
                return n;
            }
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => Count(await inner.ReadAsync(buffer, ct));
            public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) => Count(await inner.ReadAsync(buffer.AsMemory(offset, count), ct));
            public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, nextMiddleware) =>
            {
                var feature = new Feature();
                context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>(feature);
                context.Request.Body = new LimitedStream(context.Request.Body, feature);
                await nextMiddleware();
            });
            next(app);
        };
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_body_over_32_KB_answers_413_and_writes_nothing(bool english)
    {
        await using var app = f.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IStartupFilter>(new KestrelBodyLimitStartupFilter())));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.Header, NewIp());
        var token = await client.GetTokenAsync(english ? "/en/angel-network/join" : "/angel-network/join");

        // Over the cap: 413, not JSON (contract §5), so forum-landing.js shows its "too long" message; nothing stored.
        var big = Unique("big") + "@example.com";
        var tooLarge = await client.PostAsync(Endpoint(Exhibit, english), Form(token, [.. With(await ValidAsync(Exhibit, big), "Notes", new string('x', 40_000))]));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, tooLarge.StatusCode);
        Assert.DoesNotContain("application/json", tooLarge.Content.Headers.ContentType?.ToString() ?? "");
        Assert.Equal(new int[4], await CountsAsync(big));

        // Under the cap, the same pipeline still reads the form after the early read: a too-long field is a JSON field error,
        var mid = Unique("mid") + "@example.com";
        var fieldError = await client.PostAsync(Endpoint(Exhibit, english), Form(token, [.. With(await ValidAsync(Exhibit, mid), "Notes", new string('x', 20_000))]));
        Assert.Equal(HttpStatusCode.BadRequest, fieldError.StatusCode);
        Assert.Equal("Notes", (await fieldError.JsonAsync()).GetProperty("field").GetString());
        // a bad token is still the antiforgery 400 (empty body),
        var badToken = await client.PostAsync(Endpoint(Exhibit, english), Form("not-a-token", [.. await ValidAsync(Exhibit, mid)]));
        Assert.Equal(HttpStatusCode.BadRequest, badToken.StatusCode);
        Assert.Empty(await badToken.Content.ReadAsByteArrayAsync());
        // and a valid body is stored.
        var ok = await client.PostAsync(Endpoint(Exhibit, english), Form(token, [.. await ValidAsync(Exhibit, mid)]));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(Only(Exhibit), await CountsAsync(mid));
    }
}
