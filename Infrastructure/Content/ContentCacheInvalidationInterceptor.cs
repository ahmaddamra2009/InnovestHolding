using InnovestHolding.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace InnovestHolding.Infrastructure.Content;

/// <summary>
/// Every SaveChanges that adds, changes or deletes a content row drops the site snapshot — controllers cannot
/// forget it. Users and the submissions of the public forms are not page content and do not invalidate: the rule is
/// <see cref="IsContent"/> (F13b: every lead table implements <see cref="ILead"/>, so a new form cannot forget it).
/// Reviewer rule: ExecuteUpdate / ExecuteDelete / raw SQL bypass interceptors — call ISiteContentCache.Invalidate()
/// next to any such statement on a content table.
/// </summary>
public sealed class ContentCacheInvalidationInterceptor(ISiteContentCache cache) : SaveChangesInterceptor
{
    /// <summary>False for users, contact messages and every lead (<see cref="ILead"/>: registrations, applications,
    /// enquiries, interests, the five forum register forms…); true for everything else.</summary>
    public static bool IsContent(object entity) => entity is not (ILead or ContactMessage or AppUser);

    // Per-context flag between SavingChanges (entries still visible) and SavedChanges (the write committed).
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<DbContext, object> _pending = new();

    private void Inspect(DbContext? context)
    {
        if (context is null) return;
        var touchesContent = context.ChangeTracker.Entries().Any(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            && IsContent(e.Entity));
        _pending.Remove(context);
        if (touchesContent) _pending.Add(context, true);
    }

    private void Complete(DbContext? context)
    {
        if (context is not null && _pending.TryGetValue(context, out _))
        {
            _pending.Remove(context);
            cache.Invalidate();
        }
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Inspect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Inspect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Complete(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result,
        CancellationToken cancellationToken = default)
    {
        Complete(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        // A failed save may still have written part of a batch outside a transaction: invalidate to be safe.
        Complete(eventData.Context);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Complete(eventData.Context);
        return Task.CompletedTask;
    }
}
