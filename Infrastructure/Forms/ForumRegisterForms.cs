using System.Globalization;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Infrastructure.Forms;

/// <summary>
/// F13b — one register tab of the forum landing: its key (attend…), its form endpoint name (/forms/{FormName}), its id
/// prefix on the page and its OWN option groups (each group belongs to exactly one form).
/// </summary>
public sealed record ForumRegisterTab(string Key, string FormName, string IdPrefix, IReadOnlyList<string> Groups)
{
    /// <summary>SiteContents key of the tab's on/off switch.</summary>
    public string SwitchKey => ContentKeys.Register.Switch(Key);
}

public static class ForumRegisterTabs
{
    public const string Attend = "attend";
    public const string Exhibit = "exhibit";
    public const string Partner = "partner";
    public const string Startup = "startup";
    public const string Package = "package";

    public static readonly ForumRegisterTab AttendTab = new(Attend, "forum-attend", "fa",
        [ContentItemGroups.ForumAttendRoles, ContentItemGroups.ForumAttendDays]);
    public static readonly ForumRegisterTab ExhibitTab = new(Exhibit, "forum-exhibit", "fe",
        [ContentItemGroups.ForumExhibitSectors, ContentItemGroups.ForumBoothTypes]);
    public static readonly ForumRegisterTab PartnerTab = new(Partner, "forum-partner", "fp",
        [ContentItemGroups.ForumPartnerTypes]);
    public static readonly ForumRegisterTab StartupTab = new(Startup, "forum-startup", "fs",
        [ContentItemGroups.ForumStartupSectors, ContentItemGroups.ForumStartupStages]);
    /// <summary>F19: «اطلب سعر الباقة» — its one list is the packages section's own cards (ContentItemGroups.ForumPackages).</summary>
    public static readonly ForumRegisterTab PackageTab = new(Package, "forum-package", "fk", [ContentItemGroups.ForumPackages]);

    /// <summary>The five tabs in page order (<see cref="Site.ForumLanding.RegisterTabs"/> is derived from it).</summary>
    public static readonly IReadOnlyList<ForumRegisterTab> All = [AttendTab, PackageTab, ExhibitTab, PartnerTab, StartupTab];

    /// <summary>Whether the tab is switched on in the snapshot (the stored neutral value is exactly "1").</summary>
    public static bool IsOn(SiteSnapshot s, string tab) =>
        s.Content.GetValueOrDefault(ContentKeys.Register.Switch(tab))?.Ar?.Trim() == ContentKeys.Register.On;

    /// <summary>F19: the moment the tab's form closes (UTC), or null when none is set or it is malformed.</summary>
    public static DateTime? ClosesAt(IReadOnlyDictionary<string, TextPair> content, string tab) =>
        CairoTime.ParseStored(content.GetValueOrDefault(ContentKeys.Register.Until(tab))?.Ar);

    /// <summary>F19: the tab's form still takes submissions at <paramref name="now"/> (no closing moment, an out-of-range
    /// one — treated as none — or one still ahead). The switch is separate: an open form of a switched-off tab is not shown.</summary>
    public static bool IsOpenAt(IReadOnlyDictionary<string, TextPair> content, string tab, DateTimeOffset now) =>
        ClosesAt(content, tab) is not { } t || !CairoTime.InRange(t) || now.UtcDateTime < DateTime.SpecifyKind(t, DateTimeKind.Utc);
}

/// <summary>
/// F19: one visible field of a forum register form — its input name (as posted and as listed in ForumFieldOrder), the resx
/// key of its default label (the same key as the input's [Display] name) and that label's Arabic text, which the admin
/// editor shows to say which field the key renames.
/// </summary>
public sealed record ForumField(string Name, string LabelKey, string AdminName);

/// <summary>
/// F19 (Anas): the field labels of every register tab are editable in the admin, Arabic and English, one SiteContents key
/// per tab and field (<see cref="ContentKeys.Register.Label"/>). Each language stands alone: the page shows the admin's
/// label of its own language, and when that is empty the resx label of its own language (never the other language's admin
/// text) — so with both empty, as the migration inserts them, the page is unchanged. The same label names the field in
/// the client messages (data-msg-*) and in the server's validation messages.
/// </summary>
public static class ForumFieldLabels
{
    private static ForumField F(string name, string labelKey, string adminName) => new(name, labelKey, adminName);

    private static readonly ForumField Email = F("Email", MessageKeys.ForumForms.Email, "البريد الإلكتروني");
    private static readonly ForumField Country = F("Country", MessageKeys.ForumForms.Country, "الدولة");

    /// <summary>The visible fields of each tab in page order (ForumFieldOrder without Consent, whose text is a key already).</summary>
    private static readonly Dictionary<string, IReadOnlyList<ForumField>> ByTab = new(StringComparer.Ordinal)
    {
        [ForumRegisterTabs.Attend] =
        [
            F("FullName", MessageKeys.ForumForms.AttendName, "الاسم بالكامل"),
            F("Organization", MessageKeys.ForumForms.AttendOrganization, "الجهة / الشركة"),
            F("JobTitle", MessageKeys.ForumForms.JobTitle, "المسمى الوظيفي"),
            F("RoleId", MessageKeys.ForumForms.Role, "الصفة"),
            Email,
            F("Phone", MessageKeys.ForumForms.PhoneWhatsapp, "رقم الموبايل (واتساب)"),
            Country,
            F("DaysId", MessageKeys.ForumForms.Days, "الأيام"),
        ],
        [ForumRegisterTabs.Package] =
        [
            F("PackageId", MessageKeys.ForumForms.Package, "الباقة"),
            F("FullName", MessageKeys.ForumForms.AttendName, "الاسم بالكامل"),
            F("Organization", MessageKeys.ForumForms.AttendOrganization, "الجهة / الشركة"),
            Country,
            Email,
            F("Phone", MessageKeys.ForumForms.PhoneWhatsapp, "رقم الموبايل (واتساب)"),
            F("Notes", MessageKeys.ForumForms.PackageNotes, "ملاحظات أو استفسارات"),
        ],
        [ForumRegisterTabs.Exhibit] =
        [
            F("Organization", MessageKeys.ForumForms.ExhibitOrganization, "اسم الشركة / الجهة"),
            F("SectorId", MessageKeys.ForumForms.Sector, "القطاع"),
            F("FullName", MessageKeys.ForumForms.ContactName, "اسم مسؤول التواصل"),
            F("BoothTypeId", MessageKeys.ForumForms.BoothType, "نوع الجناح"),
            Email,
            F("Phone", MessageKeys.ForumForms.PhoneWhatsapp, "رقم الموبايل (واتساب)"),
            F("Notes", MessageKeys.ForumForms.Notes, "ملاحظات (مساحة مطلوبة، متطلبات خاصة)"),
        ],
        [ForumRegisterTabs.Partner] =
        [
            F("Organization", MessageKeys.ForumForms.PartnerOrganization, "اسم الجهة"),
            F("PartnershipTypeId", MessageKeys.ForumForms.PartnershipType, "نوع الشراكة"),
            F("FullName", MessageKeys.ForumForms.PartnerName, "الاسم"),
            F("JobTitle", MessageKeys.ForumForms.JobTitle, "المسمى الوظيفي"),
            Email,
            F("Phone", MessageKeys.ForumForms.PhoneWhatsapp, "رقم الموبايل (واتساب)"),
            F("Goals", MessageKeys.ForumForms.Goals, "ما الذي تودون تحقيقه من الشراكة؟"),
        ],
        [ForumRegisterTabs.Startup] =
        [
            F("StartupName", MessageKeys.ForumForms.StartupName, "اسم الشركة الناشئة / المشروع"),
            F("FullName", MessageKeys.ForumForms.FounderName, "اسم المؤسس"),
            F("SectorId", MessageKeys.ForumForms.Sector, "القطاع"),
            F("StageId", MessageKeys.ForumForms.Stage, "المرحلة"),
            Email,
            F("Phone", MessageKeys.ForumForms.PhoneWhatsapp, "رقم الموبايل (واتساب)"),
            F("WebsiteUrl", MessageKeys.ForumForms.Website, "الموقع أو رابط العرض التقديمي"),
            Country,
            F("Pitch", MessageKeys.ForumForms.Pitch, "نبذة عن المشروع (3 أسطر)"),
        ],
    };

    /// <summary>The tab's visible fields in page order (empty for an unknown tab).</summary>
    public static IReadOnlyList<ForumField> Of(string tab) => ByTab.GetValueOrDefault(tab) ?? [];

    /// <summary>The labels the admin set for the tab in the page language, by field name; a field whose value is empty in
    /// that language is absent (its resx label applies).</summary>
    public static IReadOnlyDictionary<string, string> Custom(IReadOnlyDictionary<string, TextPair> content, string tab, bool english)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in Of(tab))
        {
            var row = content.GetValueOrDefault(ContentKeys.Register.Label(tab, field.Name));
            var value = english ? row?.En : row?.Ar;
            if (!string.IsNullOrWhiteSpace(value)) labels[field.Name] = value.Trim();
        }
        return labels;
    }
}

/// <summary>
/// The active options of ONE forum form's groups, read from the database on every POST (one query, never the cached
/// snapshot: an option the admin has just switched off is refused). The GET builds the selects from the snapshot.
/// A package (<see cref="ContentItemGroups.ForumPackages"/>) is named as its select shows it: its form name (Kicker)
/// when set, else its card title — so the request stores what the visitor picked.
/// </summary>
public sealed class ForumFormChoices
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<FormChoice>> _byGroup;

    private ForumFormChoices(IReadOnlyDictionary<string, IReadOnlyList<FormChoice>> byGroup) => _byGroup = byGroup;

    /// <summary>One query for exactly <paramref name="groups"/> (the form's own lists).</summary>
    public static async Task<ForumFormChoices> LoadAsync(AppDbContext db, IReadOnlyList<string> groups, CancellationToken ct)
    {
        var wanted = groups.ToArray();
        var rows = await db.ContentItems.AsNoTracking()
            .Where(i => i.IsActive && wanted.Contains(i.Group))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => new { i.Group, i.Id, i.TextAr, i.TextEn, i.KickerAr, i.KickerEn })
            .ToListAsync(ct);
        var choices = rows.Select(r => new
        {
            r.Group,
            Choice = r.Group == ContentItemGroups.ForumPackages && !string.IsNullOrWhiteSpace(r.KickerAr)
                ? new FormChoice(r.Id, r.KickerAr, r.KickerEn)
                : new FormChoice(r.Id, r.TextAr, r.TextEn),
        }).ToList();
        return new ForumFormChoices(wanted.ToDictionary(g => g,
            g => (IReadOnlyList<FormChoice>)choices.Where(r => r.Group == g).Select(r => r.Choice).ToList(), StringComparer.Ordinal));
    }

    /// <summary>The active options of one of the loaded groups (empty for a group that was not loaded).</summary>
    public IReadOnlyList<FormChoice> Of(string group) => _byGroup.GetValueOrDefault(group) ?? [];
}

/// <summary>
/// F13b: the character filter of every free-text value a forum form posts (names, organization, notes, pitch, UTM…).
/// Removes control characters (Unicode Cc) and format characters (Cf: bidi overrides and isolates such as U+202E,
/// zero-width characters, the BOM), so a value cannot look different in the admin list, detail screen or CSV from what
/// it is (display spoofing). A multi-line field keeps its line feeds (a CR is dropped, so CRLF becomes LF).
/// </summary>
public static class ForumText
{
    /// <summary>The value without control and format characters (line feeds kept when <paramref name="multiline"/>); null stays null.</summary>
    public static string? Strip(string? value, bool multiline = false)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var kept = new System.Text.StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (multiline && c == '\n') { kept.Append(c); continue; }
            if (!char.IsControl(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format) kept.Append(c);
        }
        return kept.Length == value.Length ? value : kept.ToString();
    }
}

/// <summary>F13b: the UTM values a forum form posts, made safe to store and to show.</summary>
public static class ForumUtm
{
    /// <summary>
    /// Trimmed, without control or format characters (bidi overrides, zero-width…), cut to <see cref="ForumUtmLimits.Max"/>;
    /// empty → null. Never a reason to refuse a submission.
    /// </summary>
    public static string? Clean(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        var t = ForumText.Strip(value, multiline: false)!.Trim();
        if (t.Length == 0) return null;
        if (t.Length > ForumUtmLimits.Max)
        {
            t = t[..ForumUtmLimits.Max];
            // Never leave half of a surrogate pair at the cut.
            if (char.IsHighSurrogate(t[^1])) t = t[..^1];
            t = t.TrimEnd();
        }
        return t.Length == 0 ? null : t;
    }
}
