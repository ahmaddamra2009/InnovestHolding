using InnovestHolding.Infrastructure;
using Microsoft.Data.SqlClient;

namespace InnovestHolding.Tests;

/// <summary>The test-database suffix (two checkouts can run the suite side by side): a plain tag only.</summary>
public class TestDbTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("_C2", "_C2")]
    [InlineData("_wt7", "_wt7")]
    public void Suffix_is_accepted(string? raw, string expected) => Assert.Equal(expected, TestDb.ReadSuffix(raw));

    [Theory]
    [InlineData("C2")]
    [InlineData("_C2;Server=example.invalid")]
    [InlineData("_a b")]
    [InlineData("_123456789012345678901")]
    [InlineData("_C2\n")]
    public void Anything_else_is_refused(string raw) => Assert.Throws<InvalidOperationException>(() => TestDb.ReadSuffix(raw));

    [Fact]
    public void The_suffix_reaches_every_test_database_and_the_server_stays_local()
    {
        Assert.Equal("InnovestHolding_Tests" + TestDb.Suffix, TestAppFactory.TestDatabase);
        Assert.Equal("InnovestHolding_MigrationTests" + TestDb.Suffix, MigrationTests.Database);
        var b = new SqlConnectionStringBuilder(TestAppFactory.TestConnectionString);
        var expectedServer = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(TestDb.ServerVariable))
            ? TestDb.DefaultDataSource
            : new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(TestDb.ServerVariable)).DataSource;
        Assert.Equal(expectedServer, b.DataSource);
        Assert.True(LocalDbGuard.IsLocalDatabase(TestAppFactory.TestConnectionString));
        Assert.Equal(TestAppFactory.TestDatabase, b.InitialCatalog);
    }

    [Theory] // INNOVEST_TEST_SQL: empty → LocalDB; a loopback base string → its server, our database (its own one replaced)
    [InlineData(null, @"(localdb)\InnovestLocal")]
    [InlineData("  ", @"(localdb)\InnovestLocal")]
    [InlineData("Server=127.0.0.1,14333;User ID=u;Password=p;TrustServerCertificate=True", "127.0.0.1,14333")]
    [InlineData("Server=localhost;Database=Other;User ID=u;Password=p", "localhost")]
    public void The_test_server_comes_from_the_variable_or_LocalDB(string? baseSql, string expectedServer)
    {
        var b = new SqlConnectionStringBuilder(TestDb.ConnectionString(baseSql, "X_Tests"));
        Assert.Equal(expectedServer, b.DataSource);
        Assert.Equal("X_Tests", b.InitialCatalog);
    }

    [Theory] // a non-local INNOVEST_TEST_SQL stops the run, and the message never echoes it
    [InlineData("Server=example.invalid;User ID=someone;Password=hunter2")]
    [InlineData("Server=127.0.0.1,14333;Password=hunter2;Failover Partner=example.invalid")]
    [InlineData("Server=localhost.example.invalid;Password=hunter2")]
    [InlineData("not a connection string hunter2")]
    [InlineData("Server=127.0.0.1,14333;Max Pool Size=hunter2")]                     // FormatException quotes the value
    [InlineData("Server=127.0.0.1,14333;Network Library=hunter2")]                   // NotSupportedException
    public void A_non_local_test_server_is_refused(string baseSql)
    {
        var e = Assert.Throws<InvalidOperationException>(() => TestDb.ConnectionString(baseSql, "X_Tests"));
        Assert.DoesNotContain("hunter2", e.Message);
        Assert.DoesNotContain("example.invalid", e.Message);
    }
}
