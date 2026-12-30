using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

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
    /// Notes the pending changes before saving, one step per changed row; the steps publish them after saving, and note in
    /// <paramref name="published"/> what they changed.
    /// </summary>
    internal abstract List<BsyncProjectionStep> Capture(DbContext context, BsyncPublishedScopes published);

    private sealed class Typed<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDocument,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TEntity>(
        BsyncEntitySet<TDocument, TEntity> set, IBsyncPublisher<TDocument> publisher) : BsyncProjection
        where TDocument : class, IBsyncEntity, new()
        where TEntity : class, new()
    {
        internal override List<BsyncProjectionStep> Capture(DbContext context, BsyncPublishedScopes published) =>
            [.. context.ChangeTracker.Entries<TEntity>()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => new Step(context, set, publisher, published, entry))];

        private sealed class Step(
            DbContext context, BsyncEntitySet<TDocument, TEntity> set, IBsyncPublisher<TDocument> publisher, BsyncPublishedScopes published, EntityEntry<TEntity> entry) : BsyncProjectionStep
        {
            private readonly EntityState _state = entry.State;
            private readonly BsyncEntitySet<TDocument, TEntity>.Mapping _mapping = set.Map(context.Model);
            private string? _storedScope;

            public override async Task PrepareAsync(CancellationToken cancellationToken)
            {
                if (_state == EntityState.Added)
                {
                    return;
                }

                // The row leaves the scope it was stored in, also when the application changed its scope column first. Its
                // original values tell that scope only when it does not come from another row: the database is asked when
                // they do not give one, or when the row seems to move or now refers to another row.
                var (stored, current) = (set.ScopeOfColumns(entry.OriginalValues), TryScopeOf(entry.Entity));
                if (stored is null || !string.Equals(stored, current, StringComparison.Ordinal) || RefersToAnotherRow())
                {
                    stored = await ReadScopeAsync(cancellationToken).ConfigureAwait(false) ?? stored ?? current;
                }

                _storedScope = stored;
            }

            public override async Task PublishAsync(DbTransaction transaction, CancellationToken cancellationToken)
            {
                // Read after saving, so store-generated values are included. (The key of a tracked row cannot change.)
                var id = _mapping.IdOf(entry.Entity);
                if (_state == EntityState.Deleted)
                {
                    await DeleteAsync(_storedScope ?? set.ScopeOf(entry.Entity), id, transaction, cancellationToken).ConfigureAwait(false);
                    return;
                }

                var scope = await SavedScopeAsync(cancellationToken).ConfigureAwait(false);
                if (_storedScope is { } stored && !string.Equals(stored, scope, StringComparison.Ordinal))
                {
                    // A row moved to another scope leaves the old one: its replicas get a tombstone instead of keeping a
                    // document that no longer belongs to them.
                    await DeleteAsync(stored, id, transaction, cancellationToken).ConfigureAwait(false);
                }

                published.Add(publisher, scope, await publisher.UpsertAsync(scope, set.Document(context, entry.Entity), transaction, cancellationToken).ConfigureAwait(false));
            }

            private async Task DeleteAsync(string scope, string id, DbTransaction transaction, CancellationToken cancellationToken) =>
                published.Add(publisher, scope, await publisher.DeleteAsync(scope, id, transaction, cancellationToken).ConfigureAwait(false));

            /// <summary>
            /// The scope of the saved row. An entity given only the foreign key of a row that is not loaded has no navigation
            /// to it, which <see cref="BsyncEntitySet{TDocument, TEntity}.ScopeOf"/> may read: the database is asked then.
            /// </summary>
            private async Task<string> SavedScopeAsync(CancellationToken cancellationToken)
            {
                var scope = LacksIncludedRow() ? null : TryScopeOf(entry.Entity);
                return scope ?? await ReadScopeAsync(cancellationToken).ConfigureAwait(false) ?? set.ScopeOf(entry.Entity);
            }

            /// <summary>The scope of the row in the database, or <see langword="null"/> when it is not there or has none (its parent is gone).</summary>
            private async Task<string?> ReadScopeAsync(CancellationToken cancellationToken) =>
                await set.Stored(context, _mapping.KeyOf(entry.Entity)).AsNoTrackingWithIdentityResolution().SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false) is { } row
                    ? TryScopeOf(row)
                    : null;

            private string? TryScopeOf(TEntity entity)
            {
                try
                {
                    return set.ScopeOf(entity);
                }
                catch (Exception)
                {
                    return null;
                }
            }

            private bool RefersToAnotherRow() =>
                entry.Properties.Any(p => p.Metadata.IsForeignKey() && !Equals(p.OriginalValue, p.CurrentValue));

            private bool LacksIncludedRow() =>
                entry.References.Any(r => r.CurrentValue is null && r.Metadata is INavigation { IsOnDependent: true, IsEagerLoaded: true } navigation
                    && navigation.ForeignKey.Properties.All(p => entry.Property(p.Name).CurrentValue is not null));
        }
    }
}
