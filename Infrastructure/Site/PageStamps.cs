using InnovestHolding.Data;
using Microsoft.EntityFrameworkCore;

namespace InnovestHolding.Infrastructure.Site;

/// <summary>
/// F13a — the sitemap's lastmod of a page whose content lives in other tables (the forum landing reads SiteContents,
/// ContentItems, Faqs, SponsorshipPackages and PageSections): an admin save of that content stamps
/// <c>Pages.UpdatedAt</c> of the page in the SAME SaveChanges, so the sitemap changes exactly when the page did.
/// </summary>
public static class PageStamps
{
    /// <summary>Tracks the page row (when it exists) with UpdatedAt = now; the caller's SaveChanges writes it.</summary>
    public static async Task TouchAsync(AppDbContext db, string pageKey, CancellationToken ct = default)
    {
        var row = db.Pages.Local.FirstOrDefault(p => p.Key == pageKey)
                  ?? await db.Pages.FirstOrDefaultAsync(p => p.Key == pageKey, ct);
        if (row is not null) row.UpdatedAt = DateTime.UtcNow;
    }
}
