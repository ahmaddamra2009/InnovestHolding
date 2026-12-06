using System.Net;
using static InnovestHolding.Tests.TestHelpers;

namespace InnovestHolding.Tests;

/// <summary>
/// F17: after sign-in the admin lands on the admin page that sent them to the login (ReturnUrl), and only on a local
/// /Admin path; any other value goes to the dashboard, as before.
/// </summary>
[Collection("App")]
public class LoginReturnUrlTests(TestAppFactory f)
{
    private async Task<HttpResponseMessage> LoginWith(HttpClient client, string? loginPath, string? returnUrl)
    {
        var (user, password) = await f.CreateAdminAsync();
        var token = await client.GetTokenAsync(loginPath ?? "/Account/Login");
        var fields = new List<(string, string)> { ("Username", user), ("Password", password) };
        if (returnUrl is not null) fields.Add(("ReturnUrl", returnUrl));
        return await client.PostAsync("/Account/Login", Form(token, fields.ToArray()));
    }

    private async Task<string> DashboardLocation()
    {
        var response = await LoginWith(f.NewClient(), null, null);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.Location!.OriginalString;
    }

    [Theory]
    [InlineData("/Admin/Faq")]
    [InlineData("/Admin/ContentItems?group=values")]
    public async Task Anonymous_admin_request_returns_to_that_page_after_sign_in(string page)
    {
        var client = f.NewClient();
        var challenge = await client.GetAsync(page);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var login = challenge.Headers.Location!;
        var loginPath = login.IsAbsoluteUri ? login.PathAndQuery : login.OriginalString;
        Assert.Contains("ReturnUrl=", loginPath);

        // The login page carries it in a hidden field (HTML-encoded), and the POST honours it.
        var html = await (await client.GetAsync(loginPath)).Content.ReadAsStringAsync();
        Assert.Contains($"name=\"ReturnUrl\" value=\"{WebUtility.HtmlEncode(page)}\"", html);

        var response = await LoginWith(client, loginPath, page);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(page, response.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(page)).StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example/Admin/Faq")]
    [InlineData("//evil.example/Admin/Faq")]
    [InlineData("/\\evil.example/Admin/Faq")]
    [InlineData("/forum")]
    [InlineData("/Administrator")]
    [InlineData("Admin/Faq")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/Admin/../forum")]
    [InlineData("/Admin/./../forum")]
    [InlineData("/Admin/%2e%2e/forum")]
    [InlineData("/Admin/\\evil.example")]
    [InlineData("/Admin/\u00e9")]
    [InlineData("/Admin/Faq\r\nX-Injected: 1")]
    [InlineData("/Admin%2F..%2Fforum")]
    [InlineData("/%2F%2Fevil.example/Admin")]
    public async Task Any_other_return_url_goes_to_the_dashboard(string returnUrl)
    {
        var dashboard = await DashboardLocation();
        var client = f.NewClient();

        // Not echoed into the login page either.
        var html = await (await client.GetAsync("/Account/Login?ReturnUrl=" + Uri.EscapeDataString(returnUrl))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("name=\"ReturnUrl\"", html);

        var response = await LoginWith(client, null, returnUrl);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(dashboard, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_return_url_over_2048_characters_goes_to_the_dashboard()
    {
        var dashboard = await DashboardLocation();
        var response = await LoginWith(f.NewClient(), null, "/Admin/Faq?x=" + new string('a', 2048));
        Assert.Equal(dashboard, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task A_failed_login_keeps_the_return_url_for_the_next_try()
    {
        var client = f.NewClient();
        var token = await client.GetTokenAsync("/Account/Login?ReturnUrl=%2FAdmin%2FFaq");
        var response = await client.PostAsync("/Account/Login",
            Form(token, ("Username", Unique("ghost")), ("Password", "x"), ("ReturnUrl", "/Admin/Faq")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("name=\"ReturnUrl\" value=\"/Admin/Faq\"", await response.Content.ReadAsStringAsync());
    }
}
