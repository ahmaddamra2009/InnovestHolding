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
            ("logos", ForumLogos()),
            ("stats", LandingFigures("stats", C.ForumStats, LandingFiguresVariant.Strip, now)),
            ("overview", LandingSplit("about", C.ForumOverviewPillars, Content.Text(L.OverviewText), null, false)),
            ("past_editions", ForumEditions()),
            ("tiktok", ForumTiktok(present)),
            ("angel", LandingFigures("angel", C.ForumAngelFigures, LandingFiguresVariant.Feature, now)),
            ("program", ForumProgram()),
            ("dates", LandingFigures("dates", C.ForumKeyDates, LandingFiguresVariant.Dates, now)),
            ("packages", ForumPackages(present)),
            ("exhibit", LandingCards("exhibit", C.ForumExhibitCards, false, now, present)),
            ("startups", Competition(now, present)),
            ("tiers", ForumTiers(present)),
            ("register", ForumRegister(now)),
            ("venues", LandingCards("venues", C.ForumVenues, true, now, present)),
            ("volunteer", ForumVolunteer()),
            ("faq", LandingFaq()),
            ("final_cta", FinalCta(ctas)),
            ("sticky_cta", ctas.Count == 0 ? null : new ForumStickyBlock(ctas[0], ctas.Count > 1 ? ctas[1] : null)),
        ];
    }

    /// <summary>The header's links: the active rows of <see cref="C.ForumNavLinks"/> in the admin's order, each by the
    /// rules of <see cref="LandingTarget"/> (a link to a section that is not on the page at <paramref name="now"/> is left
    /// out); then «سجّل الآن» → #register when the register section is on the page, else the hero's first button.</summary>
    public LandingNavVm? LandingNav(IReadOnlyList<BlockVm> arranged, DateTimeOffset now)
    {
        var present = PresentAnchors(now);
        var links = s.ItemsOf(C.ForumNavLinks).Select(i => LandingTarget(i.LinkUrl, P(i.TextAr, i.TextEn), present)).OfType<LinkVm>().ToList();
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
        // F19: the volunteers card and the editions' videos, while they are on the page.
        var volunteer = Content.Text(L.FooterLinkVolunteer);
        if (!volunteer.IsEmpty && arranged.OfType<ForumVolunteerBlock>().Any()) links.Add(new LinkVm("#volunteer", volunteer));
        var videos = Content.Text(L.FooterLinkVideos);
        if (!videos.IsEmpty && arranged.OfType<ForumEditionsBlock>().FirstOrDefault()?.Videos.Count > 0) links.Add(new LinkVm("#videos", videos));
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
        "past_editions" => LandingImages(C.ForumGallery).Any() || LandingImages(C.ForumVideos).Any(),
        "packages" => s.ItemsOf(C.ForumPackages).Count > 0,
        "volunteer" => !Content.Text(L.VolunteerTitle).IsEmpty,
        "tiktok" => LandingImages(C.ForumTiktok).Any(),
        "tiers" => s.Ecosystem.PackagesOf(Models.SponsorshipUnits.Forum).Count > 0,
        "venues" => LandingItems(C.ForumVenues, now).Count > 0,
        "faq" => s.Faqs.Any(f => f.Scope == Models.FaqScopes.Forum),
        // F13b: the register section is on the page while at least one of its tabs is switched on.
        "register" => ForumRegisterTabs.All.Any(t => ForumRegisterTabs.IsOn(s, t.Key)),
        _ => false,
    };

    /// <summary>
    /// The anchors whose section is visible (PageSections) and has content; with the register section present, also
    /// <c>register-{t}</c> for every tab switched on (F13b).
    /// </summary>
    private IReadOnlySet<string> PresentAnchors(DateTimeOffset now)
    {
        // Built once per request: the blocks and the header's links ask for the same instant (PublicControllerBase.Page).
        if (_present is { } cached && cached.At == now) return cached.Anchors;
        var present = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (def, visible) in PageSectionRegistry.Layout(s, PageKeys.Forum))
            if (visible && ForumLanding.Anchors.TryGetValue(def.Key, out var anchor) && HasLandingContent(def.Key, now))
                present.Add(anchor);
        if (present.Contains("register"))
            foreach (var tab in ForumRegisterTabs.All.Where(t => ForumRegisterTabs.IsOn(s, t.Key)))
                present.Add("register-" + tab.Key);
        // F19: the videos heading inside the previous editions.
        if (present.Contains("editions") && LandingImages(C.ForumVideos).Any()) present.Add("videos");
        _present = (now, present);
        return present;
    }

    private (DateTimeOffset At, HashSet<string> Anchors)? _present;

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

    /// <summary>
    /// The hero. F19: its chips are the active rows of <see cref="C.ForumHeroChips"/> (text = the bold date line, kicker =
    /// the place; a chip empty in the page language is left out) and its buttons the active rows of
    /// <see cref="C.ForumHeroButtons"/> (text + target, the rules of <see cref="LandingTarget"/>), both in the admin's order.
    /// The final band repeats the buttons and the mobile bar takes the first two.
    /// </summary>
    private ForumHeroBlock ForumHero(DateTimeOffset now, IReadOnlySet<string> present)
    {
        var chips = s.ItemsOf(C.ForumHeroChips).Select(i => new HeroChipVm(P(i.TextAr, i.TextEn), P(i.KickerAr, i.KickerEn)))
            .Where(c => !c.Date.IsEmpty || !c.Place.IsEmpty).ToList();
        var ctas = s.ItemsOf(C.ForumHeroButtons).Select(i => LandingTarget(i.LinkUrl, P(i.TextAr, i.TextEn), present)).OfType<LinkVm>().ToList();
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

    private LandingFiguresBlock? LandingFigures(string anchor, string group, LandingFiguresVariant variant, DateTimeOffset now)
    {
        var g = C.Find(group)!;
        var rows = LandingItems(group, now).Select(i => new FigureVm(P(i.TextAr, i.TextEn), P(i.DescriptionAr, i.DescriptionEn))).ToList();
        return rows.Count == 0 ? null : new LandingFiguresBlock(anchor, Head(g), rows, variant);
    }

    private LandingSplitBlock? LandingSplit(string anchor, string group, LText text, LinkVm? cta, bool alt)
    {
        var g = C.Find(group)!;
        var items = Items(group);
        var paragraphs = Paragraphs(text);
        var head = Head(g);
        if (items.Count == 0 && paragraphs.Count == 0) return null;
        return new LandingSplitBlock(anchor, head, paragraphs, items, cta, alt);
    }

    private ForumProgramBlock? ForumProgram()
    {
        var days = s.ItemsOf(C.ForumProgramDays).Select(i => new LandingCardVm(P(i.KickerAr, i.KickerEn), P(i.TextAr, i.TextEn),
            Lines(P(i.DescriptionAr, i.DescriptionEn)), P(i.TagAr, i.TagEn), null)).ToList();
        var tracks = s.ItemsOf(C.ForumTracks).Select(i => P(i.TextAr, i.TextEn)).ToList();
        if (days.Count == 0 && tracks.Count == 0) return null;
        return new ForumProgramBlock("program", Head(C.Find(C.ForumProgramDays)!), days, Content.Text(C.Find(C.ForumTracks)!.TitleKey), tracks);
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
        return cards.Count == 0 ? null : new LandingCardsBlock(anchor, Head(g), cards, venues);
    }

    private ForumTiersBlock? ForumTiers(IReadOnlySet<string> present)
    {
        var tiers = s.Ecosystem.PackagesOf(Models.SponsorshipUnits.Forum).Select(p => new TierVm(P(p.TitleAr, p.TitleEn),
            P(p.BadgeAr, p.BadgeEn), Models.PackageTones.IsValid(p.Tone) ? p.Tone : null, Lines(P(p.BenefitsAr, p.BenefitsEn)))).ToList();
        if (tiers.Count == 0) return null;
        return new ForumTiersBlock("partners", new LandingHeadVm(Content.Text(L.TiersKicker), Content.Text(L.TiersTitle), Content.Text(L.TiersText)),
            tiers, LandingLink(L.TiersCta, present), Content.Text(L.TiersNote));
    }

    // ── F13b: the register section (five forms since F19: + the package price request) ──

    /// <summary>
    /// The register section: the tabs switched on (attend, package, exhibit, partner, startup), each with its form and its own
    /// option lists from the snapshot (active rows, admin order). F19: a tab whose closing moment has passed at
    /// <paramref name="now"/> stays, showing its closed sentence instead of the form. Null when no tab is on.
    /// </summary>
    public ForumRegisterBlock? ForumRegister(DateTimeOffset now)
    {
        var tabs = new List<ForumTabVm>(ForumRegisterTabs.All.Count);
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
                ForumRegisterTabs.Package => new ForumPackageFormVm(action, tab.IdPrefix, consent, submit, PackageChoices()),
                ForumRegisterTabs.Exhibit => new ForumExhibitFormVm(action, tab.IdPrefix, consent, submit,
                    Choices(C.ForumExhibitSectors), Choices(C.ForumBoothTypes)),
                ForumRegisterTabs.Partner => new ForumPartnerFormVm(action, tab.IdPrefix, consent, submit, Choices(C.ForumPartnerTypes)),
                _ => new ForumStartupFormVm(action, tab.IdPrefix, consent, submit,
                    Choices(C.ForumStartupSectors), Choices(C.ForumStartupStages)),
            };
            form = form with { Privacy = PrivacyLink(), PrivacyTitle = Title(PageKeys.Privacy),
                Labels = ForumFieldLabels.Custom(s.Content, tab.Key, English),
                PhonePlaceholder = Placeholder(ContentKeys.Register.PhonePlaceholder), UrlPlaceholder = Placeholder(ContentKeys.Register.UrlPlaceholder) };
            LText? closed = ForumRegisterTabs.IsOpenAt(s.Content, tab.Key, now) ? null : T("closed");
            tabs.Add(new ForumTabVm(tab.Key, T("tab"), T("title"), T("intro"), T("foot"), form, closed));
        }
        if (tabs.Count == 0) return null;
        var head = new LandingHeadVm(Content.Text(ContentKeys.Register.Kicker), Content.Text(ContentKeys.Register.Title),
            Content.Text(ContentKeys.Register.Text));
        return new ForumRegisterBlock(head, Content.Text(ContentKeys.Register.TablistLabel), tabs, ForumContactEmail());
    }

    /// <summary>F19: a register field's example — the stored value, else the key's registry default.</summary>
    private string Placeholder(string key) =>
        Content.Neutral(key).Trim() is { Length: > 0 } stored ? stored : ContentKeys.Find(key)!.Default!;

    /// <summary>F19: the package form's choices — each package's form name (Kicker), else its card title.</summary>
    private IReadOnlyList<ChoiceVm> PackageChoices() =>
        s.ItemsOf(C.ForumPackages).Select(i => new ChoiceVm(i.Id,
            string.IsNullOrWhiteSpace(i.KickerAr) ? P(i.TextAr, i.TextEn) : P(i.KickerAr, i.KickerEn))).ToList();

    // ── F19: the second landing's blocks ──

    /// <summary>The row's image: its upload when the stored key and format are valid, else its bundled file when that is
    /// listed in <see cref="ForumLandingAssets"/>; else null (the row is not shown).</summary>
    private static LandingImageVm? ImageOf(ItemRow i)
    {
        if (i.Image is { } m && Media.MediaStore.KeyPattern().IsMatch(m.FileKey) && Media.ImageInspector.FromName(m.Format) is not null
            && m.Width > 0 && m.Height > 0)
            return new LandingImageVm(m.Url, m.Width, m.Height, false);
        return ForumLandingAssets.Size(i.ImagePath) is { } size ? new LandingImageVm(i.ImagePath!, size.Width, size.Height, true) : null;
    }

    /// <summary>The rows of an image list that have an image to show.</summary>
    private IEnumerable<(ItemRow Row, LandingImageVm Image)> LandingImages(string group) =>
        s.ItemsOf(group).Select(i => (Row: i, Image: ImageOf(i))).Where(x => x.Image is not null).Select(x => (x.Row, x.Image!));

    /// <summary>A video address the page may link to (https, SafeHref), else null.</summary>
    private static string? VideoUrl(string? url)
    {
        url = url?.Trim();
        return ContentKeys.IsExternalLink(url) ? url : null;
    }

    private ForumLogosBlock? ForumLogos()
    {
        var logos = LandingImages(C.ForumLogos).Select(x => new LandingLogoVm(x.Image, P(x.Row.TextAr, x.Row.TextEn))).ToList();
        return logos.Count == 0 ? null : new ForumLogosBlock(Content.Text(C.Find(C.ForumLogos)!.TitleKey), logos);
    }

    private ForumEditionsBlock? ForumEditions()
    {
        var photos = LandingImages(C.ForumGallery)
            .Select(x => new LandingPhotoVm(x.Image, P(x.Row.TextAr, x.Row.TextEn), x.Row.Variant == C.Wide)).ToList();
        var videos = LandingImages(C.ForumVideos).Select(x => new LandingVideoVm(x.Image, P(x.Row.KickerAr, x.Row.KickerEn),
            P(x.Row.TextAr, x.Row.TextEn), VideoUrl(x.Row.LinkUrl), x.Row.Variant == C.Tall)).ToList();
        if (photos.Count == 0 && videos.Count == 0) return null;
        return new ForumEditionsBlock(Head(C.Find(C.ForumGallery)!), photos, Content.Text(C.Find(C.ForumVideos)!.TitleKey), videos);
    }

    private ForumTiktokBlock? ForumTiktok(IReadOnlySet<string> present)
    {
        var videos = LandingImages(C.ForumTiktok).Select(x => new LandingVideoVm(x.Image, LText.Empty, P(x.Row.TextAr, x.Row.TextEn),
            VideoUrl(x.Row.LinkUrl), true)).ToList();
        return videos.Count == 0 ? null : new ForumTiktokBlock(Head(C.Find(C.ForumTiktok)!), LandingLink(L.TiktokCta, present), videos);
    }

    private ForumPackagesBlock? ForumPackages(IReadOnlySet<string> present)
    {
        var g = C.Find(C.ForumPackages)!;
        var button = LandingTarget("#register-package", Content.Text(L.PackagesCtaLabel), present);
        var cards = s.ItemsOf(C.ForumPackages).Select(i => new PackageCardVm(i.Id, P(i.TagAr, i.TagEn), P(i.TextAr, i.TextEn),
            Lines(P(i.DescriptionAr, i.DescriptionEn)), g.VariantOf(i.Variant) ?? "", button)).ToList();
        return cards.Count == 0 ? null : new ForumPackagesBlock(Head(g), cards);
    }

    /// <summary>The competition (startups split) with its deadline box and, once the startup form has closed, the
    /// button's closed text.</summary>
    private LandingSplitBlock? Competition(DateTimeOffset now, IReadOnlySet<string> present)
    {
        var block = LandingSplit("startups", C.ForumStartupSteps, LText.Empty, LandingLink(L.StartupsCta, present), true);
        if (block is null) return null;
        var closed = ForumRegisterTabs.IsOn(s, ForumRegisterTabs.Startup) && !ForumRegisterTabs.IsOpenAt(s.Content, ForumRegisterTabs.Startup, now);
        return block with
        {
            DeadlineLabel = Content.Text(L.StartupsDeadlineLabel),
            Deadline = Content.Text(L.StartupsDeadline),
            ClosedLabel = closed && block.Cta is { Href: "#register-startup" or "#register" } ? Content.Text(L.StartupsClosedLabel) : null,
        };
    }

    private ForumVolunteerBlock? ForumVolunteer()
    {
        var title = Content.Text(L.VolunteerTitle);
        if (title.IsEmpty) return null;
        var link = Content.Neutral(L.VolunteerLink).Trim();
        var open = Content.Neutral(L.VolunteerOn).Trim() == ContentKeys.Register.On && ContentKeys.IsExternalLink(link);
        return new ForumVolunteerBlock(title, Content.Text(L.VolunteerText), open, open ? link : null,
            Content.Text(open ? L.VolunteerLabel : L.VolunteerClosedLabel));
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
            : new LandingFaqBlock("faq", new LandingHeadVm(Content.Text(L.FaqKicker), Content.Text(L.FaqTitle), LText.Empty), faqs);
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
