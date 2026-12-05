using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Leads;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Controllers.Admin;

/// <summary>
/// The pre-F14 «الوارد» URLs (/Admin/Leads?type=…), reduced to redirects. F14 (Anas, 2026-12-05: every form has its own
/// table and its own screen, nothing shared): each form's inbox is its own FormInboxController (/Admin/{Form}); an old
/// bookmark lands on that form's screen with its list filter, or on the dashboard (which links every form) when the type
/// is missing or unknown. Only the validated filter values travel (never a URL from the request). The old POST actions
/// are gone: the screens post to their own controller. Admin-only like every admin screen. GET only.
/// Before F14 <c>?type=sponsorship</c> covered both sponsorship units: an old link to a Forum enquiry's details is sent to
/// «استفسار رعاية — المنتدى» when the id is in that table and not in the TV table. For a pre-F14 id that is exact: the
/// ids came from ONE table, so a pre-F14 id is in at most one of the two. After F14 the two identities move on
/// independently, so a new id can exist in both; then the TV table is preferred (checked first, as
/// for every id). The only data this controller reads is that existence check.
/// </summary>
public class LeadsController(AppDbContext db) : AdminControllerBase
{
    /// <summary>Where a request without a form lands (the dashboard lists every form's own screen).</summary>
    public const string DashboardUrl = "/Admin";

    [HttpGet]
    public IActionResult Index(string? type, string? read, string? status, int? page) =>
        FormInboxes.ByLegacyType(type) is { } form ? Redirect(Target(form, "", read, status, page)) : Redirect(DashboardUrl);

    [HttpGet]
    public async Task<IActionResult> Details(string? type, int id, string? listType, string? read, string? status, int? page)
    {
        if (FormInboxes.ByLegacyType(type) is not { } form || id <= 0) return NotFound();
        if (form.Controller == "TvSponsorship"
            && !await db.SponsorshipEnquiries.AnyAsync(s => s.Id == id)
            && await db.ForumSponsorshipEnquiries.AnyAsync(s => s.Id == id))
            form = FormInboxes.Leads.Single(i => i.Controller == "ForumSponsorship");
        return Redirect(Target(form, "/Details/" + id, read, status, page));
    }

    [HttpGet]
    public IActionResult Export(string? type, string? read, string? status) =>
        FormInboxes.ByLegacyType(type) is { } form ? Redirect(Target(form, "/Export", read, status, null)) : Redirect(DashboardUrl);

    private static string Target(FormInbox form, string action, string? read, string? status, int? page)
    {
        var f = InboxFilter.Parse(read, status);
        var query = QueryString.Create(new KeyValuePair<string, string?>[]
        {
            new("read", f.Read),
            new("status", f.StatusKey),
            new("page", page > 1 ? page.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : null),
        }.Where(p => p.Value is not null));
        return "/Admin/" + form.Controller + action + query;
    }
}
