using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// The rules every name is held to before it reaches a store - the in-memory provider's own, and what a file manager
/// warns about while a name is typed - and the numbered names a kept copy takes.
/// </summary>
internal static class BitFileManagerNames
{
    /// <summary>The longest name, in characters, as most file systems allow.</summary>
    internal const int MaxLength = 255;

    /// <summary>
    /// Why the name cannot be used, or null when it can.
    /// </summary>
    internal static BitFileManagerNameProblem? Check(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return BitFileManagerNameProblem.Empty;
        if (name.Length > MaxLength) return BitFileManagerNameProblem.TooLong;
        if (name is "." or "..") return BitFileManagerNameProblem.Dots;
        if (char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1])) return BitFileManagerNameProblem.Spaces;

        foreach (var c in name)
        {
            if (c is '/' or '\\') return BitFileManagerNameProblem.Separator;
            if (char.IsControl(c)) return BitFileManagerNameProblem.Control;
        }

        return null;
    }

    /// <summary>
    /// The name with a number put in, before a file's extension: <c>report (2).pdf</c>, <c>Photos (3)</c>. A name that
    /// starts with its only dot (<c>.gitignore</c>) has no extension. A name the number would take past
    /// <see cref="MaxLength"/> is cut short before it, and an extension that leaves no room for any of the name is cut
    /// as the rest of it.
    /// </summary>
    internal static string Numbered(string name, int number, bool isFolder)
    {
        var suffix = string.Create(CultureInfo.InvariantCulture, $" ({number})");
        var dot = isFolder ? -1 : name.LastIndexOf('.');

        if (dot > 0)
        {
            var kept = Cut(name, dot, MaxLength - suffix.Length - (name.Length - dot));
            if (kept > 0) return string.Concat(name.AsSpan(0, kept), suffix, name.AsSpan(dot));
        }

        return string.Concat(name.AsSpan(0, Cut(name, name.Length, MaxLength - suffix.Length)), suffix);
    }

    // How many of the name's first characters fit, never one half of a surrogate pair without the other.
    private static int Cut(string name, int length, int max)
    {
        if (length <= max) return length;
        if (max <= 0) return 0;

        return char.IsHighSurrogate(name[max - 1]) ? max - 1 : max;
    }
}

/// <summary>
/// Why a name cannot be used (<see cref="BitFileManagerNames.Check"/>).
/// </summary>
internal enum BitFileManagerNameProblem
{
    /// <summary>Empty, or white space alone.</summary>
    Empty,

    /// <summary>Longer than <see cref="BitFileManagerNames.MaxLength"/>.</summary>
    TooLong,

    /// <summary><c>.</c> or <c>..</c>, which stand for folders in every path.</summary>
    Dots,

    /// <summary>Starts or ends with white space, which a user cannot see and many stores trim away.</summary>
    Spaces,

    /// <summary>Holds a <c>/</c> or a <c>\</c>, which separate the names of a path.</summary>
    Separator,

    /// <summary>Holds a control character.</summary>
    Control,
}
