using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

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
/// <c>connection =&gt; new AppDb(new DbContextOptionsBuilder&lt;AppDb&gt;().UseNpgsql(connection).Options)</c>. Its query filters
/// apply to the rows a replica may change: keep those on the tenant, and leave out those that hide rows replicas still have
/// (archived, soft-deleted), or a delete of such a row is accepted without removing it.</param>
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

        await using var context = createContext(write.Connection).Tracking();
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
        if (entity is not null && !IsInScope(context, entity, write.Caller.Scope))
        {
            // A query filter can hide the row the scope comes from: the stored row decides, as it does after the save.
            if (!EmptyReferences(context).Any() || await RefuseScopeAsync(context, key, write.Caller.Scope, cancellationToken).ConfigureAwait(false) is not null)
            {
                // Rows are keyed by id alone; documents of another scope must not be touched.
                return BsyncWriteDecision<TDocument>.Reject(BsyncPushErrorCodes.Forbidden, "The id belongs to another scope.");
            }

            context.ChangeTracker.Clear();
            entity = await context.Set<TEntity>().FindAsync([key], cancellationToken).ConfigureAwait(false);
        }

        if (entity is not null && !IsRowOf(entity))
        {
            // The database's collation compares keys more loosely than the authority compares ids: this is the row of
            // another document, whose access rules were not asked.
            return OtherRow();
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
        catch (DbUpdateException error) when (entity is not null && IsLasting(error) && IsInAnotherScope(entity, write.Caller.Scope))
        {
            // Whether another scope already has a value is not the caller's to know: the answer is the one without a conflict.
            return OtherScope();
        }

        if (document.Deleted)
        {
            return BsyncWriteDecision<TDocument>.Accept(document);
        }

        // The authority undoes the save with an operation that is not accepted.
        if (!IsRowOf(entity!))
        {
            return OtherRow(); // an id that is the key type's default, for which EF Core or the database generated another key
        }

        if (await RefuseScopeAsync(context, key, write.Caller.Scope, cancellationToken).ConfigureAwait(false) is { } refusal)
        {
            return refusal;
        }

        // Replicas get what the row holds, not what the client sent for a member it does not decide.
        set.ReadBack(context, entity!, document);
        return BsyncWriteDecision<TDocument>.Accept(document);

        bool IsRowOf(TEntity row) => string.Equals(mapping.IdOf(row), document.Id, StringComparison.Ordinal);

        void Write(TEntity row)
        {
            if (set.AssignScope is not { } assign)
            {
                set.Write(context, document, row);
                return;
            }

            // The document is the client's: a member that maps to the scope column must not choose the scope. A row whose
            // scope the document left alone keeps what the application set.
            var before = set.ScopeOfColumns(context.Entry(row).CurrentValues);
            set.Write(context, document, row);
            if (!string.Equals(before, set.ScopeOfColumns(context.Entry(row).CurrentValues), StringComparison.Ordinal))
            {
                assign(row, write.Caller.Scope);
            }
        }
    }

    private static BsyncWriteDecision<TDocument> OtherRow() =>
        BsyncWriteDecision<TDocument>.Reject(BsyncPushErrorCodes.InvalidDocument, "The id is not the one of the row the database has for it.");

    private static BsyncWriteDecision<TDocument> OtherScope() =>
        BsyncWriteDecision<TDocument>.Reject(BsyncPushErrorCodes.Forbidden, "The document would put the row in another scope.");

    /// <summary>
    /// The answer to a write whose saved row is not in <paramref name="scope"/>, or <see langword="null"/> when it is. The
    /// row is read again: only the database has what the application's context, a default or a trigger set while saving, and
    /// the navigations of a row that was just added or moved.
    /// </summary>
    private async Task<BsyncWriteDecision<TDocument>?> RefuseScopeAsync(TContext context, object key, string scope, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        if (await set.Stored(context, key).SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is not { } stored)
        {
            return OtherScope();
        }

        if (IsInScope(context, stored, scope))
        {
            return null;
        }

        // Without a foreign key constraint a document can arrive before the one it refers to: it is sent again after it.
        return EmptyReferences(context).Any(static missing => missing)
            ? BsyncWriteDecision<TDocument>.RetryLater(BsyncPushErrorCodes.DependencyMissing, "A row this document refers to has not reached the server yet.")
            : OtherScope();
    }

    /// <summary>Whether <paramref name="entity"/>, tracked by <paramref name="context"/>, is in <paramref name="scope"/>.</summary>
    private bool IsInScope(TContext context, TEntity entity, string scope)
    {
        try
        {
            return string.Equals(set.ScopeOf(entity), scope, StringComparison.Ordinal);
        }
        catch (Exception) when (EmptyReferences(context).Any())
        {
            return false; // ScopeOf reads a row that is not there.
        }
    }

    /// <summary>
    /// The references to other rows that were loaded and found none, of the row read and the rows loaded with it: whether each
    /// names a row that does not exist (or names none).
    /// </summary>
    private static IEnumerable<bool> EmptyReferences(TContext context) =>
        from entry in context.ChangeTracker.Entries()
        from reference in entry.References
        where reference.IsLoaded && reference.CurrentValue is null && reference.Metadata is INavigation { IsOnDependent: true }
        select ((INavigation)reference.Metadata).ForeignKey.Properties.All(p => entry.Property(p.Name).CurrentValue is not null);

    private static bool IsLasting(DbUpdateException error) => !BsyncEntityFrameworkSyncAuthority<TDocument, TContext>.IsTransient(error);

    private bool IsInAnotherScope(TEntity entity, string scope)
    {
        try
        {
            return !string.Equals(set.ScopeOf(entity), scope, StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether the row is gone or has another concurrency token than the one read. If not, the save affects no row for a
    /// lasting reason (a trigger, a token the mapping overwrote), and a resend would fail the same way.
    /// </summary>
    private static async Task<bool> ChangedMeanwhileAsync(EntityEntry entry, CancellationToken cancellationToken) =>
        await entry.GetDatabaseValuesAsync(cancellationToken).ConfigureAwait(false) is not { } stored
        || entry.Metadata.GetProperties().Any(p => p.IsConcurrencyToken && !p.GetValueComparer().Equals(entry.OriginalValues[p], stored[p]));
}
