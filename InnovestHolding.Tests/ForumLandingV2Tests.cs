using System.Net;
using System.Text.RegularExpressions;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static InnovestHolding.Tests.TestHelpers;

namespace InnovestHolding.Tests;

/// <summary>
/// F19 (AddForumLandingV2) over HTTP: the package price form (ar + en, own list only, antiforgery, its switch), a tab's
/// closing time (the POST refuses with the tab's closed sentence, the page shows it instead of the form and the competition
/// button turns into a disabled one), the image / variant / video-link rules of the new admin lists, the inbox and the CSP
/// frame origins. Every test that changes shared content restores it in <c>finally</c> (the App collection shares one database).
/// </summary>
[Collection("App")]
public class ForumLandingV2Tests(TestAppFactory f)
{
    private const string PackageEndpoint = "/forms/forum-package";
    private const string StartupEndpoint = "/forms/forum-startup";

    private static string En(string path, bool english) => (english ? "/en" : "") + path;

    private async Task<(HttpClient Client, string Token)> ClientAsync(bool english = false)
    {
        var client = f.NewClient();
        return (client, await client.GetTokenAsync(english ? "/en/angel-network/join" : "/angel-network/join"));
    }

    private async Task<(HttpClient Client, string Token)> AdminAsync(string page)
    {
        var client = await f.SignedInClientAsync();
        return (client, await client.GetTokenAsync(page));
    }

    private static async Task<string> Message(HttpResponseMessage r) => (await r.JsonAsync()).GetProperty("message").GetString()!;

    private Task<(string Ar, string? En)> KeyAsync(string key) => f.DbAsync(async db =>
    {
        var row = await db.SiteContents.AsNoTracking().SingleAsync(s => s.SectionKey == key);
        return (row.ContentAr, row.ContentEn);
    });

    /// <summary>Writes both languages of a key (the content cache is dropped by the save interceptor).</summary>
    private Task SetKeyAsync(string key, string ar, string? en) => f.DbAsync(async db =>
    {
        var row = await db.SiteContents.SingleAsync(s => s.SectionKey == key);
        row.ContentAr = ar;
        row.ContentEn = en;
        return await db.SaveChangesAsync();
    });

    private Task<int> FirstActiveAsync(string group) => f.DbAsync(db => db.ContentItems.Where(i => i.Group == group && i.IsActive)
        .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).Select(i => i.Id).FirstAsync());

    private static List<(string, string)> PackageBody(int packageId, string email) =>
    [
        ("PackageId", packageId.ToString()), ("FullName", "QA Package Person"), ("Organization", "QA Org"), ("Country", "Egypt"),
        ("Email", email), ("Phone", "+20 100 000"), ("Notes", "QA notes"), ("Consent", "true"),
    ];

    private Task<int> PackageRowsAsync(string email) => f.DbAsync(db => db.ForumPackageRequests.CountAsync(r => r.Email == email));

    private Task CleanPackageRowsAsync(string email) => f.DbAsync(async db =>
    {
        db.ForumPackageRequests.RemoveRange(db.ForumPackageRequests.Where(r => r.Email == email));
        return await db.SaveChangesAsync();
    });

    // ── 1. The package price form ──

    [Theory] // a valid request writes one row: the page culture and the package's form name (Kicker, else its Arabic title)
    [InlineData(false)]
    [InlineData(true)]
    public async Task Package_request_is_saved_with_culture_and_the_package_snapshot(bool english)
    {
        var (c, t) = await ClientAsync(english);
        var email = Unique("v2pkg") + "@example.test";
        var packageId = await FirstActiveAsync(ContentItemGroups.ForumPackages);
        var package = await f.DbAsync(db => db.ContentItems.AsNoTracking().Where(i => i.Id == packageId)
            .Select(i => new { i.TextAr, i.KickerAr }).SingleAsync());
        // The name the package select shows (SiteViews.PackageChoices): its Kicker, else its card title — Arabic snapshot.
        var expected = string.IsNullOrWhiteSpace(package.KickerAr) ? package.TextAr : package.KickerAr;
        try
        {
            var r = await c.PostAsync(En(PackageEndpoint, english), Form(t, [.. PackageBody(packageId, email)]));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.True((await r.JsonAsync()).GetProperty("success").GetBoolean());

            var row = await f.DbAsync(db => db.ForumPackageRequests.AsNoTracking().SingleAsync(x => x.Email == email));
            Assert.Equal(english ? "en" : "ar", row.Culture);
            Assert.False(string.IsNullOrWhiteSpace(row.Package));
            Assert.Equal(expected, row.Package);
            Assert.Equal<(string, string?, string?, string?)>(("QA Package Person", "QA Org", "Egypt", "QA notes"), (row.FullName, row.Organization, row.Country, row.Notes));
            Assert.NotEqual(default, row.ConsentAt);
        }
        finally { await CleanPackageRowsAsync(email); }
    }

    [Fact] // an option id of another form's list is not a package
    public async Task Package_id_of_another_group_is_refused()
    {
        var (c, t) = await ClientAsync();
        var email = Unique("v2pkgbad") + "@example.test";
        var foreign = await FirstActiveAsync(ContentItemGroups.ForumAttendRoles);
        try
        {
            var r = await c.PostAsync(PackageEndpoint, Form(t, [.. PackageBody(foreign, email)]));
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            var json = await r.JsonAsync();
            Assert.False(json.GetProperty("success").GetBoolean());
            Assert.Equal("PackageId", json.GetProperty("field").GetString());
            Assert.Equal(0, await PackageRowsAsync(email));
        }
        finally { await CleanPackageRowsAsync(email); }
    }

    [Fact]
    public async Task Package_without_antiforgery_token_is_refused()
    {
        var email = Unique("v2pkgcsrf") + "@example.test";
        var packageId = await FirstActiveAsync(ContentItemGroups.ForumPackages);
        try
        {
            var r = await f.NewClient().PostAsync(PackageEndpoint, Form([.. PackageBody(packageId, email)]));
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal(0, await PackageRowsAsync(email));
        }
        finally { await CleanPackageRowsAsync(email); }
    }

    [Fact] // forum_reg_package_on = "0" → 404 (both routes); positive control once switched back on
    public async Task Package_switched_off_is_404()
    {
        var key = ContentKeys.Register.Switch(ForumRegisterTabs.Package);
        var saved = await KeyAsync(key);
        var email = Unique("v2pkgoff") + "@example.test";
        var packageId = await FirstActiveAsync(ContentItemGroups.ForumPackages);
        try
        {
            await SetKeyAsync(key, ContentKeys.Register.Off, saved.En);
            foreach (var english in new[] { false, true })
            {
                var (c, t) = await ClientAsync(english);
                Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync(En(PackageEndpoint, english), Form(t, [.. PackageBody(packageId, email)]))).StatusCode);
            }
            Assert.Equal(0, await PackageRowsAsync(email));

            await SetKeyAsync(key, ContentKeys.Register.On, saved.En);
            var (c2, t2) = await ClientAsync();
            Assert.Equal(HttpStatusCode.OK, (await c2.PostAsync(PackageEndpoint, Form(t2, [.. PackageBody(packageId, email)]))).StatusCode);
        }
        finally
        {
            await SetKeyAsync(key, saved.Ar, saved.En);
            await CleanPackageRowsAsync(email);
        }
    }

    [Fact] // the inbox lists the request and its CSV has the package column and the row
    public async Task Package_inbox_lists_and_exports_the_request()
    {
        var (c, t) = await ClientAsync();
        var email = Unique("v2pkgcsv") + "@example.test";
        var packageId = await FirstActiveAsync(ContentItemGroups.ForumPackages);
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await c.PostAsync(PackageEndpoint, Form(t, [.. PackageBody(packageId, email)]))).StatusCode);
            var admin = await f.SignedInClientAsync();
            var list = await admin.GetAsync("/Admin/ForumPackage");
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);

            var r = await admin.GetAsync("/Admin/ForumPackage/Export");
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal("text/csv", r.Content.Headers.ContentType!.MediaType);
            Assert.Contains("forum-package", r.Content.Headers.ContentDisposition!.ToString());
            var bytes = await r.Content.ReadAsByteArrayAsync();
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            Assert.Contains("\"" + Msg.Ar(MessageKeys.Admin.CsvPackage) + "\"", text);
            Assert.Contains(email, text);
        }
        finally { await CleanPackageRowsAsync(email); }
    }

    // ── 2. A tab's closing time ──

    private const string PastUtc = "2020-01-01T00:00:00Z";
    private const string FutureUtc = "2099-12-31T00:00:00Z";

    /// <summary>Runs <paramref name="body"/> with the startup tab's until / closed keys set, then restores both.</summary>
    private async Task WithStartupAsync(string until, string closedAr, string? closedEn, Func<Task> body)
    {
        var untilKey = ContentKeys.Register.Until(ForumRegisterTabs.Startup);
        var closedKey = ContentKeys.Register.Closed(ForumRegisterTabs.Startup);
        var savedUntil = await KeyAsync(untilKey);
        var savedClosed = await KeyAsync(closedKey);
        try
        {
            await SetKeyAsync(untilKey, until, savedUntil.En);
            await SetKeyAsync(closedKey, closedAr, closedEn);
            await body();
        }
        finally
        {
            await SetKeyAsync(untilKey, savedUntil.Ar, savedUntil.En);
            await SetKeyAsync(closedKey, savedClosed.Ar, savedClosed.En);
        }
    }

    private async Task<HttpResponseMessage> PostStartupAsync(bool english)
    {
        var (c, t) = await ClientAsync(english);
        return await c.PostAsync(En(StartupEndpoint, english), Form(t, ("FullName", "QA Closed"), ("Website", "")));
    }

    [Fact] // closed: 400 with the admin's sentence (ar on /, en on /en), the Arabic when the English is empty, else the resx text
    public async Task Closed_tab_refuses_with_its_closed_sentence()
    {
        const string ar = "التسجيل مغلق للاختبار";
        const string en = "Closed for the QA test";
        await WithStartupAsync(PastUtc, ar, en, async () =>
        {
            var r = await PostStartupAsync(false);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Equal(ar, await Message(r));
            var e = await PostStartupAsync(true);
            Assert.Equal(HttpStatusCode.BadRequest, e.StatusCode);
            Assert.Equal(en, await Message(e));
        });
        await WithStartupAsync(PastUtc, ar, "", async () => Assert.Equal(ar, await Message(await PostStartupAsync(true))));
        await WithStartupAsync(PastUtc, "", null, async () =>
        {
            Assert.Equal(Msg.Ar(MessageKeys.ForumUi.FormClosed), await Message(await PostStartupAsync(false)));
            Assert.Equal(Msg.En(MessageKeys.ForumUi.FormClosed), await Message(await PostStartupAsync(true)));
        });
    }

    [Theory] // a malformed or future closing time leaves the form open: the normal validation errors answer
    [InlineData("2020-01-01 00:00")]
    [InlineData("not a date")]
    [InlineData(FutureUtc)]
    public async Task Malformed_or_future_until_leaves_the_tab_open(string until)
    {
        const string ar = "التسجيل مغلق للاختبار";
        await WithStartupAsync(until, ar, "Closed for the QA test", async () =>
        {
            var r = await PostStartupAsync(false);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            var json = await r.JsonAsync();
            Assert.NotEqual(ar, json.GetProperty("message").GetString());
            Assert.True(json.GetProperty("errors").GetArrayLength() > 0);
        });
    }

    [Theory] // the page: closed sentence instead of the startup form; the competition button disabled with its closed label
    [InlineData(false)]
    [InlineData(true)]
    public async Task Closed_tab_page_shows_the_sentence_and_a_disabled_competition_button(bool english)
    {
        const string ar = "التسجيل مغلق للاختبار";
        const string en = "Closed for the QA test";
        var label = await KeyAsync(ContentKeys.Landing.StartupsClosedLabel);
        var labelText = english && !string.IsNullOrWhiteSpace(label.En) ? label.En : label.Ar;
        var action = $"action=\"{En(StartupEndpoint, english)}\"";
        await WithStartupAsync(PastUtc, ar, en, async () =>
        {
            var page = WebUtility.HtmlDecode(await f.NewClient().GetStringAsync(english ? "/en/forum" : "/forum"));
            Assert.Contains(english ? en : ar, page);
            Assert.DoesNotContain(action, page);
            Assert.DoesNotContain("id=\"fs-form\"", page);
            Assert.Matches("<p class=\"fl-split-cta\"><button type=\"button\" class=\"fl-btn fl-btn--off\" disabled[^>]*>" + Regex.Escape(labelText.Trim()) + "</button>", page);
            // The other tabs keep their forms.
            Assert.Contains($"action=\"{En("/forms/forum-attend", english)}\"", page);
        });
        // Negative control: a closing time still ahead → the form, no closed sentence, no disabled button.
        await WithStartupAsync(FutureUtc, ar, en, async () =>
        {
            var page = WebUtility.HtmlDecode(await f.NewClient().GetStringAsync(english ? "/en/forum" : "/forum"));
            Assert.DoesNotContain(english ? en : ar, page);
            Assert.Contains(action, page);
            Assert.Contains("id=\"fs-form\"", page);
            Assert.DoesNotMatch("<p class=\"fl-split-cta\"><button type=\"button\" class=\"fl-btn fl-btn--off\"", page);
        });
    }

    // ── 3. The new admin lists ──

    private static (string, byte[], string) Jpeg(string fixture = "photo-exif.jpg") => ("p.jpg", ImageInspectorTests.Fixture(fixture), "image/jpeg");

    private Task RemoveItemsAsync(string title) => f.DbAsync(async db =>
    {
        var rows = await db.ContentItems.Include(i => i.Image).Where(i => i.TextAr == title).ToListAsync();
        foreach (var row in rows)
        {
            if (row.Image is { } image) db.MediaFiles.Remove(image);
            db.ContentItems.Remove(row);
        }
        return await db.SaveChangesAsync();
    });

    private async Task<string> ErrorPageAsync(HttpClient c, HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        return WebUtility.HtmlDecode(await c.GetStringAsync(r.Headers.Location!.OriginalString));
    }

    [Fact] // an image list refuses a row without an image
    public async Task Image_list_create_without_a_file_is_refused()
    {
        var (c, t) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumGallery);
        var title = Unique("v2gal")[..24];
        var before = await f.DbAsync(db => db.ContentItems.CountAsync(i => i.Group == ContentItemGroups.ForumGallery));
        try
        {
            var r = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumGallery), ("TextAr", title)));
            Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.ImageRequired), await ErrorPageAsync(c, r));
            Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
            Assert.Equal(before, await f.DbAsync(db => db.ContentItems.CountAsync(i => i.Group == ContentItemGroups.ForumGallery)));
        }
        finally { await RemoveItemsAsync(title); }
    }

    [Fact] // create with an upload → ImageId set, no bundled path; replace → the old MediaFile row leaves; delete → both leave
    public async Task Image_list_upload_replace_and_delete()
    {
        var (c, t) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumGallery);
        var title = Unique("v2img")[..24];
        try
        {
            var created = await c.PostAsync("/Admin/ContentItems/Create", MediaUploadTests.Multipart(t, Jpeg(),
                ("Group", ContentItemGroups.ForumGallery), ("TextAr", title), ("ImageAltAr", "وصف")));
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
            var row = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.TextAr == title));
            Assert.NotNull(row.ImageId);
            Assert.Null(row.ImagePath);
            var firstImage = row.ImageId!.Value;
            Assert.True(await f.DbAsync(db => db.MediaFiles.AnyAsync(m => m.Id == firstImage)));

            var updated = await c.PostAsync("/Admin/ContentItems/Update", MediaUploadTests.Multipart(t, Jpeg("og-1200x630.jpg"),
                ("Id", row.Id.ToString()), ("Group", ContentItemGroups.ForumGallery), ("TextAr", title), ("ImageAltAr", "وصف"),
                ("SortOrder", row.SortOrder.ToString()), ("IsActive", "true")));
            Assert.Equal(HttpStatusCode.Redirect, updated.StatusCode);
            var after = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.Id == row.Id));
            Assert.NotNull(after.ImageId);
            Assert.NotEqual(firstImage, after.ImageId);
            Assert.Null(after.ImagePath);
            Assert.False(await f.DbAsync(db => db.MediaFiles.AnyAsync(m => m.Id == firstImage)));
            var secondImage = after.ImageId!.Value;

            var deleted = await c.PostAsync("/Admin/ContentItems/Delete", Form(t, ("id", row.Id.ToString())));
            Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
            Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.Id == row.Id)));
            Assert.False(await f.DbAsync(db => db.MediaFiles.AnyAsync(m => m.Id == secondImage)));
        }
        finally { await RemoveItemsAsync(title); }
    }

    [Fact] // a variant the group does not know is refused and nothing is written
    public async Task Unknown_package_variant_is_refused()
    {
        var (c, t) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumPackages);
        var id = await FirstActiveAsync(ContentItemGroups.ForumPackages);
        var saved = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.Id == id));
        try
        {
            var r = await c.PostAsync("/Admin/ContentItems/Update", Form(t, ("Id", id.ToString()), ("Group", ContentItemGroups.ForumPackages),
                ("TextAr", saved.TextAr), ("TextEn", saved.TextEn ?? ""), ("DescriptionAr", saved.DescriptionAr ?? ""),
                ("DescriptionEn", saved.DescriptionEn ?? ""), ("KickerAr", saved.KickerAr ?? ""), ("KickerEn", saved.KickerEn ?? ""),
                ("TagAr", saved.TagAr ?? ""), ("TagEn", saved.TagEn ?? ""), ("SortOrder", saved.SortOrder.ToString()),
                ("IsActive", saved.IsActive ? "true" : "false"), ("Variant", "evil")));
            Assert.Contains(Msg.Ar(MessageKeys.InvalidValueNoField), await ErrorPageAsync(c, r));
            Assert.Equal(saved.Variant, await f.DbAsync(db => db.ContentItems.Where(i => i.Id == id).Select(i => i.Variant).SingleAsync()));

            var title = Unique("v2var")[..24];
            try
            {
                var create = await c.PostAsync("/Admin/ContentItems/Create", Form(t, ("Group", ContentItemGroups.ForumPackages), ("TextAr", title), ("Variant", "evil")));
                Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
                Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
            }
            finally { await RemoveItemsAsync(title); }
        }
        finally
        {
            await f.DbAsync(async db =>
            {
                var row = await db.ContentItems.SingleAsync(i => i.Id == id);
                (row.TextAr, row.TextEn, row.DescriptionAr, row.DescriptionEn) = (saved.TextAr, saved.TextEn, saved.DescriptionAr, saved.DescriptionEn);
                (row.KickerAr, row.KickerEn, row.TagAr, row.TagEn) = (saved.KickerAr, saved.KickerEn, saved.TagAr, saved.TagEn);
                (row.Variant, row.SortOrder, row.IsActive) = (saved.Variant, saved.SortOrder, saved.IsActive);
                return await db.SaveChangesAsync();
            });
        }
    }

    [Theory] // a video link must be an external https link (javascript: and http: refused, for that reason)
    [InlineData("javascript:alert(1)")]
    [InlineData("http://x")]
    [InlineData("http://drive.google.com/file/d/x/view")]
    public async Task Video_link_must_be_https(string link)
    {
        var (c, t) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumVideos);
        var title = Unique("v2vid")[..24];
        try
        {
            var r = await c.PostAsync("/Admin/ContentItems/Create", MediaUploadTests.Multipart(t, Jpeg(),
                ("Group", ContentItemGroups.ForumVideos), ("TextAr", title), ("ImageAltAr", "وصف"), ("LinkUrl", link)));
            Assert.Contains(Msg.Ar(MessageKeys.AdminLanding.VideoLinkInvalid), await ErrorPageAsync(c, r));
            Assert.False(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.TextAr == title)));
        }
        finally { await RemoveItemsAsync(title); }
    }

    [Fact] // positive control of the video-link rule: the same row with an https link is written
    public async Task Video_link_https_is_accepted()
    {
        var (c, t) = await AdminAsync("/Admin/ContentItems?group=" + ContentItemGroups.ForumVideos);
        var title = Unique("v2vok")[..24];
        try
        {
            var r = await c.PostAsync("/Admin/ContentItems/Create", MediaUploadTests.Multipart(t, Jpeg(),
                ("Group", ContentItemGroups.ForumVideos), ("TextAr", title), ("ImageAltAr", "وصف"),
                ("LinkUrl", "https://drive.google.com/file/d/qa/view"), ("Variant", ContentItemGroups.Tall)));
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            var row = await f.DbAsync(db => db.ContentItems.AsNoTracking().SingleAsync(i => i.TextAr == title));
            Assert.Equal<(string?, string?)>(("https://drive.google.com/file/d/qa/view", ContentItemGroups.Tall), (row.LinkUrl, row.Variant));
        }
        finally { await RemoveItemsAsync(title); }
    }

    [Theory] // anonymous → the login page
    [InlineData("/Admin/ContentItems?group=forum_gallery")]
    [InlineData("/Admin/ForumPackage")]
    [InlineData("/Admin/ForumPackage/Export")]
    public async Task Anonymous_is_sent_to_the_login_page(string path)
    {
        var r = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Login", r.Headers.Location!.OriginalString);
    }

    // ── 4. CSP ──

    [Theory]
    [InlineData("/forum")]
    [InlineData("/en/forum")]
    public async Task Forum_page_csp_allows_the_three_video_frame_origins(string path)
    {
        var r = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var csp = string.Join(" ", r.Headers.GetValues("Content-Security-Policy"));
        var frameSrc = Regex.Match(csp, "frame-src ([^;]*)").Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("https://www.youtube-nocookie.com", frameSrc);
        Assert.Contains("https://drive.google.com", frameSrc);
        Assert.Contains("https://www.tiktok.com", frameSrc);
        Assert.Contains("frame-ancestors 'none'", csp);
    }
}

/// <summary>
/// F19 AddForumLandingV2 on the local migration test database (MigrationTests.Database; the T14 pattern of
/// ForumLandingFooterMigrationTests): a fresh Up writes the five lists, sections, keys and every text edit; Down gives back the
/// exact earlier state; Up again reaches the same state; an admin's edit (before Up, after Up, between Down and Up) survives.
/// </summary>
[Collection("App")]
public class ForumLandingV2MigrationTests
{
    private const string Bin = "COLLATE Latin1_General_100_BIN2";

    private static readonly Dictionary<string, int> ListSizes = new()
    {
        ["forum_logos"] = 70, ["forum_gallery"] = 8, ["forum_videos"] = 6, ["forum_tiktok"] = 1, ["forum_packages"] = 5,
    };

    private static (string Before, string Target) Ids(AppDbContext db)
    {
        var all = db.GetService<IMigrationsAssembly>().Migrations.Keys.Order(StringComparer.Ordinal).ToList();
        var i = all.FindIndex(m => m.EndsWith("_AddForumLandingV2", StringComparison.Ordinal));
        Assert.True(i > 0, "AddForumLandingV2 not found");
        Assert.EndsWith("_SetForumLandingContacts", all[i - 1]);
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

    private static Task<string?> Content(AppDbContext db, string key) =>
        db.Database.SqlQueryRaw<string?>("SELECT ContentAr AS [Value] FROM SiteContents WHERE SectionKey = {0}", key).SingleOrDefaultAsync();

    private static Task<int> TableExists(AppDbContext db, string table) =>
        Count(db, "SELECT COUNT(*) AS [Value] FROM sys.tables WHERE name = {0}", table);

    private static List<string> Flat(Dictionary<string, List<string>> columns) =>
        columns.SelectMany(t => t.Value.Select(c => t.Key + "|" + c)).Order(StringComparer.Ordinal).ToList();

    private static int EditIndex(string filterPart, string column) =>
        Array.FindIndex(AddForumLandingV2.Edits, e => e.Filter.Contains(filterPart, StringComparison.Ordinal) && e.Column == column);

    /// <summary>Everything a fresh Up must have written.</summary>
    private static async Task AssertUpStateAsync(AppDbContext db)
    {
        foreach (var (group, size) in ListSizes)
            Assert.Equal(size, await Count(db, "SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = {0} AND IsActive = 1", group));
        foreach (var (key, order) in AddForumLandingV2.Sections)
            Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM PageSections WHERE PageKey = 'forum' AND SectionKey = {0} AND SortOrder = {1} AND IsVisible = 1", key, order));
        var wrongKeys = new List<string>();
        foreach (var row in AddForumLandingV2.NewKeys)
        {
            var en = row[2] is null ? "ContentEn IS NULL" : $"ContentEn {Bin} = {{2}}";
            var found = await Count(db, $"SELECT COUNT(*) AS [Value] FROM SiteContents WHERE SectionKey = {{0}} AND ContentAr {Bin} = {{1}} AND {en}",
                row[0], row[1], row[2] ?? "");
            if (found != 1) wrongKeys.Add(row[0]);
        }
        Assert.Empty(wrongKeys);
        for (var i = 0; i < AddForumLandingV2.Edits.Length; i++)
        {
            var e = AddForumLandingV2.Edits[i];
            var holds = e.Whole
                ? $"ISNULL([{e.Column}], N'') {Bin} = {{0}}"
                : $"CHARINDEX({{0}} {Bin}, ISNULL([{e.Column}], N'') {Bin}) > 0";
            Assert.True(await Count(db, $"SELECT COUNT(*) AS [Value] FROM {e.Table} WHERE {e.Filter} AND {holds}", e.New) > 0,
                $"edit {i} ({e.Table}.{e.Column}) not applied");
            Assert.True(await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLandingV2.LogTable}] WHERE [Edit] = {i}") > 0, $"edit {i} not logged");
        }
        Assert.Equal(1, await TableExists(db, "ForumPackageRequests"));
    }

    [Fact] // fresh Up → lists, sections, keys, edits; Down → the exact earlier state; Up again → the same state as the first Up
    public async Task Up_writes_everything_down_restores_exactly_and_up_again_is_the_same()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var columns = await AdminControlMigrationTests.ColumnsAsync(db);
        var dumpBefore = await AdminControlMigrationTests.DumpAsync(db, columns);

        await db.GetService<IMigrator>().MigrateAsync(target);
        await AssertUpStateAsync(db);
        var upColumns = await AdminControlMigrationTests.ColumnsAsync(db);
        var firstUp = await AdminControlMigrationTests.DumpAsync(db, upColumns, withoutIdsAndTimes: true);

        // A second run of the data steps changes nothing.
        var exact = await AdminControlMigrationTests.DumpAsync(db, upColumns);
        foreach (var sql in AddForumLandingV2.UpSql()) await db.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"));
        Assert.Equal(exact, await AdminControlMigrationTests.DumpAsync(db, upColumns));

        // Down: the earlier schema and every row as it was; the new table and the log table gone.
        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal(Flat(columns), Flat(await AdminControlMigrationTests.ColumnsAsync(db)));
        var dumpAfter = await AdminControlMigrationTests.DumpAsync(db, columns);
        foreach (var table in dumpBefore.Keys) Assert.True(dumpBefore[table] == dumpAfter[table], $"{table} differs after Down");
        Assert.Equal(0, await TableExists(db, "ForumPackageRequests"));
        Assert.Equal(0, await TableExists(db, AddForumLandingV2.LogTable));

        // Up again: the same content as the first Up (ids and timestamps aside).
        await db.GetService<IMigrator>().MigrateAsync(target);
        var secondUp = await AdminControlMigrationTests.DumpAsync(db, upColumns, withoutIdsAndTimes: true);
        foreach (var table in firstUp.Keys) Assert.True(firstUp[table] == secondUp[table], $"{table} differs after Up again");
    }

    [Fact] // an admin's edits are never overwritten: before Up, after Up (kept by Down), between Down and Up (kept by Up)
    public async Task Admin_edits_survive_up_down_and_up_again()
    {
        await using var db = await AtBeforeAsync();
        var (before, target) = Ids(db);
        var startupTitle = AddForumLandingV2.Edits[EditIndex("forum_reg_startup_title", "ContentAr")];
        Assert.Equal(startupTitle.Old, await Content(db, "forum_reg_startup_title"));
        // Before Up: a whole-cell edit target and a fragment edit target already changed by the admin.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE SiteContents SET ContentAr = N'تبويب المشرف' WHERE SectionKey = 'forum_reg_startup_tab';" +
            "UPDATE SiteContents SET ContentAr = N'مقدمة المشرف' WHERE SectionKey = 'forum_reg_exhibit_intro';");

        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal("تبويب المشرف", await Content(db, "forum_reg_startup_tab"));
        Assert.Equal("مقدمة المشرف", await Content(db, "forum_reg_exhibit_intro"));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLandingV2.LogTable}] WHERE [Edit] = {EditIndex("forum_reg_startup_tab", "ContentAr")}"));
        Assert.Equal(0, await Count(db, $"SELECT COUNT(*) AS [Value] FROM [{AddForumLandingV2.LogTable}] WHERE [Edit] = {EditIndex("forum_reg_exhibit_intro", "ContentAr")}"));
        Assert.Equal(AddForumLandingV2.Edits[EditIndex("forum_hero_chip2_place", "ContentAr")].New, await Content(db, "forum_hero_chip2_place"));   // an untouched cell is edited
        Assert.Equal(startupTitle.New, await Content(db, "forum_reg_startup_title"));

        // After Up: the admin changes an edited cell and a new key.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE SiteContents SET ContentAr = N'مكان المشرف' WHERE SectionKey = 'forum_hero_chip2_place';" +
            "UPDATE SiteContents SET ContentAr = N'زر المشرف' WHERE SectionKey = 'forum_packages_cta_label';");

        await db.GetService<IMigrator>().MigrateAsync(before);
        Assert.Equal("مكان المشرف", await Content(db, "forum_hero_chip2_place"));
        Assert.Equal("زر المشرف", await Content(db, "forum_packages_cta_label"));
        Assert.Equal("تبويب المشرف", await Content(db, "forum_reg_startup_tab"));
        Assert.Equal("مقدمة المشرف", await Content(db, "forum_reg_exhibit_intro"));
        Assert.Null(await Content(db, "section_forum_packages_title"));                             // an untouched new key leaves
        Assert.Equal(startupTitle.Old, await Content(db, "forum_reg_startup_title"));                // an untouched edit undone

        // Between Down and Up: the admin writes a key Up also inserts and a row of a list Up would fill.
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO SiteContents (SectionKey, ContentAr, UpdatedAt) VALUES (N'forum_reg_package_on', N'0', SYSUTCDATETIME());" +
            "INSERT INTO ContentItems ([Group], SortOrder, TextAr, IsActive, CreatedAt) VALUES ('forum_tiktok', 1, N'فيديو المشرف', 1, SYSUTCDATETIME());");

        await db.GetService<IMigrator>().MigrateAsync(target);
        Assert.Equal("0", await Content(db, "forum_reg_package_on"));
        Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = 'forum_tiktok'"));
        Assert.Equal(1, await Count(db, "SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = 'forum_tiktok' AND TextAr = N'فيديو المشرف'"));
        Assert.Equal("مكان المشرف", await Content(db, "forum_hero_chip2_place"));
        Assert.Equal("زر المشرف", await Content(db, "forum_packages_cta_label"));
        Assert.Equal("تبويب المشرف", await Content(db, "forum_reg_startup_tab"));
        Assert.Equal(startupTitle.New, await Content(db, "forum_reg_startup_title"));                // the untouched edit again
        Assert.Equal(ListSizes["forum_packages"], await Count(db, "SELECT COUNT(*) AS [Value] FROM ContentItems WHERE [Group] = 'forum_packages'"));
    }
}

/// <summary>F19: the frozen literals of AddForumLandingV2 against today's registries (no database).</summary>
public class ForumLandingV2FrozenListTests
{
    [Fact] // every new key is registered, fits its limit in both languages, and a Cairo date-time value parses
    public void New_keys_are_registered_and_valid()
    {
        Assert.Equal(AddForumLandingV2.NewKeys.Length, AddForumLandingV2.NewKeys.Select(k => k[0]).Distinct().Count());
        // F20: the footer quick-link keys were retired by AlignForumFooterLinksAndPackagesEn (now a list; rows kept, unread).
        foreach (var row in AddForumLandingV2.NewKeys.Where(r => !AlignForumFooterLinksAndPackagesEn.RetiredKeys.Contains(r[0])))
        {
            var key = ContentKeys.Find(row[0]);
            Assert.True(key is not null, $"{row[0]} is not in ContentKeys");
            Assert.True(row[1].Length <= key!.MaxLength, $"{row[0]} (ar) is longer than {key.MaxLength}");
            Assert.True((row[2]?.Length ?? 0) <= key.MaxLength, $"{row[0]} (en) is longer than {key.MaxLength}");
            if (key.Rule == ContentRule.CairoDateTime && row[1].Length > 0)
                Assert.True(CairoTime.ParseStored(row[1]) is not null, $"{row[0]} = {row[1]} does not parse");
        }
        // Every tab has its closing-time and closed-sentence keys.
        foreach (var tab in ForumRegisterTabs.All)
        {
            Assert.Contains(AddForumLandingV2.NewKeys, k => k[0] == ContentKeys.Register.Until(tab.Key));
            Assert.Contains(AddForumLandingV2.NewKeys, k => k[0] == ContentKeys.Register.Closed(tab.Key));
        }
    }

    [Fact] // the five lists: known groups, the expected sizes, bundled images, known variants, external https links, admin limits
    public void Lists_fit_their_groups()
    {
        Assert.Equal(
            [$"{ContentItemGroups.ForumLogos}=70", $"{ContentItemGroups.ForumGallery}=8", $"{ContentItemGroups.ForumVideos}=6",
             $"{ContentItemGroups.ForumTiktok}=1", $"{ContentItemGroups.ForumPackages}=5"],
            AddForumLandingV2.Lists.Select(l => $"{l.Group}={l.Rows.Length}").ToArray());
        foreach (var (group, rows) in AddForumLandingV2.Lists)
        {
            var g = ContentItemGroups.Find(group);
            Assert.True(g is not null, $"{group} is not a ContentItemGroups group");
            foreach (var r in rows)
            {
                var at = $"{group}: {r.TextAr}";
                Assert.False(string.IsNullOrWhiteSpace(r.TextAr), at);
                Assert.True(r.TextAr.Length <= 300 && (r.TextEn?.Length ?? 0) <= 300, at + " text too long for the admin form");
                Assert.True((r.DescriptionAr?.Length ?? 0) <= 2000 && (r.DescriptionEn?.Length ?? 0) <= 2000, at + " description too long");
                Assert.True((r.KickerAr?.Length ?? 0) <= 200 && (r.KickerEn?.Length ?? 0) <= 200, at + " kicker too long");
                Assert.True((r.TagAr?.Length ?? 0) <= 100 && (r.TagEn?.Length ?? 0) <= 100, at + " tag too long");
                if (g!.Has(ItemFields.Image))
                    Assert.True(r.ImagePath is not null && ForumLandingAssets.Files.ContainsKey(r.ImagePath), $"{at}: image {r.ImagePath} not bundled");
                else
                    Assert.Null(r.ImagePath);
                if (r.Variant is not null)
                {
                    Assert.True(g.Has(ItemFields.Variant), at + " has a variant its group does not use");
                    Assert.Equal(r.Variant, g.VariantOf(r.Variant));
                }
                if (r.LinkUrl is not null)
                {
                    Assert.True(g.Has(ItemFields.VideoLink), at + " has a link its group does not use");
                    Assert.True(ContentKeys.IsExternalLink(r.LinkUrl), $"{at}: {r.LinkUrl}");
                }
            }
        }
    }

    [Fact] // the five sections are registered for the forum page, and every edit names a known table
    public void Sections_and_edits_are_known()
    {
        foreach (var (key, _) in AddForumLandingV2.Sections)
            Assert.True(PageSectionRegistry.Find(PageKeys.Forum, key) is not null, $"section {key} is not registered for the forum page");
        string[] tables = ["SiteContents", "ContentItems", "Faqs", "Pages", "SponsorshipPackages"];
        foreach (var e in AddForumLandingV2.Edits)
        {
            Assert.Contains(e.Table, tables);
            Assert.NotEqual(e.Old, e.New);
        }
    }
}
