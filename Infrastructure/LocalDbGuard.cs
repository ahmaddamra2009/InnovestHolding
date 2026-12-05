using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace InnovestHolding.Infrastructure;

/// <summary>
/// Refuses to let a Development or Testing process use any database that is not a local development database
/// (see <see cref="IsLocalDatabase"/>). The connection string and its host are never echoed in the exception; the log
/// line (<see cref="Describe"/>) shows only the data source of an accepted local database and the database name.
/// </summary>
public static partial class LocalDbGuard
{
    private const string LocalDbPrefix = @"(localdb)\";

    /// <summary>Environments in which only a local development database is accepted.</summary>
    public static bool AppliesTo(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing");

    /// <summary>
    /// True for a "local development database": a SQL Server reachable only from this machine, with no second server
    /// SqlClient could connect to. The data source must be, exactly (case-insensitive, after trimming):
    /// <list type="bullet">
    /// <item>a LocalDB instance: <c>(localdb)\Instance</c> (Windows); or</item>
    /// <item>a SQL Server on the loopback interface: host <c>localhost</c>, <c>127.0.0.1</c>, <c>::1</c> or <c>[::1]</c>,
    /// optionally prefixed with <c>tcp:</c> and optionally followed by <c>,port</c> (1–65535) — e.g. a container
    /// published on <c>127.0.0.1</c> only (macOS/Linux, where LocalDB does not exist).</item>
    /// </list>
    /// Everything else is refused: other host names (including ones that only start with "localhost"), other IPs
    /// (including the rest of 127.0.0.0/8 and alternative spellings of 127.0.0.1 such as <c>127.1</c>), <c>.</c>,
    /// <c>(local)</c>, named instances (<c>localhost\SQLEXPRESS</c>), and any other protocol prefix (<c>np:</c>,
    /// <c>lpc:</c>, <c>admin:</c>). A string with a <c>Failover Partner</c> or <c>MultiSubnetFailover=True</c> is refused
    /// whatever its data source. An unparseable string is refused. Opens nothing.
    /// </summary>
    public static bool IsLocalDatabase(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return false;
        try
        {
            // SqlConnectionStringBuilder resolves every server key (Data Source, Server, Address, Addr, Network Address;
            // the last one wins, as in SqlClient). A failover partner is a second server SqlClient may connect to, so a
            // string with one is never "local only"; MultiSubnetFailover has no meaning for a local server either.
            var b = new SqlConnectionStringBuilder(connectionString);
            if (!string.IsNullOrWhiteSpace(b.FailoverPartner) || b.MultiSubnetFailover) return false;
            var dataSource = b.DataSource?.Trim() ?? "";
            return dataSource.StartsWith(LocalDbPrefix, StringComparison.OrdinalIgnoreCase) || IsLoopbackDataSource(dataSource);
        }
        catch (Exception e) when (IsParseFailure(e))
        {
            return false; // unparseable — treat as not local (the parser's message may quote a value: never surfaced)
        }
    }

    /// <summary>
    /// The exceptions <see cref="SqlConnectionStringBuilder"/> throws for a string it cannot parse: ArgumentException
    /// (syntax, unknown key), FormatException (e.g. <c>Max Pool Size=evil</c>, whose message quotes the value),
    /// OverflowException (a number out of range), NotSupportedException (e.g. <c>Network Library=…</c>).
    /// </summary>
    public static bool IsParseFailure(Exception e) =>
        e is ArgumentException or FormatException or OverflowException or NotSupportedException;

    /// <summary>One of the exact loopback forms listed on <see cref="IsLocalDatabase"/>, with a port in range.</summary>
    private static bool IsLoopbackDataSource(string dataSource)
    {
        var m = LoopbackPattern().Match(dataSource);
        if (!m.Success) return false;
        if (!m.Groups["port"].Success) return true;
        return int.TryParse(m.Groups["port"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
               && port is >= 1 and <= 65535;
    }

    [GeneratedRegex(@"^(?:tcp:)?(?:localhost|127\.0\.0\.1|::1|\[::1\])(?:,(?<port>[0-9]{1,5}))?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LoopbackPattern();

    public static void EnsureLocalDatabase(string? connectionString, string environmentName, string source)
    {
        if (!IsLocalDatabase(connectionString))
            throw new InvalidOperationException(
                $"Environment '{environmentName}' requires a local development database: LocalDB, or SQL Server on the " +
                $"loopback interface (localhost / 127.0.0.1 / ::1) (source: {source}).");
    }

    /// <summary>
    /// "DataSource / Database" — e.g. <c>(localdb)\InnovestLocal / InnovestHolding_Local</c> or
    /// <c>127.0.0.1,14333 / InnovestHolding_Local</c>. Only for a string <see cref="IsLocalDatabase"/> accepts (so the
    /// data source is one of the exact local forms: host and port at most); anything else is described without its
    /// server. Never the user, password or other keys.
    /// </summary>
    public static string Describe(string? connectionString)
    {
        if (!IsLocalDatabase(connectionString)) return "(not a local development database; not shown)";
        var b = new SqlConnectionStringBuilder(connectionString);
        return $"{b.DataSource.Trim()} / {b.InitialCatalog}";
    }
}
