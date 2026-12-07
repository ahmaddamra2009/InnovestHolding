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
        var items = await db.ContentItems.AsNoTracking().Include(i => i.Image).Where(i => i.Group == g.Key)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id).ToListAsync();
        var counts = await db.ContentItems.AsNoTracking().GroupBy(i => i.Group)
            .Select(x => new { x.Key, Count = x.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var draft = ContentItemDraft.Read(TempData[DraftKey] as string);
        if (draft?.Group != g.Key) draft = null;
        return View("~/Views/Admin/ContentItems/Index.cshtml", new ContentItemsVm(g, items, counts, draft));
    }

    [HttpPost]
    public async Task<IActionResult> Create(ContentItemInput input)
    {
        var g = Validate(input);
        if (g is not null && g.Has(ItemFields.Image) && !input.HasUpload)
            ModelState.AddModelError(nameof(input.Image), L(MessageKeys.AdminLanding.ImageRequired));
        if (!ModelState.IsValid || g is null) return Back(g, input);
        var uploaded = g.Has(ItemFields.Image) ? await UploadImageAsync(input, UseOf(g)) : null;
        if (!ModelState.IsValid) return Back(g, input);

        var max = await db.ContentItems.Where(i => i.Group == g.Key).MaxAsync(i => (int?)i.SortOrder) ?? 0;
        var row = new ContentItem
        {
            Group = g.Key,
            TextAr = input.TextAr?.Trim() ?? "", // "" only for an OptionalText group (Validate)
            TextEn = Optional(input.TextEn),
            DescriptionAr = g.UsesDescription ? Optional(input.DescriptionAr) : null,
            DescriptionEn = g.UsesDescription ? Optional(input.DescriptionEn) : null,
            IconKey = Optional(input.IconKey),
            SortOrder = max + 1,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        ApplyFields(g, input, row);
        if (uploaded is not null) ApplyImage(db, null, uploaded, input, m => row.Image = m);
        db.ContentItems.Add(row);
        await TouchAsync(g);
        await SaveWithImageAsync(db, uploaded);
        TempData["Success"] = L(MessageKeys.Admin.ItemAdded);
        return Back(g);
    }

    [HttpPost]
    public async Task<IActionResult> Update(ContentItemUpdateInput input)
    {
        var g = Validate(input);
        if (!ModelState.IsValid || g is null) return Back(g, input);

        // The row must belong to the posted group (no moving rows between groups by tampering).
        var item = await db.ContentItems.Include(i => i.Image).FirstOrDefaultAsync(i => i.Id == input.Id && i.Group == g.Key);
        if (item is null) return NotFound();
        MediaFile? uploaded = null, leaving = null;
        if (g.Has(ItemFields.Image))
        {
            // F19: an image row keeps an image — removing the uploaded one without a bundled picture to fall back on is refused.
            if (input.RemoveImage && !input.HasUpload && item.ImagePath is null)
                ModelState.AddModelError(nameof(input.Image), L(MessageKeys.AdminLanding.ImageRequired));
            if (!ModelState.IsValid) return Back(g, input);
            uploaded = await UploadImageAsync(input, UseOf(g));
            if (!ModelState.IsValid) return Back(g, input);
            leaving = ApplyImage(db, item.Image, uploaded, input, m => item.Image = m);
            if (uploaded is not null) item.ImagePath = null; // the upload replaces the bundled picture
        }

        item.TextAr = input.TextAr?.Trim() ?? "";
        item.TextEn = Optional(input.TextEn);
        item.DescriptionAr = g.UsesDescription ? Optional(input.DescriptionAr) : item.DescriptionAr;
        item.DescriptionEn = g.UsesDescription ? Optional(input.DescriptionEn) : item.DescriptionEn;
        item.IconKey = Optional(input.IconKey);
        item.SortOrder = input.SortOrder;
        item.IsActive = input.IsActive;
        ApplyFields(g, input, item);
        await TouchAsync(g);
        await SaveWithImageAsync(db, uploaded, leaving);
        TempData["Success"] = L(MessageKeys.Admin.ItemUpdated);
        return Back(g);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await db.ContentItems.Include(i => i.Image).FirstOrDefaultAsync(i => i.Id == id);
        if (item is null) return RedirectToAction(nameof(Index));
        // A sector that an investment opportunity points to stays (the FK refuses it too): deactivate it instead.
        if (await db.InvestmentOpportunities.AnyAsync(o => o.SectorItemId == id))
        {
            TempData["Error"] = L(MessageKeys.Admin.SectorInUse);
            return Back(ContentItemGroups.Find(item.Group));
        }
        var image = item.Image; // F19: the row's uploaded image leaves with it
        db.ContentItems.Remove(item);
        if (image is not null) db.MediaFiles.Remove(image);
        await TouchAsync(ContentItemGroups.Find(item.Group));
        await SaveWithImageAsync(db, null, image);
        TempData["Success"] = L(MessageKeys.Admin.ItemDeleted);
        return Back(ContentItemGroups.Find(item.Group));
    }

    private ContentItemGroup? Validate(ContentItemInput input)
    {
        var g = ContentItemGroups.Find(input.Group);
        if (g is null) ModelState.AddModelError(nameof(input.Group), L(MessageKeys.InvalidValueNoField));
        if (!string.IsNullOrWhiteSpace(input.IconKey) && !Icons.IsKnown(input.IconKey.Trim()))
            ModelState.AddModelError(nameof(input.IconKey), L(MessageKeys.InvalidValueNoField));
        if (g is not null)
        {
            // F19: a hero button's text may be empty (a site page then shows its title): the [Required] of TextAr is lifted.
            if (g.OptionalText && string.IsNullOrWhiteSpace(input.TextAr)) ModelState.Remove(nameof(input.TextAr));
            ValidateFields(g, input);
        }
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
        if (g.Has(ItemFields.Target))
        {
            // F19: the hero's buttons and the header's links — the values the old hero/nav keys accepted (rule LandingLink:
            // #anchor of the landing, a site page key, an https address), required; a section or an https address needs the
            // Arabic text (a site page shows its own title when the text is empty).
            if (string.IsNullOrEmpty(link))
                ModelState.AddModelError(nameof(input.LinkUrl), L(MessageKeys.Required, L(MessageKeys.Fields.Target)));
            else if (!ContentKeys.IsLandingLink(link))
                ModelState.AddModelError(nameof(input.LinkUrl), L(MessageKeys.AdminLanding.LinkInvalid, L(MessageKeys.Fields.Target)));
            else if (g.OptionalText && !SiteRoutes.IsKey(link) && string.IsNullOrWhiteSpace(input.TextAr))
                ModelState.AddModelError(nameof(input.TextAr), L(MessageKeys.AdminLanding.LinkTextRequired));
        }
        if (g.Has(ItemFields.VideoLink) && !string.IsNullOrEmpty(link) && !ContentKeys.IsExternalLink(link))
            ModelState.AddModelError(nameof(input.LinkUrl), L(MessageKeys.AdminLanding.VideoLinkInvalid));
        if (g.Has(ItemFields.Variant) && !string.IsNullOrEmpty(input.Variant) && g.VariantOf(input.Variant.Trim()) is null)
            ModelState.AddModelError(nameof(input.Variant), L(MessageKeys.InvalidValueNoField));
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
        if (g.Has(ItemFields.MapLink) || g.Has(ItemFields.ButtonLink) || g.Has(ItemFields.VideoLink) || g.Has(ItemFields.Target))
            item.LinkUrl = Optional(input.LinkUrl);
        if (g.Has(ItemFields.Variant)) item.Variant = g.VariantOf(input.Variant?.Trim());
        if (g.Has(ItemFields.ButtonLink)) { item.LinkLabelAr = Optional(input.LinkLabelAr); item.LinkLabelEn = Optional(input.LinkLabelEn); }
        if (g.Has(ItemFields.Address))
        {
            item.LocalityAr = Optional(input.LocalityAr);
            item.LocalityEn = Optional(input.LocalityEn);
            item.CountryCode = ContactFormats.CountryCode(input.CountryCode);
        }
        if (g.Has(ItemFields.HideAfter)) item.HideAfterUtc = CairoTime.ParseLocalInput(input.HideAfterLocal);
    }

    /// <summary>F19: the logo strip uploads under the logo caps (ImageUse.Logo: 1 MB, 1200 px on the longest side, as partner
    /// logos); the other image lists under the general caps.</summary>
    private static Infrastructure.Media.ImageUse UseOf(ContentItemGroup g) =>
        g.Key == ContentItemGroups.ForumLogos ? Infrastructure.Media.ImageUse.Logo : Infrastructure.Media.ImageUse.General;

    /// <summary>A forum list (landing or legacy forum page) changed: the forum page's sitemap lastmod follows.</summary>
    private Task TouchAsync(ContentItemGroup? g) =>
        g is not null && (ContentKeys.IsLandingGroup(g.ContentGroup) || g.ContentGroup == ContentKeys.ForumGroup)
            ? PageStamps.TouchAsync(db, PageKeys.Forum) : Task.CompletedTask;

    private const string DraftKey = "ContentItemDraft";

    /// <summary>
    /// PRG back to the group's list (errors, if any, go to TempData["Error"]). A refused add/update form also leaves its
    /// typed values in TempData (ContentItemDraft) so the form comes back filled — never the chosen file.
    /// </summary>
    private IActionResult Back(ContentItemGroup? g, ContentItemInput? refused = null)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = JoinErrors();
            if (g is not null && refused is not null && ContentItemDraft.Write(g, refused) is { } json) TempData[DraftKey] = json;
        }
        return RedirectToAction(nameof(Index), new { group = g?.Key });
    }
}

public sealed record ContentItemsVm(ContentItemGroup Group, IReadOnlyList<ContentItem> Items, IReadOnlyDictionary<string, int> Counts,
    ContentItemDraft? Draft = null)
{
    /// <summary>The values the add form shows: the refused add form's draft, or none.</summary>
    public ContentItem? NewDraft => Draft is { Id: null } d ? d.ToItem(null) : null;

    /// <summary>The values a row's form shows: the refused update of that row, or the stored row.</summary>
    public ContentItem Shown(ContentItem stored) => Draft is { } d && d.Id == stored.Id ? d.ToItem(stored) : stored;

    /// <summary>The typed "hide after" of a refused form (it may not parse, so it is not carried as a UTC time).</summary>
    public string? HideAfterLocal(int? id) => Draft is { } d && d.Id == id ? d.HideAfterLocal ?? "" : null;
}

/// <summary>
/// F19 QA — the typed values of a refused ContentItems add/update form, carried through the PRG redirect in TempData
/// (a cookie). Kept small: the description is dropped past <see cref="MaxChars"/> characters and the whole draft past
/// it again, since TempData escapes every Arabic character to six bytes and the request headers have a size limit.
/// </summary>
public sealed record ContentItemDraft(
    string Group, int? Id, string? TextAr, string? TextEn, string? DescriptionAr, string? DescriptionEn, string? IconKey,
    string? KickerAr, string? KickerEn, string? TagAr, string? TagEn, string? LinkUrl, string? LinkLabelAr, string? LinkLabelEn,
    string? LocalityAr, string? LocalityEn, string? CountryCode, string? HideAfterLocal, string? Variant, int SortOrder, bool IsActive,
    bool DescriptionDropped = false)
{
    public const int MaxChars = 600;

    private int Chars => new[] { TextAr, TextEn, DescriptionAr, DescriptionEn, IconKey, KickerAr, KickerEn, TagAr, TagEn, LinkUrl,
        LinkLabelAr, LinkLabelEn, LocalityAr, LocalityEn, CountryCode, HideAfterLocal, Variant }.Sum(v => v?.Length ?? 0);

    public static string? Write(ContentItemGroup g, ContentItemInput i)
    {
        var u = i as ContentItemUpdateInput;
        var d = new ContentItemDraft(g.Key, u?.Id, i.TextAr, i.TextEn, i.DescriptionAr, i.DescriptionEn, i.IconKey, i.KickerAr,
            i.KickerEn, i.TagAr, i.TagEn, i.LinkUrl, i.LinkLabelAr, i.LinkLabelEn, i.LocalityAr, i.LocalityEn, i.CountryCode,
            i.HideAfterLocal, i.Variant, u?.SortOrder ?? 0, u?.IsActive ?? true);
        if (d.Chars > MaxChars) d = d with { DescriptionAr = null, DescriptionEn = null, DescriptionDropped = true };
        return d.Chars > MaxChars ? null : System.Text.Json.JsonSerializer.Serialize(d);
    }

    public static ContentItemDraft? Read(string? json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try { return System.Text.Json.JsonSerializer.Deserialize<ContentItemDraft>(json); }
        catch (System.Text.Json.JsonException) { return null; }
    }

    /// <summary>
    /// A detached row holding the typed values (never saved); the stored row's picture and identity are kept. A dropped
    /// description shows the stored one again (update) or nothing (add).
    /// </summary>
    public ContentItem ToItem(ContentItem? stored) => new()
    {
        Id = stored?.Id ?? 0,
        Group = Group,
        TextAr = TextAr ?? "",
        TextEn = TextEn,
        DescriptionAr = DescriptionDropped ? stored?.DescriptionAr : DescriptionAr,
        DescriptionEn = DescriptionDropped ? stored?.DescriptionEn : DescriptionEn,
        IconKey = IconKey,
        KickerAr = KickerAr, KickerEn = KickerEn, TagAr = TagAr, TagEn = TagEn,
        LinkUrl = LinkUrl, LinkLabelAr = LinkLabelAr, LinkLabelEn = LinkLabelEn,
        LocalityAr = LocalityAr, LocalityEn = LocalityEn, CountryCode = CountryCode,
        HideAfterUtc = stored?.HideAfterUtc,
        Variant = Variant,
        ImageId = stored?.ImageId, Image = stored?.Image, ImagePath = stored?.ImagePath,
        SortOrder = stored is null ? 0 : SortOrder,
        IsActive = stored is null || IsActive,
        CreatedAt = stored?.CreatedAt ?? default,
    };
}

/// <summary>F13a — the extra fields of a landing list row (Views/Admin/ContentItems/_LandingItemFields); Item null = an empty
/// add form. <c>HideAfterLocal</c> — the typed value of a refused form (shown instead of the item's stored time).</summary>
public sealed record LandingItemFieldsVm(ContentItemGroup Group, ContentItem? Item, string Prefix, string? HideAfterLocal = null);
