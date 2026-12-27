using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// A value that is most often the default one, which it takes no more than a reference to hold.
/// </summary>
/// <remarks>
/// For what an item of a list was last drawn from: the parts few items have would otherwise cost each of them their room.
/// </remarks>
/// <typeparam name="T">The type of the value.</typeparam>
internal struct BitSparseValue<T> where T : struct, IEquatable<T>
{
    private StrongBox<T>? _box;

    /// <summary>Whether <paramref name="value"/> is the value held.</summary>
    /// <param name="value">The value to compare with the one held.</param>
    /// <returns><see langword="true"/> when they are equal.</returns>
    public readonly bool Holds(in T value) => value.Equals(_box is null ? default : _box.Value);

    /// <summary>Holds <paramref name="value"/>, and tells whether it is another one than the one held before.</summary>
    /// <param name="value">The value to hold.</param>
    /// <returns><see langword="true"/> when the value changed.</returns>
    public bool Change(in T value)
    {
        if (Holds(value)) return false;

        if (value.Equals(default)) _box = null;
        else if (_box is null) _box = new(value);
        else _box.Value = value;

        return true;
    }
}
