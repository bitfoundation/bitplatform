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

    /// <summary>Notes the pending changes before saving; the returned steps publish them after saving.</summary>
    internal abstract List<Func<DbContext, DbTransaction, CancellationToken, Task>> Capture(DbContext context);

    private sealed class Typed<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity>(
        BsyncEntitySet<TDocument, TEntity> set, IBsyncPublisher<TDocument> publisher) : BsyncProjection
        where TDocument : class, IBsyncEntity, new()
        where TEntity : class, new()
    {
        internal override List<Func<DbContext, DbTransaction, CancellationToken, Task>> Capture(DbContext context)
        {
            var mapping = set.Map(context.Model);
            var steps = new List<Func<DbContext, DbTransaction, CancellationToken, Task>>();
            foreach (var entry in context.ChangeTracker.Entries<TEntity>())
            {
                var entity = entry.Entity;
                switch (entry.State)
                {
                    case EntityState.Deleted:
                        var (scope, id) = (set.ScopeOf(entity), mapping.IdOf(entity));
                        steps.Add((_, transaction, cancellationToken) => publisher.DeleteAsync(scope, id, transaction, cancellationToken));
                        break;
                    case EntityState.Added or EntityState.Modified:
                        // Read after saving, so store-generated values are included.
                        steps.Add((db, transaction, cancellationToken) => publisher.UpsertAsync(set.ScopeOf(entity), set.Document(db, entity), transaction, cancellationToken));
                        break;
                }
            }

            return steps;
        }
    }
}
