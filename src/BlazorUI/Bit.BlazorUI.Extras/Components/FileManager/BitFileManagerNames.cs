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
    /// starts with its only dot (<c>.gitignore</c>) has no extension.
    /// </summary>
    internal static string Numbered(string name, int number, bool isFolder)
    {
        var suffix = string.Create(CultureInfo.InvariantCulture, $" ({number})");
        var dot = isFolder ? -1 : name.LastIndexOf('.');

        return dot > 0 ? string.Concat(name.AsSpan(0, dot), suffix, name.AsSpan(dot)) : name + suffix;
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
