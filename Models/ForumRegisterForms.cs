using System.ComponentModel.DataAnnotations;

namespace InnovestHolding.Models;

// F13b — the register forms (F19: five, with the package price request) of the forum landing (/forum#register). Anas, 2026-12-05: every form has its OWN table
// and its OWN admin screen, nothing shared (ARCHITECTURE-F13b R1/R2). ForumFormEntry is shared CODE only: it is not an
// entity type (never in a DbSet, never configured), so EF maps its properties into each of the five tables and there is
// no shared table and no discriminator. Option values are Arabic SNAPSHOTS (an option edit or delete never rewrites a
// submission). Culture, ConsentAt, CreatedAt, IsRead and Status are written by the server, never bound from a request.

/// <summary>The columns every forum register form stores (each in its own table).</summary>
public abstract class ForumFormEntry : IInboxEntry, IConsentedEntry
{
    public int Id { get; set; }

    /// <summary>attend: the name · package: the name · exhibit: the contact person · partner: the name · startup: the founder.</summary>
    [Required, MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    /// <summary>Required on all five forms (the source marks it required).</summary>
    [Required, MaxLength(50)]
    public string Phone { get; set; } = "";

    [MaxLength(ForumUtmLimits.Max)] public string? UtmSource { get; set; }
    [MaxLength(ForumUtmLimits.Max)] public string? UtmMedium { get; set; }
    [MaxLength(ForumUtmLimits.Max)] public string? UtmCampaign { get; set; }
    [MaxLength(ForumUtmLimits.Max)] public string? UtmTerm { get; set; }
    [MaxLength(ForumUtmLimits.Max)] public string? UtmContent { get; set; }

    /// <summary>UTC time the visitor ticked the consent box (required to submit).</summary>
    public DateTime ConsentAt { get; set; }

    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; }

    /// <summary>Where the admin is with this submission (default New); changed only from its admin screen.</summary>
    public LeadStatus Status { get; set; }

    /// <summary>The admin's internal note (never shown on the public site).</summary>
    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

public static class ForumUtmLimits
{
    /// <summary>The length of each UTM column (the server cuts longer values).</summary>
    public const int Max = 100;
}

/// <summary>«سجّل حضورك» — table ForumAttendRegistrations.</summary>
public sealed class ForumAttendRegistration : ForumFormEntry
{
    [MaxLength(200)] public string? Organization { get; set; }
    [MaxLength(150)] public string? JobTitle { get; set; }

    /// <summary>Snapshot of «الصفة» ("" when the admin had switched every option off).</summary>
    [Required(AllowEmptyStrings = true), MaxLength(100)] public string Role { get; set; } = "";

    [MaxLength(100)] public string? Country { get; set; }

    /// <summary>Snapshot of «الأيام».</summary>
    [Required(AllowEmptyStrings = true), MaxLength(150)] public string Days { get; set; } = "";
}

/// <summary>F19 «اطلب سعر الباقة» — table ForumPackageRequests.</summary>
public sealed class ForumPackageRequest : ForumFormEntry
{
    /// <summary>Arabic snapshot of the package as the visitor's select named it: its form name (Kicker, e.g. «الماسية PREMIUM»)
    /// when set, else its card title; "" when the admin had switched every package off.</summary>
    [Required(AllowEmptyStrings = true), MaxLength(200)] public string Package { get; set; } = "";
    [MaxLength(200)] public string? Organization { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
}

/// <summary>«احجز جناحك في المعرض» — table ForumExhibitBookings.</summary>
public sealed class ForumExhibitBooking : ForumFormEntry
{
    [Required, MaxLength(200)] public string Organization { get; set; } = "";
    [Required(AllowEmptyStrings = true), MaxLength(100)] public string Sector { get; set; } = "";
    [Required(AllowEmptyStrings = true), MaxLength(100)] public string BoothType { get; set; } = "";
    [MaxLength(1000)] public string? Notes { get; set; }
}

/// <summary>«كن شريكاً أو راعياً» — table ForumPartnerRequests.</summary>
public sealed class ForumPartnerRequest : ForumFormEntry
{
    [Required, MaxLength(200)] public string Organization { get; set; } = "";
    [Required(AllowEmptyStrings = true), MaxLength(100)] public string PartnershipType { get; set; } = "";
    [MaxLength(150)] public string? JobTitle { get; set; }
    [MaxLength(1000)] public string? Goals { get; set; }
}

/// <summary>«قدّم شركتك الناشئة» — table ForumStartupApplications.</summary>
public sealed class ForumStartupApplication : ForumFormEntry
{
    [Required, MaxLength(200)] public string StartupName { get; set; } = "";
    [Required(AllowEmptyStrings = true), MaxLength(100)] public string Sector { get; set; } = "";
    [Required(AllowEmptyStrings = true), MaxLength(100)] public string Stage { get; set; } = "";

    /// <summary>https only (validated on input).</summary>
    [MaxLength(500)] public string? WebsiteUrl { get; set; }

    [MaxLength(100)] public string? Country { get; set; }
    [Required, MaxLength(1000)] public string Pitch { get; set; } = "";
}
