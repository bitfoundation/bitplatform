using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Bit.Bsync;

/// <summary>
/// Publishes the application's own changes on a plain <c>SaveChangesAsync</c> (O3): the added, changed and deleted rows
/// of the configured projections go to their sync feeds in the save's transaction (the current one, or one started
/// before saving and committed after publishing), exactly as <see cref="BsyncDbContextExtensions.SaveChangesAndPublishAsync(DbContext, IEnumerable{BsyncProjection}, CancellationToken)"/>
/// does. Register it on the application's context:
/// <c>options.AddInterceptors(new BsyncPublishingInterceptor(BsyncProjection.For(todos, publisher)))</c>.
/// </summary>
/// <remarks>
/// <para>Replicated writes applied by <see cref="BsyncEntityFrameworkWriteHandler{TDocument, TEntity, TContext}"/> and saves
/// made through <c>SaveChangesAndPublishAsync</c> are not published again, so the interceptor can sit on every context
/// of the application. Publishing is asynchronous: a synchronous <c>SaveChanges</c> that changes a mapped row throws.
/// With a retrying execution strategy, save inside <c>CreateExecutionStrategy().ExecuteAsync</c>.</para>
/// <para>A save that has rows to publish is made by the interceptor itself, before EF Core's own (which it skips): it saves
/// without accepting the changes, publishes, commits the transaction it started, and only then accepts the changes. When
/// publishing fails, that transaction rolls back and the context still holds the changes, so saving again retries them
/// (with <c>acceptAllChangesOnSuccess: false</c> the changes are accepted all the same). Other save-changes interceptors
/// of the context therefore see such a save twice: once for the application's call, once for the interceptor's.</para>
/// </remarks>
public sealed class BsyncPublishingInterceptor : SaveChangesInterceptor
{
    private static readonly AsyncLocal<int> Suppressed = new();
    private readonly Func<IReadOnlyList<BsyncProjection>> _projections;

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
        if (eventData.Context is { } context && Suppressed.Value == 0 && !result.HasResult && Capture(context, new BsyncPublishedScopes()).Count > 0)
        {
            throw new InvalidOperationException(
                "Saving rows that Bsync publishes needs SaveChangesAsync: publishing to the sync feed is asynchronous.");
        }

        return result;
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not { } context || Suppressed.Value > 0 || result.HasResult)
        {
            return result;
        }

        var published = new BsyncPublishedScopes();
        var steps = Capture(context, published);
        if (steps.Count == 0)
        {
            return result;
        }

        // Saved, published and committed here, and the changes accepted only then; EF Core's own save is skipped.
        return InterceptionResult<int>.SuppressWithResult(
            await BsyncDbContextExtensions.SaveAndPublishAsync(context, steps, published, cancellationToken).ConfigureAwait(false));
    }

    private List<Func<DbContext, System.Data.Common.DbTransaction, CancellationToken, Task>> Capture(DbContext context, BsyncPublishedScopes published) =>
        [.. _projections().SelectMany(p => p.Capture(context, published))];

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
