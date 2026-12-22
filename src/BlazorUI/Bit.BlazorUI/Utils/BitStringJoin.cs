using System;

namespace Bit.BlazorUI;

/// <summary>
/// Joins the parts of an attribute value - the ids of an aria-describedby, the classes of a class attribute, the
/// declarations of a style - leaving out the ones with nothing in them.
/// </summary>
/// <remarks>
/// Components read these on every render, many of them once per item, so it builds nothing but the value: the parts
/// are a span on the caller's stack rather than an array, nothing enumerates them, and a part standing alone is
/// handed back as it is. That is what <c>string.Join(' ', new[] { ... }.Where(p => p.HasValue()))</c> cost an array,
/// an iterator and a delegate call per part for.
/// </remarks>
internal static class BitStringJoin
{
    /// <summary>
    /// The parts that have a value (<see cref="StringExtensions.HasValue"/>), in the order given and with the separator
    /// between each two of them, and null where none has one.
    /// </summary>
    internal static string? Join(char separator, params ReadOnlySpan<string?> parts)
    {
        string? single = null;
        var count = 0;
        var length = 0;
        foreach (var part in parts)
        {
            if (part.HasNoValue()) continue;

            single = part;
            count++;
            length += part!.Length;
        }

        if (count < 2) return single;

        length += count - 1;
        var buffer = length <= 256 ? stackalloc char[length] : new char[length];
        var position = 0;
        foreach (var part in parts)
        {
            if (part.HasNoValue()) continue;

            if (position > 0) buffer[position++] = separator;
            part.AsSpan().CopyTo(buffer[position..]);
            position += part!.Length;
        }

        return new string(buffer);
    }
}
