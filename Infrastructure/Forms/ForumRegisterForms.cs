using System.Globalization;
using InnovestHolding.Data;
using InnovestHolding.Infrastructure.Content;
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

    public static readonly ForumRegisterTab AttendTab = new(Attend, "forum-attend", "fa",
        [ContentItemGroups.ForumAttendRoles, ContentItemGroups.ForumAttendDays]);
    public static readonly ForumRegisterTab ExhibitTab = new(Exhibit, "forum-exhibit", "fe",
        [ContentItemGroups.ForumExhibitSectors, ContentItemGroups.ForumBoothTypes]);
    public static readonly ForumRegisterTab PartnerTab = new(Partner, "forum-partner", "fp",
        [ContentItemGroups.ForumPartnerTypes]);
    public static readonly ForumRegisterTab StartupTab = new(Startup, "forum-startup", "fs",
        [ContentItemGroups.ForumStartupSectors, ContentItemGroups.ForumStartupStages]);

    /// <summary>The four tabs in page order (<see cref="Site.ForumLanding.RegisterTabs"/> is derived from it).</summary>
    public static readonly IReadOnlyList<ForumRegisterTab> All = [AttendTab, ExhibitTab, PartnerTab, StartupTab];

    /// <summary>Whether the tab is switched on in the snapshot (the stored neutral value is exactly "1").</summary>
    public static bool IsOn(SiteSnapshot s, string tab) =>
        s.Content.GetValueOrDefault(ContentKeys.Register.Switch(tab))?.Ar?.Trim() == ContentKeys.Register.On;
}

/// <summary>
/// The active options of ONE forum form's groups, read from the database on every POST (one query, never the cached
/// snapshot: an option the admin has just switched off is refused). The GET builds the selects from the snapshot.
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
            .Select(i => new { i.Group, Choice = new FormChoice(i.Id, i.TextAr, i.TextEn) })
            .ToListAsync(ct);
        return new ForumFormChoices(wanted.ToDictionary(g => g,
            g => (IReadOnlyList<FormChoice>)rows.Where(r => r.Group == g).Select(r => r.Choice).ToList(), StringComparer.Ordinal));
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
