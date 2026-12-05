using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Models;
using InnovestHolding.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using C = InnovestHolding.Infrastructure.Content.ContentItemGroups;

namespace InnovestHolding.Controllers.Admin;

/// <summary>
/// Show/hide and order the sections of a public page (PageSections; Infrastructure/Site/PageSectionRegistry), plus the
/// home/Forum counts. The id is a page key that has sections (anything else → 404); a section key outside the page's
/// registry → 404; hiding a section that cannot be hidden, or moving a fixed one → 400. Every action is a plain POST
/// form (global antiforgery) that redirects back (PRG); the site cache is invalidated by the save interceptor.
/// </summary>
public class PageSectionsController(AppDbContext db, ISiteContentCache cache) : AdminControllerBase
{
    private const string IndexView = "~/Views/Admin/PageSections/Index.cshtml";

    [HttpGet]
    public async Task<IActionResult> Index(string? id)
    {
        var key = string.IsNullOrEmpty(id) ? PageKeys.Home : id;
        if (PageSectionRegistry.Of(key).Count == 0) return NotFound();
        return View(IndexView, await LoadCardAsync(db, cache, key, HttpContext.RequestAborted));
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(string? id, string? section, string? from)
    {
        if (Def(id, section) is not { } def) return NotFound();
        if (!def.CanHide) return BadRequest();
        var rows = await RowsAsync(id!);
        var row = rows.Single(r => r.SectionKey == def.Key);
        // Visible as the page renders it (registry rows only; a fixed section is always visible): the card's rule.
        if (row.IsVisible && rows.Count(r => PageSectionRegistry.Find(id!, r.SectionKey) is { } d && (r.IsVisible || !d.CanHide)) <= 1)
        {
            TempData["Error"] = L(MessageKeys.AdminSections.LastVisible);
            return Back(id!, def.Key, from);
        }
        row.IsVisible = !row.IsVisible;
        row.UpdatedAt = DateTime.UtcNow;
        await PageStamps.TouchAsync(db, id!); // F13a: the page's sitemap lastmod follows its layout
        await db.SaveChangesAsync();
        TempData["Success"] = L(row.IsVisible ? MessageKeys.AdminSections.Shown : MessageKeys.AdminSections.Hidden, def.Label);
        return Back(id!, def.Key, from);
    }

    [HttpPost]
    public async Task<IActionResult> Move(string? id, string? section, int direction, string? from)
    {
        if (Def(id, section) is not { } def || direction is not (-1 or 1)) return NotFound();
        if (!def.Movable) return BadRequest();
        var rows = await RowsAsync(id!);
        var movable = PageSectionRegistry.Of(id!).Where(d => d.Movable).Select(d => d.Key).ToList();
        var rowId = rows.Single(r => r.SectionKey == def.Key).Id;
        await PageStamps.TouchAsync(db, id!); // saved by MoveAsync's SaveChanges (same scoped context)
        var result = await MoveAsync(db.PageSections.Where(r => r.PageKey == id && movable.Contains(r.SectionKey)), rowId, direction);
        if (result is null) return NotFound();
        TempData["Success"] = L(MessageKeys.AdminSections.Moved, def.Label, result.Position, result.Count);
        return Back(id!, def.Key, from);
    }

    /// <summary>Sets one of the counts of <see cref="PageSectionRegistry.Limits"/> (an invalid value changes nothing).</summary>
    [HttpPost]
    public async Task<IActionResult> SetLimit(string? key, string? value, string? from)
    {
        if (PageSectionRegistry.FindLimit(key) is not { } limit) return NotFound();
        if (PageSectionRegistry.ParseLimit(limit, value) is not { } n)
        {
            TempData["Error"] = L(MessageKeys.AdminSections.LimitInvalid, limit.Label, limit.Max);
            return Back(limit.Page, limit.Section, from);
        }
        var row = await db.SiteContents.FirstOrDefaultAsync(s => s.SectionKey == limit.Key);
        if (row is null)
        {
            row = new SiteContent { SectionKey = limit.Key };
            db.SiteContents.Add(row);
        }
        row.ContentAr = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        row.ContentEn = null;
        row.UpdatedAt = DateTime.UtcNow;
        await PageStamps.TouchAsync(db, limit.Page);
        await db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.ContentSaved);
        return Back(limit.Page, limit.Section, from);
    }

    private static SectionDef? Def(string? page, string? section) =>
        page is null ? null : PageSectionRegistry.Find(page, section);

    /// <summary>The <c>from</c> value the card posts when it is embedded in Pages/Edit.</summary>
    public const string EmbeddedFrom = "pages";

    /// <summary>Back to the screen the card was on: Pages/Edit when it posted <c>from=pages</c> (QA C5-4), else this
    /// screen. Only the literal "pages" is honoured and the page is a registry key, so this is never an open redirect.</summary>
    private IActionResult Back(string page, string section, string? from = null) =>
        Redirect(from == EmbeddedFrom
            ? $"/Admin/Pages/Edit/{page}#section-{section}"
            : $"/Admin/PageSections/Index/{page}#section-{section}");

    /// <summary>The page's rows, tracked; a registry section without a row (not possible after AddAdminControl) gets one.</summary>
    private async Task<List<PageSection>> RowsAsync(string page)
    {
        var rows = await db.PageSections.Where(r => r.PageKey == page).ToListAsync();
        var missing = PageSectionRegistry.Of(page).Where(d => !rows.Exists(r => r.SectionKey == d.Key)).ToList();
        if (missing.Count == 0) return rows;
        var next = rows.Count == 0 ? 0 : rows.Max(r => r.SortOrder);
        foreach (var d in missing)
        {
            var row = new PageSection { PageKey = page, SectionKey = d.Key, IsVisible = true, SortOrder = next += 10 };
            db.PageSections.Add(row);
            rows.Add(row);
        }
        await db.SaveChangesAsync();
        return rows;
    }

    /// <summary>
    /// The card of one page (also embedded by Pages/Edit, «كتل الصفحة»): its sections in render order with the admin's
    /// switch, how much content each has on the live site and the counts edited here.
    /// </summary>
    public static async Task<PageSectionsCardVm> LoadCardAsync(AppDbContext db, ISiteContentCache cache, string pageKey, CancellationToken ct,
        bool embedded = false)
    {
        var snapshot = await cache.GetAsync(ct);
        var content = await db.SiteContents.AsNoTracking()
            .Where(s => PageSectionRegistry.Limits.Select(l => l.Key).Contains(s.SectionKey))
            .ToDictionaryAsync(s => s.SectionKey, s => s.ContentAr, ct);
        // The live switches (not the cached ones: the screen shows exactly what is stored).
        var stored = await db.PageSections.AsNoTracking().Where(r => r.PageKey == pageKey)
            .OrderBy(r => r.SortOrder).ThenBy(r => r.Id)
            .Select(r => new SectionRow(r.SectionKey, r.IsVisible, r.SortOrder)).ToListAsync(ct);
        var live = snapshot with
        {
            SectionData = new Dictionary<string, IReadOnlyList<SectionRow>>(StringComparer.Ordinal) { [pageKey] = stored },
        };
        // Fixed sections first (they never move: e.g. the hero figures), then the movable ones in render order.
        var layout = PageSectionRegistry.Layout(live, pageKey).OrderBy(x => x.Def.Movable).ToList();
        var movable = layout.Where(x => x.Def.Movable).Select(x => x.Def.Key).ToList();
        var rows = layout.Select(x =>
        {
            var limit = PageSectionRegistry.Limits.FirstOrDefault(l => l.Page == pageKey && l.Section == x.Def.Key);
            return new PageSectionRowVm(x.Def, x.Visible, ContentCount(snapshot, pageKey, x.Def.Key),
                x.Def.Movable ? movable.IndexOf(x.Def.Key) + 1 : 0, movable.Count,
                limit, limit is null ? null : PageSectionRegistry.ParseLimit(limit, content.GetValueOrDefault(limit.Key)) ?? limit.Default);
        }).ToList();
        var title = snapshot.Page(pageKey)?.TitleAr ?? pageKey;
        return new PageSectionsCardVm(pageKey, title, SiteRoutes.PathFor(SiteRoutes.Get(pageKey), false), rows, embedded);
    }

    /// <summary>
    /// How many items a section has on the live site (null = not a list: always has content). 0 = the section is
    /// hidden automatically whatever its switch.
    /// </summary>
    internal static int? ContentCount(SiteSnapshot s, string page, string section)
    {
        var v = new SiteViews(s, false);
        int Items(string group) => s.ItemsOf(group).Count;
        return (page, section) switch
        {
            // F13a: the forum landing's sections (the counts of SiteViews.HasLandingContent's lists; null = not a list).
            (PageKeys.Forum, "hero" or "final_cta" or "sticky_cta") => null,
            (PageKeys.Forum, "stats") => Items(C.ForumStats),
            // The overview shows with its text alone: no pillars but a text = "not a list".
            (PageKeys.Forum, "overview") => Items(C.ForumOverviewPillars) == 0 && !v.Content.Text(ContentKeys.Landing.OverviewText).IsEmpty
                ? null : Items(C.ForumOverviewPillars),
            (PageKeys.Forum, "angel") => Items(C.ForumAngelFigures),
            (PageKeys.Forum, "program") => Items(C.ForumProgramDays) + Items(C.ForumTracks),
            (PageKeys.Forum, "dates") => Items(C.ForumKeyDates),
            (PageKeys.Forum, "exhibit") => Items(C.ForumExhibitCards),
            (PageKeys.Forum, "startups") => Items(C.ForumStartupSteps),
            (PageKeys.Forum, "tiers") => s.Ecosystem.PackagesOf(SponsorshipUnits.Forum).Count,
            (PageKeys.Forum, "venues") => Items(C.ForumVenues),
            // F13b: the register section shows the tabs switched on (0 → not rendered).
            (PageKeys.Forum, "register") => Infrastructure.Forms.ForumRegisterTabs.All.Count(t => Infrastructure.Forms.ForumRegisterTabs.IsOn(s, t.Key)),
            (PageKeys.Forum, "faq") => s.Faqs.Count(f => f.Scope == FaqScopes.Forum),
            (_, "hero_stats" or "stats") => s.Stats.Count,
            (PageKeys.Home, "ecosystem") or (PageKeys.Ecosystem, "units") => v.Cards(PageKeys.Ecosystem, false).Count,
            (_, "units") => v.Cards(page, false).Count,
            (PageKeys.Home, "platforms") or (PageKeys.Ecosystem, "services") => s.Platforms.Count,
            (PageKeys.Home or PageKeys.Forum, "events") => s.Events.Count,
            (PageKeys.Home, "news") => s.News.Count,
            (PageKeys.Home, "partners") => s.Partners.Count(p => p.ShowOnHome),
            (_, "faq") => s.Faqs.Count(f => f.Scope == FaqScopes.General),
            (PageKeys.About, "values") => Items(C.Values),
            (PageKeys.About, "why") => Items(C.WhyPoints),
            // F10: the forum page's own lists (its «sectors» are forum_sectors, not the company list).
            (PageKeys.Forum, "sectors") => Items(C.ForumSectors),
            (PageKeys.Forum, "figures") => Items(C.ForumFigures),
            (PageKeys.Forum, "audiences") => Items(C.ForumAudiences),
            (PageKeys.Forum, "pillars") => Items(C.ForumPillars),
            (PageKeys.Forum, "goals") => Items(C.ForumGoals),
            (_, "sectors") => Items(C.Sectors),
            (PageKeys.About, "partners_in_success") => Items(C.PartnersInSuccess),
            (PageKeys.About, "founder") => string.IsNullOrWhiteSpace(s.Content.GetValueOrDefault("founder_message")?.Ar) ? 0 : null,
            (PageKeys.Ecosystem, "pillars") => Items(C.EcosystemPillars),
            (PageKeys.Ecosystem, "programs") => Items(C.Programs),
            (PageKeys.Ecosystem, "government") => Items(C.GovernmentServices),
            (PageKeys.Ecosystem, "universities") => Items(C.UniversityServices),
            (PageKeys.Forum, "components") => Items(C.ForumComponents),
            (_, "investor_services") => Items(C.InvestorServices),
            (PageKeys.Network, "steps") => Items(C.NetworkSteps),
            (PageKeys.NetworkStartups, "startup_services") => Items(C.StartupServices),
            (PageKeys.ForumPartners, "partner_types") => Items(C.PartnerTypes),
            (PageKeys.ForumPartners, "packages") => s.Ecosystem.PackagesOf(SponsorshipUnits.Forum).Count,
            (PageKeys.TvSponsorship, "packages") => s.Ecosystem.PackagesOf(SponsorshipUnits.Tv).Count,
            _ => null,
        };
    }
}
