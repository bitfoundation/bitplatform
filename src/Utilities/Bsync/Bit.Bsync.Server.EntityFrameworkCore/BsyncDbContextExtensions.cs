using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Bit.Bsync;

/// <summary>Saving and publishing in one transaction (D9).</summary>
public static class BsyncDbContextExtensions
{
    /// <summary>
    /// Saves the context and publishes the added, changed and deleted rows of <paramref name="projections"/> to their
    /// sync feeds in the same transaction (the current one, or one started and committed here), so replicas see the
    /// application's own changes. Rows are published in their scope as of saving; a row whose scope changed is also
    /// deleted from the feed of the scope it was stored in. The changes are accepted (<see cref="Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker.AcceptAllChanges"/>)
    /// only once they are saved, published and, in a transaction started here, committed: when anything fails the
    /// transaction started here rolls back and the context still holds the changes, so saving again retries them. With a
    /// retrying execution strategy, call this inside <c>CreateExecutionStrategy().ExecuteAsync</c>.
    /// </summary>
    /// <remarks>
    /// The EF Core authority announces the commit of a transaction started here to connected clients, through an
    /// <see cref="IBsyncCommitRelay"/> also to those of other server processes. When you commit the transaction yourself, tell
    /// it afterwards (<see cref="BsyncEntityFrameworkSyncAuthority{TDocument, TContext}.NotifyCommitted"/> with the changed
    /// ids), or clients hear of it at the next poll. The PostgreSQL authority announces both on its own.
    /// </remarks>
    public static Task<int> SaveChangesAndPublishAsync(this DbContext context, IEnumerable<BsyncProjection> projections, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(projections);
        var published = new BsyncPublishedScopes();
        return SaveAndPublishAsync(context, [.. projections.SelectMany(p => p.Capture(context, published))], published, cancellationToken);
    }

    /// <summary>
    /// Makes a context of the application's factory track what it reads and notice changes to it, as the code here that
    /// changes loaded rows needs; the application may have configured it not to.
    /// </summary>
    internal static TContext Tracking<TContext>(this TContext context)
        where TContext : DbContext
    {
        context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.TrackAll;
        context.ChangeTracker.AutoDetectChangesEnabled = true;
        return context;
    }

    /// <summary>
    /// Prepares <paramref name="steps"/>, saves without accepting the changes, publishes the steps, commits a transaction it
    /// started, then accepts the changes and announces what the steps <paramref name="published"/>.
    /// </summary>
    internal static async Task<int> SaveAndPublishAsync(
        DbContext context,
        List<BsyncProjectionStep> steps,
        BsyncPublishedScopes published,
        CancellationToken cancellationToken)
    {
        var own = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;
        try
        {
            foreach (var step in steps)
            {
                await step.PrepareAsync(cancellationToken).ConfigureAwait(false);
            }

            int saved;
            using (BsyncPublishingInterceptor.Suppress())
            {
                saved = await context.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken).ConfigureAwait(false);
            }

            var transaction = context.Database.CurrentTransaction!.GetDbTransaction();
            foreach (var step in steps)
            {
                await step.PublishAsync(transaction, cancellationToken).ConfigureAwait(false);
            }

            if (own is not null)
            {
                await own.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            context.ChangeTracker.AcceptAllChanges();
            if (own is not null)
            {
                published.Announce();
            }

            return saved;
        }
        finally
        {
            if (own is not null)
            {
                await own.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Saves and publishes one projection; see <see cref="SaveChangesAndPublishAsync(DbContext, IEnumerable{BsyncProjection}, CancellationToken)"/>.</summary>
    public static Task<int> SaveChangesAndPublishAsync(this DbContext context, BsyncProjection projection, CancellationToken cancellationToken = default) =>
        context.SaveChangesAndPublishAsync([projection], cancellationToken);
}
