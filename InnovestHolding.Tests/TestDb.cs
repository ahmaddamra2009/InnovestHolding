using System.Text.RegularExpressions;
using InnovestHolding.Infrastructure;
using Microsoft.Data.SqlClient;

namespace InnovestHolding.Tests;

/// <summary>
/// Server and names of the databases the tests drop and recreate. The server is LocalDB <c>(localdb)\InnovestLocal</c>
/// (Windows) unless <c>INNOVEST_TEST_SQL</c> holds a base connection string (no database; e.g. a SQL Server container on
/// 127.0.0.1 on macOS) — which must pass <see cref="LocalDbGuard.IsLocalDatabase"/> or every test refuses to start.
/// The variable is never echoed. Two checkouts (worktrees) can run `dotnet test` at
/// the same time when each sets its own <c>INNOVEST_TEST_DB_SUFFIX</c> (e.g. <c>_C2</c>): every test database name gets
/// that suffix. The suffix is restricted to <c>_</c> + letters/digits so it can never change the server or inject
/// connection-string syntax; the fixtures still refuse anything that is not a local development database.
/// </summary>
internal static partial class TestDb
{
    public const string SuffixVariable = "INNOVEST_TEST_DB_SUFFIX";
    public const string ServerVariable = "INNOVEST_TEST_SQL";
    public const string DefaultDataSource = @"(localdb)\InnovestLocal";

    public static string Suffix { get; } = ReadSuffix(Environment.GetEnvironmentVariable(SuffixVariable));

    internal static string ReadSuffix(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        if (!SuffixPattern().IsMatch(raw))
            throw new InvalidOperationException($"{SuffixVariable} must match ^_[A-Za-z0-9]{{1,20}} (no trailing newline).");
        return raw;
    }

    public static string Name(string baseName) => baseName + Suffix;

    public static string ConnectionString(string database) =>
        ConnectionString(Environment.GetEnvironmentVariable(ServerVariable), database);

    /// <summary>The test connection for <paramref name="database"/>: LocalDB when <paramref name="baseSql"/> is empty,
    /// else that base string with its database replaced. Throws (without echoing it) when the result is not local.</summary>
    internal static string ConnectionString(string? baseSql, string database)
    {
        SqlConnectionStringBuilder b;
        if (string.IsNullOrWhiteSpace(baseSql))
            b = new SqlConnectionStringBuilder { DataSource = DefaultDataSource, IntegratedSecurity = true, TrustServerCertificate = true };
        else
        {
            try { b = new SqlConnectionStringBuilder(baseSql); }
            // Never chain the parser's exception: its message can quote a value of the variable.
            catch (Exception e) when (LocalDbGuard.IsParseFailure(e))
            {
                throw new InvalidOperationException($"{ServerVariable} is not a connection string.");
            }
        }
        b.InitialCatalog = database;
        if (!LocalDbGuard.IsLocalDatabase(b.ConnectionString))
            throw new InvalidOperationException($"{ServerVariable} must name a local development database (LocalDB or loopback).");
        return b.ConnectionString;
    }

    /// <summary>The data source every test database uses (no credentials).</summary>
    public static string DataSource => new SqlConnectionStringBuilder(ConnectionString("master")).DataSource;

    [GeneratedRegex(@"^_[A-Za-z0-9]{1,20}\z")]
    private static partial Regex SuffixPattern();
}
