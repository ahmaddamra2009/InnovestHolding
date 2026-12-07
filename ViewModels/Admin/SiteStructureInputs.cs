using System.ComponentModel.DataAnnotations;
using InnovestHolding.Infrastructure;
using F = InnovestHolding.Infrastructure.Localization.MessageKeys.Fields;
using K = InnovestHolding.Infrastructure.Localization.MessageKeys;

namespace InnovestHolding.ViewModels.Admin;

/// <summary>A list entry (Admin/ContentItems). The group is checked against the registry; the icon against the whitelist.
/// F19: the image fields (read only for a group with <see cref="Infrastructure.Content.ItemFields.Image"/>).</summary>
public class ContentItemInput : ImageFieldsInput
{
    [Required(ErrorMessage = K.Required)]
    [StringLength(40, ErrorMessage = K.MaxLength)]
    public string? Group { get; set; }

    [Display(Name = F.Text)]
    [Required(ErrorMessage = K.Required)]
    [StringLength(300, ErrorMessage = K.MaxLength)]
    public string? TextAr { get; set; }

    [Display(Name = F.TextEn)]
    [StringLength(300, ErrorMessage = K.MaxLength)]
    public string? TextEn { get; set; }

    [Display(Name = F.Description)]
    [StringLength(2000, ErrorMessage = K.MaxLength)]
    public string? DescriptionAr { get; set; }

    [Display(Name = F.DescriptionEn)]
    [StringLength(2000, ErrorMessage = K.MaxLength)]
    public string? DescriptionEn { get; set; }

    [StringLength(40, ErrorMessage = K.MaxLength)]
    public string? IconKey { get; set; }

    // F13a — the landing groups' extra fields (ContentItemGroup.Fields decides which are read; the others are ignored).
    // The limits are the model's (Models/ContentItem).
    [Display(Name = F.Kicker)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? KickerAr { get; set; }

    [Display(Name = F.KickerEn)]
    [StringLength(200, ErrorMessage = K.MaxLength)]
    public string? KickerEn { get; set; }

    [Display(Name = F.Tag)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? TagAr { get; set; }

    [Display(Name = F.TagEn)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? TagEn { get; set; }

    [Display(Name = F.LandingLink)]
    [StringLength(500, ErrorMessage = K.MaxLength)]
    public string? LinkUrl { get; set; }

    [Display(Name = F.LinkLabel)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? LinkLabelAr { get; set; }

    [Display(Name = F.LinkLabelEn)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? LinkLabelEn { get; set; }

    [Display(Name = F.Locality)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? LocalityAr { get; set; }

    [Display(Name = F.LocalityEn)]
    [StringLength(100, ErrorMessage = K.MaxLength)]
    public string? LocalityEn { get; set; }

    /// <summary>ISO 3166-1 alpha-2 (checked and upper-cased by the controller).</summary>
    [Display(Name = F.CountryCode)]
    [StringLength(2, ErrorMessage = K.MaxLength)]
    public string? CountryCode { get; set; }

    /// <summary>Cairo wall-clock time (datetime-local); stored as UTC in <c>HideAfterUtc</c>. Empty = always shown.</summary>
    [Display(Name = F.HideAfter)]
    [StringLength(25, ErrorMessage = K.MaxLength)]
    public string? HideAfterLocal { get; set; }

    /// <summary>F19: one of the group's variants (checked by the controller; unknown = refused).</summary>
    [StringLength(10, ErrorMessage = K.MaxLength)]
    public string? Variant { get; set; }
}

public class ContentItemUpdateInput : ContentItemInput
{
    public int Id { get; set; }

    [Display(Name = F.SortOrder)]
    [Range(0, 100_000, ErrorMessage = K.Range)]
    public int SortOrder { get; set; }

    public bool IsActive { get; set; }
}
