using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Bit.Bsync;

/// <summary>
/// Publishes the application's own changes on a plain <c>SaveChangesAsync</c> (O3): the added, changed and deleted rows
/// of the configured projections go to their sync feeds in the save's transaction (the current one, or one started
/// before saving and committed after publishing), exactly as <see cref="BsyncDbContextExtensions.SaveChangesAndPublishAsync(DbContext, IEnumerable{BsyncProjection}, CancellationToken)"/>
/// does. Register it on the application's context:
/// <c>options.AddInterceptors(new BsyncPublishingInterceptor(BsyncProjection.For(todos, publisher)))</c>.
/// </summary>
/// <remarks>
/// Replicated writes applied by <see cref="BsyncEntityFrameworkWriteHandler{TDocument, TEntity, TContext}"/> and saves
/// made through <c>SaveChangesAndPublishAsync</c> are not published again, so the interceptor can sit on every context
/// of the application. Publishing is asynchronous: a synchronous <c>SaveChanges</c> that changes a mapped row throws.
/// With a retrying execution strategy, save inside <c>CreateExecutionStrategy().ExecuteAsync</c>.
/// </remarks>
public sealed class BsyncPublishingInterceptor : SaveChangesInterceptor
{
    private static readonly AsyncLocal<int> Suppressed = new();
    private readonly Func<IReadOnlyList<BsyncProjection>> _projections;
    private readonly ConditionalWeakTable<DbContext, Pending> _pending = [];

    /// <summary>Publishes the changes of <paramref name="projections"/>.</summary>
    public BsyncPublishingInterceptor(params IEnumerable<BsyncProjection> projections)
    {
        ArgumentNullException.ThrowIfNull(projections);
        var list = projections.ToList();
        _projections = () => list;
    }

    /// <summary>
    /// Publishes the changes of the projections <paramref name="projections"/> returns, resolved on the first save (for
    /// publishers that come from the service provider after the contexts are configured).
    /// </summary>
    public BsyncPublishingInterceptor(Func<IEnumerable<BsyncProjection>> projections)
    {
        ArgumentNullException.ThrowIfNull(projections);
        var resolved = new Lazy<IReadOnlyList<BsyncProjection>>(() => projections().ToList());
        _projections = () => resolved.Value;
    }

    /// <summary>Within the returned scope, saves on this async flow are not published (replicated writes, explicit publishing).</summary>
    internal static IDisposable Suppress()
    {
        Suppressed.Value++;
        return new Restore();
    }

    /// <inheritdoc />
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context && Suppressed.Value == 0 && Capture(context).Count > 0)
        {
            throw new InvalidOperationException(
                "Saving rows that Bsync publishes needs SaveChangesAsync: publishing to the sync feed is asynchronous.");
        }

        return result;
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } context || Suppressed.Value > 0)
        {
            return result;
        }

        var steps = Capture(context);
        if (steps.Count == 0)
        {
            return result;
        }

        var own = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false)
            : null;
        _pending.AddOrUpdate(context, new Pending(steps, own));
        return result;
    }

    /// <inheritdoc />
    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } context || !_pending.TryGetValue(context, out var pending))
        {
            return result;
        }

        _pending.Remove(context);
        try
        {
            var transaction = context.Database.CurrentTransaction!.GetDbTransaction();
            foreach (var step in pending.Steps)
            {
                await step(context, transaction, cancellationToken).ConfigureAwait(false);
            }

            if (pending.Own is not null)
            {
                await pending.Own.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (pending.Own is not null)
            {
                await pending.Own.DisposeAsync().ConfigureAwait(false);
            }
        }

        return result;
    }

    /// <inheritdoc />
    public override async Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default) =>
        await AbandonAsync(eventData.Context).ConfigureAwait(false);

    /// <inheritdoc />
    public override async Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default) =>
        await AbandonAsync(eventData.Context).ConfigureAwait(false);

    private List<Func<DbContext, System.Data.Common.DbTransaction, CancellationToken, Task>> Capture(DbContext context) =>
        [.. _projections().SelectMany(p => p.Capture(context))];

    private async Task AbandonAsync(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
        {
            return;
        }

        _pending.Remove(context);
        if (pending.Own is not null)
        {
            // Disposing an uncommitted transaction rolls it back: nothing was saved or published.
            await pending.Own.DisposeAsync().ConfigureAwait(false);
        }
    }

    private sealed record Pending(List<Func<DbContext, System.Data.Common.DbTransaction, CancellationToken, Task>> Steps, IDbContextTransaction? Own);

    private sealed class Restore : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                Suppressed.Value--;
            }
        }
    }
}
