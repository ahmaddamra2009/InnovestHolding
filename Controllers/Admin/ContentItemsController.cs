using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Models;
using InnovestHolding.ViewModels.Admin;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Controllers.Admin;

/// <summary>
/// The bilingual lists shown on the pages (values, sectors, services of a unit…), one group at a time. Only groups of
/// the registry (Infrastructure/Content/ContentItemGroups) and icons of the whitelist (Icons) are accepted.
/// </summary>
public class ContentItemsController(AppDbContext db) : AdminControllerBase
{
    public async Task<IActionResult> Index(string? group)
    {
        var g = ContentItemGroups.Find(group) ?? ContentItemGroups.All[0];
        var items = await db.ContentItems.AsNoTracking().Where(i => i.Group == g.Key)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync();
        var counts = await db.ContentItems.AsNoTracking().GroupBy(i => i.Group)
            .Select(x => new { x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        return View("~/Views/Admin/ContentItems/Index.cshtml", new ContentItemsVm(g, items, counts));
    }

    [HttpPost]
    public async Task<IActionResult> Create(ContentItemInput input)
    {
        var g = Validate(input);
        if (!ModelState.IsValid || g is null) return Back(g);

        var max = await db.ContentItems.Where(i => i.Group == g.Key).MaxAsync(i => (int?)i.SortOrder) ?? 0;
        var row = new ContentItem
        {
            Group = g.Key,
            TextAr = input.TextAr!.Trim(),
            TextEn = Optional(input.TextEn),
            DescriptionAr = g.UsesDescription ? Optional(input.DescriptionAr) : null,
            DescriptionEn = g.UsesDescription ? Optional(input.DescriptionEn) : null,
            IconKey = Optional(input.IconKey),
            SortOrder = max + 1,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        ApplyFields(g, input, row);
        db.ContentItems.Add(row);
        await TouchAsync(g);
        await db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.ItemAdded);
        return Back(g);
    }

    [HttpPost]
    public async Task<IActionResult> Update(ContentItemUpdateInput input)
    {
        var g = Validate(input);
        if (!ModelState.IsValid || g is null) return Back(g);

        // The row must belong to the posted group (no moving rows between groups by tampering).
        var item = await db.ContentItems.FirstOrDefaultAsync(i => i.Id == input.Id && i.Group == g.Key);
        if (item is null) return NotFound();

        item.TextAr = input.TextAr!.Trim();
        item.TextEn = Optional(input.TextEn);
        item.DescriptionAr = g.UsesDescription ? Optional(input.DescriptionAr) : item.DescriptionAr;
        item.DescriptionEn = g.UsesDescription ? Optional(input.DescriptionEn) : item.DescriptionEn;
        item.IconKey = Optional(input.IconKey);
        item.SortOrder = input.SortOrder;
        item.IsActive = input.IsActive;
        ApplyFields(g, input, item);
        await TouchAsync(g);
        await db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.ItemUpdated);
        return Back(g);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.ContentItems.FindAsync(id);
        if (item is null) return RedirectToAction(nameof(Index));
        // A sector that an investment opportunity points to stays (the FK refuses it too): deactivate it instead.
        if (await db.InvestmentOpportunities.AnyAsync(o => o.SectorItemId == id))
        {
            TempData["Error"] = L(MessageKeys.Admin.SectorInUse);
            return Back(ContentItemGroups.Find(item.Group));
        }
        db.ContentItems.Remove(item);
        await TouchAsync(ContentItemGroups.Find(item.Group));
        await db.SaveChangesAsync();
        TempData["Success"] = L(MessageKeys.Admin.ItemDeleted);
        return Back(ContentItemGroups.Find(item.Group));
    }

    private ContentItemGroup? Validate(ContentItemInput input)
    {
        var g = ContentItemGroups.Find(input.Group);
        if (g is null) ModelState.AddModelError(nameof(input.Group), L(MessageKeys.InvalidValueNoField));
        if (!string.IsNullOrWhiteSpace(input.IconKey) && !Icons.IsKnown(input.IconKey.Trim()))
            ModelState.AddModelError(nameof(input.IconKey), L(MessageKeys.InvalidValueNoField));
        if (g is not null) ValidateFields(g, input);
        return g;
    }

    // ── F13a: the landing groups' extra fields (ContentItemGroup.Fields) ──

    private void ValidateFields(ContentItemGroup g, ContentItemInput input)
    {
        // Lengths: [StringLength] on ContentItemInput. Here: the rules a length cannot express.
        var link = input.LinkUrl?.Trim();
        if (g.Has(ItemFields.MapLink) && !string.IsNullOrEmpty(link) && !ContentKeys.IsExternalLink(link))
            ModelState.AddModelError(nameof(input.LinkUrl), L(MessageKeys.AdminLanding.MapLinkInvalid));
        if (g.Has(ItemFields.ButtonLink) && !string.IsNullOrEmpty(link))
        {
            if (!ContentKeys.IsLandingLink(link))
                ModelState.AddModelError(nameof(input.LinkUrl), L(MessageKeys.AdminLanding.LinkInvalid, L(MessageKeys.Fields.LinkTarget)));
            else if (string.IsNullOrWhiteSpace(input.LinkLabelAr))
                ModelState.AddModelError(nameof(input.LinkLabelAr), L(MessageKeys.AdminLanding.ButtonLabelRequired));
        }
        if (g.Has(ItemFields.Address) && !string.IsNullOrWhiteSpace(input.CountryCode) && ContactFormats.CountryCode(input.CountryCode) is null)
            ModelState.AddModelError(nameof(input.CountryCode), L(MessageKeys.ContentCountryCode, L(MessageKeys.Fields.CountryCode)));
        if (g.Has(ItemFields.HideAfter) && !string.IsNullOrWhiteSpace(input.HideAfterLocal))
        {
            if (CairoTime.Zone is null)
                ModelState.AddModelError(nameof(input.HideAfterLocal), L(MessageKeys.AdminLanding.CairoZoneMissing));
            else if (CairoTime.ParseLocalInput(input.HideAfterLocal) is null) // malformed, the DST gap, or outside the years
                ModelState.AddModelError(nameof(input.HideAfterLocal), CairoTime.IsOutOfRange(input.HideAfterLocal)
                    ? L(MessageKeys.AdminLanding.CairoTimeOutOfRange, L(MessageKeys.Fields.HideAfter), CairoTime.MinYear, CairoTime.MaxYear)
                    : L(MessageKeys.AdminLanding.CairoTimeInvalid, L(MessageKeys.Fields.HideAfter)));
        }
    }

    /// <summary>Copies the fields the group uses; a field the group does not use is left as stored (never posted over).</summary>
    private static void ApplyFields(ContentItemGroup g, ContentItemInput input, ContentItem item)
    {
        if (g.Has(ItemFields.Kicker)) { item.KickerAr = Optional(input.KickerAr); item.KickerEn = Optional(input.KickerEn); }
        if (g.Has(ItemFields.Tag)) { item.TagAr = Optional(input.TagAr); item.TagEn = Optional(input.TagEn); }
        if (g.Has(ItemFields.MapLink) || g.Has(ItemFields.ButtonLink)) item.LinkUrl = Optional(input.LinkUrl);
        if (g.Has(ItemFields.ButtonLink)) { item.LinkLabelAr = Optional(input.LinkLabelAr); item.LinkLabelEn = Optional(input.LinkLabelEn); }
        if (g.Has(ItemFields.Address))
        {
            item.LocalityAr = Optional(input.LocalityAr);
            item.LocalityEn = Optional(input.LocalityEn);
            item.CountryCode = ContactFormats.CountryCode(input.CountryCode);
        }
        if (g.Has(ItemFields.HideAfter)) item.HideAfterUtc = CairoTime.ParseLocalInput(input.HideAfterLocal);
    }

    /// <summary>A forum list (landing or legacy forum page) changed: the forum page's sitemap lastmod follows.</summary>
    private Task TouchAsync(ContentItemGroup? g) =>
        g is not null && (ContentKeys.IsLandingGroup(g.ContentGroup) || g.ContentGroup == ContentKeys.ForumGroup)
            ? PageStamps.TouchAsync(db, PageKeys.Forum) : Task.CompletedTask;

    /// <summary>PRG back to the group's list (errors, if any, go to TempData["Error"]).</summary>
    private IActionResult Back(ContentItemGroup? g)
    {
        if (!ModelState.IsValid) TempData["Error"] = JoinErrors();
        return RedirectToAction(nameof(Index), new { group = g?.Key });
    }
}

public sealed record ContentItemsVm(ContentItemGroup Group, IReadOnlyList<ContentItem> Items, IReadOnlyDictionary<string, int> Counts);

/// <summary>F13a — the extra fields of a landing list row (Views/Admin/ContentItems/_LandingItemFields); Item null = the add form.</summary>
public sealed record LandingItemFieldsVm(ContentItemGroup Group, ContentItem? Item, string Prefix);
