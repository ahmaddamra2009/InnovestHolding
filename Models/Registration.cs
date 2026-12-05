using System.ComponentModel.DataAnnotations;

namespace InnovestHolding.Models;

/// <summary>A quick registration (the home page's register section). One form, one table (F14).</summary>
public class Registration : IInboxEntry
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(200)]
    public string Email { get; set; } = "";

    [MaxLength(50)]
    public string Phone { get; set; } = "";

    /// <summary>Arabic name of the chosen option when the visitor registered (snapshot: survives option edits/deletes).</summary>
    [MaxLength(100)]
    public string Interest { get; set; } = "";

    public int? InterestOptionId { get; set; }

    public InterestOption? InterestOption { get; set; }

    /// <summary>
    /// The value of the admin inbox's type for this form (F14: the quick registration is the only form that writes this
    /// table; the Forum registration form writes <see cref="ForumRegistration"/>).
    /// </summary>
    public const string Quick = "quick";

    /// <summary>Page language the visitor submitted from ("ar" / "en"); written by the server, never bound.</summary>
    [MaxLength(5)]
    public string Culture { get; set; } = "ar";

    public bool IsRead { get; set; } = false;

    /// <summary>Where the admin is with this lead (existing rows: New).</summary>
    public LeadStatus Status { get; set; }

    /// <summary>The admin's internal note (never shown on the public site).</summary>
    [MaxLength(LeadLimits.NoteMax)]
    public string? AdminNote { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
