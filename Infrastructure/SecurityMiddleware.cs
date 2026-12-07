namespace InnovestHolding.Infrastructure;

public static class SecurityMiddlewareExtensions
{
    /// <summary>The origin of the episode player (Infrastructure/Content/YouTube.EmbedUrl).</summary>
    public const string YouTubeFrameOrigin = "https://www.youtube-nocookie.com";
    /// <summary>F19: the forum landing's video dialog also plays Google Drive files and TikTok videos.</summary>
    public const string DriveFrameOrigin = "https://drive.google.com";
    public const string TiktokFrameOrigin = "https://www.tiktok.com";
    public const string FrameOrigins = YouTubeFrameOrigin + " " + DriveFrameOrigin + " " + TiktokFrameOrigin;

    /// <summary>
    /// Adds the baseline security headers to every response, static files included (register it before
    /// UseStaticFiles). A full script/style CSP is not set: Index.cshtml still has inline script/style.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var h = context.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "DENY";
            // frame-src: the only frames the site creates are video players built on a click — the episode player
            // (privacy-enhanced YouTube, main.js) and the forum landing's dialog (F19, forum-landing.js: YouTube, a Google
            // Drive file's /preview, TikTok's /player/v1). Any other frame is refused by the browser.
            h["Content-Security-Policy"] = "frame-ancestors 'none'; frame-src " + FrameOrigins;
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            await next();
        });
}
