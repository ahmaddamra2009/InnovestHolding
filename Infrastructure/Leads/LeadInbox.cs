using InnovestHolding.Data;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Infrastructure.Leads;

/// <summary>One public form's admin screen: /Admin/{Controller}, its sidebar link and its dashboard card.</summary>
/// <param name="LegacyType">The <c>/Admin/Leads?type=…</c> key the form had before F14 (old bookmarks redirect), or null.</param>
public sealed record FormInbox(string Controller, string Title, string? LegacyType = null);

/// <summary>
/// F14 — every public form's admin screen (Anas, 2026-12-05: every form has its own table and its own screen, nothing
/// shared; ARCHITECTURE-F13b R1/R2). Each entry is a FormInboxController that reads only its own table. The order is the
/// sidebar's and the dashboard's. Contact messages keep their own inbox («رسائل التواصل», MessagesController).
/// </summary>
public static class FormInboxes
{
    public const string LeadsGroupTitle = "الوارد";
    public const string ForumGroupTitle = "تسجيلات المنتدى";

    /// <summary>The older public forms (C4), each with its own table since F14.</summary>
    public static readonly IReadOnlyList<FormInbox> Leads =
    [
        new("ForumRegistrations", "تسجيل في المنتدى", "forum"),
        new("InvestorApplications", "انضمام — مستثمر", "investor"),
        new("StartupApplications", "انضمام — شركة ناشئة", "startup"),
        new("TvSponsorship", "استفسار رعاية — البرنامج التلفزيوني", "sponsorship"),
        new("ForumSponsorship", "استفسار رعاية — المنتدى", "forum-sponsorship"),
        new("OpportunityInterests", "اهتمام بالفرص", "interest"),
        new("QuickRegistrations", "تسجيل سريع (الرئيسية)", "quick"),
    ];

    /// <summary>F13b — the forum landing's register forms (F19: + the package price requests).</summary>
    public static readonly IReadOnlyList<FormInbox> Forum =
    [
        new("ForumAttend", "تسجيل حضور المنتدى"),
        new("ForumPackage", "طلبات أسعار الباقات"),
        new("ForumExhibit", "حجز أجنحة المعرض"),
        new("ForumPartner", "طلبات الشراكة والرعاية (المنتدى)"),
        new("ForumStartup", "طلبات مسابقة الشركات الناشئة"),
    ];

    public static readonly IReadOnlyList<FormInbox> All = [.. Leads, .. Forum];

    public static string Title(string controller) => All.FirstOrDefault(i => i.Controller == controller)?.Title ?? controller;

    /// <summary>The screen of a pre-F14 <c>?type=</c> key (any letter case), or null.</summary>
    public static FormInbox? ByLegacyType(string? type) =>
        type is null ? null : Leads.FirstOrDefault(i => string.Equals(i.LegacyType, type, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Unread rows per form (one query; the admin sidebar and dashboard read it). No total across forms (F13b R2).</summary>
public sealed class UnreadCounts
{
    public int QuickRegistrations { get; init; }
    public int ForumRegistrations { get; init; }
    public int InvestorApplications { get; init; }
    public int StartupApplications { get; init; }
    public int TvSponsorship { get; init; }
    public int ForumSponsorship { get; init; }
    public int OpportunityInterests { get; init; }
    public int Messages { get; init; }
    public int ForumAttend { get; init; }
    public int ForumPackage { get; init; }
    public int ForumExhibit { get; init; }
    public int ForumPartner { get; init; }
    public int ForumStartup { get; init; }

    /// <summary>The unread count of a form's screen (its controller name), 0 for anything else.</summary>
    public int Of(string controller) => controller switch
    {
        nameof(QuickRegistrations) => QuickRegistrations,
        nameof(ForumRegistrations) => ForumRegistrations,
        nameof(InvestorApplications) => InvestorApplications,
        nameof(StartupApplications) => StartupApplications,
        nameof(TvSponsorship) => TvSponsorship,
        nameof(ForumSponsorship) => ForumSponsorship,
        nameof(OpportunityInterests) => OpportunityInterests,
        nameof(ForumAttend) => ForumAttend,
        nameof(ForumPackage) => ForumPackage,
        nameof(ForumExhibit) => ForumExhibit,
        nameof(ForumPartner) => ForumPartner,
        nameof(ForumStartup) => ForumStartup,
        _ => 0,
    };
}

/// <summary>The unread counts of every form's table (sidebar badges, dashboard cards).</summary>
public static class LeadInbox
{
    private static readonly object RequestKey = new();

    /// <summary>
    /// The unread counts once per request: the admin layout (sidebar badges) and the controller that also shows them
    /// (form screen, dashboard) share one query instead of running it twice (C4 review F3).
    /// </summary>
    public static async Task<UnreadCounts> UnreadForRequestAsync(HttpContext http, AppDbContext db)
    {
        if (http.Items.TryGetValue(RequestKey, out var cached) && cached is UnreadCounts counts) return counts;
        counts = await UnreadAsync(db, http.RequestAborted);
        http.Items[RequestKey] = counts;
        return counts;
    }

    /// <summary>Unread rows per form in one statement (one table per form since F14; each read by its filtered IsRead index).</summary>
    public static Task<UnreadCounts> UnreadAsync(AppDbContext db, CancellationToken ct = default) =>
        db.Database.SqlQueryRaw<UnreadCounts>(UnreadSql).SingleAsync(ct);

    /// <summary>One COUNT per form table (+ contact messages); a test checks every lead table is in it.</summary>
    public const string UnreadSql =
            """
            SELECT
              (SELECT COUNT(*) FROM Registrations WHERE IsRead = 0) AS QuickRegistrations,
              (SELECT COUNT(*) FROM ForumRegistrations WHERE IsRead = 0) AS ForumRegistrations,
              (SELECT COUNT(*) FROM NetworkApplications WHERE IsRead = 0) AS InvestorApplications,
              (SELECT COUNT(*) FROM StartupApplications WHERE IsRead = 0) AS StartupApplications,
              (SELECT COUNT(*) FROM SponsorshipEnquiries WHERE IsRead = 0) AS TvSponsorship,
              (SELECT COUNT(*) FROM ForumSponsorshipEnquiries WHERE IsRead = 0) AS ForumSponsorship,
              (SELECT COUNT(*) FROM OpportunityInterests WHERE IsRead = 0) AS OpportunityInterests,
              (SELECT COUNT(*) FROM ContactMessages WHERE IsRead = 0) AS Messages,
              (SELECT COUNT(*) FROM ForumAttendRegistrations WHERE IsRead = 0) AS ForumAttend,
              (SELECT COUNT(*) FROM ForumPackageRequests WHERE IsRead = 0) AS ForumPackage,
              (SELECT COUNT(*) FROM ForumExhibitBookings WHERE IsRead = 0) AS ForumExhibit,
              (SELECT COUNT(*) FROM ForumPartnerRequests WHERE IsRead = 0) AS ForumPartner,
              (SELECT COUNT(*) FROM ForumStartupApplications WHERE IsRead = 0) AS ForumStartup
            """;
}
