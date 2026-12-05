using System.Globalization;

namespace InnovestHolding.Infrastructure;

/// <summary>
/// The forum's time zone (F13a countdown, key-date hide-after): the admin types Cairo wall-clock time, the database keeps
/// UTC. Resolved by name — the IANA id first, then the Windows id (production is IIS on Windows; without ICU only the
/// Windows id exists) — so Egypt's summer time follows the OS zone data, never a fixed offset. When neither id resolves,
/// <see cref="Zone"/> is null and the editor refuses the fields (no guessed offset).
/// </summary>
public static class CairoTime
{
    public const string IanaId = "Africa/Cairo";
    public const string WindowsId = "Egypt Standard Time";

    /// <summary>The value format of an &lt;input type="datetime-local"&gt; (minutes).</summary>
    public const string LocalInputFormat = "yyyy-MM-dd'T'HH:mm";

    /// <summary>How a UTC instant is stored in SiteContents (neutral text).</summary>
    public const string StoredFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>
    /// The years a forum instant may fall in (inclusive; Yasser L-F13a-1/2). Outside them a typed time is refused and a
    /// stored one is treated as missing, so a value like 0001-01-01 or 9999-12-31 never reaches a zone conversion
    /// (which throws near DateTime's limits) and the public page fails to "off" instead of a 500.
    /// </summary>
    public const int MinYear = 2000, MaxYear = 2100;

    /// <summary>True when the instant's year is within <see cref="MinYear"/>–<see cref="MaxYear"/>.</summary>
    public static bool InRange(DateTime value) => value.Year is >= MinYear and <= MaxYear;

    public static TimeZoneInfo? Zone { get; } = Find(IanaId) ?? Find(WindowsId);

    private static TimeZoneInfo? Find(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz) ? tz : null;

    /// <summary>
    /// A Cairo wall-clock time → UTC. Null when the zone is unknown or the time does not exist (the spring-forward gap).
    /// An ambiguous time (the autumn hour that happens twice) takes the standard-time instant (the later one).
    /// </summary>
    public static DateTime? ToUtc(DateTime local)
    {
        if (Zone is not { } tz || !InRange(local)) return null;
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(local)) return null;
        var offset = tz.IsAmbiguousTime(local) ? tz.BaseUtcOffset : tz.GetUtcOffset(local);
        var utc = DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
        // The stored instant is checked too (Hassan R2): 2000-01-01 00:30 Cairo is 1999-12-31 22:30 UTC, which ParseStored
        // would refuse on read — so it is refused on save instead (one rule: the UTC instant is within the years).
        return InRange(utc) ? utc : null;
    }

    /// <summary>A UTC instant → Cairo wall-clock time (null when the zone is unknown or the instant is out of range).</summary>
    public static DateTime? ToLocal(DateTime utc) =>
        Zone is { } tz && InRange(utc) ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), tz) : null;

    /// <summary>The instant as an ISO 8601 date-time with Cairo's offset (e.g. 2027-01-11T09:00:00+02:00); UTC "Z" when the
    /// zone is unknown or the instant is out of range.</summary>
    public static string IsoWithOffset(DateTime utc)
    {
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (Zone is not { } tz || !InRange(utc)) return utc.ToString(StoredFormat, CultureInfo.InvariantCulture);
        var local = new DateTimeOffset(utc).ToOffset(tz.GetUtcOffset(utc));
        return local.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
    }

    /// <summary>The Cairo calendar date of an instant (UTC date when the zone is unknown).</summary>
    public static DateOnly Date(DateTime utc) => DateOnly.FromDateTime(ToLocal(utc) ?? utc);

    /// <summary>A stored value (<see cref="StoredFormat"/>) → UTC instant; null when empty, not in that exact form or out of
    /// range.</summary>
    public static DateTime? ParseStored(string? value) =>
        DateTime.TryParseExact(value?.Trim(), StoredFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc) && InRange(utc)
            ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : null;

    /// <summary>
    /// True when the value is a well-formed date-time (typed Cairo time, or a stored "…Z" value posted back) whose instant
    /// falls outside <see cref="MinYear"/>–<see cref="MaxYear"/> — so the editor can name the real reason (QA N2) instead of
    /// "bad format or summer-time gap".
    /// </summary>
    public static bool IsOutOfRange(string? value)
    {
        var v = value?.Trim();
        if (DateTime.TryParseExact(v, StoredFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var stored))
            return !InRange(stored);
        if (!DateTime.TryParseExact(v, [LocalInputFormat, LocalInputFormat + ":ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return false;
        if (!InRange(local)) return true;
        if (Zone is not { } tz || tz.IsInvalidTime(local)) return false;
        var offset = tz.IsAmbiguousTime(local) ? tz.BaseUtcOffset : tz.GetUtcOffset(local);
        return !InRange(local - offset);
    }

    /// <summary>A datetime-local input value (Cairo time, minutes, optional seconds) → UTC; null when malformed, in the DST
    /// gap, out of range or when the zone is unknown.</summary>
    public static DateTime? ParseLocalInput(string? value) =>
        DateTime.TryParseExact(value?.Trim(), [LocalInputFormat, LocalInputFormat + ":ss"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var local) ? ToUtc(local) : null;

    /// <summary>A UTC instant as the datetime-local value in Cairo time ("" when the zone is unknown).</summary>
    public static string ToLocalInput(DateTime? utc) =>
        utc is { } u && ToLocal(u) is { } local ? local.ToString(LocalInputFormat, CultureInfo.InvariantCulture) : "";
}
