using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Bit.Bsync;

/// <summary>An immutable array compared by its items, for incremental caching.</summary>
internal readonly struct BsyncEquatableArray<T>(ImmutableArray<T> items) : IEquatable<BsyncEquatableArray<T>>
    where T : IEquatable<T>
{
    private readonly ImmutableArray<T> _items = items;

    public ImmutableArray<T> Items => _items.IsDefault ? ImmutableArray<T>.Empty : _items;

    public bool Contains(T item) => Items.Contains(item);

    public IEnumerable<T> Where(Func<T, bool> predicate) => Items.Where(predicate);

    public bool Equals(BsyncEquatableArray<T> other) => Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => obj is BsyncEquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var item in Items)
        {
            hash = unchecked((hash * 31) + (item?.GetHashCode() ?? 0));
        }

        return hash;
    }
}
