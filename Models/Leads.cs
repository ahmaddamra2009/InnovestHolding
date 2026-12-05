using System.ComponentModel.DataAnnotations;

namespace InnovestHolding.Models;

// The lead tables of the public forms (Join the Network, sponsorship enquiry, opportunity interest). Leads are personal
// data: admin-only, never shown on the public site. Every option text is a SNAPSHOT of the Arabic text at submission
// time (an option edit or delete never rewrites a lead). Culture, ConsentAt, IsRead and CreatedAt are written by the
// server, never bound from a request.

/// <summary>The admin's workflow state of a lead. Stored as a number; the labels come from the resx.</summary>
public enum LeadStatus
{
    New = 0,
    Contacted = 1,
    Closed = 2,
}

/// <summary>What the admin inbox reads and changes on every lead table.</summary>
public interface ILead
{
    int Id { get; }
    bool IsRead { get; set; }
    LeadStatus Status { get; set; }
    string? AdminNote { get; set; }
}

/// <summary>
/// F14 — what every form's admin screen reads from its table (FormInboxController): one table per form, so the screen
/// code is shared but the rows never are. The name column differs per form (named by the screen).
/// </summary>
public interface IInboxEntry : ILead
{
    string Email { get; }
    string? Phone { get; }
    string Culture { get; }
    DateTime CreatedAt { get; }
}

/// <summary>A form with a consent checkbox (every lead form except the home page's quick registration).</summary>
public interface IConsentedEntry
{
    DateTime ConsentAt { get; }
}

public static class LeadLimits
{
    /// <summary>The internal note's column length.</summary>
    public const int NoteMax = 2000;
}

/// <summary>
/// A «Join the Network» application as an INVESTOR. The startup application has its own table since F14
/// (<see cref="StartupApplication"/>).
/// </summary>
public class NetworkApplication : IInboxEntry, IConsentedEntry
{
    /// <summary>The «Kind» values the public Join form posts (investor → this table, startup → StartupApplications).</summary>
    public const string Investor = "investor";
    public const string Startup = "startup";

    public int Id { get; set; }

    /// <summary>The investor's name.</summary>
    [Required, MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string? Phone { get; set; }

    [Required, MaxLength(100)]
    public string Country { get; set; } = "";

    /// <summary>The investor's organisation.</summary>
    [MaxLength(200)]
    public string? Organization { get; set; }

    [MaxLength(100)]
    public string? InvestorType { get; set; }

    [MaxLength(100)]
    public string? TicketSize { get; set; }

    /// <summary>The sectors of interest, joined.</summary>
    [MaxLength(500)]
    public string? Sectors { get; set; }

    [MaxLength(500)]
    public string? LinkedInUrl { get; set; }

    [MaxLength(2000)]
    public string? Message { get; set; }

    /// <summary>UTC time the visitor ticked the consent box (required to submit).</summary>
    public DateTime ConsentAt { get; set; }

    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; }

    /// <summary>Where the admin is with this lead (default New); changed only from the admin inbox.</summary>
    public LeadStatus Status { get; set; }

    /// <summary>The admin's internal note (never shown on the public site).</summary>
    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// A sponsorship enquiry for the TV Program. The Forum enquiry has its own table since F14
/// (<see cref="ForumSponsorshipEnquiry"/>).
/// </summary>
public class SponsorshipEnquiry : IInboxEntry, IConsentedEntry
{
    /// <summary>The «Unit» values the public sponsorship form posts (tv → this table, forum → ForumSponsorshipEnquiries).</summary>
    public const string Forum = "forum";
    public const string Tv = "tv";

    public int Id { get; set; }

    /// <summary>
    /// The active TV package chosen on the form, if any. Foreign key to SponsorshipPackages, ON DELETE
    /// SET NULL: deleting the package keeps the enquiry and its <see cref="PackageTitle"/> snapshot.
    /// </summary>
    public int? PackageId { get; set; }
    public SponsorshipPackage? Package { get; set; }

    [MaxLength(150)]
    public string? PackageTitle { get; set; }

    [Required, MaxLength(200)]
    public string CompanyName { get; set; } = "";

    [Required, MaxLength(200)]
    public string ContactName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(2000)]
    public string? Message { get; set; }

    public DateTime ConsentAt { get; set; }

    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; }

    /// <summary>Where the admin is with this lead (default New); changed only from the admin inbox.</summary>
    public LeadStatus Status { get; set; }

    /// <summary>The admin's internal note (never shown on the public site).</summary>
    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// «Express interest» in investment opportunities. <see cref="OpportunityId"/> is null for an interest in the network's
/// opportunities in general; otherwise it names a published opportunity that was open for interest when the form was
/// posted. Foreign key to InvestmentOpportunities, ON DELETE SET NULL: deleting the opportunity keeps the lead and its
/// <see cref="OpportunityTitle"/> snapshot.
/// </summary>
public class OpportunityInterest : IInboxEntry, IConsentedEntry
{
    public int Id { get; set; }

    public int? OpportunityId { get; set; }
    public InvestmentOpportunity? Opportunity { get; set; }

    [MaxLength(200)]
    public string? OpportunityTitle { get; set; }

    [Required, MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(2000)]
    public string? Message { get; set; }

    public DateTime ConsentAt { get; set; }

    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; }

    /// <summary>Where the admin is with this lead (default New); changed only from the admin inbox.</summary>
    public LeadStatus Status { get; set; }

    /// <summary>The admin's internal note (never shown on the public site).</summary>
    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}
