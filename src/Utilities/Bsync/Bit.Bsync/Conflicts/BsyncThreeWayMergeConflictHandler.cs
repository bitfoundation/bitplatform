using System.Text.Json.Serialization.Metadata;

namespace Bit.Bsync;

/// <summary>
/// Merges conflicting edits field by field (<see cref="BsyncThreeWayMerge"/>). Changes to different fields are combined
/// and pushed; if both sides changed the same field, or one deleted what the other changed, or the common ancestor
/// is unknown, or a counter changed on both sides while the local change may already be applied
/// (<see cref="BsyncConflictContext{TDocument}.MayAlreadyBeApplied"/>), the decision goes to <paramref name="fallback"/> (by default <see cref="BsyncDeferConflictHandler{TDocument}"/>,
/// which keeps the conflict for the user). Deterministic and free of side effects.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type.</typeparam>
/// <param name="typeInfo">Source-generated JSON metadata for the document type.</param>
/// <param name="fallback">The handler for conflicts the merge cannot settle.</param>
/// <param name="options">Members merged as sets or counters.</param>
public sealed class BsyncThreeWayMergeConflictHandler<TDocument>(JsonTypeInfo<TDocument> typeInfo, IBsyncConflictHandler<TDocument>? fallback = null, BsyncThreeWayMergeOptions? options = null) : IBsyncConflictHandler<TDocument>
    where TDocument : class, IBsyncEntity
{
    private readonly JsonTypeInfo<TDocument> _typeInfo = typeInfo ?? throw new ArgumentNullException(nameof(typeInfo));
    private readonly IBsyncConflictHandler<TDocument> _fallback = fallback ?? new BsyncDeferConflictHandler<TDocument>();

    /// <inheritdoc />
    public BsyncConflictResolution<TDocument> Resolve(BsyncConflictContext<TDocument> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.AssumedMaster is null)
        {
            return _fallback.Resolve(context);
        }

        // A counter changed on both sides goes to the fallback when the server may already hold the local increment.
        var rules = options ?? BsyncThreeWayMergeOptions.Default;
        if (context.MayAlreadyBeApplied && rules.Counters.Count > 0)
        {
            rules = rules with { CountersMayBeApplied = true };
        }

        var result = BsyncThreeWayMerge.Merge(context.AssumedMaster, context.Fork, context.RealMaster, _typeInfo, rules);
        if (!result.IsClean)
        {
            return _fallback.Resolve(context);
        }

        return result.SameAsServer ? BsyncConflictResolution<TDocument>.AcceptMaster() : BsyncConflictResolution<TDocument>.Resolve(result.Merged);
    }
}
