using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Migrations;
using InnovestHolding.ViewModels.Public;
using Microsoft.EntityFrameworkCore;
using static InnovestHolding.Tests.TestHelpers;
using FF = InnovestHolding.Infrastructure.Localization.MessageKeys.ForumForms;

namespace InnovestHolding.Tests;

/// <summary>
/// F19 (Anas): the field labels of every forum register tab are admin-editable in Arabic and English
/// (forum_reg_{tab}_label_{field}). Empty = the resx label of the page language (each language on its own), so the page is
/// unchanged until the admin edits one; a set label shows above the field, in the client messages and in the server's
/// validation messages. Every test that changes shared content restores it in <c>finally</c> (one shared database).
/// </summary>
[Collection("App")]
public class ForumFieldLabelTests(TestAppFactory f)
{
    private static readonly Dictionary<string, (Type Input, string[] Order)> Forms = new()
    {
        [ForumRegisterTabs.Attend] = (typeof(ForumAttendInput), ForumFieldOrder.Attend),
        [ForumRegisterTabs.Package] = (typeof(ForumPackageInput), ForumFieldOrder.Package),
        [ForumRegisterTabs.Exhibit] = (typeof(ForumExhibitInput), ForumFieldOrder.Exhibit),
        [ForumRegisterTabs.Partner] = (typeof(ForumPartnerInput), ForumFieldOrder.Partner),
        [ForumRegisterTabs.Startup] = (typeof(ForumStartupInput), ForumFieldOrder.Startup),
    };

    public static TheoryData<string> Tabs()
    {
        var data = new TheoryData<string>();
        foreach (var tab in ForumRegisterTabs.All) data.Add(tab.Key);
        return data;
    }

    // ── The registry: every visible field of every tab has a key, registered, inserted empty by the migration ──

    [Theory]
    [MemberData(nameof(Tabs))]
    public void Every_visible_field_of_the_tab_has_a_label_key(string tab)
    {
        var (input, order) = Forms[tab];
        var fields = ForumFieldLabels.Of(tab);
        // Every field the form posts and shows (Consent's text is its own key: forum_reg_{tab}_consent).
        Assert.Equal(order.Where(n => n != "Consent"), fields.Select(x => x.Name));

        var inserted = AddForumLandingV2.NewKeys.ToDictionary(r => r[0], r => (Ar: r[1], En: r[2]));
        foreach (var field in fields)
        {
            // The default label is the input's own [Display] name (the server's messages use it) and the admin's
            // description quotes its Arabic text.
            var display = input.GetProperty(field.Name)!.GetCustomAttribute<DisplayAttribute>()!.Name;
            Assert.Equal(display, field.LabelKey);
            Assert.Equal(Msg.Ar(field.LabelKey), field.AdminName);

            var key = ContentKeys.Register.Label(tab, field.Name);
            Assert.Equal($"forum_reg_{tab}_label_{field.Name.ToLowerInvariant()}", key);
            Assert.True(key.Length <= 50, key);                                    // SiteContents.SectionKey is nvarchar(50)
            var registered = ContentKeys.Find(key);
            Assert.NotNull(registered);
            Assert.Equal(ContentKeys.Register.Group, registered.Group);
            Assert.True(registered.AllowEmpty && registered.Optional && !registered.Neutral, key);
            Assert.Contains(field.AdminName, registered.Label);

            // Standing Check #2: shipped by the migration, empty in both languages (the page stays as it was).
            Assert.True(inserted.TryGetValue(key, out var value), key);
            Assert.Equal("", value.Ar);
            Assert.Null(value.En);
        }
    }

    [Fact]
    public void No_label_key_is_registered_for_a_field_that_does_not_exist()
    {
        var expected = ForumRegisterTabs.All.SelectMany(t => ForumFieldLabels.Of(t.Key).Select(x => ContentKeys.Register.Label(t.Key, x.Name)))
            .Order().ToList();
        var registered = ContentKeys.All.Where(k => Regex.IsMatch(k.Key, "^forum_reg_[a-z]+_label_")).Select(k => k.Key).Order().ToList();
        Assert.Equal(expected, registered);
        Assert.Equal(38, registered.Count);
    }

    // ── The page ──

    private static string? LabelText(string html, string id)
    {
        var m = Regex.Match(html, $"<label for=\"{Regex.Escape(id)}\">([^<]*)<");
        return m.Success ? m.Groups[1].Value : null;
    }

    private Task SetAsync(string key, string ar, string? en) => f.DbAsync(async db =>
    {
        var row = await db.SiteContents.SingleAsync(s => s.SectionKey == key);
        row.ContentAr = ar;
        row.ContentEn = en;
        return await db.SaveChangesAsync();
    });

    [Theory]
    [InlineData("/forum", false)]
    [InlineData("/en/forum", true)]
    public async Task Empty_keys_show_the_resx_label_of_the_page_language(string path, bool english)
    {
        var html = await f.NewClient().GetStringAsync(path);
        var shown = 0;
        foreach (var tab in ForumRegisterTabs.All)
        {
            if (!html.Contains($"id=\"{tab.IdPrefix}-form\"")) continue;           // a switched-off or closed tab has no form
            foreach (var field in ForumFieldLabels.Of(tab.Key))
            {
                var text = LabelText(html, $"{tab.IdPrefix}-{field.Name.ToLowerInvariant()}");
                if (text is null) continue;                                       // a select with an empty list is not offered
                Assert.Equal(english ? Msg.En(field.LabelKey) : Msg.Ar(field.LabelKey), System.Net.WebUtility.HtmlDecode(text));   // "Founder&#x27;s name"
                shown++;
            }
        }
        // The attend form is open in the test database: at least its six text fields were checked.
        Assert.True(shown >= 6, $"only {shown} labels found");
        Assert.Equal(english ? Msg.En(FF.AttendName) : Msg.Ar(FF.AttendName), LabelText(html, "fa-fullname"));
    }

    [Fact]
    public async Task An_admin_label_shows_on_the_page_and_in_the_client_messages_in_each_language()
    {
        var key = ContentKeys.Register.Label(ForumRegisterTabs.Attend, "FullName");
        const string ar = "اسمك كما في الهوية", en = "Your name as on your ID";
        try
        {
            await SetAsync(key, ar, en);
            var arHtml = await f.NewClient().GetStringAsync("/forum");
            var enHtml = await f.NewClient().GetStringAsync("/en/forum");
            Assert.Equal(ar, LabelText(arHtml, "fa-fullname"));
            Assert.Equal(en, LabelText(enHtml, "fa-fullname"));
            Assert.Contains($"data-msg-required=\"{Msg.Ar(MessageKeys.Required, ar)}\"", arHtml);
            Assert.Contains($"data-msg-required=\"{Msg.En(MessageKeys.Required, en)}\"", enHtml);
            // Only that tab's field: the package form's name field keeps its default.
            Assert.Equal(Msg.Ar(FF.AttendName), LabelText(arHtml, "fk-fullname"));

            // English empty → the English resx label (never the Arabic admin text).
            await SetAsync(key, ar, null);
            var enDefault = await f.NewClient().GetStringAsync("/en/forum");
            Assert.Equal(Msg.En(FF.AttendName), LabelText(enDefault, "fa-fullname"));
            Assert.DoesNotContain(ar, enDefault);
            Assert.Equal(ar, LabelText(await f.NewClient().GetStringAsync("/forum"), "fa-fullname"));
        }
        finally
        {
            await SetAsync(key, "", null);
        }
        Assert.Equal(Msg.Ar(FF.AttendName), LabelText(await f.NewClient().GetStringAsync("/forum"), "fa-fullname"));   // restored
    }

    // ── The server's messages ──

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_server_names_the_field_with_the_admin_label(bool english)
    {
        var nameKey = ContentKeys.Register.Label(ForumRegisterTabs.Attend, "FullName");
        var countryKey = ContentKeys.Register.Label(ForumRegisterTabs.Attend, "Country");
        const string nameAr = "اسمك كما في الهوية", nameEn = "Your name as on your ID";
        const string countryAr = "بلد الإقامة", countryEn = "Country of residence";
        var endpoint = (english ? "/en" : "") + "/forms/forum-attend";
        string Expect(string key, params object[] args) => english ? Msg.En(key, args) : Msg.Ar(key, args);

        async Task<System.Text.Json.JsonElement> PostAsync(params (string, string)[] fields)
        {
            var client = f.NewClient();
            var token = await client.GetTokenAsync(english ? "/en/angel-network/join" : "/angel-network/join");
            var r = await client.PostAsync(endpoint, Form(token, fields));
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            return await r.JsonAsync();
        }

        var email = Unique("labels") + "@example.com";
        (string, string)[] noName = [("Email", email), ("Phone", "+20 100 000"), ("Consent", "true"), ("Country", new string('x', 101))];

        // Negative control: with the keys empty the messages name the resx labels.
        var standard = await PostAsync(noName);
        Assert.Equal(Expect(MessageKeys.Required, english ? Msg.En(FF.AttendName) : Msg.Ar(FF.AttendName)), standard.GetProperty("message").GetString());

        try
        {
            await SetAsync(nameKey, nameAr, nameEn);
            await SetAsync(countryKey, countryAr, countryEn);
            var json = await PostAsync(noName);
            var errors = json.GetProperty("errors").EnumerateArray()
                .ToDictionary(e => e.GetProperty("field").GetString()!, e => e.GetProperty("message").GetString());
            Assert.Equal(Expect(MessageKeys.Required, english ? nameEn : nameAr), errors["FullName"]);
            Assert.Equal(Expect(MessageKeys.MaxLength, english ? countryEn : countryAr, 100), errors["Country"]);
            Assert.Equal(errors["FullName"], json.GetProperty("message").GetString());
            // A message that names no field is unchanged.
            var badPhone = await PostAsync([("FullName", "QA"), ("Email", email), ("Phone", "abc"), ("Consent", "true")]);
            Assert.Contains(badPhone.GetProperty("errors").EnumerateArray(), e =>
                e.GetProperty("field").GetString() == "Phone" && e.GetProperty("message").GetString() == Expect(MessageKeys.Phone));
        }
        finally
        {
            await SetAsync(nameKey, "", null);
            await SetAsync(countryKey, "", null);
        }
    }

    [Theory] // a select's label is not a [Display] name: the server's own select checks (LabelOf) use the admin label too
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_server_names_a_select_with_the_admin_label(bool english)
    {
        var roleKey = ContentKeys.Register.Label(ForumRegisterTabs.Attend, "RoleId");
        const string roleAr = "صفتك في المنتدى", roleEn = "Your role at the forum";
        var endpoint = (english ? "/en" : "") + "/forms/forum-attend";
        string Expect(string key, params object[] args) => english ? Msg.En(key, args) : Msg.Ar(key, args);
        var days = await f.DbAsync(db => db.ContentItems.Where(i => i.Group == ContentItemGroups.ForumAttendDays && i.IsActive)
            .OrderBy(i => i.Id).Select(i => (int?)i.Id).FirstOrDefaultAsync());
        Assert.True(await f.DbAsync(db => db.ContentItems.AnyAsync(i => i.Group == ContentItemGroups.ForumAttendRoles && i.IsActive)),
            "the attend roles list must have an active option (a select is required only then)");

        async Task<System.Text.Json.JsonElement> PostAsync(params (string, string)[] extra)
        {
            var client = f.NewClient();
            var token = await client.GetTokenAsync(english ? "/en/angel-network/join" : "/angel-network/join");
            (string, string)[] fields = [("FullName", "QA"), ("Email", Unique("labels") + "@example.com"), ("Phone", "+20 100 000"),
                ("Consent", "true"), .. days is { } d ? [("DaysId", d.ToString())] : Array.Empty<(string, string)>(), .. extra];
            var r = await client.PostAsync(endpoint, Form(token, fields));
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            return await r.JsonAsync();
        }

        // Negative control: with the key empty the messages name the resx label.
        var standard = await PostAsync();
        Assert.Equal("RoleId", standard.GetProperty("field").GetString());
        Assert.Equal(Expect(MessageKeys.Required, Expect(FF.Role)), standard.GetProperty("message").GetString());

        try
        {
            await SetAsync(roleKey, roleAr, roleEn);
            var label = english ? roleEn : roleAr;
            var missing = await PostAsync();
            Assert.Equal("RoleId", missing.GetProperty("field").GetString());
            Assert.Equal(Expect(MessageKeys.Required, label), missing.GetProperty("message").GetString());

            var foreign = await PostAsync(("RoleId", int.MaxValue.ToString()));
            Assert.Equal("RoleId", foreign.GetProperty("field").GetString());
            Assert.Equal(Expect(MessageKeys.OptionInvalid, label), foreign.GetProperty("message").GetString());
        }
        finally
        {
            await SetAsync(roleKey, "", null);
        }
        Assert.Equal(Expect(MessageKeys.Required, Expect(FF.Role)), (await PostAsync()).GetProperty("message").GetString());   // restored
    }
}
