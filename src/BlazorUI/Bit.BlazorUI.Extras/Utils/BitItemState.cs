namespace Bit.BlazorUI;

/// <summary>
/// What an item's template is given and the version of what else it reads, as the state of a <see cref="_BitItemGate{TState}"/>.
/// Two items are the same when they are the same instance (a value type: when they are equal), since an equality of the
/// app's own may leave out what the template shows.
/// </summary>
internal readonly struct BitItemState<TItem>(TItem item, int version) : IEquatable<BitItemState<TItem>>
{
    public TItem Item { get; } = item;

    public int Version { get; } = version;

    public bool Equals(BitItemState<TItem> other)
        => Version == other.Version &&
           (typeof(TItem).IsValueType ? EqualityComparer<TItem>.Default.Equals(Item, other.Item) : ReferenceEquals(Item, other.Item));

    public override bool Equals(object? obj) => obj is BitItemState<TItem> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Item, Version);
}
