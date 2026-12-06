using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;

namespace InnovestHolding.ViewModels;

// F13a — the blocks of the forum landing (/forum, Views/Site/ForumLanding.cshtml). Every text comes from the snapshot,
// resolved for the page language; anchors are code constants (ForumLanding.Anchors).

/// <summary>A landing section: its &lt;section id&gt; and its sub-nav label (empty = not in the sub-nav).</summary>
public interface ILandingSection
{
    string Anchor { get; }
    LText NavLabel { get; }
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
    public LText NavLabel => LText.Empty;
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
    public LText NavLabel { get; init; }
}

/// <summary>Text column (kicker, heading, paragraphs, optional button) beside numbered cards (overview, startups).</summary>
public sealed record LandingSplitBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<LText> Paragraphs, IReadOnlyList<ItemVm> Items,
    LinkVm? Cta, bool Alt) : BlockVm, ILandingSection
{
    public LText NavLabel { get; init; }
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
    public LText NavLabel { get; init; }
}

/// <param name="Venues">True for the venues (map buttons open a new tab, addresses as lines).</param>
public sealed record LandingCardsBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<LandingCardVm> Cards, bool Venues)
    : BlockVm, ILandingSection
{
    public LText NavLabel { get; init; }
}

/// <param name="Tone">Models.PackageTones or null.</param>
public sealed record TierVm(LText Title, LText Badge, string? Tone, IReadOnlyList<LText> Bullets);

public sealed record ForumTiersBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<TierVm> Tiers, LinkVm? Cta, LText Note)
    : BlockVm, ILandingSection
{
    public LText NavLabel { get; init; }
}

public sealed record LandingFaqBlock(string Anchor, LandingHeadVm Head, IReadOnlyList<FaqVm> Faqs) : BlockVm, ILandingSection
{
    public LText NavLabel { get; init; }
}

/// <summary>The closing band; its buttons are the hero's (one source of truth).</summary>
public sealed record ForumFinalCtaBlock(LText Title, LText Text, IReadOnlyList<LinkVm> Buttons) : BlockVm, ILandingSection
{
    public string Anchor => "final";
    public LText NavLabel => LText.Empty;
}

/// <summary>The mobile bar: the hero's first two buttons.</summary>
public sealed record ForumStickyBlock(LinkVm Primary, LinkVm? Secondary) : BlockVm;

/// <summary>The sub-nav: the visible landing sections that have a label, in page order, and the trailing button.</summary>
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
/// معنا» (the forum's email, phones, address, website), «روابط سريعة» (the register tabs on the page) and the copyright
/// row. Every text from SiteContents (keys of <see cref="Infrastructure.Content.ContentKeys.Landing.FooterGroup"/> and the
/// forum's contact keys); an empty value is not shown.
/// </summary>
public sealed record ForumLandingFooterVm(LText Text, LText ContactTitle, IReadOnlyList<ForumFooterLineVm> Contact, LText LinksTitle,
    IReadOnlyList<LinkVm> Links, LText Copyright, ForumFooterLineVm? Website);
