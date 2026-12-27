using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;

namespace Bit.Bsync;

/// <summary>An entity set whose changes <c>SaveChangesAndPublishAsync</c> publishes (D9).</summary>
public abstract class BsyncProjection
{
    private protected BsyncProjection()
    {
    }

    /// <summary>Publishes the changes of <paramref name="set"/>'s rows through <paramref name="publisher"/> (the authority).</summary>
    public static BsyncProjection For<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity>(
        BsyncEntitySet<TDocument, TEntity> set, IBsyncPublisher<TDocument> publisher)
        where TDocument : class, IBsyncEntity, new()
        where TEntity : class, new()
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(publisher);
        return new Typed<TDocument, TEntity>(set, publisher);
    }

    /// <summary>
    /// Notes the pending changes before saving; the returned steps publish them after saving, and note in
    /// <paramref name="published"/> what they changed.
    /// </summary>
    internal abstract List<Func<DbContext, DbTransaction, CancellationToken, Task>> Capture(DbContext context, BsyncPublishedScopes published);

    private sealed class Typed<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity>(
        BsyncEntitySet<TDocument, TEntity> set, IBsyncPublisher<TDocument> publisher) : BsyncProjection
        where TDocument : class, IBsyncEntity, new()
        where TEntity : class, new()
    {
        internal override List<Func<DbContext, DbTransaction, CancellationToken, Task>> Capture(DbContext context, BsyncPublishedScopes published)
        {
            var mapping = set.Map(context.Model);
            var steps = new List<Func<DbContext, DbTransaction, CancellationToken, Task>>();
            foreach (var entry in context.ChangeTracker.Entries<TEntity>())
            {
                var entity = entry.Entity;
                switch (entry.State)
                {
                    case EntityState.Deleted:
                        // The row leaves the scope it was stored in, also when the application changed its scope column first.
                        var (scope, id) = (StoredScope(entry), mapping.IdOf(entity));
                        steps.Add(async (_, transaction, cancellationToken) =>
                            published.Add(publisher, scope, await publisher.DeleteAsync(scope, id, transaction, cancellationToken).ConfigureAwait(false)));
                        break;
                    case EntityState.Modified:
                        // A row moved to another scope leaves the old one: its replicas get a tombstone instead of keeping a
                        // document that no longer belongs to them. (The key of a tracked row cannot change.)
                        var (stored, moved) = (StoredScope(entry), mapping.IdOf(entity));
                        if (!string.Equals(stored, set.ScopeOf(entity), StringComparison.Ordinal))
                        {
                            steps.Add(async (_, transaction, cancellationToken) =>
                                published.Add(publisher, stored, await publisher.DeleteAsync(stored, moved, transaction, cancellationToken).ConfigureAwait(false)));
                        }

                        steps.Add((db, transaction, cancellationToken) => UpsertAsync(db, entity, transaction, cancellationToken));
                        break;
                    case EntityState.Added:
                        // Read after saving, so store-generated values are included.
                        steps.Add((db, transaction, cancellationToken) => UpsertAsync(db, entity, transaction, cancellationToken));
                        break;
                }
            }

            return steps;

            async Task UpsertAsync(DbContext db, TEntity entity, DbTransaction transaction, CancellationToken cancellationToken)
            {
                var scope = set.ScopeOf(entity);
                published.Add(publisher, scope, await publisher.UpsertAsync(scope, set.Document(db, entity), transaction, cancellationToken).ConfigureAwait(false));
            }
        }

        /// <summary>
        /// The scope of the row as stored: <see cref="BsyncEntitySet{TDocument, TEntity}.ScopeOf"/> of a copy holding the
        /// entry's original values. A <c>ScopeOf</c> that reads a navigation finds none on that copy; the row's current
        /// scope is used then.
        /// </summary>
        private string StoredScope(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<TEntity> entry)
        {
            try
            {
                return set.ScopeOf((TEntity)entry.OriginalValues.ToObject());
            }
            catch (NullReferenceException)
            {
                return set.ScopeOf(entry.Entity);
            }
        }
    }
}
