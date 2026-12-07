using System.Net;
using InnovestHolding.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using static InnovestHolding.Tests.TestHelpers;

namespace InnovestHolding.Tests;

[Collection("App")]
public class HeadersTests(TestAppFactory f)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Account/Login")]
    [InlineData("/css/style.css")]
    public async Task Responses_carry_the_security_headers(string path)
    {
        var response = await f.NewClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("frame-ancestors 'none'; frame-src https://www.youtube-nocookie.com https://drive.google.com https://www.tiktok.com", Header(response, "Content-Security-Policy"));
        Assert.Equal("strict-origin-when-cross-origin", Header(response, "Referrer-Policy"));
        Assert.StartsWith("max-age=", Header(response, "Strict-Transport-Security"));
    }

    [Fact]
    public async Task Http_is_redirected_to_https()
    {
        var response = await f.NewClient().GetAsync("http://innovest.test/");
        Assert.Contains((int)response.StatusCode, new[] { 307, 308 });
        Assert.StartsWith("https://innovest.test", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Auth_and_antiforgery_cookies_are_secure_httponly_samesite()
    {
        var (user, password) = await f.CreateAdminAsync();
        var client = f.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://innovest.test"), AllowAutoRedirect = false, HandleCookies = false
        });
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.Header, NewIp());

        var get = await client.GetAsync("/Account/Login");
        var antiforgery = SetCookies(get).Single(c => c.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
        AssertCookieFlags(antiforgery, "strict");

        using var post = new HttpRequestMessage(HttpMethod.Post, "/Account/Login")
        {
            Content = Form(ExtractToken(await get.Content.ReadAsStringAsync()), ("Username", user), ("Password", password))
        };
        post.Headers.Add("Cookie", antiforgery.Split(';')[0]);
        var response = await client.SendAsync(post);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        AssertCookieFlags(SetCookies(response).Single(c => c.StartsWith("Innovest.Auth=", StringComparison.Ordinal)), "lax");
    }

    private static void AssertCookieFlags(string setCookie, string sameSite)
    {
        var lower = setCookie.ToLowerInvariant();
        Assert.Contains("; secure", lower);
        Assert.Contains("; httponly", lower);
        Assert.Contains($"; samesite={sameSite}", lower);
    }

    private static IEnumerable<string> SetCookies(HttpResponseMessage r) =>
        r.Headers.TryGetValues("Set-Cookie", out var v) ? v : [];

    private static string Header(HttpResponseMessage r, string name) =>
        r.Headers.TryGetValues(name, out var v) ? string.Join(",", v)
        : r.Content.Headers.TryGetValues(name, out var c) ? string.Join(",", c) : "";
}

[Collection("App")]
public class ErrorHandlingTests(TestAppFactory f)
{
    [Fact]
    public async Task Error_page_exists_for_get_and_tokenless_post()
    {
        var client = f.NewClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Home/Error")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/Home/Error", Form())).StatusCode);
    }
}

public class UnitTests
{
    [Theory]
    // Accepted: LocalDB, and SQL Server on the loopback interface in the exact forms (optional tcp:, optional ,port).
    [InlineData(@"Server=(localdb)\InnovestLocal;Database=X;Trusted_Connection=True", true)]
    [InlineData(@"Data Source=(LocalDB)\Other;Initial Catalog=X", true)]
    [InlineData("Server=localhost;Database=X", true)]
    [InlineData("Server=LOCALHOST;Database=X", true)]
    [InlineData("Server=127.0.0.1;Database=X;User ID=u;Password=p", true)]
    [InlineData("Server=127.0.0.1,14333;Database=X;User ID=u;Password=p", true)]
    [InlineData("Server=tcp:127.0.0.1,14333;Database=X", true)]
    [InlineData("Server=TCP:localhost,1433;Database=X", true)]
    [InlineData("Server=::1;Database=X", true)]
    [InlineData("Server=[::1],14333;Database=X", true)]
    [InlineData("Server=tcp:[::1];Database=X", true)]
    [InlineData("Server= 127.0.0.1,14333 ;Database=X", true)]
    [InlineData("Server=127.0.0.1,65535;Database=X", true)]
    [InlineData("Addr=example.invalid;Server=127.0.0.1;Database=X", true)]                   // the last server key wins
    // Refused: not a server at all.
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("this is not a connection string", false)]
    [InlineData("Database=X", false)]                                                        // no data source
    // Refused: the parser throws something other than ArgumentException (fail closed, no exception escapes).
    [InlineData("Server=localhost;Database=X;Max Pool Size=evil", false)]                     // FormatException
    [InlineData("Server=localhost;Database=X;MultiSubnetFailover=maybe", false)]              // FormatException
    [InlineData("Server=localhost;Database=X;Max Pool Size=99999999999", false)]              // OverflowException
    [InlineData("Server=localhost;Database=X;Network Library=dbnmpntw", false)]               // NotSupportedException
    // Refused: remote hosts, and hosts that only look local.
    [InlineData("Server=example.invalid;Database=X;User Id=u;Password=p", false)]
    [InlineData("Server=localhost.example.invalid;Database=X", false)]
    [InlineData("Server=localhost.;Database=X", false)]
    [InlineData("Server=localhostx;Database=X", false)]
    [InlineData("Server=xlocalhost;Database=X", false)]
    [InlineData("Server=127.0.0.1.example.invalid;Database=X", false)]
    [InlineData("Server=127.0.0.1@example.invalid;Database=X", false)]
    [InlineData("Server=127.0.0.1,14333,1;Database=X", false)]
    [InlineData("Server=127.0.0.1;Database=X;Server=example.invalid", false)]                // the last server key wins
    [InlineData("Server=localhost;Database=X;Addr=example.invalid", false)]
    // Refused: other loopback spellings and the rest of 127.0.0.0/8 (exact forms only).
    [InlineData("Server=127.0.0.2;Database=X", false)]
    [InlineData("Server=127.1;Database=X", false)]
    [InlineData("Server=2130706433;Database=X", false)]
    [InlineData("Server=0x7f000001;Database=X", false)]
    [InlineData("Server=0:0:0:0:0:0:0:1;Database=X", false)]
    [InlineData("Server=::ffff:127.0.0.1;Database=X", false)]
    [InlineData("Server=0.0.0.0;Database=X", false)]
    [InlineData("Server=192.168.1.10;Database=X", false)]
    // Refused: local-machine forms that are not the exact loopback ones, named instances, other protocols.
    [InlineData("Server=.;Database=X", false)]
    [InlineData("Server=(local);Database=X", false)]
    [InlineData(@"Server=localhost\SQLEXPRESS;Database=X", false)]
    [InlineData(@"Server=np:\\.\pipe\sql\query;Database=X", false)]
    [InlineData("Server=np:localhost;Database=X", false)]
    [InlineData("Server=lpc:localhost;Database=X", false)]
    [InlineData("Server=admin:localhost;Database=X", false)]
    [InlineData("Server=udp:127.0.0.1;Database=X", false)]
    // Refused: bad ports.
    [InlineData("Server=127.0.0.1,0;Database=X", false)]
    [InlineData("Server=127.0.0.1,65536;Database=X", false)]
    [InlineData("Server=127.0.0.1,99999;Database=X", false)]
    [InlineData("Server=127.0.0.1,;Database=X", false)]
    [InlineData("Server=127.0.0.1,abc;Database=X", false)]
    // Refused: a local data source with a second server SqlClient may use.
    [InlineData("Server=127.0.0.1,14333;Database=X;Failover Partner=tcp:example.invalid", false)]
    [InlineData("Server=localhost;Database=X;MultiSubnetFailover=True", false)]
    [InlineData(@"Server=(localdb)\InnovestLocal;Database=X;Failover Partner=example.invalid", false)]
    public void LocalDbGuard_accepts_localdb_and_exact_loopback_only(string? cs, bool expected) =>
        Assert.Equal(expected, LocalDbGuard.IsLocalDatabase(cs));

    [Theory]
    [InlineData("Server=example.invalid;Database=Secret;Password=hunter2")]
    [InlineData("Server=localhost.example.invalid,1433;Database=Secret;User ID=someone;Password=hunter2")]
    public void LocalDbGuard_message_never_echoes_the_connection_string(string cs)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => LocalDbGuard.EnsureLocalDatabase(cs, "Development", "configuration"));
        foreach (var secret in new[] { "example.invalid", "Secret", "someone", "hunter2" })
            Assert.DoesNotContain(secret, ex.Message);
        Assert.Contains("requires a local development database", ex.Message);
    }

    [Theory] // each parser failure kind the guard catches (so the cases above exercise every branch of IsParseFailure)
    [InlineData("this is not a connection string", nameof(ArgumentException))]
    [InlineData("Server=localhost;Max Pool Size=evil", nameof(FormatException))]
    [InlineData("Server=localhost;Max Pool Size=99999999999", nameof(OverflowException))]
    [InlineData("Server=localhost;Network Library=dbnmpntw", nameof(NotSupportedException))]
    public void The_parser_failure_kinds_are_the_ones_the_guard_catches(string cs, string expected)
    {
        var e = Record.Exception(() => new SqlConnectionStringBuilder(cs));
        Assert.NotNull(e);
        Assert.Equal(expected, e.GetType().Name);
        Assert.True(LocalDbGuard.IsParseFailure(e));
    }

    [Theory] // an unparseable value is refused by both guards and never quoted in their messages
    [InlineData("Server=localhost;Database=X;Max Pool Size=evil", "evil")]
    [InlineData("Server=localhost;Database=X;Max Pool Size=99999999999", "99999999999")]
    [InlineData("Server=localhost;Database=X;Network Library=dbnmpntw", "dbnmpntw")]
    [InlineData("Server=localhost;Database=X;Connect Timeout=hunter2", "hunter2")]
    public void An_unparseable_value_is_refused_and_never_echoed(string cs, string value)
    {
        var local = Assert.Throws<InvalidOperationException>(() => LocalDbGuard.EnsureLocalDatabase(cs, "Development", "configuration"));
        Assert.DoesNotContain(value, local.Message);
        var prod = Assert.Throws<ProductionDbGuardException>(() => ProductionDbGuard.Ensure(cs, _ => null, "configuration"));
        Assert.DoesNotContain(value, prod.Message);
        Assert.Equal("(not a local development database; not shown)", LocalDbGuard.Describe(cs));
    }

    [Theory] // the startup log line: data source (host[,port] or LocalDB instance) and database, nothing else
    [InlineData("Server=127.0.0.1,14333;Database=InnovestHolding_Local;User ID=someone;Password=hunter2;TrustServerCertificate=True", "127.0.0.1,14333 / InnovestHolding_Local")]
    [InlineData(@"Server=(localdb)\InnovestLocal;Database=InnovestHolding_Local;Trusted_Connection=True", @"(localdb)\InnovestLocal / InnovestHolding_Local")]
    [InlineData("Server=example.invalid;Database=Secret;User ID=someone;Password=hunter2", "(not a local development database; not shown)")]
    [InlineData("not a connection string hunter2", "(not a local development database; not shown)")]
    public void LocalDbGuard_describe_shows_only_host_port_and_database(string cs, string expected) =>
        Assert.Equal(expected, LocalDbGuard.Describe(cs));

    [Theory]
    [InlineData("#about", true)]
    [InlineData("/Home/Index", true)]
    [InlineData("https://example.org/x", true)]
    [InlineData("http://example.org", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData(" JavaScript:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("//evil.example", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("ftp://example.org", false)]
    [InlineData("vbscript:x", false)]
    // mailto:, tel: and relative paths are allowed; everything else stays refused.
    [InlineData("mailto:info@example.com", true)]
    [InlineData("MAILTO:info@example.com", true)]
    [InlineData("tel:+966500000000", true)]
    [InlineData("page.html", true)]
    [InlineData("about/team?x=1#y", true)]
    [InlineData("about/a:b", true)]
    [InlineData("?q=1", true)]
    [InlineData("mailto:", false)]
    [InlineData("tel:", false)]
    [InlineData("data:image/svg+xml,x", false)]
    [InlineData("VBScript:x", false)]
    [InlineData("javascript://%0aalert(1)", false)]
    [InlineData("\\\\evil.example", false)]
    [InlineData("\\/evil.example", false)]
    [InlineData("about\\..\\x", false)]
    [InlineData("java\tscript:alert(1)", false)]
    public void SafeHref_allows_fragments_paths_http_mailto_and_tel_only(string href, bool expected) =>
        Assert.Equal(expected, SafeHrefAttribute.IsSafe(href));
}
