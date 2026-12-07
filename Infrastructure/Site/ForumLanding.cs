using System.Globalization;

namespace InnovestHolding.Infrastructure.Site;

/// <summary>Where the countdown stands at a given instant (F13a).</summary>
public enum CountdownState
{
    /// <summary>No (valid) start and end: the card shows the logo and the note only.</summary>
    Off,
    Before,
    Live,
    After,
}

/// <summary>The countdown at one instant: the state and, before the start, the remaining time (never negative).</summary>
public readonly record struct CountdownTime(CountdownState State, int Days, int Hours, int Minutes, int Seconds);

/// <summary>
/// F13a — the forum landing's code constants: the in-page anchors (never admin data), the link whitelist of
/// <see cref="Content.ContentRule.LandingLink"/> and the countdown's state. Everything is decided per request from the
/// instant passed in (TimeProvider), never at snapshot load.
/// </summary>
public static class ForumLanding
{
    /// <summary>The landing's section keys (PageSections) → the id of their &lt;section&gt;.</summary>
    public static readonly IReadOnlyDictionary<string, string> Anchors = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["hero"] = "top",
        ["logos"] = "logos",
        ["stats"] = "stats",
        ["overview"] = "about",
        ["past_editions"] = "editions",
        ["tiktok"] = "tiktok",
        ["angel"] = "angel",
        ["program"] = "program",
        ["dates"] = "dates",
        ["packages"] = "packages",
        ["exhibit"] = "exhibit",
        ["startups"] = "startups",
        ["tiers"] = "partners",
        ["register"] = "register",
        ["venues"] = "venues",
        ["volunteer"] = "volunteer",
        ["faq"] = "faq",
        ["final_cta"] = "final",
    };

    /// <summary>
    /// The register tabs a link may open, in page order: the keys of <see cref="Forms.ForumRegisterTabs.All"/> (one source
    /// of truth: a tab added there is a link target here). Rendered by the register section while the tab is switched on.
    /// </summary>
    public static readonly IReadOnlyList<string> RegisterTabs = [.. Forms.ForumRegisterTabs.All.Select(t => t.Key)];

    /// <summary>The in-page targets a button may point to (#…): the anchors the admin can see named, plus the register tabs.</summary>
    public static readonly IReadOnlyList<string> LinkAnchors =
    [
        "about", "editions", "videos", "tiktok", "program", "packages", "exhibit", "startups", "partners", "faq", "venues", "volunteer",
        "register",
        .. RegisterTabs.Select(t => "register-" + t),
    ];

    /// <summary>"#about", "#register-attend"… (exact, case-sensitive).</summary>
    public static bool IsAnchorLink(string? value) =>
        value is { Length: > 1 } && value[0] == '#' && LinkAnchors.Contains(value[1..], StringComparer.Ordinal);

    /// <summary>The section anchor a link anchor needs on the page ("register-attend" → "register").</summary>
    public static string SectionAnchorOf(string linkAnchor) =>
        linkAnchor.StartsWith("register-", StringComparison.Ordinal) ? "register" : linkAnchor;

    /// <summary>
    /// The countdown at <paramref name="now"/>: <see cref="CountdownState.Off"/> unless both instants are set and the end
    /// is not before the start (and both are within CairoTime's years); before the start the remaining days (floor) and h/m/s; never a negative number.
    /// </summary>
    public static CountdownTime Countdown(DateTime? startUtc, DateTime? endUtc, DateTimeOffset now)
    {
        if (startUtc is not { } start || endUtc is not { } end || end < start || !CairoTime.InRange(start) || !CairoTime.InRange(end))
            return new(CountdownState.Off, 0, 0, 0, 0);
        var at = now.UtcDateTime;
        if (at > end) return new(CountdownState.After, 0, 0, 0, 0);
        if (at >= start) return new(CountdownState.Live, 0, 0, 0, 0);
        var left = start - at;
        // Whole seconds remaining, rounded up so the display reaches 0 exactly at the start.
        var total = (long)Math.Ceiling(left.TotalSeconds);
        return new(CountdownState.Before, (int)(total / 86400), (int)(total % 86400 / 3600), (int)(total % 3600 / 60), (int)(total % 60));
    }

    /// <summary>"05" — two digits, Western, for the hours/minutes/seconds cells.</summary>
    public static string Two(int n) => n.ToString("00", CultureInfo.InvariantCulture);

    public static string State(CountdownState s) => s switch
    {
        CountdownState.Before => "before",
        CountdownState.Live => "live",
        CountdownState.After => "after",
        _ => "off",
    };
}
