using System.ComponentModel.DataAnnotations;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Forms;
using K = InnovestHolding.Infrastructure.Localization.MessageKeys;

namespace InnovestHolding.ViewModels.Public;

// F13b — the POST bodies of the forum landing's register forms (/forms/forum-{attend,package,exhibit,partner,startup} and the
// /en twins). F13b-CONTRACT.md §2. Lengths mirror the columns; option fields are ids the controller checks against the
// ACTIVE rows of the form's OWN option groups (a required select is required only while its list has an active option).
// Nothing here binds to an entity; Culture, ConsentAt, CreatedAt, IsRead and Status are the server's. Every free-text
// field drops control and format characters as it is bound (ForumText.Strip: bidi overrides, zero-width…), so the
// required and length checks see the value that is stored.
//
// Not derived from LeadInputBase (ARCHITECTURE-F13b §4.2 said so): Phone is REQUIRED on all five forms and FullName is
// labelled differently per form (name / contact person / founder), so each declares its own Display name and the error
// message names the field exactly as the form's label does.

public abstract class ForumFormInputBase
{
    [Display(Name = K.ForumForms.Email)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    [ContactEmail]
    public string? Email { get; set; }

    /// <summary>The consent checkbox (value "true"); the server stores the time it was given.</summary>
    [Display(Name = K.Fields.Consent)]
    [MustBeTrue]
    public bool Consent { get; set; }

    /// <summary>Honeypot — hidden from people; must stay empty.</summary>
    public string? Website { get; set; }

    // Campaign attribution (hidden inputs filled by the page script). Never validated: cleaned by ForumUtm.Clean.
    public string? UtmSource { get; set; }
    public string? UtmMedium { get; set; }
    public string? UtmCampaign { get; set; }
    public string? UtmTerm { get; set; }
    public string? UtmContent { get; set; }

    public const string PhonePattern = @"^[0-9+\-\s().]*$";
}

/// <summary>POST /forms/forum-attend.</summary>
public sealed class ForumAttendInput : ForumFormInputBase
{
    [Display(Name = K.ForumForms.AttendName)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? FullName { get => _fullName; set => _fullName = ForumText.Strip(value); }
    private string? _fullName;

    [Display(Name = K.ForumForms.AttendOrganization)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? Organization { get => _organization; set => _organization = ForumText.Strip(value); }
    private string? _organization;

    [Display(Name = K.ForumForms.JobTitle)]
    [StringLength(150, ErrorMessage = K.MaxLength)]
    public string? JobTitle { get => _jobTitle; set => _jobTitle = ForumText.Strip(value); }
    private string? _jobTitle;

    [Display(Name = K.ForumForms.Role)]
    public int? RoleId { get; set; }

    [Display(Name = K.ForumForms.PhoneWhatsapp)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(50, ErrorMessage = K.MaxLength)]
    [RegularExpression(PhonePattern, ErrorMessage = K.Phone)]
    public string? Phone { get; set; }

    [Display(Name = K.ForumForms.Country)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? Country { get => _country; set => _country = ForumText.Strip(value); }
    private string? _country;

    [Display(Name = K.ForumForms.Days)]
    public int? DaysId { get; set; }
}

/// <summary>POST /forms/forum-exhibit. FullName is the contact person.</summary>
public sealed class ForumExhibitInput : ForumFormInputBase
{
    [Display(Name = K.ForumForms.ExhibitOrganization)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? Organization { get => _organization; set => _organization = ForumText.Strip(value); }
    private string? _organization;

    [Display(Name = K.ForumForms.Sector)]
    public int? SectorId { get; set; }

    [Display(Name = K.ForumForms.ContactName)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? FullName { get => _fullName; set => _fullName = ForumText.Strip(value); }
    private string? _fullName;

    [Display(Name = K.ForumForms.BoothType)]
    public int? BoothTypeId { get; set; }

    [Display(Name = K.ForumForms.PhoneWhatsapp)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(50, ErrorMessage = K.MaxLength)]
    [RegularExpression(PhonePattern, ErrorMessage = K.Phone)]
    public string? Phone { get; set; }

    [Display(Name = K.ForumForms.Notes)]
    [StringLength(1000, ErrorMessage = K.MaxLength)]
    public string? Notes { get => _notes; set => _notes = ForumText.Strip(value, multiline: true); }
    private string? _notes;
}

/// <summary>POST /forms/forum-partner.</summary>
public sealed class ForumPartnerInput : ForumFormInputBase
{
    [Display(Name = K.ForumForms.PartnerOrganization)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? Organization { get => _organization; set => _organization = ForumText.Strip(value); }
    private string? _organization;

    [Display(Name = K.ForumForms.PartnershipType)]
    public int? PartnershipTypeId { get; set; }

    [Display(Name = K.ForumForms.PartnerName)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? FullName { get => _fullName; set => _fullName = ForumText.Strip(value); }
    private string? _fullName;

    [Display(Name = K.ForumForms.JobTitle)]
    [StringLength(150, ErrorMessage = K.MaxLength)]
    public string? JobTitle { get => _jobTitle; set => _jobTitle = ForumText.Strip(value); }
    private string? _jobTitle;

    [Display(Name = K.ForumForms.PhoneWhatsapp)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(50, ErrorMessage = K.MaxLength)]
    [RegularExpression(PhonePattern, ErrorMessage = K.Phone)]
    public string? Phone { get; set; }

    [Display(Name = K.ForumForms.Goals)]
    [StringLength(1000, ErrorMessage = K.MaxLength)]
    public string? Goals { get => _goals; set => _goals = ForumText.Strip(value, multiline: true); }
    private string? _goals;
}

/// <summary>POST /forms/forum-startup. FullName is the founder; WebsiteUrl is the startup's site (Website = honeypot).</summary>
public sealed class ForumStartupInput : ForumFormInputBase
{
    [Display(Name = K.ForumForms.StartupName)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? StartupName { get => _startupName; set => _startupName = ForumText.Strip(value); }
    private string? _startupName;

    [Display(Name = K.ForumForms.FounderName)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? FullName { get => _fullName; set => _fullName = ForumText.Strip(value); }
    private string? _fullName;

    [Display(Name = K.ForumForms.Sector)]
    public int? SectorId { get; set; }

    [Display(Name = K.ForumForms.Stage)]
    public int? StageId { get; set; }

    [Display(Name = K.ForumForms.PhoneWhatsapp)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(50, ErrorMessage = K.MaxLength)]
    [RegularExpression(PhonePattern, ErrorMessage = K.Phone)]
    public string? Phone { get; set; }

    [Display(Name = K.ForumForms.Website)]
    [StringLength(500, ErrorMessage = K.MaxLength)]
    [HttpsUrl]
    [RegularExpression(JoinInput.SafeUrlChars, ErrorMessage = K.HttpsUrl)]
    public string? WebsiteUrl { get; set; }

    [Display(Name = K.ForumForms.Country)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? Country { get => _country; set => _country = ForumText.Strip(value); }
    private string? _country;

    [Display(Name = K.ForumForms.Pitch)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(1000, ErrorMessage = K.MaxLength)]
    public string? Pitch { get => _pitch; set => _pitch = ForumText.Strip(value, multiline: true); }
    private string? _pitch;
}

/// <summary>POST /forms/forum-package (F19): a price request for one of the packages shown on the page.</summary>
public sealed class ForumPackageInput : ForumFormInputBase
{
    [Display(Name = K.ForumForms.Package)]
    public int? PackageId { get; set; }

    [Display(Name = K.ForumForms.AttendName)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? FullName { get => _fullName; set => _fullName = ForumText.Strip(value); }
    private string? _fullName;

    [Display(Name = K.ForumForms.AttendOrganization)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? Organization { get => _organization; set => _organization = ForumText.Strip(value); }
    private string? _organization;

    [Display(Name = K.ForumForms.Country)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? Country { get => _country; set => _country = ForumText.Strip(value); }
    private string? _country;

    [Display(Name = K.ForumForms.PhoneWhatsapp)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(50, ErrorMessage = K.MaxLength)]
    [RegularExpression(PhonePattern, ErrorMessage = K.Phone)]
    public string? Phone { get; set; }

    [Display(Name = K.ForumForms.PackageNotes)]
    [StringLength(1000, ErrorMessage = K.MaxLength)]
    public string? Notes { get => _notes; set => _notes = ForumText.Strip(value, multiline: true); }
    private string? _notes;
}

/// <summary>
/// The fields of each forum register form in the order the source landing shows them (F13b-CONTRACT.md §2): a refused POST
/// lists its errors in this order and the page focuses the first.
/// </summary>
public static class ForumFieldOrder
{
    public static readonly string[] Attend =
        ["FullName", "Organization", "JobTitle", "RoleId", "Email", "Phone", "Country", "DaysId", "Consent"];

    public static readonly string[] Exhibit =
        ["Organization", "SectorId", "FullName", "BoothTypeId", "Email", "Phone", "Notes", "Consent"];

    public static readonly string[] Partner =
        ["Organization", "PartnershipTypeId", "FullName", "JobTitle", "Email", "Phone", "Goals", "Consent"];

    public static readonly string[] Package =
        ["PackageId", "FullName", "Organization", "Country", "Email", "Phone", "Notes", "Consent"];

    public static readonly string[] Startup =
        ["StartupName", "FullName", "SectorId", "StageId", "Email", "Phone", "WebsiteUrl", "Country", "Pitch", "Consent"];
}
