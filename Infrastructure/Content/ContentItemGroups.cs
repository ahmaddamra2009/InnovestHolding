namespace InnovestHolding.Infrastructure.Content;

/// <param name="Key">ContentItems.Group.</param>
/// <param name="Label">Arabic admin label.</param>
/// <param name="TitleKey">SiteContents key of the section heading on the public page.</param>
/// <param name="IntroKey">SiteContents key of the optional lead sentence (null: none).</param>
/// <param name="UsesDescription">The admin form shows the description fields.</param>
/// <param name="UsesIcon">The admin form shows the icon picker.</param>
/// <param name="FormOptions">The choices of a public form's select (not a section of a page: no heading keys).</param>
/// <param name="Kind">How the rows read (F10): a plain list, figures (Text = the figure as displayed, Description = its
/// label) or bullet cards (Text = the card title, Description = one bullet per line).</param>
/// <param name="Numbered">The public block numbers the rows 01, 02, … (F10: goals, sectors).</param>
/// <param name="NoteKey">SiteContents key of an optional closing paragraph under the list (F10), else null.</param>
/// <param name="AdminGroup">F13a: the admin Content card of the group's heading keys when it is not the default (the
/// landing's lists go to «صفحة المنتدى (الهبوط) — عناوين القوائم», not to the frozen «صفحات المنتدى» card). F19: for a
/// <see cref="Headless"/> group, the card that holds the rest of its block's texts (the hero's, the header's).</param>
/// <param name="KickerKey">F13a: SiteContents key of the small line above the heading, else null.</param>
/// <param name="Fields">F13a: the optional per-row fields the admin form shows (and the actions store) for this group.</param>
/// <param name="Variants">F19: the values <see cref="ItemFields.Variant"/> accepts, with their admin labels; the first is the
/// default (stored as NULL when its value is "").</param>
/// <param name="KickerLabel">F19: the admin label of the Kicker field when the group gives it another meaning.</param>
/// <param name="Headless">F19: the rows are parts of a block, not a section (the hero's chips and buttons, the header's
/// links): no heading, intro or kicker keys (TitleKey is "").</param>
/// <param name="OptionalText">F19: the Arabic text may be empty (a hero button to a site page then shows the page's title).</param>
public sealed record ContentItemGroup(string Key, string Label, string TitleKey, string? IntroKey, bool UsesDescription, bool UsesIcon,
    bool FormOptions = false, ContentItemKind Kind = ContentItemKind.List, bool Numbered = false, string? NoteKey = null,
    string? AdminGroup = null, string? KickerKey = null, ItemFields Fields = ItemFields.None,
    IReadOnlyList<(string Value, string Label)>? Variants = null, string? KickerLabel = null, bool Headless = false,
    bool OptionalText = false)
{
    /// <summary>The admin Content card that holds the group's heading, intro and note keys (forum lists: «صفحات المنتدى»).</summary>
    public string ContentGroup => AdminGroup ?? (Key.StartsWith("forum_", StringComparison.Ordinal) ? ContentKeys.ForumGroup : "pages");

    public bool Has(ItemFields field) => (Fields & field) == field;

    /// <summary>F19: the stored variant when the group knows it ("" and unknown → null = the default).</summary>
    public string? VariantOf(string? value) =>
        Variants is { } v && !string.IsNullOrEmpty(value) && v.Any(x => x.Value == value) ? value : null;
}

/// <summary>F13a: optional per-row fields of a list (ContentItems columns that stay NULL for groups without them).</summary>
[Flags]
public enum ItemFields
{
    None = 0,
    /// <summary>KickerAr/En: the date line above a card's title.</summary>
    Kicker = 1,
    /// <summary>TagAr/En: a chip on the card.</summary>
    Tag = 2,
    /// <summary>LinkUrl (ContentRule.LandingLink) + LinkLabelAr/En: a button on the card.</summary>
    ButtonLink = 4,
    /// <summary>LinkUrl (https only): a map link; the label is the landing's forum_venues_map_label.</summary>
    MapLink = 8,
    /// <summary>HideAfterUtc: the row disappears by itself from that moment (typed in Cairo time).</summary>
    HideAfter = 16,
    /// <summary>LocalityAr/En + CountryCode: a venue's city and country (Event JSON-LD address).</summary>
    Address = 32,
    /// <summary>F19: ImageId (an upload; required) — or the bundled ImagePath the migration set. The row's text is its alt.</summary>
    Image = 64,
    /// <summary>F19: LinkUrl (https only): a video (Google Drive, YouTube or TikTok plays on the page; any other address opens
    /// in a new tab).</summary>
    VideoLink = 128,
    /// <summary>F19: Variant, one of <see cref="ContentItemGroup.Variants"/>.</summary>
    Variant = 256,
    /// <summary>F19: LinkUrl (ContentRule.LandingLink, required): where the row goes; the row's text is the link's text.</summary>
    Target = 512,
}

/// <summary>What the rows of a <see cref="ContentItemGroup"/> hold (the admin form relabels its fields per kind).</summary>
public enum ContentItemKind
{
    /// <summary>Title (+ optional description and icon).</summary>
    List,
    /// <summary>Text = the figure as displayed in each language («+2000» / "2000+"), Description = its label.</summary>
    Figures,
    /// <summary>Text = the card title, Description = the bullets, one per line.</summary>
    Bullets,
    /// <summary>F13a landing cards: Text = the card title, Description = lines (bullets / address), plus the group's
    /// <see cref="ItemFields"/> (date line, chip, button or map link).</summary>
    Cards,
}

/// <summary>
/// The lists an admin can edit in «القوائم» (ContentItems). Only these groups are accepted by the admin actions (no
/// over-posting); the migration AddSiteStructure inserts their rows from the company profile.
/// </summary>
public static class ContentItemGroups
{
    public const string Values = "values";
    public const string WhyPoints = "why_points";
    public const string Sectors = "sectors";
    public const string EcosystemPillars = "ecosystem_pillars";
    public const string Programs = "programs";
    public const string ForumComponents = "forum_components";
    public const string InvestorServices = "investor_services";
    public const string StartupServices = "startup_services";
    public const string GovernmentServices = "government_services";
    public const string UniversityServices = "university_services";
    public const string PartnerTypes = "partner_types";
    public const string PartnersInSuccess = "partners_in_success";
    public const string NetworkSteps = "network_steps";

    // F10 — the forum page's lists (the migration AddForumContent inserts them from the event profile).
    public const string ForumAudiences = "forum_audiences";
    public const string ForumFigures = "forum_figures";
    public const string ForumPillars = "forum_pillars";
    public const string ForumGoals = "forum_goals";
    public const string ForumSectors = "forum_sectors";

    // F13a — the forum landing's lists (the migration AddForumLanding inserts them from the INNOVEST 2027 landing).
    public const string ForumStats = "forum_stats";
    public const string ForumOverviewPillars = "forum_overview_pillars";
    public const string ForumAngelFigures = "forum_angel_figures";
    public const string ForumProgramDays = "forum_program_days";
    public const string ForumTracks = "forum_tracks";
    public const string ForumKeyDates = "forum_key_dates";
    public const string ForumExhibitCards = "forum_exhibit_cards";
    public const string ForumStartupSteps = "forum_startup_steps";
    public const string ForumVenues = "forum_venues";

    // F19 — the second landing (INNOVEST-Landing-Page-2027; AddForumLandingV2 inserts them).
    public const string ForumLogos = "forum_logos";
    public const string ForumGallery = "forum_gallery";
    public const string ForumVideos = "forum_videos";
    public const string ForumTiktok = "forum_tiktok";
    public const string ForumPackages = "forum_packages";

    // F19 (Anas) — the hero's chips and buttons and the header's links, fixed slots until then (AddForumLandingV2 copies the
    // SiteContents values that held them into these lists).
    public const string ForumHeroChips = "forum_hero_chips";
    public const string ForumHeroButtons = "forum_hero_buttons";
    public const string ForumNavLinks = "forum_nav_links";

    // F20 (Anas: كل المحتوى من الأدمن) — the footer's quick links, fixed keys until then (forum_footer_link_{tab}, _volunteer,
    // _videos); AlignForumFooterLinksAndPackagesEn copies their values into this list.
    public const string ForumFooterLinks = "forum_footer_links";

    /// <summary>F19: the gallery photo spanning two columns (the first photo is always the large one).</summary>
    public const string Wide = "wide";
    /// <summary>F19: a portrait video (9:16 player).</summary>
    public const string Tall = "tall";

    // Choices of the «Join the Network» form (the migration AddLeadForms inserts them). Sectors reuse Sectors above.
    public const string InvestorTypes = "investor_types";
    public const string TicketSizes = "ticket_sizes";
    public const string StartupStages = "startup_stages";
    public const string FundingRanges = "funding_ranges";

    // F13b — the choices of the forum landing's four register forms (AddForumRegisterForms inserts them). Each group belongs
    // to exactly ONE form (Anas, 2026-12-05: nothing shared): the Join form's sectors/stages are not reused.
    public const string ForumAttendRoles = "forum_attend_roles";
    public const string ForumAttendDays = "forum_attend_days";
    public const string ForumExhibitSectors = "forum_exhibit_sectors";
    public const string ForumBoothTypes = "forum_booth_types";
    public const string ForumPartnerTypes = "forum_partner_types";
    public const string ForumStartupSectors = "forum_startup_sectors";
    public const string ForumStartupStages = "forum_startup_stages";

    private static ContentItemGroup Options(string key, string label) => new(key, label, "", null, false, false, FormOptions: true);

    private static ContentItemGroup G(string key, string label, bool description = false, bool icon = true, string? titleKey = null,
        ContentItemKind kind = ContentItemKind.List, bool numbered = false, bool note = false) =>
        new(key, label, titleKey ?? $"section_{key}_title", $"section_{key}_intro", description, icon, false, kind, numbered,
            note ? $"section_{key}_note" : null);

    private static ContentItemGroup Landing(string key, string label, ContentItemKind kind, bool description = true, bool kicker = true,
        bool numbered = false, ItemFields fields = ItemFields.None, IReadOnlyList<(string, string)>? variants = null,
        string? kickerLabel = null, bool intro = true) =>
        new(key, "صفحة المنتدى — " + label, $"section_{key}_title", intro ? $"section_{key}_intro" : null, description, false, false, kind, numbered, null,
            ContentKeys.Landing.ListsGroup, kicker ? $"section_{key}_kicker" : null, fields, variants, kickerLabel);

    /// <summary>F19: a list without a heading, shown in the admin card <paramref name="adminGroup"/>'s place.</summary>
    private static ContentItemGroup Part(string key, string label, string adminGroup, ItemFields fields, string? kickerLabel = null,
        bool optionalText = false) =>
        new(key, "صفحة المنتدى — " + label, "", null, false, false, AdminGroup: adminGroup, Fields: fields, KickerLabel: kickerLabel,
            Headless: true, OptionalText: optionalText);

    /// <summary>F19: the tones of a package card (the reference's tier strategic / t-gold / t-red).</summary>
    public static readonly IReadOnlyList<(string Value, string Label)> PackageTones =
        [("", "أحمر"), (Models.PackageTones.Gold, "ذهبي"), (Models.PackageTones.Strategic, "مميز (إطار ذهبي)")];

    public static readonly IReadOnlyList<ContentItemGroup> All =
    [
        G(Values, "القيم الأساسية (من نحن)", titleKey: "values_title"),
        G(WhyPoints, "لماذا إنوفست (من نحن)"),
        G(Sectors, "القطاعات التي نخدمها"),
        G(EcosystemPillars, "ماذا نقدم (المنظومة)"),
        G(Programs, "برامجنا"),
        G(ForumComponents, "مكونات المنتدى", description: true, note: true),
        G(InvestorServices, "خدمات المستثمرين"),
        G(StartupServices, "خدمات الشركات الناشئة"),
        G(GovernmentServices, "خدمات الجهات الحكومية"),
        G(UniversityServices, "خدمات الجامعات"),
        G(PartnerTypes, "الجهات التي نعمل معها"),
        G(PartnersInSuccess, "شركاء النجاح"),
        G(NetworkSteps, "خطوات الانضمام إلى الشبكة", description: true),
        G(ForumFigures, "المنتدى — الأرقام", description: true, icon: false, kind: ContentItemKind.Figures),
        G(ForumAudiences, "المنتدى — التأثير على الأطراف الرئيسية", description: true, kind: ContentItemKind.Bullets),
        G(ForumPillars, "المنتدى — القطاعات الرئيسية (الركائز)", description: true, kind: ContentItemKind.Bullets),
        G(ForumGoals, "المنتدى — أهداف النسخة", icon: false, numbered: true, note: true),
        G(ForumSectors, "المنتدى — المحاور والقطاعات", icon: false, numbered: true, note: true),
        Part(ForumHeroChips, "شارات الواجهة", ContentKeys.Landing.HeroGroup, ItemFields.Kicker, kickerLabel: "المكان (السطر الثاني؛ اختياري)"),
        Part(ForumHeroButtons, "أزرار الواجهة", ContentKeys.Landing.HeroGroup, ItemFields.Target, optionalText: true),
        Part(ForumNavLinks, "روابط القائمة العلوية", ContentKeys.Landing.SectionsGroup, ItemFields.Target),
        Part(ForumFooterLinks, "الفوتر — الروابط السريعة", ContentKeys.Landing.FooterGroup, ItemFields.Target),
        // F20: the figures strip and the programme's tracks render no lead sentence: no intro field in the admin.
        Landing(ForumStats, "شريط الأرقام", ContentItemKind.Figures, kicker: false, intro: false),
        Landing(ForumOverviewPillars, "عن المنتدى (الأعمدة الأربعة)", ContentItemKind.List, numbered: true),
        Landing(ForumAngelFigures, "شبكة الملائكة العرب (الأرقام)", ContentItemKind.Figures),
        Landing(ForumProgramDays, "البرنامج (الأيام)", ContentItemKind.Cards, fields: ItemFields.Kicker | ItemFields.Tag),
        Landing(ForumTracks, "البرنامج (المحاور)", ContentItemKind.List, description: false, kicker: false, intro: false),
        Landing(ForumKeyDates, "المواعيد المهمة", ContentItemKind.Figures, fields: ItemFields.HideAfter),
        Landing(ForumExhibitCards, "المعرض (الأجنحة)", ContentItemKind.Cards, fields: ItemFields.Tag | ItemFields.ButtonLink),
        Landing(ForumStartupSteps, "مسابقة الشركات الناشئة (الخطوات)", ContentItemKind.List, numbered: true),
        Landing(ForumVenues, "الأماكن", ContentItemKind.Cards, fields: ItemFields.Kicker | ItemFields.MapLink | ItemFields.Address),
        // F19: the logo strip and the video cards render a heading only (SiteViews.Landing): no intro key.
        Landing(ForumLogos, "شريط الشعارات", ContentItemKind.List, description: false, kicker: false, fields: ItemFields.Image, intro: false),
        Landing(ForumGallery, "النسخ السابقة (الصور)", ContentItemKind.List, description: false,
            fields: ItemFields.Image | ItemFields.Variant, variants: [("", "عادية"), (Wide, "عريضة (عمودان)")]),
        Landing(ForumVideos, "النسخ السابقة (الفيديوهات)", ContentItemKind.Cards, description: false, kicker: false,
            fields: ItemFields.Kicker | ItemFields.Image | ItemFields.VideoLink | ItemFields.Variant,
            variants: [("", "أفقي (16:9)"), (Tall, "طولي (9:16)")], kickerLabel: "السطر العلوي (النسخة والسنة)", intro: false),
        Landing(ForumTiktok, "فيديو TikTok", ContentItemKind.List, description: false,
            fields: ItemFields.Image | ItemFields.VideoLink),
        Landing(ForumPackages, "الباقات", ContentItemKind.Cards, fields: ItemFields.Kicker | ItemFields.Tag | ItemFields.Variant,
            variants: PackageTones, kickerLabel: "اسم الباقة في نموذج «اطلب سعر الباقة» (فارغ = عنوان البطاقة)"),
        Options(InvestorTypes, "نموذج الانضمام — أنواع المستثمرين"),
        Options(TicketSizes, "نموذج الانضمام — حجم الاستثمار"),
        Options(StartupStages, "نموذج الانضمام — مراحل الشركة الناشئة"),
        Options(FundingRanges, "نموذج الانضمام — التمويل المطلوب"),
        Options(ForumAttendRoles, "نموذج الحضور (المنتدى) — الصفة"),
        Options(ForumAttendDays, "نموذج الحضور (المنتدى) — الأيام"),
        Options(ForumExhibitSectors, "نموذج المعرض (المنتدى) — القطاع"),
        Options(ForumBoothTypes, "نموذج المعرض (المنتدى) — نوع الجناح"),
        Options(ForumPartnerTypes, "نموذج الشراكات (المنتدى) — نوع الشراكة"),
        Options(ForumStartupSectors, "نموذج الشركات الناشئة (المنتدى) — القطاع"),
        Options(ForumStartupStages, "نموذج الشركات الناشئة (المنتدى) — المرحلة"),
    ];

    private static readonly Dictionary<string, ContentItemGroup> ByKey = All.ToDictionary(g => g.Key, StringComparer.Ordinal);

    public static ContentItemGroup? Find(string? key) => key is null ? null : ByKey.GetValueOrDefault(key);
}
