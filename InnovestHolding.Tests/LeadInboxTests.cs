using System.Net;
using System.Text.Json;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Leads;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static InnovestHolding.Tests.TestHelpers;

namespace InnovestHolding.Tests;

/// <summary>
/// The older public forms' admin screens (F14: one screen per form, each on its own table — /Admin/TvSponsorship,
/// /Admin/InvestorApplications, …): authorization, list/filter, detail, read state, status/note, delete, CSV, and the
/// pre-F14 /Admin/Leads?type=… URLs that now only redirect.
/// </summary>
[Collection("App")]
public class LeadInboxTests(TestAppFactory f)
{
    private const string Tv = "/Admin/TvSponsorship";

    [Fact] // Nader P3-4: the dashboard names the sections as the sidebar does and no longer describes the old menu editor
    public async Task Dashboard_uses_the_current_admin_names()
    {
        var html = await (await f.SignedInClientAsync()).GetStringAsync("/Admin/Dashboard");
        Assert.Contains("<p>الخدمات</p>", html);
        Assert.Contains("<p>روابط إضافية في القائمة</p>", html);
        Assert.DoesNotContain("<p>المنصات</p>", html);
        Assert.DoesNotContain("عناصر فرعية", html);
        Assert.DoesNotContain("عناصر القائمة", html);
    }

    private async Task<(int Id, string Email)> AddSponsorshipAsync()
    {
        var email = Unique("inbox") + "@example.com";
        var id = await f.DbAsync(async db =>
        {
            var row = new SponsorshipEnquiry
            {
                CompanyName = "Inbox Co " + email, ContactName = "Inbox Person", Email = email,
                Message = "line one\nline <b>two</b>", ConsentAt = DateTime.UtcNow, Culture = "en", CreatedAt = DateTime.UtcNow,
            };
            db.SponsorshipEnquiries.Add(row);
            await db.SaveChangesAsync();
            return row.Id;
        });
        return (id, email);
    }

    [Theory]
    [InlineData("/Admin/Leads")]
    [InlineData("/Admin/Leads/Details/1?type=sponsorship")]
    [InlineData("/Admin/Leads?type=forum")]
    [InlineData("/Admin/Registrations")]           // F11: the old screen only redirects, and only for the Admin
    [InlineData("/Admin/QuickRegistrations")]
    [InlineData("/Admin/ForumRegistrations")]
    [InlineData("/Admin/InvestorApplications")]
    [InlineData("/Admin/StartupApplications")]
    [InlineData("/Admin/TvSponsorship")]
    [InlineData("/Admin/ForumSponsorship/Details/1")]
    [InlineData("/Admin/OpportunityInterests/Export")]
    public async Task Anonymous_is_sent_to_the_login_page(string path)
    {
        var r = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Login", r.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Anonymous_post_is_refused_and_changes_nothing()
    {
        var (id, _) = await AddSponsorshipAsync();
        var client = f.NewClient();
        var token = await client.GetTokenAsync("/Account/Login");
        var r = await client.PostAsync(Tv + "/Delete", Form(token, ("id", id.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Login", r.Headers.Location!.OriginalString);
        Assert.True(await f.DbAsync(db => db.SponsorshipEnquiries.AnyAsync(s => s.Id == id)));
    }

    [Fact]
    public async Task Admin_lists_filters_reads_toggles_and_deletes_a_lead()
    {
        var (id, email) = await AddSponsorshipAsync();
        var client = await f.SignedInClientAsync();

        var list = await client.GetStringAsync(Tv + "?read=unread");
        Assert.Contains(email, list);
        Assert.Contains("<time class=\"utc-time\" datetime=\"", list);
        Assert.DoesNotContain(email, await client.GetStringAsync("/Admin/InvestorApplications"));
        Assert.DoesNotContain(email, await client.GetStringAsync(Tv + "?read=read"));

        var detail = await client.GetStringAsync($"{Tv}/Details/{id}");
        Assert.Contains("Inbox Person", detail);
        Assert.Contains("line &lt;b&gt;two&lt;/b&gt;", detail);   // encoded, never raw HTML
        Assert.Contains("الموافقة على التواصل", detail);           // the form has a consent box
        Assert.DoesNotContain("id=\"utm\"", detail);                 // the older forms carry no UTM values

        var token = ExtractToken(detail);
        var toggled = await client.PostAsync(Tv + "/ToggleRead", Form(token, ("id", id.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, toggled.StatusCode);
        Assert.Equal(Tv, toggled.Headers.Location!.OriginalString);
        Assert.True(await f.DbAsync(db => db.SponsorshipEnquiries.Where(s => s.Id == id).Select(s => s.IsRead).SingleAsync()));
        Assert.Contains(email, await client.GetStringAsync(Tv + "?read=read"));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(Tv + "/Delete", Form(("id", id.ToString())))).StatusCode);
        Assert.True(await f.DbAsync(db => db.SponsorshipEnquiries.AnyAsync(s => s.Id == id)));

        var deleted = await client.PostAsync(Tv + "/Delete", Form(token, ("id", id.ToString())));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.False(await f.DbAsync(db => db.SponsorshipEnquiries.AnyAsync(s => s.Id == id)));
    }

    [Fact]
    public async Task Quick_and_forum_registrations_each_have_their_own_screen_and_the_old_page_redirects()
    {
        var quick = Unique("quick") + "@example.com";
        var forum = Unique("forumreg") + "@example.com";
        var (quickId, forumId) = await f.DbAsync(async db =>
        {
            var q = new Registration { FullName = "Quick One", Email = quick, Culture = "ar", CreatedAt = DateTime.UtcNow };
            var r = new ForumRegistration { FullName = "Forum One", Email = forum, Culture = "ar", ConsentAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow };
            db.Registrations.Add(q);
            db.ForumRegistrations.Add(r);
            await db.SaveChangesAsync();
            return (q.Id, r.Id);
        });
        var client = await f.SignedInClientAsync();
        // F11: the old mixed «التسجيلات» screen sends an old bookmark away; F13b: to the dashboard (no all-forms list).
        var old = await client.GetAsync("/Admin/Registrations");
        Assert.Equal(HttpStatusCode.Redirect, old.StatusCode);
        Assert.Equal("/Admin", old.Headers.Location!.OriginalString);
        Assert.Contains(quick, await client.GetStringAsync("/Admin/QuickRegistrations"));
        Assert.DoesNotContain(forum, await client.GetStringAsync("/Admin/QuickRegistrations"));
        Assert.Contains(forum, await client.GetStringAsync("/Admin/ForumRegistrations"));
        Assert.DoesNotContain(quick, await client.GetStringAsync("/Admin/ForumRegistrations"));
        // The quick form has no consent box: no consent row on its detail screen, no consent column in its CSV.
        Assert.DoesNotContain("الموافقة على التواصل", await client.GetStringAsync($"/Admin/QuickRegistrations/Details/{quickId}"));
        Assert.Contains("الموافقة على التواصل", await client.GetStringAsync($"/Admin/ForumRegistrations/Details/{forumId}"));
        Assert.DoesNotContain(Msg.Ar(MessageKeys.Admin.CsvConsentAt), await client.GetStringAsync("/Admin/QuickRegistrations/Export"));
        Assert.Contains(Msg.Ar(MessageKeys.Admin.CsvConsentAt), await client.GetStringAsync("/Admin/ForumRegistrations/Export"));
        // F14: each form in its own table.
        Assert.Equal((1, 0), (await f.DbAsync(db => db.Registrations.CountAsync(r => r.Email == quick)), await f.DbAsync(db => db.ForumRegistrations.CountAsync(r => r.Email == quick))));
        Assert.Equal((0, 1), (await f.DbAsync(db => db.Registrations.CountAsync(r => r.Email == forum)), await f.DbAsync(db => db.ForumRegistrations.CountAsync(r => r.Email == forum))));
    }

    /// <summary>One row in each of the seven older forms' tables, all named with the same marker; returns their ids.</summary>
    private async Task<(Dictionary<string, int> Ids, string Marker)> SeedOneInEachAsync()
    {
        var m = Guid.NewGuid().ToString("N")[..10];
        string E(string form) => $"{form.ToLowerInvariant()}-{m}@example.com";
        var now = DateTime.UtcNow;
        var ids = await f.DbAsync(async db =>
        {
            var quick = new Registration { FullName = "QuickRegistrations " + m, Email = E("QuickRegistrations"), Interest = "i", Culture = "ar", CreatedAt = now };
            var forum = new ForumRegistration { FullName = "ForumRegistrations " + m, Email = E("ForumRegistrations"), Organization = "Org " + m, Culture = "ar", ConsentAt = now, CreatedAt = now };
            var inv = new NetworkApplication { FullName = "InvestorApplications " + m, Email = E("InvestorApplications"), Country = "Egypt", InvestorType = "Angel", TicketSize = "Big", LinkedInUrl = "https://example.com/in", Message = "Hello", Culture = "ar", ConsentAt = now, CreatedAt = now };
            var stp = new StartupApplication { FullName = "StartupApplications " + m, Email = E("StartupApplications"), Country = "Egypt", StartupName = "Start " + m, Stage = "Seed", FundingSought = "1M", Pitch = "P", Culture = "ar", ConsentAt = now, CreatedAt = now };
            var tv = new SponsorshipEnquiry { CompanyName = "TV Co", ContactName = "TvSponsorship " + m, Email = E("TvSponsorship"), Culture = "ar", ConsentAt = now, CreatedAt = now };
            var fsp = new ForumSponsorshipEnquiry { CompanyName = "Forum Co", ContactName = "ForumSponsorship " + m, Email = E("ForumSponsorship"), Culture = "ar", ConsentAt = now, CreatedAt = now };
            var oi = new OpportunityInterest { FullName = "OpportunityInterests " + m, Email = E("OpportunityInterests"), Culture = "ar", ConsentAt = now, CreatedAt = now };
            db.AddRange(quick, forum, inv, stp, tv, fsp, oi);
            await db.SaveChangesAsync();
            return new Dictionary<string, int>
            {
                ["QuickRegistrations"] = quick.Id, ["ForumRegistrations"] = forum.Id, ["InvestorApplications"] = inv.Id,
                ["StartupApplications"] = stp.Id, ["TvSponsorship"] = tv.Id, ["ForumSponsorship"] = fsp.Id,
                ["OpportunityInterests"] = oi.Id,
            };
        });
        return (ids, m);
    }

    public static TheoryData<string> OlderForms => new(FormInboxes.Leads.Select(i => i.Controller));

    [Theory] // F14 R1/R2: each screen lists, opens and exports only its own table's rows
    [MemberData(nameof(OlderForms))]
    public async Task Each_form_screen_lists_details_and_exports_only_its_own_table(string form)
    {
        var (ids, m) = await SeedOneInEachAsync();
        var client = await f.SignedInClientAsync();
        var list = await client.GetStringAsync("/Admin/" + form);
        Assert.Contains(form + " " + m, list);
        foreach (var other in ids.Keys.Where(k => k != form)) Assert.DoesNotContain(other + " " + m, list);
        Assert.Contains("<title>" + FormInboxes.Title(form) + " - ", list);
        Assert.Contains($"href=\"/Admin/{form}/Export\"", list);
        Assert.Contains("<table class=\"admin-table lead-table\" data-export=\"server\">", list);

        var detail = await client.GetStringAsync($"/Admin/{form}/Details/{ids[form]}");
        Assert.Contains(form + " " + m, detail);
        Assert.Contains($"action=\"/Admin/{form}/Update\"", detail);

        var csv = await client.GetAsync($"/Admin/{form}/Export");
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        Assert.Contains(CsvPrefix(form), csv.Content.Headers.ContentDisposition!.ToString());
        var text = await csv.Content.ReadAsStringAsync();
        Assert.Contains(form + " " + m, text);
        foreach (var other in ids.Keys.Where(k => k != form)) Assert.DoesNotContain(other + " " + m, text);
        Assert.DoesNotContain("\"النوع\"", text);   // one form: no type column
        Assert.DoesNotContain(Msg.Ar(MessageKeys.Admin.CsvUtmSource), text);           // the older forms have no UTM
    }

    private static string CsvPrefix(string form) => form switch
    {
        "QuickRegistrations" => "quick-registrations",
        "ForumRegistrations" => "forum-registrations",
        "InvestorApplications" => "investor-applications",
        "StartupApplications" => "startup-applications",
        "TvSponsorship" => "tv-sponsorship",
        "ForumSponsorship" => "forum-sponsorship",
        _ => "opportunity-interests",
    };

    [Fact] // F14: the investor and startup screens show their own fields; the CSV has the form's own columns
    public async Task Investor_and_startup_screens_have_their_own_fields_and_columns()
    {
        var (ids, _) = await SeedOneInEachAsync();
        var client = await f.SignedInClientAsync();
        var investor = await client.GetStringAsync($"/Admin/InvestorApplications/Details/{ids["InvestorApplications"]}");
        Assert.Contains("نوع المستثمر", investor);
        Assert.Contains("Angel", investor);
        Assert.Contains("https://example.com/in", investor);
        Assert.DoesNotContain("التمويل المطلوب", investor);
        var startup = await client.GetStringAsync($"/Admin/StartupApplications/Details/{ids["StartupApplications"]}");
        Assert.Contains("اسم المؤسس", startup);
        Assert.Contains("التمويل المطلوب", startup);
        Assert.DoesNotContain("نوع المستثمر", startup);

        string Header(string csv) => csv[..csv.IndexOf("\r\n", StringComparison.Ordinal)];
        var invHeader = Header(await client.GetStringAsync("/Admin/InvestorApplications/Export"));
        var stpHeader = Header(await client.GetStringAsync("/Admin/StartupApplications/Export"));
        Assert.Contains(Msg.Ar(MessageKeys.Admin.CsvInvestorType), invHeader);
        Assert.DoesNotContain(Msg.Ar(MessageKeys.Admin.CsvFundingSought), invHeader);
        Assert.Contains(Msg.Ar(MessageKeys.Admin.CsvFundingSought), stpHeader);
        Assert.DoesNotContain(Msg.Ar(MessageKeys.Admin.CsvInvestorType), stpHeader);
    }

    [Fact] // an id present in one table only is 404 on every other screen: Details, ToggleRead, Update, Delete
    public async Task An_id_of_another_forms_table_is_404_on_every_action()
    {
        await SeedOneInEachAsync();
        var max = await f.DbAsync(async db => new[]
        {
            await db.Registrations.MaxAsync(r => (int?)r.Id) ?? 0, await db.ForumRegistrations.MaxAsync(r => (int?)r.Id) ?? 0,
            await db.NetworkApplications.MaxAsync(r => (int?)r.Id) ?? 0, await db.StartupApplications.MaxAsync(r => (int?)r.Id) ?? 0,
            await db.ForumSponsorshipEnquiries.MaxAsync(r => (int?)r.Id) ?? 0, await db.OpportunityInterests.MaxAsync(r => (int?)r.Id) ?? 0,
        }.Max());
        // A TV enquiry whose id no other older form's table has.
        var tvOnly = await f.DbAsync(async db =>
        {
            SponsorshipEnquiry last;
            do
            {
                last = new SponsorshipEnquiry { CompanyName = "Only TV", ContactName = "Only", Email = Unique("only") + "@example.com", ConsentAt = DateTime.UtcNow, Culture = "ar", CreatedAt = DateTime.UtcNow };
                db.SponsorshipEnquiries.Add(last);
                await db.SaveChangesAsync();
            } while (last.Id <= max);
            return last.Id;
        });
        var client = await f.SignedInClientAsync();
        var token = await client.GetTokenAsync(Tv);
        foreach (var form in FormInboxes.Leads.Select(i => i.Controller).Where(c => c != "TvSponsorship"))
        {
            var url = "/Admin/" + form;
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{url}/Details/{tvOnly}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(url + "/ToggleRead", Form(token, ("id", tvOnly.ToString())))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(url + "/Update", Form(token, ("Id", tvOnly.ToString()), ("Status", "closed")))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(url + "/Delete", Form(token, ("id", tvOnly.ToString())))).StatusCode);
        }
        var row = await f.DbAsync(db => db.SponsorshipEnquiries.AsNoTracking().SingleAsync(s => s.Id == tvOnly));
        Assert.Equal((false, LeadStatus.New), (row.IsRead, row.Status));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Tv}/Details/{tvOnly}")).StatusCode);   // control
    }

    [Fact]
    public async Task Unread_counts_match_the_tables()
    {
        await AddSponsorshipAsync();
        var counts = await f.DbAsync(db => LeadInbox.UnreadAsync(db));
        Assert.Equal(await f.DbAsync(db => db.SponsorshipEnquiries.CountAsync(s => !s.IsRead)), counts.TvSponsorship);
        Assert.Equal(await f.DbAsync(db => db.Registrations.CountAsync(s => !s.IsRead)), counts.QuickRegistrations);
        Assert.Equal(await f.DbAsync(db => db.ForumRegistrations.CountAsync(s => !s.IsRead)), counts.ForumRegistrations);
        Assert.Equal(await f.DbAsync(db => db.NetworkApplications.CountAsync(s => !s.IsRead)), counts.InvestorApplications);
        Assert.Equal(await f.DbAsync(db => db.StartupApplications.CountAsync(s => !s.IsRead)), counts.StartupApplications);
        Assert.Equal(await f.DbAsync(db => db.ForumSponsorshipEnquiries.CountAsync(s => !s.IsRead)), counts.ForumSponsorship);
        Assert.Equal(await f.DbAsync(db => db.OpportunityInterests.CountAsync(s => !s.IsRead)), counts.OpportunityInterests);
        Assert.Equal(await f.DbAsync(db => db.ContactMessages.CountAsync(s => !s.IsRead)), counts.Messages);
        var client = await f.SignedInClientAsync();
        var dashboard = await client.GetStringAsync("/Admin/Dashboard");
        // No badge totals several forms: the TV sponsorship link carries the TV sponsorship count only.
        var link = SidebarLink(dashboard, Tv);
        Assert.Contains($"<span class=\"sidebar-badge\">{counts.TvSponsorship}</span>", link.Groups[2].Value);
        Assert.False(SidebarLink(dashboard, "/Admin/Leads").Success);
    }

    /// <summary>The sidebar link of one screen: its opening tag (active or not) and its whole markup up to the badge.</summary>
    private static System.Text.RegularExpressions.Match SidebarLink(string html, string href) =>
        System.Text.RegularExpressions.Regex.Match(html, $"<a href=\"{System.Text.RegularExpressions.Regex.Escape(href)}\" class=\"sidebar-link( active)?\"[^>]*>(.*?)</a>",
            System.Text.RegularExpressions.RegexOptions.Singleline);

    /// <summary>Whether that sidebar link is the current one; fails when the link is missing, so "not current" proves it is there.</summary>
    private static bool IsActive(string html, string href)
    {
        var link = SidebarLink(html, href);
        Assert.True(link.Success, href);
        return link.Groups[1].Success;
    }

    [Fact] // Anas 2026-11-09: every public form has its own place in the dashboard, with its own unread count
    public async Task Every_form_has_its_own_sidebar_screen_with_its_own_badge()
    {
        await AddSponsorshipAsync();
        var counts = await f.DbAsync(db => LeadInbox.UnreadAsync(db));
        var client = await f.SignedInClientAsync();

        var dashboard = await client.GetStringAsync("/Admin/Dashboard");
        foreach (var form in FormInboxes.All)
        {
            var link = SidebarLink(dashboard, "/Admin/" + form.Controller);
            Assert.True(link.Success, form.Controller);
            Assert.False(link.Groups[1].Success, form.Controller);           // not current on another screen
            Assert.Contains(form.Title, link.Groups[2].Value);
            var unread = counts.Of(form.Controller);
            if (unread > 0) Assert.Contains($"<span class=\"sidebar-badge\">{unread}</span>", link.Groups[2].Value);
            else Assert.DoesNotContain("sidebar-badge", link.Groups[2].Value);
        }
        Assert.Equal(12, FormInboxes.All.Select(i => i.Controller).Distinct().Count());   // F19: + ForumPackage
        Assert.DoesNotContain("href=\"/Admin/Leads", dashboard);              // F14: no link to the old URL is left
        Assert.DoesNotContain("كل الطلبات", dashboard);
        Assert.False(SidebarLink(dashboard, "/Admin/Registrations").Success); // the old mixed registrations link is gone
        // The dashboard's unread cards open that form's unread rows.
        Assert.Contains($"href=\"{Tv}?read=unread\"", dashboard);

        // A form's own screen: its link is current, and the page shows that form only.
        var own = await client.GetStringAsync(Tv);
        Assert.True(IsActive(own, Tv));
        Assert.False(IsActive(own, "/Admin/InvestorApplications"));
        Assert.DoesNotContain("lead-type-card", own);                        // no cards of the other forms
        Assert.Contains("<title>استفسار رعاية — البرنامج التلفزيوني - ", own);
        Assert.Contains($"href=\"{Tv}/Export\"", own);

        // A row opened from the screen keeps that screen current, with its back link.
        var (id, _) = await AddSponsorshipAsync();
        var detail = await client.GetStringAsync($"{Tv}/Details/{id}");
        Assert.True(IsActive(detail, Tv));
        Assert.Contains($"href=\"{Tv}\" class=\"btn-admin btn-secondary btn-sm\">→ العودة", detail);
    }

    [Theory] // F14: the pre-F14 URLs redirect to the form's own screen, with only the validated filter
    [InlineData("/Admin/Leads?type=sponsorship", "/Admin/TvSponsorship")]
    [InlineData("/Admin/Leads?type=SPONSORSHIP&read=unread&status=new&page=2", "/Admin/TvSponsorship?read=unread&status=new&page=2")]
    [InlineData("/Admin/Leads?type=forum-sponsorship", "/Admin/ForumSponsorship")]
    [InlineData("/Admin/Leads?type=forum", "/Admin/ForumRegistrations")]
    [InlineData("/Admin/Leads?type=quick&read=read", "/Admin/QuickRegistrations?read=read")]
    [InlineData("/Admin/Leads?type=investor", "/Admin/InvestorApplications")]
    [InlineData("/Admin/Leads?type=startup", "/Admin/StartupApplications")]
    [InlineData("/Admin/Leads?type=interest&read=%22%3E%3Cscript%3E&status=2&page=-1", "/Admin/OpportunityInterests")]
    [InlineData("/Admin/Leads/Details/7?type=startup&listType=startup&read=unread", "/Admin/StartupApplications/Details/7?read=unread")]
    [InlineData("/Admin/Leads/Export?type=interest&status=closed", "/Admin/OpportunityInterests/Export?status=closed")]
    [InlineData("/Admin/Leads", "/Admin")]
    [InlineData("/Admin/Leads?type=nonsense", "/Admin")]
    [InlineData("/Admin/Leads?type=//evil.example", "/Admin")]
    [InlineData("/Admin/Leads/Export", "/Admin")]
    [InlineData("/Admin/Leads/Export?type=nonsense", "/Admin")]
    public async Task Old_inbox_urls_redirect_to_the_forms_own_screen(string path, string target)
    {
        var client = await f.SignedInClientAsync();
        var r = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(target, r.Headers.Location!.OriginalString);
    }

    [Fact] // F14 review L-6: every lead table has exactly one admin screen, and its unread count is in the badge query
    public async Task Every_lead_table_has_exactly_one_form_screen_and_an_unread_count()
    {
        var leadEntities = await f.DbAsync(db => Task.FromResult(db.Model.GetEntityTypes()
            .Where(e => typeof(ILead).IsAssignableFrom(e.ClrType) && !e.ClrType.IsAbstract)
            .Select(e => (e.ClrType, Table: e.GetTableName()!)).ToList()));
        var screens = typeof(Controllers.Admin.AdminControllerBase).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.BaseType is { IsGenericType: true } b
                        && b.GetGenericTypeDefinition() == typeof(Controllers.Admin.FormInboxController<>))
            .Select(t => (Entity: t.BaseType!.GetGenericArguments()[0], Controller: t.Name[..^"Controller".Length])).ToList();

        Assert.Equal(12, leadEntities.Count);   // F19: + ForumPackageRequest
        Assert.Equal(leadEntities.Select(e => e.ClrType.FullName).Order(), screens.Select(s => s.Entity.FullName).Order());   // one to one
        Assert.Equal(screens.Count, screens.Select(s => s.Entity).Distinct().Count());
        Assert.Equal(screens.Select(s => s.Controller).Order(), FormInboxes.All.Select(i => i.Controller).Order());        // each in the registry
        foreach (var (_, table) in leadEntities)
            Assert.Contains($"FROM {table} WHERE IsRead = 0", LeadInbox.UnreadSql);
    }

    [Fact] // F14 review L-1: before F14 ?type=sponsorship covered both units; an old details link of a Forum enquiry still opens it
    public async Task Old_sponsorship_details_link_opens_the_table_that_holds_the_id()
    {
        var (tvId, _) = await AddSponsorshipAsync();
        var maxTv = await f.DbAsync(db => db.SponsorshipEnquiries.MaxAsync(s => s.Id));
        var forumOnly = await f.DbAsync(async db =>
        {
            ForumSponsorshipEnquiry last;
            do
            {
                last = new ForumSponsorshipEnquiry { CompanyName = "Old link", ContactName = "P", Email = Unique("oldlink") + "@example.com", ConsentAt = DateTime.UtcNow, Culture = "ar", CreatedAt = DateTime.UtcNow };
                db.ForumSponsorshipEnquiries.Add(last);
                await db.SaveChangesAsync();
            } while (last.Id <= maxTv);
            return last.Id;
        });
        var client = await f.SignedInClientAsync();
        async Task<string> Target(string path)
        {
            var r = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            return r.Headers.Location!.OriginalString;
        }
        Assert.Equal($"/Admin/ForumSponsorship/Details/{forumOnly}?read=unread", await Target($"/Admin/Leads/Details/{forumOnly}?type=sponsorship&read=unread"));
        Assert.Equal($"/Admin/TvSponsorship/Details/{tvId}", await Target($"/Admin/Leads/Details/{tvId}?type=sponsorship"));
        Assert.Equal($"/Admin/ForumSponsorship/Details/{forumOnly}", await Target($"/Admin/Leads/Details/{forumOnly}?type=forum-sponsorship"));
        var nowhere = forumOnly + 1_000_000;   // in neither table: the TV screen (which answers 404)
        Assert.Equal($"/Admin/TvSponsorship/Details/{nowhere}", await Target($"/Admin/Leads/Details/{nowhere}?type=sponsorship"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/Admin/ForumSponsorship/Details/{forumOnly}")).StatusCode);
        // GET only (security I1): a POST to the old URL is not routed to the redirect.
        var token = await client.GetTokenAsync(Tv);
        Assert.NotEqual(HttpStatusCode.Redirect, (await client.PostAsync($"/Admin/Leads/Details/{tvId}?type=sponsorship", Form(token))).StatusCode);
    }

    [Fact] // the old Details with an unknown type stays 404; the old POST actions are gone (the screens post to themselves)
    public async Task Old_inbox_details_of_an_unknown_type_is_404_and_old_posts_change_nothing()
    {
        var (id, _) = await AddSponsorshipAsync();
        var client = await f.SignedInClientAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Admin/Leads/Details/{id}?type=nonsense")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Admin/Leads/Details/{id}")).StatusCode);
        var token = await client.GetTokenAsync(Tv);
        foreach (var action in new[] { "ToggleRead", "Update", "Delete" })
            Assert.NotEqual(HttpStatusCode.Redirect, (await client.PostAsync("/Admin/Leads/" + action,
                Form(token, ("type", "sponsorship"), ("Type", "sponsorship"), ("id", id.ToString()), ("Status", "closed")))).StatusCode);
        var row = await f.DbAsync(db => db.SponsorshipEnquiries.AsNoTracking().SingleAsync(s => s.Id == id));
        Assert.Equal((false, LeadStatus.New), (row.IsRead, row.Status));
        Assert.DoesNotContain(AdminControllerConstraint.Names, n => n.StartsWith("FormInbox", StringComparison.OrdinalIgnoreCase));
        foreach (var form in FormInboxes.All) Assert.Contains(form.Controller, AdminControllerConstraint.Names);
    }

    [Fact] // C4 Y4: saving or marking on the detail screen returns to it with the list filter it was opened from
    public async Task Save_and_mark_on_the_detail_screen_keep_the_list_filter()
    {
        var (id, _) = await AddSponsorshipAsync();
        var client = await f.SignedInClientAsync();
        var detail = await client.GetStringAsync($"{Tv}/Details/{id}?read=unread&status=new&page=2");
        Assert.Contains($"href=\"{Tv}?read=unread&amp;status=new&amp;page=2\"", detail);
        Assert.Contains("name=\"ListPage\" value=\"2\"", detail);
        var token = ExtractToken(detail);
        var expected = $"{Tv}/Details/{id}?read=unread&status=new&page=2";

        var saved = await client.PostAsync(Tv + "/Update", Form(token, ("Id", id.ToString()), ("Status", "contacted"),
            ("AdminNote", ""), ("ListRead", "unread"), ("ListStatus", "new"), ("ListPage", "2")));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Equal(expected, saved.Headers.Location!.OriginalString);
        var invalid = await client.PostAsync(Tv + "/Update", Form(token, ("Id", id.ToString()), ("Status", "bad"),
            ("ListRead", "unread"), ("ListStatus", "new"), ("ListPage", "2")));
        Assert.Equal(expected, invalid.Headers.Location!.OriginalString);

        var marked = await client.PostAsync(Tv + "/ToggleRead", Form(token, ("id", id.ToString()), ("fromDetails", "true"),
            ("read", "unread"), ("status", "new"), ("page", "2")));
        Assert.Equal(expected, marked.Headers.Location!.OriginalString);

        // a hostile filter is dropped, never echoed into the redirect
        var hostile = await client.PostAsync(Tv + "/Update", Form(token, ("Id", id.ToString()), ("Status", "new"),
            ("ListRead", "//evil.example"), ("ListStatus", "2"), ("ListPage", "-1")));
        Assert.Equal($"{Tv}/Details/{id}", hostile.Headers.Location!.OriginalString);
    }

    [Fact] // C4 F2 (+F13b, F14): the read-state indexes hold unread rows only; one per form table + contact, no Kind left to include
    public async Task Read_state_indexes_are_filtered_to_unread_rows()
    {
        var rows = await f.DbAsync(db => db.Database.SqlQueryRaw<string>("""
            SELECT OBJECT_NAME(i.object_id) + '|' + ISNULL(i.filter_definition, '-') + '|' +
                   ISNULL((SELECT STRING_AGG(c.name, ',') FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                           WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 1), '-') AS [Value]
            FROM sys.indexes i WHERE i.name LIKE 'IX[_]%[_]IsRead'
            """).ToListAsync());
        Assert.Equal(
            ["ContactMessages|([IsRead]=(0))|-", "ForumAttendRegistrations|([IsRead]=(0))|-", "ForumExhibitBookings|([IsRead]=(0))|-",
             "ForumPackageRequests|([IsRead]=(0))|-", "ForumPartnerRequests|([IsRead]=(0))|-", "ForumRegistrations|([IsRead]=(0))|-", "ForumSponsorshipEnquiries|([IsRead]=(0))|-",
             "ForumStartupApplications|([IsRead]=(0))|-", "NetworkApplications|([IsRead]=(0))|-", "OpportunityInterests|([IsRead]=(0))|-",
             "Registrations|([IsRead]=(0))|-", "SponsorshipEnquiries|([IsRead]=(0))|-", "StartupApplications|([IsRead]=(0))|-"],
            rows.Order());
    }

    [Fact] // C4 F3: a form screen (and the dashboard) share one unread-count query with the layout's sidebar badges
    public async Task Admin_pages_run_the_unread_count_query_once()
    {
        var sink = new CapturingLoggerProvider();
        await using var app = f.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(sink)));
        var (user, password) = await f.CreateAdminAsync();
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.Header, NewIp());
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostLoginAsync(user, password)).StatusCode);
        foreach (var path in new[] { Tv, "/Admin/Dashboard" })
        {
            sink.Lines.Clear();
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
            var commands = sink.Lines.Where(l => l.StartsWith("Microsoft.EntityFrameworkCore.Database.Command|Executed DbCommand")).ToList();
            Assert.NotEmpty(commands);
            Assert.Single(commands, l => l.Contains("AS Messages"));
        }
    }

    [Fact]
    public async Task Status_and_note_are_saved_by_an_antiforgery_post_and_filter_the_list()
    {
        var (id, email) = await AddSponsorshipAsync();
        var client = await f.SignedInClientAsync();
        var detail = await client.GetStringAsync($"{Tv}/Details/{id}");
        var token = ExtractToken(detail);
        FormUrlEncodedContent Body(string? tk, string status, string note) =>
            Form(tk, ("Id", id.ToString()), ("Status", status), ("AdminNote", note));

        // anonymous and token-less posts change nothing
        var anon = f.NewClient();
        var anonToken = await anon.GetTokenAsync("/Account/Login");
        Assert.Contains("/Account/Login", (await anon.PostAsync(Tv + "/Update", Body(anonToken, "closed", "x"))).Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(Tv + "/Update", Body(null, "closed", "x"))).StatusCode);
        // only the three keys; a number or a casing variant is not a status; an over-long note is refused
        foreach (var bad in new[] { "2", "Closed", "archived", "" })
            await client.PostAsync(Tv + "/Update", Body(token, bad, "x"));
        await client.PostAsync(Tv + "/Update", Body(token, "closed", new string('n', LeadLimits.NoteMax + 1)));
        var row = await f.DbAsync(db => db.SponsorshipEnquiries.AsNoTracking().SingleAsync(s => s.Id == id));
        Assert.Equal((LeadStatus.New, (string?)null), (row.Status, row.AdminNote));

        var ok = await client.PostAsync(Tv + "/Update", Body(token, "contacted", "Called <b>Monday</b>"));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        row = await f.DbAsync(db => db.SponsorshipEnquiries.AsNoTracking().SingleAsync(s => s.Id == id));
        Assert.Equal((LeadStatus.Contacted, "Called <b>Monday</b>"), (row.Status, row.AdminNote));
        Assert.Contains("Called &lt;b&gt;Monday&lt;/b&gt;", await client.GetStringAsync($"{Tv}/Details/{id}"));

        Assert.Contains(email, await client.GetStringAsync(Tv + "?status=contacted"));
        Assert.DoesNotContain(email, await client.GetStringAsync(Tv + "?status=new"));
        Assert.DoesNotContain(email, await client.GetStringAsync(Tv + "?status=closed"));
    }

    [Fact]
    public async Task Export_is_admin_only_csv_with_bom_that_respects_the_filter_and_neutralises_formulas()
    {
        var formulaName = "=HYPERLINK(\"http://x\")" + Guid.NewGuid().ToString("N");
        var email = Unique("csv") + "@example.com";
        await f.DbAsync(async db =>
        {
            db.OpportunityInterests.Add(new OpportunityInterest { FullName = formulaName, Email = email, Phone = "+20 1", Message = "m",
                ConsentAt = DateTime.UtcNow, Culture = "ar", CreatedAt = DateTime.UtcNow, Status = LeadStatus.Closed, AdminNote = "@note" });
            return await db.SaveChangesAsync();
        });
        // another form with the SAME status: its own table keeps it out of the file
        var (otherId, otherEmail) = await AddSponsorshipAsync();
        await f.DbAsync(db => db.SponsorshipEnquiries.Where(s => s.Id == otherId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, LeadStatus.Closed)));

        var anon = await f.NewClient().GetAsync("/Admin/OpportunityInterests/Export");
        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.Contains("/Account/Login", anon.Headers.Location!.OriginalString);

        var client = await f.SignedInClientAsync();
        var r = await client.GetAsync("/Admin/OpportunityInterests/Export?status=closed");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("text/csv", r.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("attachment", r.Content.Headers.ContentDisposition!.ToString());
        Assert.Equal("no-store", r.Headers.CacheControl!.ToString());
        // streamed (C4 F5): not a buffered body sent with its length (NonValidated: the ContentLength getter would compute one)
        Assert.False(r.Content.Headers.NonValidated.Contains("Content-Length"));
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        // The form's own columns, Arabic resx headers (admin requests are Arabic), in this order.
        string[] keys =
        [
            MessageKeys.Admin.CsvId, MessageKeys.Admin.CsvDate, MessageKeys.Admin.CsvName, MessageKeys.Admin.CsvEmail, MessageKeys.Admin.CsvPhone,
            MessageKeys.Admin.CsvOpportunity, MessageKeys.Admin.CsvOpportunityId, MessageKeys.Admin.CsvMessage,
            MessageKeys.Admin.CsvStatus, MessageKeys.Admin.CsvRead, MessageKeys.Admin.CsvCulture, MessageKeys.Admin.CsvConsentAt, MessageKeys.Admin.CsvNote,
        ];
        Assert.StartsWith(LeadCsv.Row(keys.Select(k => Msg.Ar(k))), text);
        Assert.Contains("\"'" + formulaName.Replace("\"", "\"\"") + "\"", text);   // apostrophe + doubled quotes
        Assert.Contains("\"'@note\"", text);
        Assert.Contains("\"" + Msg.Ar(MessageKeys.Admin.LeadStatusClosed) + "\"", text);
        Assert.Contains(email, text);
        Assert.DoesNotContain(otherEmail, text);   // another form's table
        Assert.DoesNotContain(email, await (await client.GetAsync("/Admin/OpportunityInterests/Export?status=new")).Content.ReadAsStringAsync());
    }

    [Fact] // Anas 2026-11-09: «ضيف ع كل الجداول export» — contact messages export whole (the list cuts them at 80 characters)
    public async Task Messages_export_is_admin_only_csv_with_the_full_message_and_neutralised_formulas()
    {
        var email = Unique("msgcsv") + "@example.com";
        var longMessage = "=SUM(1)" + new string('x', 120) + " النهاية";
        await f.DbAsync(async db =>
        {
            db.ContactMessages.Add(new ContactMessage { FullName = "+Name", Email = email, Subject = "s \"q\"", Message = longMessage, Culture = "en", CreatedAt = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });
        try
        {
            var anon = await f.NewClient().GetAsync("/Admin/Messages/Export");
            Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
            Assert.Contains("/Account/Login", anon.Headers.Location!.OriginalString);

            var client = await f.SignedInClientAsync();
            Assert.Contains("href=\"/Admin/Messages/Export\"", await client.GetStringAsync("/Admin/Messages"));
            var r = await client.GetAsync("/Admin/Messages/Export");
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal("text/csv", r.Content.Headers.ContentType!.MediaType);
            Assert.StartsWith("attachment", r.Content.Headers.ContentDisposition!.ToString());
            Assert.Equal("no-store", r.Headers.CacheControl!.ToString());
            var bytes = await r.Content.ReadAsByteArrayAsync();
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
            var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            Assert.StartsWith("\"" + Msg.Ar(MessageKeys.Admin.CsvId) + "\",", text);
            Assert.Contains("\"" + Msg.Ar(MessageKeys.Admin.CsvMessage) + "\"", text);
            Assert.Contains("\"'" + longMessage + "\"", text);       // whole, not the list's 80 characters; formula neutralised
            Assert.Contains("\"'+Name\"", text);
            Assert.Contains("\"s \"\"q\"\"\"", text);                 // quotes doubled
            Assert.Contains("\"" + Msg.Ar(MessageKeys.Admin.CsvEnglish) + "\"", text);
        }
        finally
        {
            await f.DbAsync(db => db.ContactMessages.Where(m => m.Email == email).ExecuteDeleteAsync());
        }
    }

    [Fact] // the generic table export (admin-table-export.js) is on every admin page; the server-exported tables opt out
    public async Task Every_admin_page_loads_the_table_export_and_server_exported_tables_opt_out()
    {
        await AddSponsorshipAsync();
        var client = await f.SignedInClientAsync();
        foreach (var path in new[] { "/Admin/Dashboard", "/Admin/News", "/Admin/Partners", "/Admin/Speakers" })
            Assert.Contains("/js/admin-table-export.js", await client.GetStringAsync(path));
        Assert.Contains("<table class=\"admin-table lead-table\" data-export=\"server\">", await client.GetStringAsync(Tv));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/js/admin-table-export.js")).StatusCode);

        // «رسائل وأزرار الموقع» is a list of editors, not a table: the view marks its rows for the export.
        var texts = await client.GetStringAsync("/Admin/SiteTexts");
        Assert.Contains("data-export-list", texts);
        Assert.Contains("data-export-group=\"", texts);
        Assert.Contains("data-export-row", texts);
        Assert.Contains("data-export-col=\"المفتاح\"", texts);
        // After a refused save the fields hold what was typed, not what is saved: no export then (F12 review R2).
        var refused = await client.PostAsync("/Admin/SiteTexts", Form(await client.GetTokenAsync("/Admin/SiteTexts"),
            ($"texts[{MessageKeys.Ui.ContactSocial}].Ar", new string('x', 400))));
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        var refusedHtml = await refused.Content.ReadAsStringAsync();
        Assert.Contains("data-export-row", refusedHtml);
        Assert.DoesNotContain("data-export-list", refusedHtml);

        var email = Unique("msgtable") + "@example.com";
        await f.DbAsync(async db =>
        {
            db.ContactMessages.Add(new ContactMessage { FullName = "QA", Email = email, Subject = "s", Message = "m", CreatedAt = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });
        try
        {
            Assert.Contains("<table class=\"admin-table\" data-export=\"server\">", await client.GetStringAsync("/Admin/Messages"));
        }
        finally
        {
            await f.DbAsync(db => db.ContactMessages.Where(m => m.Email == email).ExecuteDeleteAsync());
        }
    }

    [Fact] // Nader F11 obs 2: a form's unread card opens its unread rows, or the whole form when none is unread
    public async Task Unread_cards_open_the_unread_rows_only_when_there_are_some()
    {
        await AddSponsorshipAsync();
        // One form with nothing unread, so the zero branch runs too.
        await f.DbAsync(db => db.OpportunityInterests.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true)));
        var counts = await f.DbAsync(db => LeadInbox.UnreadAsync(db));
        var client = await f.SignedInClientAsync();
        var dashboard = await client.GetStringAsync("/Admin/Dashboard");
        Assert.True(counts.TvSponsorship > 0);
        Assert.Equal(0, counts.OpportunityInterests);
        var cards = dashboard[dashboard.IndexOf("id=\"lead-unread\"", StringComparison.Ordinal)..];
        foreach (var form in FormInboxes.Leads)
        {
            // The sidebar has href="/Admin/x" on every page, so the zero case is pinned by the absence of the unread link
            // (no card may send a form with nothing unread to an empty unread list).
            var unreadHref = $"href=\"/Admin/{form.Controller}?read=unread\"";
            if (counts.Of(form.Controller) > 0) Assert.Contains(unreadHref, cards);
            else { Assert.DoesNotContain(unreadHref, cards); Assert.Contains($"href=\"/Admin/{form.Controller}\"", cards); }
        }
    }

    [Theory]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("+20 100", "\"'+20 100\"")]
    [InlineData("-5", "\"'-5\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("\tx", "\"'\tx\"")]
    [InlineData("\rx", "\"'\rx\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("نص عربي", "\"نص عربي\"")]
    [InlineData(null, "\"\"")]
    // C4 L4: fullwidth forms, the pipe, and whitespace before a formula character
    [InlineData("＝1+1", "\"'＝1+1\"")]
    [InlineData("＋20", "\"'＋20\"")]
    [InlineData("－5", "\"'－5\"")]
    [InlineData("＠SUM(A1)", "\"'＠SUM(A1)\"")]
    [InlineData("|calc", "\"'|calc\"")]
    [InlineData(" =1+1", "\"' =1+1\"")]
    [InlineData("\n=1+1", "\"'\n=1+1\"")]
    [InlineData("  \t+1", "\"'  \t+1\"")]
    [InlineData("a=b", "\"a=b\"")]
    [InlineData("  text", "\"  text\"")]
    public void Csv_cells_are_quoted_and_formula_prefixes_neutralised(string? value, string expected) =>
        Assert.Equal(expected, LeadCsv.Cell(value));

    [Fact] // F14: every CSV header of the older forms has an Arabic and an English text
    public void The_older_forms_csv_headers_exist_in_both_languages()
    {
        foreach (var key in new[]
        {
            MessageKeys.Admin.CsvInterest, MessageKeys.Admin.CsvEvent, MessageKeys.Admin.CsvEventId, MessageKeys.Admin.CsvInvestorType,
            MessageKeys.Admin.CsvTicketSize, MessageKeys.Admin.CsvSectors, MessageKeys.Admin.CsvLinkedIn, MessageKeys.Admin.CsvFundingSought,
            MessageKeys.Admin.CsvCompany, MessageKeys.Admin.CsvPackage, MessageKeys.Admin.CsvPackageId, MessageKeys.Admin.CsvOpportunity,
            MessageKeys.Admin.CsvOpportunityId,
        })
        {
            Assert.NotEqual(key, Msg.Ar(key));
            Assert.NotEqual(key, Msg.En(key));
            Assert.NotEqual(Msg.Ar(key), Msg.En(key));
        }
    }
}

/// <summary>The AddLeadForms migration on a database in the state before it (AddEcosystemEntities) holding real rows.</summary>
[Collection("App")]
public class LeadFormsMigrationTests
{
    private const string Before = "20261022213309_AddEcosystemEntities";
    private const string LeadForms = "20261022221815_AddLeadForms";

    private static async Task<string> Json(AppDbContext db, string sql) =>
        (await db.Database.SqlQueryRaw<string>(sql).ToListAsync()).Single() ?? "";

    private const string OldRegistrations =
        "SELECT (SELECT Id, FullName, Email, Phone, Interest, InterestOptionId, Culture, IsRead, CreatedAt FROM Registrations ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]";
    private const string OldMessages = "SELECT (SELECT * FROM ContactMessages ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]";
    private const string OldEvents = "SELECT (SELECT * FROM Events ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]";

    private static Task<string> Intro(AppDbContext db, string key, string column) =>
        // column is one of two constants of this file; the key travels as a parameter
        db.Database.SqlQueryRaw<string>("SELECT ISNULL([" + (column == "IntroEn" ? "IntroEn" : "IntroAr") + "], N'<NULL>') AS [Value] FROM Pages WHERE [Key] = {0}", key).SingleAsync();

    [Fact]
    public async Task Up_keeps_every_row_and_admin_edit_and_Down_restores_the_previous_state()
    {
        await using var db = MigrationTests.NewContext();
        await db.Database.EnsureDeletedAsync();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(Before);

        // Real data of an existing install + three admin edits the migration must not touch.
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Events (Slug, TitleAr, DescriptionAr, EventDay, EventMonthAr, LocationAr, TimeAr, IsActive, SortOrder, CreatedAt)
              VALUES ('real-event', N'فعالية حقيقية', N'وصف', 5, N'نوفمبر', N'القاهرة', N'مساءً', 1, 1, '2026-09-01T10:00:00');
            INSERT INTO Registrations (FullName, Email, Phone, Interest, InterestOptionId, Culture, IsRead, CreatedAt)
              VALUES (N'زائر', N'real-1@example.com', N'+20 1', N'الاستثمار', NULL, 'ar', 0, '2026-10-01T10:00:00'),
                     (N'Visitor', N'real-2@example.com', N'', N'', NULL, 'en', 1, '2026-10-02T10:00:00');
            INSERT INTO ContactMessages (FullName, Email, Subject, Message, Culture, IsRead, CreatedAt)
              VALUES (N'مرسل', N'real-3@example.com', N'موضوع', N'رسالة', 'ar', 0, '2026-10-03T10:00:00');
            UPDATE Pages SET IntroEn = N'Admin wrote this.' WHERE [Key] = 'network.join';
            INSERT INTO ContentItems ([Group], TextAr, TextEn, SortOrder, IsActive, CreatedAt) VALUES ('investor_types', N'نوع أضافه المشرف', NULL, 1, 1, SYSUTCDATETIME());
            INSERT INTO SiteContents (SectionKey, ContentAr, ContentEn, UpdatedAt) VALUES ('forms_consent', N'موافقة المشرف', NULL, SYSUTCDATETIME());
            """);
        var regs = await Json(db, OldRegistrations);
        var msgs = await Json(db, OldMessages);
        var events = await Json(db, OldEvents);
        var joinIntroAr = await Intro(db, "network.join", "IntroAr");

        await migrator.MigrateAsync(LeadForms);

        Assert.Equal(regs, await Json(db, OldRegistrations));
        Assert.Equal(msgs, await Json(db, OldMessages));
        Assert.Equal(events, await Json(db, OldEvents));
        // Raw SQL: the current model (F14) no longer has these columns; this is the schema of AddLeadForms.
        Assert.Equal(["quick", "quick"], await db.Database.SqlQueryRaw<string>("SELECT Kind AS [Value] FROM Registrations ORDER BY Id").ToListAsync());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM Registrations WHERE Status = 0 AND AdminNote IS NULL").SingleAsync());
        Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM Registrations WHERE ConsentAt IS NULL AND EventId IS NULL AND EventTitle IS NULL").SingleAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
            "SELECT (SELECT COUNT(*) FROM NetworkApplications) + (SELECT COUNT(*) FROM SponsorshipEnquiries) + (SELECT COUNT(*) FROM OpportunityInterests) AS [Value]").SingleAsync());

        // admin edits kept; unedited values updated
        Assert.Equal(["نوع أضافه المشرف"], await db.ContentItems.Where(i => i.Group == "investor_types").Select(i => i.TextAr).ToListAsync());
        Assert.Equal(4, await db.ContentItems.CountAsync(i => i.Group == "ticket_sizes"));
        Assert.Equal(5, await db.ContentItems.CountAsync(i => i.Group == "startup_stages"));
        Assert.Equal(4, await db.ContentItems.CountAsync(i => i.Group == "funding_ranges"));
        Assert.Equal("موافقة المشرف", await db.SiteContents.Where(c => c.SectionKey == "forms_consent").Select(c => c.ContentAr).SingleAsync());
        Assert.Equal(7, await db.SiteContents.CountAsync(c => new[] { "join_kind_title", "join_side_title", "join_side_text", "sponsorship_form_title",
            "sponsorship_form_text", "interest_form_title", "interest_form_text" }.Contains(c.SectionKey)));
        Assert.Equal("Admin wrote this.", await Intro(db, "network.join", "IntroEn"));
        Assert.Contains("املأ النموذج أدناه", await Intro(db, "network.join", "IntroAr"));
        Assert.StartsWith("سواء كنت ترغب", await Intro(db, "tv.sponsorship", "IntroAr"));
        Assert.StartsWith("Whether you want", await Intro(db, "tv.sponsorship", "IntroEn"));
        // every content key of the registry exists after the migration
        var keys = await db.SiteContents.Select(c => c.SectionKey).ToListAsync();
        Assert.Empty(Infrastructure.Content.ContentKeys.All.Select(k => k.Key).Except(AdminLinksTests.AddedByAdminControl)
            .Except(Migrations.AddForumContent.NewKeys.Select(k => k[0])).Except(Migrations.AddForumLanding.NewKeys.Select(k => k[0]))
            .Except(Migrations.AddForumRegisterForms.NewKeys.Select(k => k[0]))
            .Except(Migrations.AddForumLandingFooter.NewKeys.Select(k => k[0]))
            .Except(Migrations.AddForumLandingV2.NewKeys.Select(k => k[0])).Except(keys));   // F13b, F18, F19 (later)

        var after = await StateAsync(db);

        // Down: the previous schema and values come back; the admin's rows and edits stay.
        await migrator.MigrateAsync(Before);
        Assert.Equal(regs, await Json(db, OldRegistrations));
        Assert.Equal(msgs, await Json(db, OldMessages));
        Assert.Equal(joinIntroAr, await Intro(db, "network.join", "IntroAr"));
        Assert.Equal("Admin wrote this.", await Intro(db, "network.join", "IntroEn"));
        Assert.Equal("", await Intro(db, "tv.sponsorship", "IntroAr"));
        Assert.Equal("<NULL>", await Intro(db, "tv.sponsorship", "IntroEn"));
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = 'investor_types'").SingleAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] IN ('ticket_sizes','startup_stages','funding_ranges')").SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = 'forms_consent'").SingleAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name IN ('NetworkApplications','SponsorshipEnquiries','OpportunityInterests')").SingleAsync());

        // Up again reaches the same state.
        await migrator.MigrateAsync(LeadForms);
        Assert.Equal(after, await StateAsync(db));
    }

    private static async Task<string> StateAsync(AppDbContext db) =>
        await Json(db, OldRegistrations) + await Json(db, OldMessages)
        + await Json(db, "SELECT (SELECT [Group], TextAr, TextEn, SortOrder, IsActive FROM ContentItems ORDER BY [Group], SortOrder, TextAr FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]")
        + await Json(db, "SELECT (SELECT SectionKey, ContentAr, ContentEn FROM SiteContents ORDER BY SectionKey FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]")
        + await Json(db, "SELECT (SELECT [Key], IntroAr, IntroEn FROM Pages ORDER BY [Key] FOR JSON PATH, INCLUDE_NULL_VALUES) AS [Value]");
}
