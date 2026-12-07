using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;

namespace InnovestHolding.ViewModels;

// F13a — the blocks of the forum landing (/forum, Views/Site/ForumLanding.cshtml). Every text comes from the snapshot,
// resolved for the page language; anchors are code constants (ForumLanding.Anchors).

/// <summary>A landing section: its &lt;section id&gt; (F19: the header's links are the list forum_nav_links, not the sections).</summary>
public interface ILandingSection
{
    string Anchor { get; }
}

/// <summary>Small line above the heading, the heading (Highlight format: <c>{…}</c>) and the lead paragraph.</summary>
public sealed record LandingHeadVm(LText Kicker, LText Title, LText Lead)
{
    public bool IsEmpty => Kicker.IsEmpty && Title.IsEmpty && Lead.IsEmpty;
}

/// <summary>The countdown, decided by the server for the request's instant (the script continues from the same instants).</summary>
/// <param name="StartUtc">ISO UTC (data-start), null when off.</param>
/// <param name="StartLocal">ISO with Cairo's offset (&lt;time datetime&gt;), null when off.</param>
public sealed record CountdownVm(CountdownState State, string? StartUtc, string? EndUtc, string? StartLocal, int Days, int Hours,
    int Minutes, int Seconds, LText Label, LText Note, LText Live, LText After)
{
    public string StateName => ForumLanding.State(State);
}

public sealed record HeroChipVm(LText Date, LText Place);

/// <summary>The hero (the page's only h1 = the page title) with its chips, buttons and countdown card.</summary>
public sealed record ForumHeroBlock(LText Kicker, LText Tagline, IReadOnlyList<HeroChipVm> Chips, IReadOnlyList<LinkVm> Ctas,
    CountdownVm Countdown, string LogoSrc, int LogoWidth, int LogoHeight, LText LogoAlt) : BlockVm, ILandingSection
{
    public string Anchor => "top";
}

public enum LandingFiguresVariant
{
    /// <summary>The stats strip (no visible heading: its title is the strip's accessible name).</summary>
    Strip,
    /// <summary>The key dates (date + label tiles).</summary>
    Dates,
    /// <summary>The dark split with big figures (Arab Angel Investors Network).</summary>
    Feature,
}

public sealed record LandingFiguresBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<FigureVm> Figures, LandingFiguresVariant Variant)
    : BlockVm, ILandingSection
{
}

/// <summary>Text column (kicker, heading, paragraphs, optional button) beside numbered cards (overview, startups).</summary>
public sealed record LandingSplitBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<LText> Paragraphs, IReadOnlyList<ItemVm> Items,
    LinkVm? Cta, bool Alt) : BlockVm, ILandingSection
{

    /// <summary>F19 (the competition): the deadline box's title and date (an empty date = no box).</summary>
    public LText DeadlineLabel { get; init; }
    public LText Deadline { get; init; }

    /// <summary>F19: the button's text once the form it opens has closed (shown disabled), else null.</summary>
    public LText? ClosedLabel { get; init; }
}

/// <param name="Kicker">The date line above the title.</param>
/// <param name="Lines">Bullets (programme, exhibition) or the address lines (venues).</param>
/// <param name="Link">The card's button (exhibition) or map link (venues: external, new tab).</param>
public sealed record LandingCardVm(LText Kicker, LText Title, IReadOnlyList<LText> Lines, LText Tag, LinkVm? Link)
{
    /// <summary>A venue's city (page language) and ISO country code: the Event JSON-LD address, not shown on the card.</summary>
    public LText Locality { get; init; }
    public string? Country { get; init; }
}

public sealed record ForumProgramBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<LandingCardVm> Days, LText TracksLabel,
    IReadOnlyList<LText> Tracks) : BlockVm, ILandingSection
{
}

/// <param name="Venues">True for the venues (map buttons open a new tab, addresses as lines).</param>
public sealed record LandingCardsBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<LandingCardVm> Cards, bool Venues)
    : BlockVm, ILandingSection
{
}

/// <param name="Tone">Models.PackageTones or null.</param>
public sealed record TierVm(LText Title, LText Badge, string? Tone, IReadOnlyList<LText> Bullets);

public sealed record ForumTiersBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<TierVm> Tiers, LinkVm? Cta, LText Note)
    : BlockVm, ILandingSection
{
}

public sealed record LandingFaqBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<FaqVm> Faqs) : BlockVm, ILandingSection
{
}

/// <summary>The closing band; its buttons are the hero's (one source of truth).</summary>
public sealed record ForumFinalCtaBlock(LText Title, LText Text, IReadOnlyList<LinkVm> Buttons) : BlockVm, ILandingSection
{
    public string Anchor => "final";
}

/// <summary>The mobile bar: the hero's first two buttons.</summary>
public sealed record ForumStickyBlock(LinkVm Primary, LinkVm? Secondary) : BlockVm;

/// <summary>The header's links (F19: the list forum_nav_links, admin order, links to sections not on the page left out) and the trailing button.</summary>
public sealed record LandingNavVm(IReadOnlyList<LinkVm> Links, LinkVm? Cta);

/// <summary>
/// F18 — the landing's own header (Views/Shared/_ForumLandingHeader): the forum mark and name with the edition line, the
/// section links and the registration button of <see cref="LandingNavVm"/>, and the language switch. Replaces the site
/// header, the breadcrumb, the unit tabs and the separate sub-nav on /forum and /en/forum only.
/// </summary>
/// <param name="BrandHref">"#top" while the hero is on the page, else the forum page's own address.</param>
public sealed record ForumLandingHeaderVm(string BrandHref, string LogoSrc, int LogoWidth, int LogoHeight, LText Name, LText Edition,
    LandingNavVm? Nav);

/// <summary>A footer contact line: the text as shown and its link (null = plain text).</summary>
public sealed record ForumFooterLineVm(LText Text, string? Href, bool Ltr);

/// <summary>
/// F18 — the landing's own footer (Views/Shared/_ForumLandingFooter): the company logo, one line about the forum, «تواصل
/// معنا» (the forum's email, phones, address, website), «روابط سريعة» (F20: the admin list
/// <see cref="Infrastructure.Content.ContentItemGroups.ForumFooterLinks"/>) and the copyright row. Every other text from
/// SiteContents (keys of <see cref="Infrastructure.Content.ContentKeys.Landing.FooterGroup"/> and the forum's contact keys); an
/// empty value is not shown.
/// </summary>
public sealed record ForumLandingFooterVm(LText Text, LText ContactTitle, IReadOnlyList<ForumFooterLineVm> Contact, LText LinksTitle,
    IReadOnlyList<LinkVm> Links, LText Copyright, ForumFooterLineVm? Website);

// ── F19: the second landing's blocks (INNOVEST-Landing-Page-2027) ──

/// <summary>An image of a landing list: an upload (/media/…) or a bundled file, with its natural size in pixels.</summary>
public sealed record LandingImageVm(string Src, int Width, int Height, bool Bundled);

/// <summary>A logo of the strip; its alt is the organisation's name (page language).</summary>
public sealed record LandingLogoVm(LandingImageVm Image, LText Name)
{
    /// <summary>The display box of the reference: at most 150×75 CSS pixels, the aspect kept (the bundled logos fit
    /// within 300×150: up to 2×).</summary>
    public (int Width, int Height) Box
    {
        get
        {
            var scale = Math.Min(Math.Min(150d / Image.Width, 75d / Image.Height), 1d);
            return ((int)Math.Round(Image.Width * scale), (int)Math.Round(Image.Height * scale));
        }
    }
}

/// <summary>F19: the logo strip under the hero (fits the first screen with it). Label = the strip's visible line and name.</summary>
public sealed record ForumLogosBlock(LText Label, IReadOnlyList<LandingLogoVm> Logos) : BlockVm, ILandingSection
{
    public string Anchor => "logos";
}

public sealed record LandingPhotoVm(LandingImageVm Image, LText Caption, bool Wide);

/// <param name="Url">https; null = a card without a link.</param>
/// <param name="Tall">A portrait video (9:16 player in the dialog).</param>
public sealed record LandingVideoVm(LandingImageVm Image, LText Label, LText Title, string? Url, bool Tall);

/// <summary>F19: the previous editions — a photo grid (each opens in the dialog) and the video cards under their heading.</summary>
public sealed record ForumEditionsBlock(LandingHeadVm Head, IReadOnlyList<LandingPhotoVm> Photos, LText VideosTitle,
    IReadOnlyList<LandingVideoVm> Videos) : BlockVm, ILandingSection
{
    public string Anchor => "editions";
}

/// <summary>F19: the TikTok band — text, the follow button and the portrait video card(s).</summary>
public sealed record ForumTiktokBlock(LandingHeadVm Head, LinkVm? Cta, IReadOnlyList<LandingVideoVm> Videos) : BlockVm, ILandingSection
{
    public string Anchor => "tiktok";
}

/// <param name="Id">The ContentItems id: the value of the package form's select.</param>
/// <param name="Tone">"" (red), gold or strategic.</param>
/// <param name="Button">«اطلب سعر الباقة» → #register-package (null: no label, or no package form on the page).</param>
public sealed record PackageCardVm(int Id, LText Badge, LText Title, IReadOnlyList<LText> Bullets, string Tone, LinkVm? Button);

/// <summary>F19: the five packages without prices, each with «اطلب سعر الباقة».</summary>
public sealed record ForumPackagesBlock(LandingHeadVm Head, IReadOnlyList<PackageCardVm> Packages) : BlockVm, ILandingSection
{
    public string Anchor => "packages";
}

/// <summary>F19: the volunteers card — open: a button to the form (https, new tab); closed: a disabled button.</summary>
public sealed record ForumVolunteerBlock(LText Title, LText Text, bool Open, string? Link, LText Label) : BlockVm, ILandingSection
{
    public string Anchor => "volunteer";
}
