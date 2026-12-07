using System.ComponentModel.DataAnnotations;

namespace InnovestHolding.Models;

/// <summary>
/// One entry of a bilingual list shown on a page (core values, sectors, services of a unit…). <see cref="Group"/> is a
/// key of Infrastructure/Content/ContentItemGroups; <see cref="IconKey"/> is a key of Infrastructure/Content/Icons (the
/// SVG comes from code, never from the database).
/// </summary>
public class ContentItem
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string Group { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string TextAr { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? TextEn { get; set; }

    [MaxLength(3370)]
    public string? DescriptionAr { get; set; }

    [MaxLength(3370)]
    public string? DescriptionEn { get; set; }

    [MaxLength(40)]
    public string? IconKey { get; set; }

    // ── F13a landing fields (NULL = not used by this group; ContentItemGroup.Fields says which apply) ──

    /// <summary>Date line above a card title (programme day, venue).</summary>
    [MaxLength(200)]
    public string? KickerAr { get; set; }

    [MaxLength(200)]
    public string? KickerEn { get; set; }

    /// <summary>Chip text ("الحضور بالدعوة").</summary>
    [MaxLength(100)]
    public string? TagAr { get; set; }

    [MaxLength(100)]
    public string? TagEn { get; set; }

    /// <summary>A venue map (https) or a card button target (ContentRule.LandingLink).</summary>
    [MaxLength(500)]
    public string? LinkUrl { get; set; }

    [MaxLength(100)]
    public string? LinkLabelAr { get; set; }

    [MaxLength(100)]
    public string? LinkLabelEn { get; set; }

    /// <summary>A venue's city (Event JSON-LD addressLocality; fix round 1, Noor).</summary>
    [MaxLength(100)]
    public string? LocalityAr { get; set; }

    [MaxLength(100)]
    public string? LocalityEn { get; set; }

    /// <summary>A venue's ISO 3166-1 alpha-2 country code (Event JSON-LD addressCountry), e.g. EG.</summary>
    [MaxLength(2)]
    public string? CountryCode { get; set; }

    /// <summary>The item disappears from the page from this instant (UTC; edited in Cairo time).</summary>
    public DateTime? HideAfterUtc { get; set; }

    // ── F19 landing fields (NULL = not used by this group) ──

    /// <summary>An image uploaded from the admin (one owner: this row). Wins over <see cref="ImagePath"/>.</summary>
    public int? ImageId { get; set; }
    public MediaFile? Image { get; set; }

    /// <summary>
    /// A bundled image (wwwroot/assets/forum/landing/…) the migration AddForumLandingV2 set: shown only while the path is in
    /// Infrastructure/Content/ForumLandingAssets (checked on read) and no image was uploaded. Never written by the admin.
    /// </summary>
    [MaxLength(200)]
    public string? ImagePath { get; set; }

    /// <summary>A layout choice of the group (Infrastructure/Content/ContentItemGroups: «wide», «tall», a package tone…).</summary>
    [MaxLength(10)]
    public string? Variant { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
