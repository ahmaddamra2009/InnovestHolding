using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace InnovestHolding.Tests;

/// <summary>
/// F13b (public UI) — the landing's register section: tabs markup (roles, ids, no-JS state), the four forms (contract
/// field names and order, antiforgery, honeypot, UTM inputs, required marks, actions per language), the one-tab / no-tab
/// cases, empty option lists, the English fallback marking, the {privacy} token, and the CSS/JS rules that cannot be
/// exercised without a browser (logical properties, the computed-direction arrow keys). Behaviour in a browser
/// (keyboard, deep links, submit) is Stage 9's.
/// The page tests run against the section as the page model carries it (SiteViews.ForumRegister with the migration's seeds —
/// the assertions are structural, never the seed text).
/// </summary>
[Collection("App")]
public class ForumRegisterUiTests(TestAppFactory f)
{
    private static readonly string[] Keys = ["attend", "package", "exhibit", "partner", "startup"];   // page order (F19: + package)

    /// <summary>The posted names of each form, in the contract §2 order (honeypot, UTM and token excluded).</summary>
    private static readonly Dictionary<string, string[]> Fields = new()
    {
        ["attend"] = ["FullName", "Organization", "JobTitle", "RoleId", "Email", "Phone", "Country", "DaysId", "Consent"],
        ["package"] = ["PackageId", "FullName", "Organization", "Country", "Email", "Phone", "Notes", "Consent"],   // F19
        ["exhibit"] = ["Organization", "SectorId", "FullName", "BoothTypeId", "Email", "Phone", "Notes", "Consent"],
        ["partner"] = ["Organization", "PartnershipTypeId", "FullName", "JobTitle", "Email", "Phone", "Goals", "Consent"],
        ["startup"] = ["StartupName", "FullName", "SectorId", "StageId", "Email", "Phone", "WebsiteUrl", "Country", "Pitch", "Consent"],
    };

    private static readonly Dictionary<string, string[]> Required = new()
    {
        ["attend"] = ["FullName", "RoleId", "Email", "Phone", "DaysId", "Consent"],
        ["package"] = ["PackageId", "FullName", "Email", "Phone", "Consent"],
        ["exhibit"] = ["Organization", "SectorId", "FullName", "BoothTypeId", "Email", "Phone", "Consent"],
        ["partner"] = ["Organization", "PartnershipTypeId", "FullName", "Email", "Phone", "Consent"],
        ["startup"] = ["StartupName", "FullName", "SectorId", "StageId", "Email", "Phone", "Pitch", "Consent"],
    };

    private static string Section(string html)
    {
        var m = Regex.Match(html, "<section id=\"register\"[^>]*>.*?</section>", RegexOptions.Singleline);
        Assert.True(m.Success, "no <section id=\"register\">");
        return m.Value;
    }

    private static string Form(string section, string prefix)
    {
        var m = Regex.Match(section, $"<form\\b[^>]*id=\"{prefix}-form\"[^>]*>.*?</form>", RegexOptions.Singleline);
        Assert.True(m.Success, $"no form {prefix}");
        return m.Value;
    }

    private static string Tag(string html, string pattern)
    {
        var m = Regex.Match(html, pattern, RegexOptions.Singleline);
        Assert.True(m.Success, $"no match for {pattern}");
        return m.Value;
    }

    private static string Prefix(string key) => key switch { "attend" => "fa", "package" => "fk", "exhibit" => "fe", "partner" => "fp", _ => "fs" };

    // ── The page (ar + en) ──

    [Theory]
    [InlineData("/forum", "")]
    [InlineData("/en/forum", "/en")]
    public async Task Register_section_renders_four_tabs_for_the_no_js_state(string path, string lang)
    {
        var html = await f.NewClient().GetStringAsync(path);
        Assert.Single(Regex.Matches(html, "<section id=\"register\""));
        var s = Section(html);

        // Tablist rendered hidden (the script reveals it), labelled; four tabs, the first selected.
        var tablist = Tag(s, "<div class=\"fl-reg-tabs\"[^>]*>");
        Assert.Contains("role=\"tablist\"", tablist);
        Assert.Matches("aria-label=\"[^\"]+\"", tablist);
        Assert.Contains(" hidden", tablist);
        Assert.Equal(5, Regex.Matches(s, "role=\"tab\"").Count);   // + the package tab (F19)
        // No-JS state: the panels are plain regions (the script adds role=tabpanel, aria-labelledby and tabindex with the tablist).
        Assert.DoesNotContain("role=\"tabpanel\"", s);
        for (var i = 0; i < Keys.Length; i++)
        {
            var k = Keys[i];
            var tab = Tag(s, $"<button[^>]*id=\"tab-{k}\"[^>]*>");
            Assert.Contains("type=\"button\"", tab);
            Assert.Contains($"aria-controls=\"panel-{k}\"", tab);
            Assert.Contains(i == 0 ? "aria-selected=\"true\"" : "aria-selected=\"false\"", tab);
            Assert.Contains(i == 0 ? "tabindex=\"0\"" : "tabindex=\"-1\"", tab);
            var panel = Tag(s, $"<div class=\"fl-reg-panel\"[^>]*id=\"panel-{k}\"[^>]*>");
            Assert.DoesNotContain("aria-labelledby", panel);
            Assert.DoesNotContain("tabindex", panel);
            Assert.DoesNotContain("hidden", panel);   // no JS → every panel shows
            Assert.Single(Regex.Matches(s, $"id=\"register-{k}\""));
        }
        Assert.Equal(5, Regex.Matches(s, "<h3[ >]").Count);   // + the package form (F19)

        // Four forms on our script (NOT main.js's js-ajax-form), each posting to its own endpoint in the page language.
        foreach (var k in Keys)
        {
            var form = Form(s, Prefix(k));
            var open = Tag(form, "<form\\b[^>]*>");
            Assert.Contains("class=\"fl-reg-form\"", open);
            Assert.DoesNotContain("js-ajax-form", open);
            Assert.Contains($"action=\"{lang}/forms/forum-{k}\"", open);
            Assert.Contains("method=\"post\"", open);
            Assert.Matches("data-msg-error=\"[^\"]+\"", open);
            Assert.Matches("data-msg-summary=\"[^\"]+\"", open);
            Assert.Single(Regex.Matches(form, "name=\"__RequestVerificationToken\""));
            Assert.Matches("<input type=\"text\" name=\"Website\"[^>]*class=\"hp-field\"[^>]*tabindex=\"-1\"[^>]*aria-hidden=\"true\"", form);
            foreach (var u in new[] { "UtmSource", "UtmMedium", "UtmCampaign", "UtmTerm", "UtmContent" })
                Assert.Single(Regex.Matches(form, $"<input type=\"hidden\" name=\"{u}\" value=\"\">"));
            Assert.Matches("class=\"fl-reg-alert\" role=\"alert\" tabindex=\"-1\"", form);
            Assert.Matches("class=\"fl-reg-success\" role=\"status\" tabindex=\"-1\"", form);
        }
        Assert.DoesNotContain("ForumForm_", s);   // every resx key resolved
        Assert.DoesNotContain("ForumUi_", s);
    }

    [Theory]
    [InlineData("/forum")]
    [InlineData("/en/forum")]
    public async Task Each_form_posts_the_contract_fields_in_order_with_required_marks(string path)
    {
        var s = Section(await f.NewClient().GetStringAsync(path));
        foreach (var k in Keys)
        {
            var form = Form(s, Prefix(k));
            var names = Regex.Matches(form, "<(?:input|select|textarea)\\b[^>]*\\bname=\"([^\"]+)\"[^>]*>")
                .Select(m => (Tag: m.Value, Name: m.Groups[1].Value))
                .Where(x => x.Name != "Website" && x.Name != "__RequestVerificationToken" && !x.Name.StartsWith("Utm", StringComparison.Ordinal))
                .ToList();
            Assert.Equal(Fields[k], names.Select(x => x.Name).ToArray());
            foreach (var (tag, name) in names)
            {
                var req = Required[k].Contains(name);
                Assert.True(req == Regex.IsMatch(tag, "\\srequired(=\"required\")?(?=[\\s>])"), $"{k}.{name}: required={req} — {tag}");
                // Every control has a label and its own message slot (id-err), ids prefixed per form.
                var id = Regex.Match(tag, "\\bid=\"([^\"]+)\"").Groups[1].Value;
                Assert.StartsWith(Prefix(k) + "-", id);
                Assert.Contains($"<label for=\"{id}\">", form);
                Assert.Contains($"id=\"{id}-err\"", form);
                if (req) Assert.Matches("data-msg-required=\"[^\"]+\"", tag);
            }
            // Required marks: a visible * hidden from screen readers + a visually hidden «(required)».
            Assert.Equal(Required[k].Length, Regex.Matches(form, "<span class=\"fl-req\" aria-hidden=\"true\">\\*</span><span class=\"visually-hidden\">").Count);
            // Email / phone / URL: left-to-right, the right type and autocomplete.
            Assert.Matches("<input type=\"email\"[^>]*name=\"Email\"[^>]*autocomplete=\"email\"[^>]*dir=\"ltr\"", form);
            Assert.Matches("<input type=\"tel\"[^>]*name=\"Phone\"[^>]*autocomplete=\"tel\"[^>]*dir=\"ltr\"[^>]*placeholder=\"(\\+|&#x2B;)20\"[^>]*pattern=", form);
            // Selects start with the empty «choose» option.
            foreach (Match sel in Regex.Matches(form, "<select\\b[^>]*>\\s*<option value=\"\">([^<]+)</option>"))
                Assert.False(string.IsNullOrWhiteSpace(sel.Groups[1].Value));
            Assert.Equal(Regex.Matches(form, "<select\\b").Count, Regex.Matches(form, "<select\\b[^>]*>\\s*<option value=\"\">").Count);
        }
        Assert.Matches("<input type=\"url\"[^>]*name=\"WebsiteUrl\"[^>]*dir=\"ltr\"", Form(s, "fs"));
    }

    [Theory]
    [InlineData("/forum", false)]
    [InlineData("/en/forum", true)]
    public async Task Labels_and_messages_come_from_the_page_language(string path, bool english)
    {
        var s = Section(await f.NewClient().GetStringAsync(path));
        var culture = english ? Cultures.English : Cultures.Arabic;
        string R(string key) => WebUtility.HtmlEncode(Msg.Resources.GetString(key, culture)!);
        Assert.Contains(R(MessageKeys.ForumForms.PhoneWhatsapp), s);
        Assert.Contains(R(MessageKeys.ForumForms.BoothType), s);
        Assert.Contains(R(MessageKeys.ForumForms.ErrorSummary), s);
        Assert.Contains(R(MessageKeys.ForumUi.TooLarge), s);
        Assert.Contains(R(MessageKeys.ForumUi.Expired), s);
        Assert.Contains(R(MessageKeys.Ui.FormRequiredNote), s);
        // Review L3: the client's per-field messages are the server's own (phone: Msg_Phone; required: Msg_Required).
        var phone = Tag(Form(s, "fa"), "<input type=\"tel\"[^>]*>");
        Assert.Contains($"data-msg-invalid=\"{R(MessageKeys.Phone)}\"", phone);
        var label = Msg.Resources.GetString(MessageKeys.ForumForms.PhoneWhatsapp, culture)!;
        Assert.Contains($"data-msg-required=\"{WebUtility.HtmlEncode(string.Format(culture, Msg.Resources.GetString(MessageKeys.Required, culture)!, label))}\"", phone);
        var other = english ? Cultures.Arabic : Cultures.English;
        Assert.DoesNotContain(WebUtility.HtmlEncode(Msg.Resources.GetString(MessageKeys.ForumForms.BoothType, other)!), s);
    }

    [Fact]
    public async Task Element_ids_are_unique_on_the_page()
    {
        foreach (var path in new[] { "/forum", "/en/forum" })
        {
            var html = await f.NewClient().GetStringAsync(path);
            var ids = Regex.Matches(html, "\\sid=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
            var dupes = ids.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.Empty(dupes);
        }
    }

    // ── The partial with crafted view models (cases the seeded page does not show) ──

    private static ForumAttendFormVm Attend(IReadOnlyList<ChoiceVm>? roles = null, LText? consent = null) =>
        new("/forms/forum-attend", "fa", consent ?? new LText("I agree.", false), new LText("Send", false),
            roles ?? [new ChoiceVm(7, new LText("Investor", false))], [new ChoiceVm(9, new LText("Day one", false))]);

    private static ForumTabVm Tab(string key, ForumFormVm form, LText? title = null, LText? foot = null) =>
        new(key, new LText("Tab " + key, false), title ?? new LText("Title " + key, false), new LText("Intro " + key, false),
            foot ?? LText.Empty, form);

    private static ForumRegisterBlock Block(params ForumTabVm[] tabs) =>
        new(new LandingHeadVm(new LText("K", false), new LText("Choose {how}", false), LText.Empty), new LText("Type", false), tabs, "info@example.com");

    private async Task<string> RenderAsync(object model, bool english = true, string view = "~/Views/Shared/Blocks/_LandingRegister.cshtml")
    {
        using var scope = f.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var (ui, cur) = (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = english ? Cultures.English : Cultures.Arabic;
        try
        {
            var http = new DefaultHttpContext { RequestServices = sp };
            http.Request.Scheme = "https";   // the antiforgery cookie is Secure-only
            var action = new ActionContext(http, new RouteData(), new ActionDescriptor());
            var found = sp.GetRequiredService<IRazorViewEngine>().GetView(null, view, isMainPage: false);
            Assert.True(found.Success, view);
            var data = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) { Model = model };
            var temp = new TempDataDictionary(http, sp.GetRequiredService<ITempDataProvider>());
            await using var w = new StringWriter();
            await found.View.RenderAsync(new ViewContext(action, found.View, data, temp, w, new HtmlHelperOptions()));
            return w.ToString();
        }
        finally
        {
            CultureInfo.CurrentUICulture = ui;
            CultureInfo.CurrentCulture = cur;
        }
    }

    [Fact]
    public async Task One_tab_renders_its_form_without_a_tablist()
    {
        var html = await RenderAsync(Block(Tab("exhibit", new ForumExhibitFormVm("/forms/forum-exhibit", "fe", new LText("ok", false), new LText("Go", false),
            [new ChoiceVm(1, new LText("Health", false))], [new ChoiceVm(2, new LText("Booth", false))]))));
        Assert.Contains("<section id=\"register\"", html);
        Assert.DoesNotContain("role=\"tablist\"", html);
        Assert.DoesNotContain("role=\"tab\"", html);
        Assert.DoesNotContain("role=\"tabpanel\"", html);
        Assert.Contains("id=\"register-exhibit\"", html);
        Assert.Contains("id=\"fe-form\"", html);

        // Negative control: two tabs DO render the tablist.
        var two = await RenderAsync(Block(Tab("attend", Attend()), Tab("partner", new ForumPartnerFormVm("/forms/forum-partner", "fp",
            new LText("ok", false), new LText("Go", false), []))));
        Assert.Contains("role=\"tablist\"", two);
        Assert.Equal(2, Regex.Matches(two, "role=\"tab\"").Count);
    }

    [Fact]
    public async Task No_tab_renders_nothing()
    {
        var html = await RenderAsync(Block());
        Assert.DoesNotContain("<section", html);
        Assert.True(string.IsNullOrWhiteSpace(html));
    }

    [Fact]
    public async Task An_empty_option_list_is_not_offered()
    {
        var html = await RenderAsync(Block(Tab("attend", Attend(roles: [])), Tab("startup", new ForumStartupFormVm("/forms/forum-startup", "fs",
            new LText("ok", false), new LText("Go", false), [], [new ChoiceVm(3, new LText("Idea", false))]))));
        Assert.DoesNotContain("name=\"RoleId\"", html);
        Assert.Contains("name=\"DaysId\"", html);
        Assert.DoesNotContain("name=\"SectorId\"", html);
        Assert.Contains("name=\"StageId\"", html);
        // The option's value is its id; the text its page-language text.
        Assert.Contains("<option value=\"3\">Idea</option>", html);
    }

    [Fact]
    public async Task An_arabic_fallback_is_marked_on_the_english_page()
    {
        var ar = new LText("سجّل حضورك", true);
        var html = await RenderAsync(Block(Tab("attend", Attend(roles: [new ChoiceVm(1, new LText("مستثمر", true))]), title: ar,
            foot: new LText("ملاحظة", true))));
        Assert.Contains("<h3 lang=\"ar\" dir=\"rtl\">", html);
        Assert.Contains("<option value=\"1\" lang=\"ar\" dir=\"rtl\">", html);
        Assert.Contains("<small lang=\"ar\" dir=\"rtl\">", html);
        // Negative control: a text in the page language carries no lang/dir.
        Assert.Contains("<h3>Title attend</h3>", await RenderAsync(Block(Tab("attend", Attend()))));
    }

    [Fact] // SEO Low: the h3s never stand without the section h2; a tab never renders an empty button or no heading
    public async Task Empty_section_title_and_empty_tab_names_fall_back_to_the_resx()
    {
        var tab = Tab("partner", new ForumPartnerFormVm("/forms/forum-partner", "fp", new LText("ok", false), new LText("Go", false), []))
            with { Label = LText.Empty, Title = LText.Empty };
        var block = Block(Tab("attend", Attend()), tab) with
        {
            Head = new LandingHeadVm(new LText("K", false), LText.Empty, LText.Empty),
        };
        foreach (var english in new[] { true, false })
        {
            var culture = english ? Cultures.English : Cultures.Arabic;
            string R(string key) => WebUtility.HtmlEncode(Msg.Resources.GetString(key, culture)!);
            var html = await RenderAsync(block, english);
            Assert.Contains("aria-labelledby=\"fl-h-register\"", html);
            Assert.Contains($"<h2 class=\"fl-h2\" id=\"fl-h-register\">{R(MessageKeys.ForumUi.RegisterTitle)}</h2>", html);
            Assert.Matches($"<button[^>]*id=\"tab-partner\"[^>]*>{Regex.Escape(R(MessageKeys.ForumUi.TabPartner))}</button>", html);
            Assert.Contains($"<h3>{R(MessageKeys.ForumUi.TabPartner)}</h3>", html);
            Assert.Equal(2, Regex.Matches(html, "<h3[ >]").Count);
        }

        // Negative control: the admin's texts win over the resx.
        var own = await RenderAsync(Block(Tab("attend", Attend()), Tab("partner", tab.Form)));
        Assert.Contains("<h2 class=\"fl-h2\" id=\"fl-h-register\">", own);
        Assert.Contains("Choose <", own);
        Assert.DoesNotContain(WebUtility.HtmlEncode(Msg.Resources.GetString(MessageKeys.ForumUi.RegisterTitle, Cultures.English)!), own);
        Assert.Matches("<button[^>]*id=\"tab-partner\"[^>]*>Tab partner</button>", own);
        Assert.Contains("<h3>Title partner</h3>", own);

        // A tab with a label but no title: the label is its heading too.
        var labelOnly = await RenderAsync(Block(Tab("attend", Attend()), tab with { Label = new LText("Partners", false) }));
        Assert.Contains("<h3>Partners</h3>", labelOnly);
    }

    [Fact]
    public async Task Consent_privacy_token_becomes_the_link_or_the_title()
    {
        var link = new LinkVm("/en/privacy", new LText("Privacy policy", false));
        var withLink = Attend(consent: new LText("I accept the {privacy}.", false)) with { Privacy = link, PrivacyTitle = new LText("Privacy policy", false) };
        var html = await RenderAsync(Block(Tab("attend", withLink)));
        Assert.Matches("I accept the <a href=\"/en/privacy\" class=\"consent-privacy\" target=\"_blank\" rel=\"noopener\">Privacy policy<span class=\"visually-hidden\">", html);
        Assert.DoesNotContain("{privacy}", html);

        var noLink = Attend(consent: new LText("I accept the {privacy}.", false)) with { PrivacyTitle = new LText("Privacy policy", false) };
        var plain = await RenderAsync(Block(Tab("attend", noLink)));
        Assert.Contains("I accept the Privacy policy.", plain);
        Assert.DoesNotContain("consent-privacy", plain);
    }

    [Fact]
    public async Task Send_error_names_the_contact_email_or_omits_it()
    {
        var html = await RenderAsync(Block(Tab("attend", Attend())));
        Assert.Contains("info@example.com", Tag(html, "<form\\b[^>]*>"));
        var none = await RenderAsync(Block(Tab("attend", Attend())) with { ContactEmail = null });
        var error = WebUtility.HtmlDecode(Regex.Match(none, "data-msg-error=\"([^\"]*)\"").Groups[1].Value);
        Assert.Equal(Msg.En(MessageKeys.ForumForms.SendErrorNoEmail), error);
    }

    // ── CSS / JS rules (no browser here: Stage 9 exercises the behaviour) ──

    private static string Asset(params string[] parts) => File.ReadAllText(Path.Combine([ForumIdentityUnitTests.ProjectDir(), "wwwroot", .. parts]));

    [Fact]
    public void Register_css_uses_logical_properties_only()
    {
        var css = Asset("css", "forum-landing.css");
        var start = css.IndexOf("/* ---- Register (F13b)", StringComparison.Ordinal);
        Assert.True(start > 0);
        var block = css[start..css.IndexOf("/* ---- Final band", start, StringComparison.Ordinal)];
        Assert.DoesNotMatch("(margin|padding|border)-(left|right)|text-align:\\s*(left|right)|(^|[;{\\s])(left|right)\\s*:|float:", block);
        // No-JS: nothing in the register CSS hides a panel; the [hidden] rule of the landing wins over component display.
        Assert.Contains(".forum-landing [hidden] { display: none !important; }", css);
        Assert.Contains("@media (max-width: 640px)", css);
        Assert.Matches("\\.fl-reg-row \\{ grid-template-columns: 1fr; \\}", css);
    }

    [Fact]
    public void Register_script_follows_the_ux_rules()
    {
        var js = Asset("js", "forum-landing.js");
        Assert.Contains("getComputedStyle(tablist).direction", js);
        Assert.Contains("'Home'", js);
        Assert.Contains("'End'", js);
        Assert.Contains("'hashchange'", js);
        Assert.Contains("history.replaceState", js);
        Assert.Contains("sessionStorage", js);
        foreach (var u in new[] { "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content" }) Assert.Contains($"'{u}'", js);
        Assert.Contains("form.fl-reg-form", js);
        Assert.Contains("aria-invalid", js);
        Assert.Contains("res.status === 413", js);
        // Review L2: once the server said the row is saved, the send-error message can no longer appear.
        var success = Regex.Match(js, "if \\(data && data\\.success\\) \\{(.*?)\\n          \\}", RegexOptions.Singleline);
        Assert.True(success.Success, "success branch not found");
        Assert.Matches("^\\s*saved = true;\\s*\\n\\s*//[^\\n]*\\n\\s*try \\{", success.Groups[1].Value);
        Assert.Matches("\\.catch\\(function \\(\\) \\{\\s*busy\\(false\\);\\s*if \\(saved\\) return;\\s*showAlert\\(d\\.msgError\\)", js);
        // The panels get their tab roles only when the tablist is revealed.
        Assert.Contains("panel.setAttribute('role', 'tabpanel')", js);
        Assert.Contains("panel.setAttribute('aria-labelledby', t.id)", js);
        Assert.DoesNotContain("innerHTML", js);   // server and admin text only through textContent
        // main.js must not bind the register forms (they are not js-ajax-form).
        Assert.Contains("form.js-ajax-form", Asset("js", "main.js"));
    }

    [Fact] // F13b-QA B1: an in-page link to #register-{t} opens its tab even though main.js smooth-scrolls every "#" link
    public void Register_tab_links_are_claimed_before_main_js_smooth_scroll()
    {
        var js = Asset("js", "forum-landing.js");
        // One document listener in the CAPTURE phase (runs before any listener on the link, whatever the script order) that
        // selects the tab, scrolls the box, sets the hash and calls preventDefault().
        var claim = Regex.Match(js, "document\\.addEventListener\\('click', function \\(e\\) \\{(.*?)\\n    \\}, true\\);", RegexOptions.Singleline);
        Assert.True(claim.Success, "capture-phase click listener not found");
        var body = claim.Groups[1].Value;
        Assert.Contains("closest('a[href^=\"#register-\"]')", body);
        Assert.Contains("openHash(hash, true)", body);
        Assert.Contains("e.preventDefault()", body);
        Assert.Contains("history.replaceState(history.state, '', hash)", body);
        Assert.Matches("var openHash = function \\(hash, smooth\\) \\{[^}]*selectTab\\(tabFor\\(", js);
        Assert.Contains("box.scrollIntoView({ block: 'start'", js);
        // main.js's smooth scroll leaves a click a page script has already handled.
        var main = Asset("js", "main.js");
        var anchor = main.IndexOf("anchor.addEventListener('click', function(e) {", StringComparison.Ordinal);
        Assert.True(anchor > 0);
        var firstStatement = Regex.Match(main[anchor..], "\\{\\s*(?://[^\\n]*\\s*)*([^\\n]*)").Groups[1].Value;
        Assert.Equal("if (e.defaultPrevented) return;", firstStatement.Trim());
    }
}
