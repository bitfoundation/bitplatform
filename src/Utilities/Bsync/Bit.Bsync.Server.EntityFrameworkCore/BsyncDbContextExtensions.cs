using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Bit.Bsync;

/// <summary>Saving and publishing in one transaction (D9).</summary>
public static class BsyncDbContextExtensions
{
    /// <summary>
    /// Saves the context and publishes the added, changed and deleted rows of <paramref name="projections"/> to their
    /// sync feeds in the same transaction (the current one, or one started and committed here), so replicas see the
    /// application's own changes. Rows are published in their scope as of saving; to move a row to another scope, delete
    /// and add it. With a retrying execution strategy, call this inside <c>CreateExecutionStrategy().ExecuteAsync</c>.
    /// </summary>
    public static async Task<int> SaveChangesAndPublishAsync(this DbContext context, IEnumerable<BsyncProjection> projections, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(projections);
        var steps = projections.SelectMany(p => p.Capture(context)).ToList();
        var own = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;
        try
        {
            int saved;
            using (BsyncPublishingInterceptor.Suppress())
            {
                saved = await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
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
