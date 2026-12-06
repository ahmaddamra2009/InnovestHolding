using InnovestHolding.Data;
using InnovestHolding.Infrastructure;
using InnovestHolding.Infrastructure.Localization;
using InnovestHolding.ViewModels;
using InnovestHolding.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace InnovestHolding.Controllers;

public class AccountController : Controller
{
    /// <summary>
    /// Verified against when the username does not exist, so an unknown user costs the same BCrypt time
    /// as a wrong password (no timing oracle). Computed once from a random value.
    /// </summary>
    private static readonly Lazy<string> DummyHash =
        new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")));

    private readonly AppDbContext _db;
    private readonly ILoginThrottle _throttle;
    private readonly IStringLocalizer<SharedResource> _l;

    public AccountController(AppDbContext db, ILoginThrottle throttle, IStringLocalizer<SharedResource> l)
    {
        _db = db;
        _throttle = throttle;
        _l = l;
    }

    // The cookie handler sends an anonymous admin request here with ?ReturnUrl=<the page>; it is carried through the form
    // and honoured after sign-in only when it is a local /Admin path (anything else goes to the dashboard).
    [HttpGet]
    public IActionResult Login(string? returnUrl) => View(new LoginViewModel { ReturnUrl = SafeReturnUrl(returnUrl) });

    // Pinned to ONE route: /Account/Login/{id} and /Admin/Account/Login do not reach it.
    [HttpPost("/Account/Login")]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [RequestSizeLimit(InputLimits.LoginBodyBytes)]
    public async Task<IActionResult> Login(LoginInput input)
    {
        // NFKC + trim: the same canonical form for the lookup and for an unknown-name throttle key.
        var username = LoginKey.NormalizeName(input.Username);
        var ip = RateLimitPolicies.ClientIp(HttpContext);

        if (!ModelState.IsValid)
            return LoginView(username, _l[MessageKeys.LoginInvalid], input.ReturnUrl);

        // Resolve the account first (one indexed query, no BCrypt) so the lockout is counted against the
        // ACCOUNT, not the spelling: every variant the database's case/width-insensitive collation maps to
        // this user shares one key. An unknown name gets a normalised key; same message either way.
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == username);
        var key = user is null ? LoginKey.ForUnknownName(username) : LoginKey.ForAccount(user.Id);

        // Locked: no BCrypt.
        if (_throttle.IsLocked(key, ip))
            return LoginView(username, _l[MessageKeys.LoginLocked], input.ReturnUrl);

        var valid = BCrypt.Net.BCrypt.Verify(input.Password, user?.PasswordHash ?? DummyHash.Value);

        if (user == null || !valid)
        {
            _throttle.RecordFailure(key, ip);
            return LoginView(username, _l[MessageKeys.LoginInvalid], input.ReturnUrl);
        }

        _throttle.ResetUser(key); // the IP counter is NOT reset: a valid login must not wipe an attacker's failures from the same IP

        await AdminSession.SignInAsync(HttpContext, user);
        var returnUrl = SafeReturnUrl(input.ReturnUrl);
        return returnUrl is null ? RedirectToAction("Index", "Dashboard", new { area = "" }) : LocalRedirect(returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Login");
    }

    private ViewResult LoginView(string username, string error, string? returnUrl) =>
        View(nameof(Login), new LoginViewModel { Username = username, ErrorMessage = error, ReturnUrl = SafeReturnUrl(returnUrl) });

    /// <summary>
    /// The page to open after sign-in, or null for the dashboard: only a local URL (Url.IsLocalUrl refuses absolute,
    /// protocol-relative "//host" and "/\host" forms) whose path is /Admin or under /Admin/, at most 2048 printable
    /// ASCII characters (a non-ASCII Location header would fail the response), with no "." or ".." segment and no
    /// backslash (either could lead the browser out of /Admin).
    /// </summary>
    private static string? SafeReturnUrl(string? returnUrl, Func<string, bool> isLocalUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Length > 2048 || !isLocalUrl(returnUrl)) return null;
        if (returnUrl.Any(c => c < 0x21 || c > 0x7E || c == '\\')) return null;
        var end = returnUrl.IndexOfAny(['?', '#']);
        var path = end < 0 ? returnUrl : returnUrl[..end];
        if (path.Split('/').Any(seg => seg is "." or ".." || seg.StartsWith("%2e", StringComparison.OrdinalIgnoreCase)
                || seg.StartsWith(".%2e", StringComparison.OrdinalIgnoreCase)))
            return null;
        return path.Equals("/Admin", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/Admin/", StringComparison.OrdinalIgnoreCase) ? returnUrl : null;
    }

    private string? SafeReturnUrl(string? returnUrl) => SafeReturnUrl(returnUrl, Url.IsLocalUrl);
}
