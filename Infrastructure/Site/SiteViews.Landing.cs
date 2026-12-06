using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.ViewModels;
using C = InnovestHolding.Infrastructure.Content.ContentItemGroups;
using L = InnovestHolding.Infrastructure.Content.ContentKeys.Landing;

namespace InnovestHolding.Infrastructure.Site;

/// <summary>
/// F13a — the forum landing's blocks. Thin and query-free: everything comes from the snapshot. Time-dependent output (the
/// countdown, a key date's hide-after) is decided from the <c>now</c> passed in, per request.
/// An in-page link (#about, #register-attend…) is rendered only when its target section is on the page (visible AND not
/// empty — the same rules the blocks below use), so no button ever points to nothing.
/// </summary>
public sealed partial class SiteViews
{
    /// <summary>The landing's blocks, keyed by their PageSections key (PublicControllerBase.Page arranges them).</summary>
    public IReadOnlyList<(string Key, BlockVm? Block)> ForumLandingBlocks(DateTimeOffset now)
    {
        var present = PresentAnchors(now);
        var hero = ForumHero(now, present);
        var ctas = hero.Ctas;
        return
        [
            ("hero", hero),
            ("stats", LandingFigures("stats", C.ForumStats, LandingFiguresVariant.Strip, now)),
            ("overview", LandingSplit("about", C.ForumOverviewPillars, Content.Text(L.OverviewText), null, false)),
            ("angel", LandingFigures("angel", C.ForumAngelFigures, LandingFiguresVariant.Feature, now)),
            ("program", ForumProgram()),
            ("dates", LandingFigures("dates", C.ForumKeyDates, LandingFiguresVariant.Dates, now)),
            ("exhibit", LandingCards("exhibit", C.ForumExhibitCards, false, now, present)),
            ("startups", LandingSplit("startups", C.ForumStartupSteps, LText.Empty, LandingLink(L.StartupsCta, present), true)),
            ("tiers", ForumTiers(present)),
            ("register", ForumRegister()),
            ("venues", LandingCards("venues", C.ForumVenues, true, now, present)),
            ("faq", LandingFaq()),
            ("final_cta", FinalCta(ctas)),
            ("sticky_cta", ctas.Count == 0 ? null : new ForumStickyBlock(ctas[0], ctas.Count > 1 ? ctas[1] : null)),
        ];
    }

    /// <summary>The sub-nav: labelled landing sections in page order, then «سجّل الآن» → #register when the register
    /// section is on the page, else the hero's first button.</summary>
    public LandingNavVm? LandingNav(IReadOnlyList<BlockVm> arranged)
    {
        var links = arranged.OfType<ILandingSection>().Where(b => !b.NavLabel.IsEmpty)
            .Select(b => new LinkVm("#" + b.Anchor, b.NavLabel)).ToList();
        var label = Content.Text(L.NavCtaLabel);
        LinkVm? cta = null;
        if (arranged.OfType<ILandingSection>().Any(b => b.Anchor == "register")) cta = new LinkVm("#register", label);
        else if (arranged.OfType<ForumHeroBlock>().FirstOrDefault()?.Ctas is [var first, ..])
            cta = label.IsEmpty ? first : first with { Title = label };
        return links.Count == 0 && cta is null ? null : new LandingNavVm(links, cta);
    }

    // ── F18: the landing's own header and footer ──

    /// <summary>
    /// The header: the forum mark (the uploaded logo for light backgrounds, else the bundled symbol — the hero card's
    /// image), the forum's name (the page title) with the edition line (the hero kicker), and the sub-nav's links and button.
    /// </summary>
    public ForumLandingHeaderVm LandingHeader(IReadOnlyList<BlockVm> arranged, LandingNavVm? nav)
    {
        var logo = ForumIdentity.Image(s, ForumIdentity.LogoOnLight);
        var href = arranged.OfType<ForumHeroBlock>().Any() ? "#top" : Url(PageKeys.Forum);
        return new ForumLandingHeaderVm(href, logo?.Url ?? ForumAssets.Symbol, logo?.Width ?? ForumAssets.SymbolWidth,
            logo?.Height ?? ForumAssets.SymbolHeight, Title(PageKeys.Forum), Content.Text(L.HeroKicker), nav);
    }

    /// <summary>
    /// The footer: its texts (FooterGroup keys), the forum's contact lines (email — the forum's, else the site's —, the
    /// three phones — a tel: link when dialable with a country code, else plain text —, the address; empty or invalid values left out), the website (a valid https address only) and one quick
    /// link per register tab on the page (<c>#register-{t}</c>) that has a label. The copyright's {year} is the view's.
    /// </summary>
    public ForumLandingFooterVm LandingFooter(IReadOnlyList<BlockVm> arranged)
    {
        var contact = new List<ForumFooterLineVm>();
        if (ForumContactEmail() is { } email) contact.Add(new ForumFooterLineVm(new LText(email, false), "mailto:" + email, true));
        foreach (var key in new[] { ContentKeys.Forum.ContactPhone, L.ContactPhone2, L.ContactPhone3 })
        {
            // A phone the admin's rule accepts (IsPhone) is shown; it is a tel: link only when it is dialable with its
            // country code (ToE164), else plain LTR text. An empty or invalid value is left out.
            var phone = Content.Neutral(key).Trim();
            if (ContactFormats.IsPhone(phone))
                contact.Add(new ForumFooterLineVm(new LText(phone, false), ContactFormats.ToE164(phone) is { } e164 ? "tel:" + e164 : null, true));
        }
        var address = Content.Text(ContentKeys.Forum.ContactAddress);
        if (!address.IsEmpty) contact.Add(new ForumFooterLineVm(address, null, false));
        ForumFooterLineVm? website = null;
        var site = Content.Neutral(ContentKeys.Forum.ContactWebsite).Trim();
        if (Seo.SiteUrl.IsHttpsUrl(site) && SafeHrefAttribute.IsSafe(site) && Uri.TryCreate(site, UriKind.Absolute, out var uri))
        {
            website = new ForumFooterLineVm(new LText(uri.Host, false), site, true);
            contact.Add(website);
        }

        var tabs = arranged.OfType<ForumRegisterBlock>().FirstOrDefault()?.Tabs ?? [];
        var links = tabs.Select(t => (t.Key, Label: Content.Text(L.FooterLink(t.Key)))).Where(t => !t.Label.IsEmpty)
            .Select(t => new LinkVm("#register-" + t.Key, t.Label)).ToList();
        return new ForumLandingFooterVm(Content.Text(L.FooterText), Content.Text(L.FooterContactTitle), contact,
            Content.Text(L.FooterLinksTitle), links, Content.Text(L.FooterCopyright), website);
    }

    // ── Presence (what a #link may target) ──

    private IReadOnlyList<ItemRow> LandingItems(string group, DateTimeOffset now) => s.ItemsOf(group).Where(i => i.VisibleAt(now)).ToList();

    private bool HasLandingContent(string section, DateTimeOffset now) => section switch
    {
        "overview" => s.ItemsOf(C.ForumOverviewPillars).Count > 0 || !Content.Text(L.OverviewText).IsEmpty,
        "program" => s.ItemsOf(C.ForumProgramDays).Count > 0 || s.ItemsOf(C.ForumTracks).Count > 0,
        "exhibit" => LandingItems(C.ForumExhibitCards, now).Count > 0,
        "startups" => s.ItemsOf(C.ForumStartupSteps).Count > 0,
        "tiers" => s.Ecosystem.PackagesOf(Models.SponsorshipUnits.Forum).Count > 0,
        "venues" => LandingItems(C.ForumVenues, now).Count > 0,
        "faq" => s.Faqs.Any(f => f.Scope == Models.FaqScopes.Forum),
        // F13b: the register section is on the page while at least one of its four tabs is switched on.
        "register" => ForumRegisterTabs.All.Any(t => ForumRegisterTabs.IsOn(s, t.Key)),
        _ => false,
    };

    /// <summary>
    /// The anchors whose section is visible (PageSections) and has content; with the register section present, also
    /// <c>register-{t}</c> for every tab switched on (F13b).
    /// </summary>
    private HashSet<string> PresentAnchors(DateTimeOffset now)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (def, visible) in PageSectionRegistry.Layout(s, PageKeys.Forum))
            if (visible && ForumLanding.Anchors.TryGetValue(def.Key, out var anchor) && HasLandingContent(def.Key, now))
                present.Add(anchor);
        if (present.Contains("register"))
            foreach (var tab in ForumRegisterTabs.All.Where(t => ForumRegisterTabs.IsOn(s, t.Key)))
                present.Add("register-" + tab.Key);
        return present;
    }

    // ── Links ──

    /// <summary>
    /// A landing button: <c>{name}_link</c> (rule LandingLink) titled <c>{name}_label</c>. Empty target → no button; a
    /// page key / https address → the C5 rules (unpublished → none, external needs its text); an in-page anchor → only
    /// while its section is on the page, and only with a text.
    /// </summary>
    public LinkVm? LandingLink(string name, IReadOnlySet<string> present) =>
        LandingTarget(Stored(name + "_link"), Content.Text(name + "_label"), present);

    public LinkVm? LandingTarget(string? target, LText label, IReadOnlySet<string> present)
    {
        target = target?.Trim();
        if (string.IsNullOrEmpty(target)) return null;
        if (ForumLanding.IsAnchorLink(target))
        {
            if (label.IsEmpty) return null;
            var anchor = target[1..];
            if (present.Contains(anchor)) return new LinkVm(target, label);
            // F13b: a switched-off register tab falls back to the register section while it shows another tab.
            return ForumLanding.SectionAnchorOf(anchor) is "register" && anchor != "register" && present.Contains("register")
                ? new LinkVm("#register", label) : null;
        }
        if (!ContentKeys.IsLink(target)) return null;
        // A page link keeps the C5 rule: the label in the page language, else the page's own title.
        var own = label.IsFallback ? LText.Empty : label;
        return Resolve(target, own, label);
    }

    // ── Blocks ──

    private LandingHeadVm Head(ContentItemGroup g) =>
        new(g.KickerKey is null ? LText.Empty : Content.Text(g.KickerKey), Content.Text(g.TitleKey), Intro(g));

    private ForumHeroBlock ForumHero(DateTimeOffset now, IReadOnlySet<string> present)
    {
        var chips = new List<HeroChipVm>();
        for (var n = 1; n <= 2; n++)
        {
            var date = Content.Text(L.HeroChipDate(n));
            var place = Content.Text(L.HeroChipPlace(n));
            if (!date.IsEmpty || !place.IsEmpty) chips.Add(new HeroChipVm(date, place));
        }
        var ctas = Enumerable.Range(1, 3).Select(n => LandingLink(L.HeroCta(n), present)).OfType<LinkVm>().ToList();
        var logo = ForumIdentity.Image(s, ForumIdentity.LogoOnLight);
        var name = Title(PageKeys.Forum);
        var alt = logo is null ? LText.Empty : P(logo.AltAr, logo.AltEn);
        return new ForumHeroBlock(Content.Text(L.HeroKicker), Content.Text(L.HeroTagline), chips, ctas, Countdown(now),
            logo?.Url ?? ForumAssets.Symbol, logo?.Width ?? ForumAssets.SymbolWidth, logo?.Height ?? ForumAssets.SymbolHeight,
            alt.IsEmpty ? name : alt);
    }

    /// <summary>The countdown's two instants (null when missing or malformed).</summary>
    public (DateTime? Start, DateTime? End) CountdownInstants() =>
        (CairoTime.ParseStored(Stored(L.CountdownStart)), CairoTime.ParseStored(Stored(L.CountdownEnd)));

    public CountdownVm Countdown(DateTimeOffset now)
    {
        var (start, end) = CountdownInstants();
        var t = ForumLanding.Countdown(start, end, now);
        var on = t.State != CountdownState.Off;
        return new CountdownVm(t.State,
            on ? start!.Value.ToString(CairoTime.StoredFormat, System.Globalization.CultureInfo.InvariantCulture) : null,
            on ? end!.Value.ToString(CairoTime.StoredFormat, System.Globalization.CultureInfo.InvariantCulture) : null,
            on ? CairoTime.IsoWithOffset(start!.Value) : null,
            t.Days, t.Hours, t.Minutes, t.Seconds, Content.Text(L.CountdownLabel), Content.Text(L.CountdownNote),
            Content.Text(L.CountdownLive), Content.Text(L.CountdownAfter));
    }

    private string NavKeyOf(string anchor) => ContentKeys.Landing.NavAnchors.Contains(anchor) ? L.NavLabel(anchor) : "";

    private LText Nav(string anchor) => NavKeyOf(anchor) is { Length: > 0 } key ? Content.Text(key) : LText.Empty;

    private LandingFiguresBlock? LandingFigures(string anchor, string group, LandingFiguresVariant variant, DateTimeOffset now)
    {
        var g = C.Find(group)!;
        var rows = LandingItems(group, now).Select(i => new FigureVm(P(i.TextAr, i.TextEn), P(i.DescriptionAr, i.DescriptionEn))).ToList();
        return rows.Count == 0 ? null : new LandingFiguresBlock(anchor, Head(g), rows, variant) { NavLabel = Nav(anchor) };
    }

    private LandingSplitBlock? LandingSplit(string anchor, string group, LText text, LinkVm? cta, bool alt)
    {
        var g = C.Find(group)!;
        var items = Items(group);
        var paragraphs = Paragraphs(text);
        var head = Head(g);
        if (items.Count == 0 && paragraphs.Count == 0) return null;
        return new LandingSplitBlock(anchor, head, paragraphs, items, cta, alt) { NavLabel = Nav(anchor) };
    }

    private ForumProgramBlock? ForumProgram()
    {
        var days = s.ItemsOf(C.ForumProgramDays).Select(i => new LandingCardVm(P(i.KickerAr, i.KickerEn), P(i.TextAr, i.TextEn),
            Lines(P(i.DescriptionAr, i.DescriptionEn)), P(i.TagAr, i.TagEn), null)).ToList();
        var tracks = s.ItemsOf(C.ForumTracks).Select(i => P(i.TextAr, i.TextEn)).ToList();
        if (days.Count == 0 && tracks.Count == 0) return null;
        return new ForumProgramBlock("program", Head(C.Find(C.ForumProgramDays)!), days, Content.Text(C.Find(C.ForumTracks)!.TitleKey), tracks)
            { NavLabel = Nav("program") };
    }

    private LandingCardsBlock? LandingCards(string anchor, string group, bool venues, DateTimeOffset now, IReadOnlySet<string> present)
    {
        var g = C.Find(group)!;
        var mapLabel = Content.Text(L.VenuesMapLabel);
        var cards = LandingItems(group, now).Select(i =>
        {
            LinkVm? link = null;
            if (g.Has(ItemFields.MapLink))
                link = ContentKeys.IsExternalLink(i.LinkUrl) && !mapLabel.IsEmpty ? new LinkVm(i.LinkUrl!.Trim(), mapLabel, External: true) : null;
            else if (g.Has(ItemFields.ButtonLink))
                link = LandingTarget(i.LinkUrl, P(i.LinkLabelAr, i.LinkLabelEn), present);
            return new LandingCardVm(g.Has(ItemFields.Kicker) ? P(i.KickerAr, i.KickerEn) : LText.Empty, P(i.TextAr, i.TextEn),
                Lines(P(i.DescriptionAr, i.DescriptionEn)), g.Has(ItemFields.Tag) ? P(i.TagAr, i.TagEn) : LText.Empty, link)
            {
                Locality = g.Has(ItemFields.Address) ? P(i.LocalityAr, i.LocalityEn) : LText.Empty,
                Country = g.Has(ItemFields.Address) ? Infrastructure.Content.ContactFormats.CountryCode(i.CountryCode) : null,
            };
        }).ToList();
        return cards.Count == 0 ? null : new LandingCardsBlock(anchor, Head(g), cards, venues) { NavLabel = Nav(anchor) };
    }

    private ForumTiersBlock? ForumTiers(IReadOnlySet<string> present)
    {
        var tiers = s.Ecosystem.PackagesOf(Models.SponsorshipUnits.Forum).Select(p => new TierVm(P(p.TitleAr, p.TitleEn),
            P(p.BadgeAr, p.BadgeEn), Models.PackageTones.IsValid(p.Tone) ? p.Tone : null, Lines(P(p.BenefitsAr, p.BenefitsEn)))).ToList();
        if (tiers.Count == 0) return null;
        return new ForumTiersBlock("partners", new LandingHeadVm(Content.Text(L.TiersKicker), Content.Text(L.TiersTitle), Content.Text(L.TiersText)),
            tiers, LandingLink(L.TiersCta, present), Content.Text(L.TiersNote)) { NavLabel = Nav("partners") };
    }

    // ── F13b: the register section (four forms) ──

    /// <summary>
    /// The register section: the tabs switched on (attend, exhibit, partner, startup), each with its form and its own option
    /// lists from the snapshot (active rows, admin order). Null when no tab is on (the section is not rendered).
    /// </summary>
    public ForumRegisterBlock? ForumRegister()
    {
        var tabs = new List<ForumTabVm>(4);
        foreach (var tab in ForumRegisterTabs.All.Where(t => ForumRegisterTabs.IsOn(s, t.Key)))
        {
            LText T(string part) => Content.Text(ContentKeys.Register.Key(tab.Key, part));
            IReadOnlyList<ChoiceVm> Choices(string group) => s.ItemsOf(group).Select(i => new ChoiceVm(i.Id, P(i.TextAr, i.TextEn))).ToList();
            var action = CultureUrls.Form(tab.FormName, English);
            var (consent, submit) = (T("consent"), T("submit"));
            ForumFormVm form = tab.Key switch
            {
                ForumRegisterTabs.Attend => new ForumAttendFormVm(action, tab.IdPrefix, consent, submit,
                    Choices(C.ForumAttendRoles), Choices(C.ForumAttendDays)),
                ForumRegisterTabs.Exhibit => new ForumExhibitFormVm(action, tab.IdPrefix, consent, submit,
                    Choices(C.ForumExhibitSectors), Choices(C.ForumBoothTypes)),
                ForumRegisterTabs.Partner => new ForumPartnerFormVm(action, tab.IdPrefix, consent, submit, Choices(C.ForumPartnerTypes)),
                _ => new ForumStartupFormVm(action, tab.IdPrefix, consent, submit,
                    Choices(C.ForumStartupSectors), Choices(C.ForumStartupStages)),
            };
            form = form with { Privacy = PrivacyLink(), PrivacyTitle = Title(PageKeys.Privacy) };
            tabs.Add(new ForumTabVm(tab.Key, T("tab"), T("title"), T("intro"), T("foot"), form));
        }
        if (tabs.Count == 0) return null;
        var head = new LandingHeadVm(Content.Text(ContentKeys.Register.Kicker), Content.Text(ContentKeys.Register.Title),
            Content.Text(ContentKeys.Register.Text));
        return new ForumRegisterBlock(head, Content.Text(ContentKeys.Register.TablistLabel), tabs, ForumContactEmail());
    }

    /// <summary>The forum's email when set and valid, else the site's contact email when valid, else null.</summary>
    public string? ForumContactEmail()
    {
        foreach (var key in new[] { L.ContactEmail, "contact_email" })
            if (Content.Neutral(key).Trim() is { Length: > 0 } email && ContactFormats.IsEmail(email)) return email;
        return null;
    }

    private LandingFaqBlock? LandingFaq()
    {
        var faqs = Faqs(Models.FaqScopes.Forum);
        return faqs.Count == 0 ? null
            : new LandingFaqBlock("faq", new LandingHeadVm(Content.Text(L.FaqKicker), Content.Text(L.FaqTitle), LText.Empty), faqs)
                { NavLabel = Nav("faq") };
    }

    private ForumFinalCtaBlock? FinalCta(IReadOnlyList<LinkVm> buttons)
    {
        var title = Content.Text(L.FinalTitle);
        var text = Content.Text(L.FinalText);
        return title.IsEmpty && text.IsEmpty && buttons.Count == 0 ? null : new ForumFinalCtaBlock(title, text, buttons);
    }

    /// <summary>The forum's extra contact lines (F13a: email, two more phones) — empty values are not shown.</summary>
    private IEnumerable<FactVm> ForumContactExtras(LText phoneLabel, LText emailLabel)
    {
        var email = Content.Neutral(L.ContactEmail).Trim();
        if (ContactFormats.IsEmail(email))
            yield return new FactVm("mail", emailLabel, new LText(email, false), "mailto:" + email);
        foreach (var key in new[] { L.ContactPhone2, L.ContactPhone3 })
        {
            var phone = Content.Neutral(key).Trim();
            if (phone.Length > 0)
                yield return new FactVm("phone", phoneLabel, new LText(phone, false), ContactFormats.ToE164(phone) is { } e164 ? "tel:" + e164 : null);
        }
    }
}
