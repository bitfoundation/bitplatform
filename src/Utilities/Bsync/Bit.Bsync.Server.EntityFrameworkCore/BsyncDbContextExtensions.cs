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
    /// Saves without accepting the changes, runs <paramref name="steps"/>, commits a transaction it started, then accepts the
    /// changes and announces what the steps <paramref name="published"/>.
    /// </summary>
    internal static async Task<int> SaveAndPublishAsync(
        DbContext context,
        List<Func<DbContext, System.Data.Common.DbTransaction, CancellationToken, Task>> steps,
        BsyncPublishedScopes published,
        CancellationToken cancellationToken)
    {
        var own = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;
        try
        {
            int saved;
            using (BsyncPublishingInterceptor.Suppress())
            {
                saved = await context.SaveChangesAsync(acceptAllChangesOnSuccess: false, cancellationToken).ConfigureAwait(false);
            }

            var transaction = context.Database.CurrentTransaction!.GetDbTransaction();
            foreach (var step in steps)
            {
                await step(context, transaction, cancellationToken).ConfigureAwait(false);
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
