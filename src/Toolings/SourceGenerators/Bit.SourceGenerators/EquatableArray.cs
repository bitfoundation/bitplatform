using System;
using System.Collections;
using System.Collections.Generic;

namespace Bit.SourceGenerators;

/// <summary>
/// An immutable array compared by its items, so a model that holds one keeps the incremental pipeline's cache.
/// </summary>
internal readonly struct EquatableArray<T> : IEquatable<EquatableArray<T>>, IEnumerable<T> where T : IEquatable<T>
{
    private readonly T[]? items;

    public EquatableArray(IEnumerable<T> items)
    {
        this.items = [.. items];
    }

    public int Length => items?.Length ?? 0;

    public T this[int index] => items![index];

    public bool Equals(EquatableArray<T> other)
    {
        if (Length != other.Length) return false;

        for (var i = 0; i < Length; i++)
        {
            if (items![i].Equals(other.items![i]) is false) return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = 17;

        for (var i = 0; i < Length; i++)
        {
            hash = unchecked((hash * 31) + items![i].GetHashCode());
        }

        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(items ?? [])).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
