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

// F13b — the forum landing's four register forms (F13b-CONTRACT.md). Each writes to its OWN table (Anas: nothing shared).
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
    /// The shared skeleton of the four forum forms (shared code, separate tables). <paramref name="map"/> receives the
    /// chosen option of each select (same order as <paramref name="selects"/>; null when none was chosen).
    /// </summary>
    private async Task<IActionResult> SubmitForumAsync<TEntry>(ForumRegisterTab tab, ForumFormInputBase input,
        IReadOnlyList<string> order, AppDbContext data, DbSet<TEntry> table, IReadOnlyList<ForumSelect> selects,
        Func<IReadOnlyList<FormChoice?>, TEntry> map) where TEntry : ForumFormEntry
    {
        var ct = HttpContext.RequestAborted;
        if (!string.IsNullOrEmpty(input.Website)) return await ForumSuccessAsync(tab);

        // The form's own lists only: an id of another form's group is not in them and is refused below.
        var choices = await ForumFormChoices.LoadAsync(data, tab.Groups, ct);
        // A list is required only while it has an active option (the page does not offer an empty list).
        foreach (var select in selects)
            if (select.Id is null && choices.Of(select.Group).Count > 0) Missing(select.LabelKey, select.Field);
        if (!ModelState.IsValid) return Invalid(order);

        var picked = new List<FormChoice?>(selects.Count);
        foreach (var select in selects)
        {
            var choice = LeadFormChoices.Find(choices.Of(select.Group), select.Id);
            if (select.Id is not null && choice is null) return BadChoice(select.LabelKey, select.Field);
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
        return await ForumSuccessAsync(tab);
    }

    /// <summary>The tab's success text in the page language (Arabic fallback), else the resx default.</summary>
    private async Task<JsonResult> ForumSuccessAsync(ForumRegisterTab tab)
    {
        var snapshot = await HttpContext.RequestServices.GetRequiredService<ISiteContentCache>().GetAsync(HttpContext.RequestAborted);
        var row = snapshot.Content.GetValueOrDefault(ContentKeys.Register.Key(tab.Key, "success"));
        var english = Cultures.IsEnglishRequest;
        var text = english && !string.IsNullOrWhiteSpace(row?.En) ? row!.En : row?.Ar;
        return Json(new { success = true, message = string.IsNullOrWhiteSpace(text) ? Loc[MessageKeys.ForumRegisterSuccess].Value : text.Trim() });
    }
}
