using InnovestHolding.Data;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Infrastructure.Leads;

/// <summary>One row of the admin applications inbox, whatever table it comes from.</summary>
public sealed class LeadRow
{
    public string Type { get; init; } = "";
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";
    public string? Phone { get; init; }
    /// <summary>The line that tells leads apart in the list (organisation, company, event, interest…).</summary>
    public string Summary { get; init; } = "";
    public string Culture { get; init; } = "";
    public bool IsRead { get; init; }
    public LeadStatus Status { get; init; }
    public string? Note { get; init; }
    public DateTime CreatedAt { get; init; }

    /// <summary>
    /// The record the lead names: the opportunity of an interest, the package of a sponsorship enquiry, the event of a
    /// Forum registration — the Arabic title SNAPSHOT taken at submission (kept after the record is deleted).
    /// </summary>
    public string? Reference { get; init; }

    /// <summary>The referenced record's id; null when none was chosen or the record has since been deleted (FK SET NULL).</summary>
    public int? ReferenceId { get; init; }
}

/// <summary>Unread rows per form (one query; the admin sidebar and dashboard read it). No total across forms (F13b R2).</summary>
public sealed class UnreadCounts
{
    public int Quick { get; init; }
    public int Forum { get; init; }
    public int Investor { get; init; }
    public int Startup { get; init; }
    public int Sponsorship { get; init; }
    public int Interest { get; init; }
    public int Messages { get; init; }

    // F13b — the forum landing's four register forms (each its own table and screen; keyed by controller name).
    public int ForumAttend { get; init; }
    public int ForumExhibit { get; init; }
    public int ForumPartner { get; init; }
    public int ForumStartup { get; init; }

    /// <summary>The unread count of a forum register form's screen (its controller name), 0 for anything else.</summary>
    public int OfForum(string controller) => controller switch
    {
        nameof(ForumAttend) => ForumAttend,
        nameof(ForumExhibit) => ForumExhibit,
        nameof(ForumPartner) => ForumPartner,
        nameof(ForumStartup) => ForumStartup,
        _ => 0,
    };

    public int Of(string type) => type switch
    {
        LeadInbox.Quick => Quick,
        LeadInbox.Forum => Forum,
        LeadInbox.Investor => Investor,
        LeadInbox.Startup => Startup,
        LeadInbox.Sponsorship => Sponsorship,
        LeadInbox.Interest => Interest,
        _ => 0,
    };
}

/// <summary>
/// The inboxes of the older public forms (registrations — quick and Forum —, Join the Network applications, sponsorship
/// enquiries, opportunity interests): ONE form's leads at a time, filtered by read state and status, newest first. F13b
/// (Anas, 2026-12-05: nothing shared in the admin): there is no all-forms list any more. The forum landing's four forms
/// have their own screens (<see cref="ForumInboxes"/>). Contact messages keep their own inbox («الرسائل»).
/// </summary>
public static class LeadInbox
{
    public const string Quick = Registration.Quick;
    public const string Forum = Registration.Forum;
    public const string Investor = NetworkApplication.Investor;
    public const string Startup = NetworkApplication.Startup;
    public const string Sponsorship = "sponsorship";
    public const string Interest = "interest";

    /// <summary>The types, in the order of the filter, with their Arabic admin labels.</summary>
    public static readonly IReadOnlyList<(string Key, string Label)> Types =
    [
        (Forum, "تسجيل في المنتدى"),
        (Investor, "انضمام — مستثمر"),
        (Startup, "انضمام — شركة ناشئة"),
        (Sponsorship, "استفسار رعاية"),
        (Interest, "اهتمام بالفرص"),
        (Quick, "تسجيل سريع (الرئيسية)"),
    ];

    public static bool IsType(string? type) => type is not null && Types.Any(t => t.Key == type);

    public static string Label(string type) => Types.FirstOrDefault(t => t.Key == type).Label ?? type;

    /// <summary>One form's leads as list rows (paging and counting stay in the database). Never several forms together.</summary>
    public static IQueryable<LeadRow> Query(AppDbContext db, string type)
    {
        IQueryable<LeadRow> Registrations(string kind) => db.Registrations.Where(r => r.Kind == kind).Select(r => new LeadRow
        {
            Type = kind, Id = r.Id, Name = r.FullName, Email = r.Email,
            Summary = r.EventTitle ?? r.Organization ?? r.Interest,
            Phone = r.Phone, Culture = r.Culture, IsRead = r.IsRead, Status = r.Status, Note = r.AdminNote, CreatedAt = r.CreatedAt,
            Reference = r.EventTitle, ReferenceId = r.EventId,
        });
        IQueryable<LeadRow> Network(string kind) => db.NetworkApplications.Where(a => a.Kind == kind).Select(a => new LeadRow
        {
            Type = kind, Id = a.Id, Name = a.FullName, Email = a.Email,
            Summary = a.Organization ?? a.InvestorType ?? "",
            Phone = a.Phone, Culture = a.Culture, IsRead = a.IsRead, Status = a.Status, Note = a.AdminNote, CreatedAt = a.CreatedAt,
            Reference = null, ReferenceId = null,
        });
        IQueryable<LeadRow> Sponsorships() => db.SponsorshipEnquiries.Select(s => new LeadRow
        {
            Type = Sponsorship, Id = s.Id, Name = s.ContactName, Email = s.Email,
            Summary = s.CompanyName,
            Phone = s.Phone, Culture = s.Culture, IsRead = s.IsRead, Status = s.Status, Note = s.AdminNote, CreatedAt = s.CreatedAt,
            Reference = s.PackageTitle, ReferenceId = s.PackageId,
        });
        IQueryable<LeadRow> Interests() => db.OpportunityInterests.Select(i => new LeadRow
        {
            Type = Interest, Id = i.Id, Name = i.FullName, Email = i.Email,
            Summary = i.OpportunityTitle ?? "",
            Phone = i.Phone, Culture = i.Culture, IsRead = i.IsRead, Status = i.Status, Note = i.AdminNote, CreatedAt = i.CreatedAt,
            Reference = i.OpportunityTitle, ReferenceId = i.OpportunityId,
        });

        return type switch
        {
            Quick or Forum => Registrations(type),
            Investor or Startup => Network(type),
            Sponsorship => Sponsorships(),
            Interest => Interests(),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a lead form."),
        };
    }

    private static readonly object RequestKey = new();

    /// <summary>
    /// The unread counts once per request: the admin layout (sidebar badges) and the controller that also shows them
    /// (inbox list, dashboard) share one query instead of running it twice (C4 review F3).
    /// </summary>
    public static async Task<UnreadCounts> UnreadForRequestAsync(HttpContext http, AppDbContext db)
    {
        if (http.Items.TryGetValue(RequestKey, out var cached) && cached is UnreadCounts counts) return counts;
        counts = await UnreadAsync(db, http.RequestAborted);
        http.Items[RequestKey] = counts;
        return counts;
    }

    /// <summary>Unread rows per type in one statement; the kind values travel as parameters (the model's constants).</summary>
    public static Task<UnreadCounts> UnreadAsync(AppDbContext db, CancellationToken ct = default) =>
        db.Database.SqlQueryRaw<UnreadCounts>(
            """
            SELECT
              (SELECT COUNT(*) FROM Registrations WHERE IsRead = 0 AND Kind = {0}) AS Quick,
              (SELECT COUNT(*) FROM Registrations WHERE IsRead = 0 AND Kind = {1}) AS Forum,
              (SELECT COUNT(*) FROM NetworkApplications WHERE IsRead = 0 AND Kind = {2}) AS Investor,
              (SELECT COUNT(*) FROM NetworkApplications WHERE IsRead = 0 AND Kind = {3}) AS Startup,
              (SELECT COUNT(*) FROM SponsorshipEnquiries WHERE IsRead = 0) AS Sponsorship,
              (SELECT COUNT(*) FROM OpportunityInterests WHERE IsRead = 0) AS Interest,
              (SELECT COUNT(*) FROM ContactMessages WHERE IsRead = 0) AS Messages,
              (SELECT COUNT(*) FROM ForumAttendRegistrations WHERE IsRead = 0) AS ForumAttend,
              (SELECT COUNT(*) FROM ForumExhibitBookings WHERE IsRead = 0) AS ForumExhibit,
              (SELECT COUNT(*) FROM ForumPartnerRequests WHERE IsRead = 0) AS ForumPartner,
              (SELECT COUNT(*) FROM ForumStartupApplications WHERE IsRead = 0) AS ForumStartup
            """, Quick, Forum, Investor, Startup).SingleAsync(ct);
}

/// <summary>F13b — the forum landing's four register forms' admin screens, in tab order (sidebar, dashboard).</summary>
public static class ForumInboxes
{
    public const string GroupTitle = "تسجيلات المنتدى";

    /// <summary>(controller name, sidebar/screen title).</summary>
    public static readonly IReadOnlyList<(string Controller, string Title)> All =
    [
        ("ForumAttend", "تسجيل حضور المنتدى"),
        ("ForumExhibit", "حجز أجنحة المعرض"),
        ("ForumPartner", "طلبات الشراكة والرعاية (المنتدى)"),
        ("ForumStartup", "طلبات مسابقة الشركات الناشئة"),
    ];

    public static string Title(string controller) => All.FirstOrDefault(i => i.Controller == controller).Title ?? controller;
}