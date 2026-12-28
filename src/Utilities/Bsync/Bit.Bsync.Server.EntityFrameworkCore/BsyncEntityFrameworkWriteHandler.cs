using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Bit.Bsync;

/// <summary>
/// Applies replicated writes to an EF entity set in the authority's transaction (D9; ADR-014): a new document adds a row
/// in the caller's scope, a changed one updates it, a deleted one removes it, and the outcome, the feed and the row commit
/// together. Works with the PostgreSQL, SQL Server and EF Core authorities, whose writes carry their connection and transaction.
/// </summary>
/// <typeparam name="TDocument">The synchronized document type.</typeparam>
/// <typeparam name="TEntity">The EF entity type.</typeparam>
/// <typeparam name="TContext">The application's DbContext.</typeparam>
/// <param name="createContext">Creates a context on the authority's open connection, for example
/// <c>connection =&gt; new AppDb(new DbContextOptionsBuilder&lt;AppDb&gt;().UseNpgsql(connection).Options)</c>.</param>
/// <param name="set">The mapping.</param>
public sealed class BsyncEntityFrameworkWriteHandler<
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity,
    TContext>(Func<DbConnection, TContext> createContext, BsyncEntitySet<TDocument, TEntity> set) : IBsyncWriteHandler<TDocument>
    where TDocument : class, IBsyncEntity, new()
    where TEntity : class, new()
    where TContext : DbContext
{
    /// <inheritdoc />
    public async ValueTask<BsyncWriteDecision<TDocument>> HandleAsync(BsyncWriteContext<TDocument> write, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(write);
        if (write.Connection is null || write.Transaction is null)
        {
            throw new InvalidOperationException("The EF Core write handler needs an authority with a database (PostgreSQL, SQL Server or EF Core).");
        }

        await using var context = createContext(write.Connection);
        await context.Database.UseTransactionAsync(write.Transaction, cancellationToken).ConfigureAwait(false);

        // The transaction is the authority's to retry: a retrying strategy of the application's context would refuse it.
        return await new BsyncEnlistedExecutionStrategy(context).ExecuteAsync(ct => ApplyAsync(context, write, ct), cancellationToken).ConfigureAwait(false);
    }

    private async Task<BsyncWriteDecision<TDocument>> ApplyAsync(TContext context, BsyncWriteContext<TDocument> write, CancellationToken cancellationToken)
    {
        var mapping = set.Map(context.Model);
        var document = write.Submitted;
        if (!mapping.TryKeyOf(document.Id, out var key))
        {
            // An id the key cannot hold, or a Guid in another form than BsyncEntitySet.GuidFormat: accepting it would
            // publish the row under a second id.
            return BsyncWriteDecision<TDocument>.Reject(BsyncPushErrorCodes.InvalidDocument, "The id is not a key of this collection in its canonical form.");
        }

        var entity = await context.Set<TEntity>().FindAsync([key], cancellationToken).ConfigureAwait(false);
        if (entity is not null && !string.Equals(set.ScopeOf(entity), write.Caller.Scope, StringComparison.Ordinal))
        {
            // Rows are keyed by id alone; documents of another scope must not be touched.
            return BsyncWriteDecision<TDocument>.Reject(BsyncPushErrorCodes.Forbidden, "The id belongs to another scope.");
        }

        if (document.Deleted)
        {
            if (entity is not null)
            {
                context.Remove(entity);
            }
        }
        else if (entity is null)
        {
            entity = new TEntity();
            mapping.SetKey(entity, document.Id);
            set.AssignScope?.Invoke(entity, write.Caller.Scope);
            Write(entity);
            context.Add(entity);
        }
        else
        {
            Write(entity);
        }

        // A replicated write is already in the feed: a BsyncPublishingInterceptor on this context must not publish it again.
        try
        {
            using (BsyncPublishingInterceptor.Suppress())
            {
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (DbUpdateConcurrencyException conflict)
        {
            foreach (var entry in conflict.Entries)
            {
                if (await ChangedMeanwhileAsync(entry, cancellationToken).ConfigureAwait(false))
                {
                    // The application wrote the row since it was read above: the resend is decided from what it left.
                    return BsyncWriteDecision<TDocument>.RetryLater(BsyncPushErrorCodes.Unavailable, "The row was changed while this change was applied.");
                }
            }

            throw;
        }

        if (!document.Deleted && !await IsInScopeAsync(context, entity!, key, write.Caller.Scope, cancellationToken).ConfigureAwait(false))
        {
            // The authority undoes the save with the rejected operation.
            return BsyncWriteDecision<TDocument>.Reject(BsyncPushErrorCodes.Forbidden, "The document would put the row in another scope.");
        }

        return BsyncWriteDecision<TDocument>.Accept(document);

        void Write(TEntity row)
        {
            set.Write(context, document, row);

            // The document is the client's: a member that maps to the scope column must not choose the scope.
            set.AssignScope?.Invoke(row, write.Caller.Scope);
        }
    }

    /// <summary>
    /// Whether the saved row is in <paramref name="scope"/>. Checked after saving, because the application's context may set
    /// the scope column while it saves. A <c>ScopeOf</c> that reads a navigation finds none on a row that was just added or
    /// moved, so a row that does not seem to be in the scope is read again before it is refused.
    /// </summary>
    private async Task<bool> IsInScopeAsync(TContext context, TEntity entity, object key, string scope, CancellationToken cancellationToken)
    {
        try
        {
            if (string.Equals(set.ScopeOf(entity), scope, StringComparison.Ordinal))
            {
                return true;
            }
        }
        catch (NullReferenceException)
        {
        }

        context.ChangeTracker.Clear();
        return await context.Set<TEntity>().FindAsync([key], cancellationToken).ConfigureAwait(false) is { } stored
            && string.Equals(set.ScopeOf(stored), scope, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether the row is gone or has another concurrency token than the one read. If not, the save affects no row for a
    /// lasting reason (a trigger, a token the mapping overwrote), and a resend would fail the same way.
    /// </summary>
    private static async Task<bool> ChangedMeanwhileAsync(EntityEntry entry, CancellationToken cancellationToken) =>
        await entry.GetDatabaseValuesAsync(cancellationToken).ConfigureAwait(false) is not { } stored
        || entry.Metadata.GetProperties().Any(p => p.IsConcurrencyToken && !p.GetValueComparer().Equals(entry.OriginalValues[p], stored[p]));
}
