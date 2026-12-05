using System.ComponentModel.DataAnnotations;

namespace InnovestHolding.Models;

// F14 — one form, one table (Anas, 2026-12-05). The three forms that used to share a table with another form get their
// own: the Forum registration (was Registrations, Kind = forum), the startup application of «Join the Network» (was
// NetworkApplications, Kind = startup) and the Forum sponsorship enquiry (was SponsorshipEnquiries, Unit = forum).
// Migration SplitSharedLeadTables moves the existing rows with their ids. Same rules as every lead table: personal data,
// admin-only; option texts are Arabic SNAPSHOTS; Culture, ConsentAt, IsRead and CreatedAt are written by the server.

/// <summary>A registration from the Forum registration page (/forum/registration).</summary>
public class ForumRegistration : IInboxEntry, IConsentedEntry
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string Phone { get; set; } = "";

    /// <summary>Arabic name of the chosen interest option (snapshot: survives option edits/deletes).</summary>
    [MaxLength(100)]
    public string Interest { get; set; } = "";

    public int? InterestOptionId { get; set; }

    public InterestOption? InterestOption { get; set; }

    /// <summary>The event chosen on the form (null: any event, or the event was deleted later).</summary>
    public int? EventId { get; set; }

    public Event? Event { get; set; }

    /// <summary>Arabic title of the chosen event at registration time (snapshot: survives event edits/deletes).</summary>
    [MaxLength(200)]
    public string? EventTitle { get; set; }

    [MaxLength(200)]
    public string? Organization { get; set; }

    [MaxLength(150)]
    public string? JobTitle { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    /// <summary>UTC time the visitor ticked the consent box (required to submit).</summary>
    public DateTime ConsentAt { get; set; }

    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; }

    public LeadStatus Status { get; set; }

    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>A «Join the Network» application as a startup (the investor application stays in <see cref="NetworkApplication"/>).</summary>
public class StartupApplication : IInboxEntry, IConsentedEntry
{
    public int Id { get; set; }

    /// <summary>The founder's name.</summary>
    [Required, MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string? Phone { get; set; }

    [Required, MaxLength(100)]
    public string Country { get; set; } = "";

    /// <summary>The startup's name (required on the form; nullable like the column it came from).</summary>
    [MaxLength(200)]
    public string? StartupName { get; set; }

    /// <summary>The startup's sector (snapshot).</summary>
    [MaxLength(500)]
    public string? Sector { get; set; }

    [MaxLength(100)]
    public string? Stage { get; set; }

    [MaxLength(100)]
    public string? FundingSought { get; set; }

    [MaxLength(500)]
    public string? WebsiteUrl { get; set; }

    [MaxLength(1000)]
    public string? Pitch { get; set; }

    public DateTime ConsentAt { get; set; }

    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; }

    public LeadStatus Status { get; set; }

    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>A sponsorship enquiry for the Forum (the TV enquiry stays in <see cref="SponsorshipEnquiry"/>).</summary>
public class ForumSponsorshipEnquiry : IInboxEntry, IConsentedEntry
{
    public int Id { get; set; }

    /// <summary>The active Forum package chosen on the form, if any (FK SET NULL; <see cref="PackageTitle"/> is the snapshot).</summary>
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

    public LeadStatus Status { get; set; }

    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}
