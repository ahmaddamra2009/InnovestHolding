using InnovestHolding.Infrastructure.Localization;

namespace InnovestHolding.Infrastructure.Content;

/// <summary>How a key's text is turned into markup on the public page.</summary>
public enum ContentFormat
{
    /// <summary>Plain text, HTML-encoded.</summary>
    Plain,
    /// <summary>One optional highlighted part between { and } → wrapped in the gold underline span.</summary>
    Highlight,
    /// <summary>Line breaks in the value become &lt;br&gt; (each line encoded).</summary>
    Lines,
    /// <summary>"{year}" is replaced by the current UTC year.</summary>
    Year,
}

/// <summary>Extra validation an admin value must pass.</summary>
public enum ContentRule
{
    None,
    /// <summary>Absolute https:// URL, or empty.</summary>
    HttpsUrl,
    /// <summary>The site base URL: https://host[:port] only (Infrastructure/Seo/SiteUrl).</summary>
    BaseUrl,
    /// <summary>A site-relative path starting with "/" (not "//"), or empty.</summary>
    SitePath,
    /// <summary>A whole number from 1 to <see cref="ContentKeys.MaxCount"/> (ASCII digits).</summary>
    Count,
    /// <summary>A key of the route table (Infrastructure/Site/SiteRoutes), e.g. network.join.</summary>
    PageKey,
    /// <summary>An international phone number as digits only (8–15), e.g. 201141410808 — used in https://wa.me/….</summary>
    Digits,
    /// <summary>A UTC offset written ±hh:mm (−14:00 … +14:00), e.g. +02:00.</summary>
    UtcOffset,
    /// <summary>
    /// Where a button goes (C5): a key of the route table (rendered as that page's URL in the page language), or an
    /// absolute https:// URL that also passes SafeHref (rendered with rel="noopener noreferrer"; needs a label).
    /// </summary>
    Link,
    /// <summary>A key of the icon whitelist (Infrastructure/Content/Icons) — never markup.</summary>
    IconKey,
    /// <summary>Comma-separated route-table keys, 1–<see cref="ContentKeys.MaxPageList"/>, no duplicates.</summary>
    PageKeyList,
    /// <summary>A phone as typed: optional leading «+», digits, spaces and dashes, 7–15 digits (<see cref="ContactFormats.IsPhone"/>).</summary>
    Phone,
    /// <summary>An ISO 3166-1 alpha-2 country code, stored upper-case (<see cref="ContactFormats.CountryCode"/>).</summary>
    CountryCode,
    /// <summary>
    /// F13a: a moment typed in Cairo time (&lt;input type="datetime-local"&gt;), stored as UTC
    /// (<see cref="CairoTime.StoredFormat"/>), neutral. A time that does not exist in Cairo (the summer-time gap) is refused.
    /// </summary>
    CairoDateTime,
    /// <summary>
    /// F13a: a <see cref="Link"/> value, or an in-page anchor of the forum landing (<see cref="Site.ForumLanding.Anchors"/>).
    /// </summary>
    LandingLink,
    /// <summary>F13a: an email address, or empty (<see cref="ContactFormats.IsEmail"/>; the same check the page uses).</summary>
    Email,
    /// <summary>F13b: an on/off switch, stored neutral as <c>1</c> or <c>0</c> (the editor shows a نعم/لا select).</summary>
    Switch,
}

/// <param name="Key">SiteContents.SectionKey.</param>
/// <param name="Group">Admin card (one of <see cref="ContentKeys.Groups"/>).</param>
/// <param name="Label">Arabic admin label.</param>
/// <param name="Neutral">One value for both languages (stored in ContentAr, ContentEn stays NULL).</param>
/// <param name="Optional">No fallback: the English page shows nothing when English is empty.</param>
/// <param name="AllowEmpty">The Arabic value may be empty (otherwise it is required).</param>
/// <param name="CountMax">Upper bound of a <see cref="ContentRule.Count"/> value.</param>
/// <param name="Default">The value used when the stored one is missing or invalid (a page key, a count, an icon key).</param>
/// <param name="LabelKey">A <see cref="ContentRule.Link"/> key's text key (an external link needs its Arabic text).</param>
public sealed record ContentKey(
    string Key, string Group, string Label, int MaxLength = ContentKeys.DefaultMax,
    ContentFormat Format = ContentFormat.Plain, ContentRule Rule = ContentRule.None,
    bool Neutral = false, bool Optional = false, bool AllowEmpty = false, bool Multiline = false, string? HintKey = null,
    int CountMax = ContentKeys.MaxCount, string? Default = null, string? LabelKey = null);

/// <summary>
/// Registry of every SiteContents key the site reads. The admin editor is generated from it (only these keys can be
/// saved — no over-posting); the migrations AddBilingualContent and ApplyCompanyProfile insert every one of them.
/// Rows that are no longer read (seo_title, seo_description — the home page's SEO is in Pages since the multi-page
/// site; footer_platforms_title; about_years and about_years_label — the old "years of experience" badge, which no page
/// shows since the company-profile redesign) stay in the database untouched but are not listed here.
/// </summary>
public static class ContentKeys
{
    public const int DefaultMax = 4000;

    // Declared before All (static fields initialise in text order; All reads this).
    /// <summary>The register tabs in page order with their admin names (F19: the package price request is the second).</summary>
    private static readonly (string Tab, string Name)[] RegisterTabNames =
        [("attend", "الحضور"), ("package", "طلب سعر باقة"), ("exhibit", "المعرض"), ("partner", "الشراكات"), ("startup", "مسابقة INNOVEST")];

    /// <summary>Upper bound of a <see cref="ContentRule.Count"/> value (keeps the home page bounded).</summary>
    public const int MaxCount = 50;

    /// <summary>How many news cards the home page shows, newest first (admin-editable; the migration writes 6).</summary>
    public const string HomeNewsLimit = "home_news_limit";

    /// <summary>Used only when the stored limit is missing or not a valid count.</summary>
    public const int HomeNewsLimitFallback = 6;

    /// <summary>The stored value when it is a valid count (1…<paramref name="max"/>), else <paramref name="fallback"/>.</summary>
    public static int ParseCount(string? value, int fallback, int max = MaxCount) =>
        int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
        && n >= 1 && n <= max ? n : fallback;

    // ── C5: counts, links and icons of the sections (AddAdminControl inserts every key with today's value) ──

    /// <summary>How many figures the home hero shows (default 4), events on the home page and on the Forum page (3).</summary>
    public const string HeroStatsLimit = "hero_stats_limit";
    public const string HomeEventsLimit = "home_events_limit";
    public const string ForumEventsLimit = "forum_events_limit";

    /// <summary>F10: how many past editions the Forum page's teaser shows (default 3, max 12).</summary>
    public const string ForumEditionsLimit = "forum_editions_limit";

    /// <summary>F10: the admin card «صفحات المنتدى» (the forum's texts and its lists' headings).</summary>
    public const string ForumGroup = "forum";

    /// <summary>F10 forum texts (AddForumContent inserts every one; values from FORUM-CONTENT.md).</summary>
    public static class Forum
    {
        public const string Tagline = "forum_tagline";
        public const string EditionLabel = "forum_edition_label";
        public const string AboutLead = "forum_about_lead";
        public const string AboutText = "forum_about_text";
        public const string PositioningTitle = "forum_positioning_title";
        public const string PositioningText = "forum_positioning_text";
        public const string StrategicLinkTitle = "forum_strategic_link_title";
        public const string StrategicLinkText = "forum_strategic_link_text";
        public const string EditionsTitle = "forum_editions_title";
        public const string EditionsMoreLabel = "forum_editions_more_label";
        public const string PatronageTitle = "forum_patronage_title";
        public const string ContactTitle = "forum_contact_title";
        public const string ContactPhoneLabel = "forum_contact_phone_label";
        public const string ContactPhone = "forum_contact_phone";
        public const string ContactSocialLabel = "forum_contact_social_label";
        public const string ContactSocial = "forum_contact_social";
        public const string ContactWebsiteLabel = "forum_contact_website_label";
        public const string ContactWebsite = "forum_contact_website";
        public const string ContactAddress = "forum_contact_address";
    }

    /// <summary>F13a — the forum landing's texts (AddForumLanding inserts every one). Admin cards: <see cref="IsLandingGroup"/>.</summary>
    public static class Landing
    {
        public const string HeroGroup = "forum_landing_hero";
        public const string SectionsGroup = "forum_landing_sections";
        public const string ListsGroup = "forum_landing_lists";

        /// <summary>The admin editor's filter value that shows the three cards together.</summary>
        public const string Filter = "forum_landing";

        public const string HeroKicker = "forum_hero_kicker";
        public const string HeroTagline = "forum_hero_tagline";
        public const string CountdownStart = "forum_countdown_start_utc";
        public const string CountdownEnd = "forum_countdown_end_utc";
        public const string CountdownLabel = "forum_countdown_label";
        public const string CountdownNote = "forum_countdown_note";
        public const string CountdownLive = "forum_countdown_live";
        public const string CountdownAfter = "forum_countdown_after";
        public const string NavCtaLabel = "forum_nav_cta_label";
        public const string OverviewText = "forum_overview_text";
        public const string StartupsCta = "forum_startups_cta";
        public const string TiersKicker = "forum_tiers_kicker";
        public const string TiersTitle = "forum_tiers_title";
        public const string TiersText = "forum_tiers_text";
        public const string TiersCta = "forum_tiers_cta";
        public const string TiersNote = "forum_tiers_note";
        public const string VenuesMapLabel = "forum_venues_map_label";
        public const string FaqKicker = "forum_faq_kicker";
        public const string FaqTitle = "forum_faq_title";
        public const string FinalTitle = "forum_final_title";
        public const string FinalText = "forum_final_text";
        public const string ContactEmail = "forum_contact_email";
        public const string ContactPhone2 = "forum_contact_phone_2";
        public const string ContactPhone3 = "forum_contact_phone_3";

        // F19 — the second landing (AddForumLandingV2).
        public const string TiktokCta = "forum_tiktok_cta";
        public const string PackagesCtaLabel = "forum_packages_cta_label";
        public const string StartupsDeadlineLabel = "forum_startups_deadline_label";
        public const string StartupsDeadline = "forum_startups_deadline";
        public const string StartupsClosedLabel = "forum_startups_closed_label";
        public const string VolunteerTitle = "forum_volunteer_title";
        public const string VolunteerText = "forum_volunteer_text";
        public const string VolunteerOn = "forum_volunteer_on";
        public const string VolunteerLink = "forum_volunteer_link";
        public const string VolunteerLabel = "forum_volunteer_label";
        public const string VolunteerClosedLabel = "forum_volunteer_closed_label";
        public const string FooterLinkVolunteer = "forum_footer_link_volunteer";
        public const string FooterLinkVideos = "forum_footer_link_videos";

        // F19: the hero's chips (forum_hero_chip{n}_date/_place), its buttons (forum_hero_cta{n}_label/_link) and the header's
        // links (forum_nav_label_{anchor}) are lists since AddForumLandingV2 (ContentItemGroups.ForumHeroChips, ForumHeroButtons,
        // ForumNavLinks); their old keys stay in the database, unread and not in this registry (AddForumLandingV2.RetiredKeys).

        // F18 — the landing's own footer (AddForumLandingFooter inserts every key).
        public const string FooterGroup = "forum_landing_footer";
        public const string FooterText = "forum_footer_text";
        public const string FooterContactTitle = "forum_footer_contact_title";
        public const string FooterLinksTitle = "forum_footer_links_title";
        public const string FooterCopyright = "forum_footer_copyright";

        /// <summary>The «روابط سريعة» label of a register tab (attend, exhibit, partner, startup); empty = not listed.</summary>
        public static string FooterLink(string tab) => $"forum_footer_link_{tab}";
    }

    /// <summary>
    /// F13b — the landing's register section and its tabs (AddForumRegisterForms inserts the first four tabs' keys;
    /// AddForumLandingV2 the package tab's, the closing keys and the field labels). Admin card «صفحة المنتدى — التسجيل»
    /// (<see cref="Group"/>, one of the landing cards: <see cref="IsLandingGroup"/>).
    /// </summary>
    public static class Register
    {
        public const string Group = "forum_landing_register";

        public const string Kicker = "forum_register_kicker";
        public const string Title = "forum_register_title";
        public const string Text = "forum_register_text";
        public const string TablistLabel = "forum_register_tablist_label";

        /// <summary>F19: the example shown inside every register form's phone field (neutral; empty = <c>+20</c>).</summary>
        public const string PhonePlaceholder = "forum_register_phone_placeholder";

        /// <summary>F19: the example shown inside the website field of the startup form (neutral; empty = <c>https://</c>).</summary>
        public const string UrlPlaceholder = "forum_register_url_placeholder";

        /// <summary>The value of a switched-on <c>forum_reg_{t}_on</c>.</summary>
        public const string On = "1";
        public const string Off = "0";

        /// <summary><c>forum_reg_{tab}_{part}</c>: on, tab, title, intro, submit, consent, foot, success.</summary>
        public static string Key(string tab, string part) => $"forum_reg_{tab}_{part}";

        public static string Switch(string tab) => Key(tab, "on");

        /// <summary>F19: the moment the tab's form closes by itself (Cairo time, stored UTC; empty = never).</summary>
        public static string Until(string tab) => Key(tab, "until");

        /// <summary>F19: the sentence the closed tab shows instead of its form.</summary>
        public static string Closed(string tab) => Key(tab, "closed");

        /// <summary>F19: <c>forum_reg_{tab}_label_{field}</c> (field = the input name in lower case, e.g. fullname, roleid):
        /// the field's label on that tab; empty = the resx label of the page language (Forms.ForumFieldLabels).</summary>
        public static string Label(string tab, string field) => Key(tab, "label_" + field.ToLowerInvariant());
    }

    /// <summary>The three admin cards of the landing (ContentController.Edit?group=forum_landing shows them together).</summary>
    public static bool IsLandingGroup(string? group) => group is not null && group.StartsWith(Landing.Filter + "_", StringComparison.Ordinal);

    /// <summary>A valid <see cref="ContentRule.LandingLink"/> value.</summary>
    public static bool IsLandingLink(string? value) =>
        IsLink(value) || Site.ForumLanding.IsAnchorLink(value?.Trim());

    /// <summary>Upper bound of the section counts above (Dana US-03).</summary>
    public const int SectionCountMax = 12;

    /// <summary>The pages the 404 page suggests (rule <see cref="ContentRule.PageKeyList"/>).</summary>
    public const string NotFoundPages = "notfound_pages";
    public const int MaxPageList = 6;

    /// <summary>The value of the link picker's «رابط خارجي…» option: the URL comes from its own text box.</summary>
    public const string ExternalLinkChoice = "external";

    /// <summary>A registry count (its own default and maximum) from the stored content.</summary>
    public static int Count(IReadOnlyDictionary<string, TextPair> content, string key)
    {
        var k = Find(key) ?? throw new ArgumentException($"Unknown content key {key}.", nameof(key));
        var fallback = int.Parse(k.Default!, System.Globalization.CultureInfo.InvariantCulture);
        return ParseCount(content.GetValueOrDefault(key)?.Ar?.Trim(), fallback, k.CountMax);
    }

    /// <summary>An external button target: an absolute https URL with a host, no whitespace, accepted by SafeHref.</summary>
    public static bool IsExternalLink(string? value) =>
        Seo.SiteUrl.IsHttpsUrl(value) && !value!.Trim().Any(char.IsWhiteSpace) && SafeHrefAttribute.IsSafe(value);

    /// <summary>A valid <see cref="ContentRule.Link"/> value: a route-table key or an external https link.</summary>
    public static bool IsLink(string? value) =>
        !string.IsNullOrWhiteSpace(value) && (Site.SiteRoutes.IsKey(value.Trim()) || IsExternalLink(value));

    /// <summary>The keys of a <see cref="ContentRule.PageKeyList"/> value, in order (whitespace trimmed, empty parts dropped).</summary>
    public static IReadOnlyList<string> PageList(string? value) =>
        (value ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Items per page of the public list pages (news, events…).</summary>
    public const string ListPageSize = "list_page_size";

    public const int ListPageSizeFallback = 12;

    /// <summary>The UTC offset a new event's date form starts with (events keep their own offset).</summary>
    public const string DefaultUtcOffset = "default_utc_offset";

    public const string DefaultUtcOffsetFallback = "+02:00";

    /// <summary>The founder block's photo: the FileKey of an uploaded image, written only by the Content editor's
    /// photo form (not a text field of the registry).</summary>
    public const string FounderPhoto = "founder_photo";

    /// <summary>The consent sentence next to the required checkbox of every lead form.</summary>
    public const string FormsConsent = "forms_consent";

    /// <summary>Internal marker of the one-time timestamp conversion — never shown in the admin.</summary>
    public const string TimestampsUtcMarker = "sys_timestamps_utc";

    /// <summary>Internal: a random id of THIS database (created by the first orphan sweep), written into the uploads
    /// folder's marker so the sweep can tell its own folder from another database's. Never shown in the admin.</summary>
    public const string MediaInstance = "sys_media_instance";

    public static readonly IReadOnlyList<(string Id, string Title)> Groups =
    [
        ("header", "الهيدر والأزرار"),
        ("brand", "الهوية"),
        ("hero", "قسم Hero - الصفحة الرئيسية"),
        ("about", "قسم من نحن"),
        ("links", "الأزرار والروابط"),
        ("sections", "عناوين أقسام الصفحة الرئيسية"),
        ("icons", "الأيقونات"),
        ("pages", "عناوين أقسام الصفحات"),
        (ForumGroup, "صفحات المنتدى"),
        (Landing.HeroGroup, "صفحة المنتدى (الهبوط) — الواجهة والعدّاد"),
        (Landing.SectionsGroup, "صفحة المنتدى (الهبوط) — نصوص الأقسام والقائمة العلوية"),
        (Landing.ListsGroup, "صفحة المنتدى (الهبوط) — عناوين القوائم"),
        (Register.Group, "صفحة المنتدى (الهبوط) — التسجيل (النماذج الخمسة)"),
        (Landing.FooterGroup, "صفحة المنتدى (الهبوط) — الفوتر"),
        ("founder", "كلمة المؤسس (تُخفى ما دام نص الكلمة فارغاً)"),
        ("register", "قسم التسجيل"),
        ("forms", "نماذج الطلبات (الانضمام، الرعاية، الاهتمام بالفرص)"),
        ("contact", "معلومات التواصل"),
        ("footer", "الفوتر"),
        ("seo", "SEO وبيانات الموقع"),
    ];

    public static readonly IReadOnlyList<ContentKey> All =
    [
        new("cta_register", "header", "نص زر «سجّل الآن»", 100),
        new("header_cta_label", "header", "نص زر الهيدر", 100),
        new("header_cta_page", "header", "الصفحة التي يفتحها زر الهيدر", 500, Rule: ContentRule.Link, Neutral: true,
            Default: Site.PageKeys.NetworkJoin, LabelKey: "header_cta_label"),

        new("brand_positioning", "brand", "الشعار الرئيسي (Positioning)", 500, Multiline: true),

        new("hero_badge", "hero", "شارة الترحيب", 200),
        new("hero_kicker", "hero", "السطر العلوي (اختياري — لا يظهر في الصفحة الإنجليزية إن تُرك فارغاً)", 100, Optional: true, AllowEmpty: true),
        new("hero_title", "hero", "العنوان الرئيسي", 200),
        new("hero_subtitle", "hero", "العنوان الفرعي", 1000, Multiline: true),
        new("hero_cta_primary", "hero", "نص الزر الثانوي", 100),

        new("about_badge", "about", "شارة القسم", 100),
        new("about_title", "about", "العنوان (الجزء المميز بين { })", 200, ContentFormat.Highlight),
        new("about_text_1", "about", "النص الأول", Multiline: true),
        new("about_text_2", "about", "النص الثاني", Multiline: true),
        new("tagline", "about", "الشعار تحت الشعار في الصورة", 200),
        new("vision_title", "about", "عنوان الرؤية", 100),
        new("vision_text", "about", "نص الرؤية", 1000, Multiline: true),
        new("mission_title", "about", "عنوان الرسالة", 100),
        new("mission_text", "about", "نص الرسالة", 1000, Multiline: true),
        new("values_title", "about", "عنوان القيم", 100),
        new("values_text", "about", "نص القيم", 1000, Multiline: true, HintKey: MessageKeys.Admin.ListHint),

        new("platforms_badge", "sections", "المنصات — الشارة", 100),
        new("platforms_title", "sections", "المنصات — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("platforms_subtitle", "sections", "المنصات — الوصف", 1000, Multiline: true),
        new("platforms_read_more", "sections", "المنصات — نص «اعرف المزيد»", 100),
        new("news_badge", "sections", "الأخبار — الشارة", 100),
        new("news_title", "sections", "الأخبار — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("news_subtitle", "sections", "الأخبار — الوصف", 1000, Multiline: true),
        new("news_read_more", "sections", "الأخبار — نص «اقرأ المزيد»", 100),
        new(HomeNewsLimit, "sections", "الأخبار — عدد الأخبار المعروضة في الصفحة الرئيسية (1–50)", 2, Rule: ContentRule.Count, Neutral: true),
        new("events_badge", "sections", "الفعاليات — الشارة", 100),
        new("events_title", "sections", "الفعاليات — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("events_subtitle", "sections", "الفعاليات — الوصف", 1000, Multiline: true),
        new("partners_badge", "sections", "الشركاء — الشارة", 100),
        new("partners_title", "sections", "الشركاء — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("partners_subtitle", "sections", "الشركاء — الوصف", 1000, Multiline: true),
        new("faq_badge", "sections", "الأسئلة الشائعة — الشارة", 100),
        new("faq_title", "sections", "الأسئلة الشائعة — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("faq_subtitle", "sections", "الأسئلة الشائعة — الوصف", 1000, Multiline: true),
        new("ecosystem_badge", "sections", "المنظومة — الشارة", 100),
        new("ecosystem_title", "sections", "المنظومة — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("ecosystem_subtitle", "sections", "المنظومة — الوصف", 1000, Multiline: true),
        new("cta_band_title", "sections", "شريط الدعوة في أسفل الصفحات — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("cta_band_text", "sections", "شريط الدعوة — النص", 500, Multiline: true),
        new(ListPageSize, "sections", "عدد العناصر في كل صفحة من القوائم (الأخبار، الفعاليات…) (1–50)", 2, Rule: ContentRule.Count, Neutral: true),
        new(HeroStatsLimit, "sections", "عدد الأرقام في واجهة الصفحة الرئيسية (1–12)", 2, Rule: ContentRule.Count, Neutral: true, CountMax: SectionCountMax, Default: "4"),
        new(HomeEventsLimit, "sections", "الفعاليات — عدد الفعاليات في الصفحة الرئيسية (1–12)", 2, Rule: ContentRule.Count, Neutral: true, CountMax: SectionCountMax, Default: "3"),
        new(ForumEventsLimit, "sections", "عدد الفعاليات في صفحة المنتدى (1–12)", 2, Rule: ContentRule.Count, Neutral: true, CountMax: SectionCountMax, Default: "3"),
        new(ForumEditionsLimit, "sections", "عدد النسخ السابقة في صفحة المنتدى (1–12)", 2, Rule: ContentRule.Count, Neutral: true, CountMax: SectionCountMax, Default: "3"),

        // C5 buttons: a text (empty = the target page's title in the page language) and a target (a page, or an https link).
        new("hero_cta_main_label", "links", "زر الواجهة الرئيسي — النص (فارغ = نص زر الهيدر، أو عنوان الصفحة المختارة)", 100, AllowEmpty: true),
        new("hero_cta_main_link", "links", "زر الواجهة الرئيسي — الوجهة", 500, Rule: ContentRule.Link, Neutral: true, AllowEmpty: true, LabelKey: "hero_cta_main_label"),
        new("hero_cta_secondary_link", "links", "زر الواجهة الثانوي — الوجهة (نصه في قسم Hero)", 500, Rule: ContentRule.Link, Neutral: true,
            Default: Site.PageKeys.Ecosystem, LabelKey: "hero_cta_primary"),
        new("about_more_label", "links", "زر «من نحن» في الرئيسية — النص (فارغ = عنوان الصفحة)", 100, AllowEmpty: true),
        new("about_more_link", "links", "زر «من نحن» في الرئيسية — الوجهة", 500, Rule: ContentRule.Link, Neutral: true,
            Default: Site.PageKeys.About, LabelKey: "about_more_label"),
        new("cta_band_button1_label", "links", "شريط الدعوة — نص الزر الأول (فارغ = عنوان الصفحة)", 100, AllowEmpty: true),
        new("cta_band_button1_link", "links", "شريط الدعوة — وجهة الزر الأول", 500, Rule: ContentRule.Link, Neutral: true,
            Default: Site.PageKeys.NetworkJoin, LabelKey: "cta_band_button1_label"),
        new("cta_band_button2_label", "links", "شريط الدعوة — نص الزر الثاني (فارغ = عنوان الصفحة)", 100, AllowEmpty: true),
        new("cta_band_button2_link", "links", "شريط الدعوة — وجهة الزر الثاني (فارغ = بلا زر ثانٍ)", 500, Rule: ContentRule.Link, Neutral: true,
            AllowEmpty: true, Default: Site.PageKeys.ForumRegistration, LabelKey: "cta_band_button2_label"),
        new("events_action_label", "links", "زر الفعاليات (التسجيل) — النص (فارغ = عنوان الصفحة)", 100, AllowEmpty: true),
        new("events_action_link", "links", "زر الفعاليات — الوجهة (قوائم الفعاليات وصفحة الفعالية والمتحدث)", 500, Rule: ContentRule.Link, Neutral: true,
            Default: Site.PageKeys.ForumRegistration, LabelKey: "events_action_label"),
        new("tv_action_label", "links", "زر البرنامج التلفزيوني (الرعاية) — النص (فارغ = عنوان الصفحة)", 100, AllowEmpty: true),
        new("tv_action_link", "links", "زر البرنامج التلفزيوني — الوجهة (الحلقات والضيوف)", 500, Rule: ContentRule.Link, Neutral: true,
            Default: Site.PageKeys.TvSponsorship, LabelKey: "tv_action_label"),
        new(NotFoundPages, "links", "الصفحات المقترحة في صفحة «غير موجودة» (404) — حتى 6 صفحات", 500, Rule: ContentRule.PageKeyList, Neutral: true,
            Default: "home,ecosystem,contact"),

        // C5 section icons (a key of Icons; empty or unknown = the default).
        new("vision_icon", "icons", "أيقونة الرؤية", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "eye"),
        new("mission_icon", "icons", "أيقونة الرسالة", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "target"),
        new("values_icon", "icons", "أيقونة القيم", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "handshake"),
        new("ecosystem_icon", "icons", "شارة قسم المنظومة", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "layers"),
        new("platforms_icon", "icons", "شارة قسم الخدمات", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "grid"),
        new("events_icon", "icons", "شارة قسم الفعاليات", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "calendar"),
        new("news_icon", "icons", "شارة قسم الأخبار", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "book"),
        new("partners_icon", "icons", "شارة قسم الشركاء", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "handshake"),
        new("faq_icon", "icons", "شارة قسم الأسئلة الشائعة", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "question"),
        new("contact_icon", "icons", "شارة قسم التواصل", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "mic"),
        new("register_icon", "icons", "شارة قسم التسجيل السريع", 40, Rule: ContentRule.IconKey, Neutral: true, AllowEmpty: true, Default: "user_plus"),
        new(DefaultUtcOffset, "sections", "فرق التوقيت الافتراضي للفعاليات الجديدة عن UTC (مثال: ‎+02:00)", 6, Rule: ContentRule.UtcOffset, Neutral: true),

        new("impact_title", "pages", "الأثر المتوقع — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("impact_intro", "pages", "الأثر المتوقع — النص التمهيدي (اختياري)", 500, AllowEmpty: true),

        new("register_badge", "register", "الشارة", 100),
        new("register_title", "register", "العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("register_text", "register", "النص", 1000, Multiline: true),

        new("contact_badge", "contact", "الشارة", 100),
        new("contact_title", "contact", "العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("contact_subtitle", "contact", "الوصف", 1000, Multiline: true),
        new("contact_intro", "contact", "النص التعريفي", 1000, Multiline: true),
        new("contact_address", "contact", "العنوان", 300),
        new("contact_phone", "contact", "الهاتف (مثال: ‎+20 1141410808)", 50, Rule: ContentRule.Phone, Neutral: true),
        new("contact_email", "contact", "البريد الإلكتروني", 200, Neutral: true),
        new("contact_whatsapp", "contact", "رقم واتساب بالصيغة الدولية — أرقام فقط (اختياري)", 15, Rule: ContentRule.Digits, Neutral: true, AllowEmpty: true),
        new("contact_website", "contact", "الموقع الإلكتروني (https — اختياري)", 200, Rule: ContentRule.HttpsUrl, Neutral: true, AllowEmpty: true),
        new("contact_hours", "contact", "ساعات العمل", 200),

        new("footer_description", "footer", "وصف الفوتر", 1000, Multiline: true),
        new("footer_quicklinks_title", "footer", "عنوان «روابط سريعة»", 100),
        new("footer_contact_title", "footer", "عنوان «تواصل معنا»", 100),
        new("footer_copyright", "footer", "حقوق النشر ({year} = السنة الحالية)", 300, ContentFormat.Year),
        new("footer_credit_text", "footer", "نص «تصميم وتطوير بواسطة»", 200),
        new("footer_credit_name", "footer", "اسم الجهة المطوّرة", 200),
        new("footer_credit_url", "footer", "رابط الجهة المطوّرة (https)", 500, Rule: ContentRule.HttpsUrl, Neutral: true, AllowEmpty: true),

        new("site_name", "seo", "اسم الموقع (العنوان، نص الشعار البديل، og:site_name)", 100),
        new("seo_og_image", "seo", "صورة المشاركة (مسار داخل الموقع يبدأ بـ /)", 300, Rule: ContentRule.SitePath, Neutral: true, AllowEmpty: true),
        new("seo_og_image_alt", "seo", "النص البديل لصورة المشاركة", 200),
        new("site_base_url", "seo", "رابط الموقع الأساسي (https://النطاق — مطلوب للـ canonical وخريطة الموقع)", 200, Rule: ContentRule.BaseUrl, Neutral: true, AllowEmpty: true),
        new("org_address_locality", "seo", "المدينة (للبيانات المنظمة — اختياري)", 100, Neutral: true, AllowEmpty: true),
        new("org_address_country", "seo", "رمز الدولة (للبيانات المنظمة — اختياري، حرفان مثل EG)", 10, Rule: ContentRule.CountryCode, Neutral: true, AllowEmpty: true),

        new("founder_heading", "founder", "عنوان القسم (المميز بين { })", 200, ContentFormat.Highlight),
        new("founder_name", "founder", "الاسم", 200),
        new("founder_title", "founder", "الصفة", 200),
        new("founder_message", "founder", "نص الكلمة (فارغ = القسم مخفي)", Multiline: true, AllowEmpty: true),

        // F10 — the forum pages (FORUM-CONTENT.md). A contact row whose value is empty is not shown.
        new(Forum.Tagline, ForumGroup, "شعار المنتدى (يظهر عنواناً لقسم «عن المنتدى»)", 300),
        new(Forum.EditionLabel, ForumGroup, "النسخة الحالية (مثال: النسخة الخامسة)", 100),
        new(Forum.AboutLead, ForumGroup, "عن المنتدى — سطر الإطلاق", 300),
        new(Forum.AboutText, ForumGroup, "عن المنتدى — النص (سطر فارغ يبدأ فقرة جديدة)", ContentKeys.DefaultMax, ContentFormat.Lines, Multiline: true),
        new(Forum.PositioningTitle, ForumGroup, "التعريف بالمنتدى — العنوان", 200),
        new(Forum.PositioningText, ForumGroup, "التعريف بالمنتدى — النص (سطر فارغ يبدأ فقرة جديدة)", 2000, ContentFormat.Lines, Multiline: true),
        new(Forum.StrategicLinkTitle, ForumGroup, "الربط الاستراتيجي — العنوان", 200),
        new(Forum.StrategicLinkText, ForumGroup, "الربط الاستراتيجي — النص (سطر لكل نقطة)", 1000, ContentFormat.Lines, Multiline: true),
        new(Forum.EditionsTitle, ForumGroup, "النسخ السابقة — عنوان القسم في صفحة المنتدى", 200),
        new(Forum.EditionsMoreLabel, ForumGroup, "النسخ السابقة — نص رابط «كل النسخ»", 100),
        new(Forum.PatronageTitle, ForumGroup, "الجهات المنظمة — عنوان القسم في صفحة المنتدى", 200),
        new(Forum.ContactTitle, ForumGroup, "طرق التواصل — العنوان", 200),
        new(Forum.ContactPhoneLabel, ForumGroup, "طرق التواصل — عنوان الهاتف", 100),
        new(Forum.ContactPhone, ForumGroup, "طرق التواصل — الهاتف (مثال: ‎+20 15 1520 4475؛ فارغ = لا يظهر)", 50, Rule: ContentRule.Phone, Neutral: true, AllowEmpty: true),
        new(Forum.ContactSocialLabel, ForumGroup, "طرق التواصل — عنوان حسابات التواصل الاجتماعي", 100),
        new(Forum.ContactSocial, ForumGroup, "طرق التواصل — اسم الحساب (نص فقط، ليس رابطاً؛ فارغ = لا يظهر)", 100, Neutral: true, AllowEmpty: true),
        new(Forum.ContactWebsiteLabel, ForumGroup, "طرق التواصل — عنوان الموقع الإلكتروني", 100),
        new(Forum.ContactWebsite, ForumGroup, "طرق التواصل — الموقع الإلكتروني (https؛ فارغ = لا يظهر)", 200, Rule: ContentRule.HttpsUrl, Neutral: true, AllowEmpty: true),
        new(Forum.ContactAddress, ForumGroup, "طرق التواصل — العنوان البريدي (فارغ = لا يظهر)", 300, AllowEmpty: true),

        // F13a — the forum landing (AddForumLanding). Buttons: a page, an https address or an in-page section (#…).
        .. LandingKeys(),

        // F13b — the landing's register section and its five forms (AddForumRegisterForms; F19: AddForumLandingV2).
        .. RegisterKeys(),

        // F18 — the landing's own footer (AddForumLandingFooter). Its contact lines are the forum's contact keys above.
        .. FooterKeys(),

        // Headings of the lists (ContentItems) on the pages: one title + optional lead sentence per group (+ an optional
        // closing paragraph for the F10 groups that have one). Forum lists sit in the «صفحات المنتدى» card.
        .. ContentItemGroups.All.Where(g => !g.FormOptions && !g.Headless && g.TitleKey != "values_title").Select(g =>
            new ContentKey(g.TitleKey, g.ContentGroup, $"{g.Label} — العنوان (المميز بين {{ }})", 200, ContentFormat.Highlight)),
        .. ContentItemGroups.All.Where(g => !g.FormOptions && !g.Headless && g.IntroKey is not null).Select(g =>
            new ContentKey(g.IntroKey!, g.ContentGroup, $"{g.Label} — النص التمهيدي (اختياري)", 500, AllowEmpty: true)),
        .. ContentItemGroups.All.Where(g => g.KickerKey is not null).Select(g =>
            new ContentKey(g.KickerKey!, g.ContentGroup, $"{g.Label} — السطر الصغير فوق العنوان", 100, AllowEmpty: true)),
        .. ContentItemGroups.All.Where(g => g.NoteKey is not null).Select(g =>
            new ContentKey(g.NoteKey!, g.ContentGroup, $"{g.Label} — الفقرة الختامية (اختيارية)", 1000, ContentFormat.Lines, AllowEmpty: true, Multiline: true)),

        // The lead forms (Forum registration, Join the Network, sponsorship, opportunity interest): AddLeadForms inserts them.
        new(FormsConsent, "forms", "نص الموافقة بجانب مربع الاختيار (إلزامي في نماذج الطلبات)", 500, Multiline: true),
        new("join_kind_title", "forms", "نموذج الانضمام — سؤال نوع الطلب", 200),
        new("join_side_title", "forms", "نموذج الانضمام — عنوان العمود الجانبي (المميز بين { })", 200, ContentFormat.Highlight),
        new("join_side_text", "forms", "نموذج الانضمام — نص العمود الجانبي", 1000, Multiline: true),
        new("sponsorship_form_title", "forms", "نموذج الرعاية — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("sponsorship_form_text", "forms", "نموذج الرعاية — النص", 1000, Multiline: true),
        new("interest_form_title", "forms", "نموذج «أبدِ اهتمامك» (صفحة الفرص) — العنوان (المميز بين { })", 200, ContentFormat.Highlight),
        new("interest_form_text", "forms", "نموذج «أبدِ اهتمامك» — النص", 1000, Multiline: true),
    ];

    private static IEnumerable<ContentKey> LandingKeys()
    {
        const string hero = Landing.HeroGroup, sec = Landing.SectionsGroup;
        const string cairo = " (بتوقيت القاهرة؛ الحقلان معاً أو فارغان معاً = بلا عدّاد)";
        yield return new(Landing.HeroKicker, hero, "الواجهة — السطر العلوي (النسخة)", 100);
        yield return new(Landing.HeroTagline, hero, "الواجهة — الشعار تحت العنوان", 200);
        yield return new(Landing.CountdownStart, hero, "العدّاد — بداية المنتدى" + cairo, 25, Rule: ContentRule.CairoDateTime, Neutral: true, AllowEmpty: true);
        yield return new(Landing.CountdownEnd, hero, "العدّاد — نهاية المنتدى" + cairo, 25, Rule: ContentRule.CairoDateTime, Neutral: true, AllowEmpty: true);
        yield return new(Landing.CountdownLabel, hero, "العدّاد — العنوان", 300);
        yield return new(Landing.CountdownNote, hero, "العدّاد — السطر تحت الأرقام", 300, AllowEmpty: true);
        yield return new(Landing.CountdownLive, hero, "العدّاد — النص أثناء انعقاد المنتدى", 300);
        yield return new(Landing.CountdownAfter, hero, "العدّاد — النص بعد انتهاء المنتدى", 300);

        yield return new(Landing.NavCtaLabel, sec, "القائمة العلوية — نص زر التسجيل", 60);
        yield return new(Landing.OverviewText, sec, "عن المنتدى — النص (سطر فارغ يبدأ فقرة جديدة)", 2000, ContentFormat.Lines, Multiline: true);
        yield return new(Landing.StartupsCta + "_label", sec, "مسابقة الشركات الناشئة — نص الزر", 100, AllowEmpty: true);
        yield return new(Landing.StartupsCta + "_link", sec, "مسابقة الشركات الناشئة — وجهة الزر (فارغ = لا يظهر)", 500,
            Rule: ContentRule.LandingLink, Neutral: true, AllowEmpty: true, LabelKey: Landing.StartupsCta + "_label");
        yield return new(Landing.StartupsClosedLabel, sec, "مسابقة الشركات الناشئة — نص الزر بعد إغلاق نموذج المسابقة (موعد الإغلاق من «التسجيل»)", 100);
        yield return new(Landing.StartupsDeadlineLabel, sec, "مسابقة الشركات الناشئة — عنوان مربع آخر موعد", 100, AllowEmpty: true);
        yield return new(Landing.StartupsDeadline, sec, "مسابقة الشركات الناشئة — آخر موعد كما يظهر (فارغ = لا يظهر المربع)", 100, AllowEmpty: true);
        yield return new(Landing.TiktokCta + "_label", sec, "فيديو TikTok — نص زر المتابعة", 100, AllowEmpty: true);
        yield return new(Landing.TiktokCta + "_link", sec, "فيديو TikTok — رابط زر المتابعة (فارغ = لا يظهر)", 500,
            Rule: ContentRule.LandingLink, Neutral: true, AllowEmpty: true, LabelKey: Landing.TiktokCta + "_label");
        yield return new(Landing.PackagesCtaLabel, sec, "الباقات — نص زر كل باقة (يفتح نموذج «اطلب سعر الباقة» والباقة مختارة؛ فارغ = بلا زر)", 100, AllowEmpty: true);
        yield return new(Landing.VolunteerTitle, sec, "التطوع — العنوان (فارغ = لا يظهر القسم)", 200, AllowEmpty: true);
        yield return new(Landing.VolunteerText, sec, "التطوع — النص", 500, AllowEmpty: true, Multiline: true);
        yield return new(Landing.VolunteerOn, sec, "التطوع — باب التطوع مفتوح؟ (لا = زر معطّل بنص الإغلاق)", 1, Rule: ContentRule.Switch, Neutral: true);
        yield return new(Landing.VolunteerLink, sec, "التطوع — رابط نموذج التطوع (https؛ يفتح في صفحة جديدة)", 500, Rule: ContentRule.HttpsUrl, Neutral: true, AllowEmpty: true);
        yield return new(Landing.VolunteerLabel, sec, "التطوع — نص الزر والباب مفتوح", 100);
        yield return new(Landing.VolunteerClosedLabel, sec, "التطوع — نص الزر المعطّل والباب مغلق", 100);
        yield return new(Landing.TiersKicker, sec, "باقات الشراكة — السطر الصغير فوق العنوان", 100, AllowEmpty: true);
        yield return new(Landing.TiersTitle, sec, "باقات الشراكة — العنوان (المميز بين { })", 200, ContentFormat.Highlight);
        yield return new(Landing.TiersText, sec, "باقات الشراكة — النص التمهيدي", 500, AllowEmpty: true, Multiline: true);
        yield return new(Landing.TiersCta + "_label", sec, "باقات الشراكة — نص الزر", 100, AllowEmpty: true);
        yield return new(Landing.TiersCta + "_link", sec, "باقات الشراكة — وجهة الزر (فارغ = لا يظهر)", 500,
            Rule: ContentRule.LandingLink, Neutral: true, AllowEmpty: true, LabelKey: Landing.TiersCta + "_label");
        yield return new(Landing.TiersNote, sec, "باقات الشراكة — سطر ختامي (اختياري)", 300, AllowEmpty: true);
        yield return new(Landing.VenuesMapLabel, sec, "الأماكن — نص زر الخريطة", 100);
        yield return new(Landing.FaqKicker, sec, "الأسئلة الشائعة — السطر الصغير فوق العنوان", 100, AllowEmpty: true);
        yield return new(Landing.FaqTitle, sec, "الأسئلة الشائعة — العنوان (المميز بين { })", 200, ContentFormat.Highlight);
        yield return new(Landing.FinalTitle, sec, "الدعوة الختامية — العنوان (المميز بين { }؛ الأزرار = أزرار الواجهة)", 200, ContentFormat.Highlight);
        yield return new(Landing.FinalText, sec, "الدعوة الختامية — النص", 500, AllowEmpty: true);
        yield return new(Landing.ContactEmail, sec, "طرق التواصل — البريد الإلكتروني للمنتدى (فارغ = لا يظهر)", 200, Rule: ContentRule.Email, Neutral: true, AllowEmpty: true);
        yield return new(Landing.ContactPhone2, sec, "طرق التواصل — هاتف إضافي (فارغ = لا يظهر)", 50, Rule: ContentRule.Phone, Neutral: true, AllowEmpty: true);
        yield return new(Landing.ContactPhone3, sec, "طرق التواصل — هاتف إضافي ثانٍ (فارغ = لا يظهر)", 50, Rule: ContentRule.Phone, Neutral: true, AllowEmpty: true);
    }

    private static IEnumerable<ContentKey> FooterKeys()
    {
        const string g = Landing.FooterGroup;
        yield return new(Landing.FooterText, g, "الفوتر — سطر التعريف تحت الشعار (فارغ = لا يظهر)", 500, AllowEmpty: true, Multiline: true);
        yield return new(Landing.FooterContactTitle, g, "الفوتر — عنوان عمود التواصل (البريد والهواتف والعنوان والموقع من «طرق التواصل»)", 100);
        yield return new(Landing.FooterLinksTitle, g, "الفوتر — عنوان عمود الروابط السريعة", 100);
        foreach (var (tab, name) in RegisterTabNames)
            yield return new(Landing.FooterLink(tab), g, $"الفوتر — رابط تبويب «{name}» في نموذج التسجيل (فارغ = لا يظهر)", 100, AllowEmpty: true);
        yield return new(Landing.FooterLinkVolunteer, g, "الفوتر — رابط قسم التطوع (فارغ = لا يظهر)", 100, AllowEmpty: true);
        yield return new(Landing.FooterLinkVideos, g, "الفوتر — رابط فيديوهات النسخ السابقة (فارغ = لا يظهر)", 100, AllowEmpty: true);
        yield return new(Landing.FooterCopyright, g, "الفوتر — سطر الحقوق ({year} = السنة الحالية)", 300);
    }

    private static IEnumerable<ContentKey> RegisterKeys()
    {
        const string g = Register.Group;
        yield return new(Register.Kicker, g, "التسجيل — السطر الصغير فوق العنوان", 100, AllowEmpty: true);
        yield return new(Register.Title, g, "التسجيل — العنوان (المميز بين { })", 200, ContentFormat.Highlight);
        yield return new(Register.Text, g, "التسجيل — النص التمهيدي", 500, AllowEmpty: true, Multiline: true);
        yield return new(Register.TablistLabel, g, "التسجيل — الاسم المقروء لشريط التبويبات (لقارئ الشاشة)", 100);
        yield return new(Register.PhonePlaceholder, g, "التسجيل — المثال داخل حقل الهاتف في كل النماذج (فارغ = +20)", 50,
            Neutral: true, AllowEmpty: true, Default: "+20");
        yield return new(Register.UrlPlaceholder, g, "التسجيل — المثال داخل حقل الموقع الإلكتروني في نموذج المسابقة (فارغ = https://)", 50,
            Neutral: true, AllowEmpty: true, Default: "https://");
        foreach (var (tab, name) in RegisterTabNames)
        {
            var p = $"نموذج {name} — ";
            yield return new(Register.Switch(tab), g, p + "مفعّل؟ (لا = يختفي التبويب ويُرفض الإرسال)", 1, Rule: ContentRule.Switch, Neutral: true);
            yield return new(Register.Until(tab), g, p + "يُغلق تلقائياً في (بتوقيت القاهرة؛ فارغ = لا يُغلق)", 25, Rule: ContentRule.CairoDateTime, Neutral: true, AllowEmpty: true);
            yield return new(Register.Closed(tab), g, p + "الرسالة بعد الإغلاق (تظهر مكان النموذج)", 500, Multiline: true);
            yield return new(Register.Key(tab, "tab"), g, p + "اسم التبويب", 60);
            yield return new(Register.Key(tab, "title"), g, p + "العنوان", 200);
            yield return new(Register.Key(tab, "intro"), g, p + "النص التمهيدي", 1000, Multiline: true);
            yield return new(Register.Key(tab, "submit"), g, p + "نص زر الإرسال", 100);
            yield return new(Register.Key(tab, "consent"), g, p + "نص الموافقة ({privacy} = رابط سياسة الخصوصية)", 500, Multiline: true);
            yield return new(Register.Key(tab, "foot"), g, p + "سطر بجانب الزر (اختياري)", 300, AllowEmpty: true);
            yield return new(Register.Key(tab, "success"), g, p + "رسالة النجاح بعد الإرسال", 500, Multiline: true);
            // F19: the form's field labels (empty = the default label shown in «…», each language on its own).
            foreach (var field in Forms.ForumFieldLabels.Of(tab))
                yield return new(Register.Label(tab, field.Name), g, p + $"تسمية حقل «{field.AdminName}» (فارغ = التسمية الافتراضية)", 200,
                    Optional: true, AllowEmpty: true);
        }
    }

    private static readonly Dictionary<string, ContentKey> ByKey = All.ToDictionary(k => k.Key);

    /// <summary>The stored list page size when valid, else <see cref="ListPageSizeFallback"/>.</summary>
    public static int PageSize(IReadOnlyDictionary<string, TextPair> content) =>
        ParseCount(content.GetValueOrDefault(ListPageSize)?.Ar, ListPageSizeFallback);

    public static ContentKey? Find(string key) => ByKey.GetValueOrDefault(key);
}
