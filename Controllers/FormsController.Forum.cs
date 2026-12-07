using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Forms;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Infrastructure.Site;
using InnovestHolding.Models;
using InnovestHolding.ViewModels.Public;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using C = InnovestHolding.Infrastructure.Content.ContentItemGroups;

namespace InnovestHolding.Controllers;

// F13b — the forum landing's register forms (F13b-CONTRACT.md; five since F19: attend, package, exhibit, partner, startup). Each writes to its OWN table (Anas: nothing shared).
// Same stack as every lead form: exact attribute routes (Arabic + /en; the rate-limit partition is the ACTION, so each form
// has its own per-IP bucket), the global antiforgery filter, a 32 KB body cap, the resource filter that answers 404 while the
// form is not shown (page unpublished, register section hidden, or the tab's switch off — before binding), the honeypot
// answered like a success with nothing written, a 400 with every field error in the form's field order, option ids checked
// against the ACTIVE rows of the form's OWN groups (one query), Arabic option snapshots, the per-form volume window, and the
// server writing Culture, ConsentAt and CreatedAt. Nothing is logged.
public partial class FormsController
{
    private const string ForumSection = "register";

    [HttpPost("/forms/forum-attend")]
    [HttpPost("/en/forms/forum-attend")]
    [PublishedFormPage(PageKeys.Forum, ForumSection, SwitchKey = "forum_reg_attend_on")]
    [JsonFormEndpoint]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    [RequestSizeLimit(InputLimits.PublicBodyBytes)]
    public Task<IActionResult> ForumAttend(ForumAttendInput input, [FromServices] AppDbContext data) =>
        SubmitForumAsync(ForumRegisterTabs.AttendTab, input, ForumFieldOrder.Attend, data, data.ForumAttendRegistrations,
        [
            new(C.ForumAttendRoles, input.RoleId, MessageKeys.ForumForms.Role, nameof(input.RoleId)),
            new(C.ForumAttendDays, input.DaysId, MessageKeys.ForumForms.Days, nameof(input.DaysId)),
        ],
        picked => new ForumAttendRegistration
        {
            FullName = input.FullName!.Trim(),
            Phone = input.Phone!.Trim(),
            Organization = LeadText.Optional(input.Organization),
            JobTitle = LeadText.Optional(input.JobTitle),
            Role = LeadText.Snap(picked[0]?.TextAr, 100) ?? "",
            Country = LeadText.Optional(input.Country),
            Days = LeadText.Snap(picked[1]?.TextAr, 150) ?? "",
        });

    [HttpPost("/forms/forum-package")]
    [HttpPost("/en/forms/forum-package")]
    [PublishedFormPage(PageKeys.Forum, ForumSection, SwitchKey = "forum_reg_package_on")]
    [JsonFormEndpoint]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    [RequestSizeLimit(InputLimits.PublicBodyBytes)]
    public Task<IActionResult> ForumPackage(ForumPackageInput input, [FromServices] AppDbContext data) =>
        SubmitForumAsync(ForumRegisterTabs.PackageTab, input, ForumFieldOrder.Package, data, data.ForumPackageRequests,
        [
            new(C.ForumPackages, input.PackageId, MessageKeys.ForumForms.Package, nameof(input.PackageId)),
        ],
        picked => new ForumPackageRequest
        {
            // The package as the visitor's select named it, in Arabic: its form name (Kicker) when set, else its card title
            // (ForumFormChoices); snapshotted as every other select (a later rename does not rewrite old requests).
            Package = LeadText.Snap(picked[0]?.TextAr, 200) ?? "",
            FullName = input.FullName!.Trim(),
            Organization = LeadText.Optional(input.Organization),
            Country = LeadText.Optional(input.Country),
            Phone = input.Phone!.Trim(),
            Notes = LeadText.Optional(input.Notes),
        });

    [HttpPost("/forms/forum-exhibit")]
    [HttpPost("/en/forms/forum-exhibit")]
    [PublishedFormPage(PageKeys.Forum, ForumSection, SwitchKey = "forum_reg_exhibit_on")]
    [JsonFormEndpoint]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    [RequestSizeLimit(InputLimits.PublicBodyBytes)]
    public Task<IActionResult> ForumExhibit(ForumExhibitInput input, [FromServices] AppDbContext data) =>
        SubmitForumAsync(ForumRegisterTabs.ExhibitTab, input, ForumFieldOrder.Exhibit, data, data.ForumExhibitBookings,
        [
            new(C.ForumExhibitSectors, input.SectorId, MessageKeys.ForumForms.Sector, nameof(input.SectorId)),
            new(C.ForumBoothTypes, input.BoothTypeId, MessageKeys.ForumForms.BoothType, nameof(input.BoothTypeId)),
        ],
        picked => new ForumExhibitBooking
        {
            Organization = input.Organization!.Trim(),
            Sector = LeadText.Snap(picked[0]?.TextAr, 100) ?? "",
            FullName = input.FullName!.Trim(),
            BoothType = LeadText.Snap(picked[1]?.TextAr, 100) ?? "",
            Phone = input.Phone!.Trim(),
            Notes = LeadText.Optional(input.Notes),
        });

    [HttpPost("/forms/forum-partner")]
    [HttpPost("/en/forms/forum-partner")]
    [PublishedFormPage(PageKeys.Forum, ForumSection, SwitchKey = "forum_reg_partner_on")]
    [JsonFormEndpoint]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    [RequestSizeLimit(InputLimits.PublicBodyBytes)]
    public Task<IActionResult> ForumPartner(ForumPartnerInput input, [FromServices] AppDbContext data) =>
        SubmitForumAsync(ForumRegisterTabs.PartnerTab, input, ForumFieldOrder.Partner, data, data.ForumPartnerRequests,
        [
            new(C.ForumPartnerTypes, input.PartnershipTypeId, MessageKeys.ForumForms.PartnershipType, nameof(input.PartnershipTypeId)),
        ],
        picked => new ForumPartnerRequest
        {
            Organization = input.Organization!.Trim(),
            PartnershipType = LeadText.Snap(picked[0]?.TextAr, 100) ?? "",
            FullName = input.FullName!.Trim(),
            JobTitle = LeadText.Optional(input.JobTitle),
            Phone = input.Phone!.Trim(),
            Goals = LeadText.Optional(input.Goals),
        });

    [HttpPost("/forms/forum-startup")]
    [HttpPost("/en/forms/forum-startup")]
    [PublishedFormPage(PageKeys.Forum, ForumSection, SwitchKey = "forum_reg_startup_on")]
    [JsonFormEndpoint]
    [EnableRateLimiting(RateLimitPolicies.PublicForm)]
    [RequestSizeLimit(InputLimits.PublicBodyBytes)]
    public Task<IActionResult> ForumStartup(ForumStartupInput input, [FromServices] AppDbContext data) =>
        SubmitForumAsync(ForumRegisterTabs.StartupTab, input, ForumFieldOrder.Startup, data, data.ForumStartupApplications,
        [
            new(C.ForumStartupSectors, input.SectorId, MessageKeys.ForumForms.Sector, nameof(input.SectorId)),
            new(C.ForumStartupStages, input.StageId, MessageKeys.ForumForms.Stage, nameof(input.StageId)),
        ],
        picked => new ForumStartupApplication
        {
            StartupName = input.StartupName!.Trim(),
            FullName = input.FullName!.Trim(),
            Sector = LeadText.Snap(picked[0]?.TextAr, 100) ?? "",
            Stage = LeadText.Snap(picked[1]?.TextAr, 100) ?? "",
            Phone = input.Phone!.Trim(),
            WebsiteUrl = LeadText.Optional(input.WebsiteUrl),
            Country = LeadText.Optional(input.Country),
            Pitch = input.Pitch!.Trim(),
        });

    /// <summary>A select of a forum form: its OWN option group, the posted id, its label key and its field name.</summary>
    private sealed record ForumSelect(string Group, int? Id, string LabelKey, string Field);

    /// <summary>
    /// The shared skeleton of the five forum forms (shared code, separate tables). <paramref name="map"/> receives the
    /// chosen option of each select (same order as <paramref name="selects"/>; null when none was chosen).
    /// </summary>
    private async Task<IActionResult> SubmitForumAsync<TEntry>(ForumRegisterTab tab, ForumFormInputBase input,
        IReadOnlyList<string> order, AppDbContext data, DbSet<TEntry> table, IReadOnlyList<ForumSelect> selects,
        Func<IReadOnlyList<FormChoice?>, TEntry> map) where TEntry : ForumFormEntry
    {
        var ct = HttpContext.RequestAborted;
        var snapshot = await HttpContext.RequestServices.GetRequiredService<ISiteContentCache>().GetAsync(ct);
        if (!string.IsNullOrEmpty(input.Website)) return ForumSuccess(snapshot, tab);
        // F19: a tab whose closing time the admin set has passed refuses with the tab's closed sentence (the page shows it).
        if (!ForumRegisterTabs.IsOpenAt(snapshot.Content, tab.Key, HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow()))
            return BadRequest(new { success = false, message = TabText(snapshot, ContentKeys.Register.Closed(tab.Key), MessageKeys.ForumUi.FormClosed) });

        // F19: the admin's field labels (page language) name the fields in every message, as on the page.
        var labels = ForumFieldLabels.Custom(snapshot.Content, tab.Key, Cultures.IsEnglishRequest);
        RelabelForumErrors(tab, input, labels);
        string LabelOf(ForumSelect select) => labels.GetValueOrDefault(select.Field) ?? Loc[select.LabelKey].Value;

        // The form's own lists only: an id of another form's group is not in them and is refused below.
        var choices = await ForumFormChoices.LoadAsync(data, tab.Groups, ct);
        // A list is required only while it has an active option (the page does not offer an empty list).
        foreach (var select in selects)
            if (select.Id is null && choices.Of(select.Group).Count > 0)
                ModelState.AddModelError(select.Field, Loc[MessageKeys.Required, LabelOf(select)].Value);
        if (!ModelState.IsValid) return Invalid(order);

        var picked = new List<FormChoice?>(selects.Count);
        foreach (var select in selects)
        {
            var choice = LeadFormChoices.Find(choices.Of(select.Group), select.Id);
            if (select.Id is not null && choice is null) return Fail(Loc[MessageKeys.OptionInvalid, LabelOf(select)].Value, select.Field);
            picked.Add(choice);
        }

        if (!Admit("Forum" + char.ToUpperInvariant(tab.Key[0]) + tab.Key[1..])) return await FullAsync();

        var entry = map(picked);
        var now = DateTime.UtcNow;
        entry.Email = input.Email!.Trim();
        entry.UtmSource = ForumUtm.Clean(input.UtmSource);
        entry.UtmMedium = ForumUtm.Clean(input.UtmMedium);
        entry.UtmCampaign = ForumUtm.Clean(input.UtmCampaign);
        entry.UtmTerm = ForumUtm.Clean(input.UtmTerm);
        entry.UtmContent = ForumUtm.Clean(input.UtmContent);
        entry.Culture = Cultures.CurrentName;
        entry.ConsentAt = now;
        entry.CreatedAt = now;
        table.Add(entry);
        await data.SaveChangesAsync(ct);
        return ForumSuccess(snapshot, tab);
    }

    /// <summary>The tab's success answer: its success text in the page language, else the resx default.</summary>
    private JsonResult ForumSuccess(SiteSnapshot snapshot, ForumRegisterTab tab) =>
        Json(new { success = true, message = TabText(snapshot, ContentKeys.Register.Key(tab.Key, "success"), MessageKeys.ForumRegisterSuccess) });

    /// <summary>A SiteContents text of a forum tab in the page language (English falls back to Arabic), else the resx
    /// text <paramref name="fallbackKey"/> when both are empty.</summary>
    private string TabText(SiteSnapshot snapshot, string contentKey, string fallbackKey)
    {
        var row = snapshot.Content.GetValueOrDefault(contentKey);
        var text = Cultures.IsEnglishRequest && !string.IsNullOrWhiteSpace(row?.En) ? row!.En : row?.Ar;
        return string.IsNullOrWhiteSpace(text) ? Loc[fallbackKey].Value : text.Trim();
    }

    /// <summary>The model-state messages the resx rules composed with a field's resx label, recomposed with the admin's
    /// label of that field (<paramref name="labels"/>, page language). Only the messages that name the field are changed
    /// (required, too long, https link, invalid value); the email and phone messages name no field and stay as they are.</summary>
    private void RelabelForumErrors(ForumRegisterTab tab, ForumFormInputBase input, IReadOnlyDictionary<string, string> labels)
    {
        if (labels.Count == 0) return;
        foreach (var field in ForumFieldLabels.Of(tab.Key))
        {
            if (!labels.TryGetValue(field.Name, out var custom)) continue;
            if (!ModelState.TryGetValue(field.Name, out var entry) || entry.Errors.Count == 0) continue;
            var standard = Loc[field.LabelKey].Value;
            var max = input.GetType().GetProperty(field.Name)?
                .GetCustomAttributes(typeof(System.ComponentModel.DataAnnotations.StringLengthAttribute), true)
                .OfType<System.ComponentModel.DataAnnotations.StringLengthAttribute>().FirstOrDefault()?.MaximumLength;
            var messages = entry.Errors.Select(e => Relabel(e.ErrorMessage, standard, custom, max)).ToList();
            entry.Errors.Clear();
            foreach (var message in messages) entry.Errors.Add(message);
        }
    }

    private static readonly string[] LabelledMessages = [MessageKeys.Required, MessageKeys.HttpsUrl, MessageKeys.InvalidValue];

    private string Relabel(string message, string standard, string custom, int? max)
    {
        foreach (var key in LabelledMessages)
            if (message == Loc[key, standard].Value) return Loc[key, custom].Value;
        if (max is { } n && message == Loc[MessageKeys.MaxLength, standard, n].Value) return Loc[MessageKeys.MaxLength, custom, n].Value;
        return message;
    }
}
