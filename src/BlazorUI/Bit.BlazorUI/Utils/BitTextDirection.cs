using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// The direction a piece of text reads in, worked out from its letters.
/// </summary>
/// <remarks>
/// A browser's <c>dir="auto"</c> goes by the first strongly directional character alone, so a brand name, a currency code
/// or a flag at the start of a Persian text turns the whole of it around, and an element carrying it is passed over by
/// the <c>dir="auto"</c> of anything around it. A component that shows a text in the text's own direction reads it here
/// instead, and applies it through the stylesheet (<c>direction</c>).
/// </remarks>
internal static class BitTextDirection
{
    /// <summary>
    /// The direction all the letters of the text agree on.
    /// </summary>
    /// <returns>
    /// <c>"rtl"</c>, <c>"ltr"</c>, or <c>null</c> when the text has letters of both directions or of none (a price, a time),
    /// which is then best read in the direction of what is around it.
    /// </returns>
    internal static string? Of(string? text) => Of(text, marks: true);

    /// <summary>
    /// The direction all the letters of the text agree on, whatever marks of direction are in it.
    /// </summary>
    /// <remarks>
    /// For a formatted value: the negative sign of a culture carries a mark of its own ("\u200E-" in he-IL, "\u200E\u2212"
    /// in fa-IR), which would make a negative number read in another direction than a positive one.
    /// </remarks>
    /// <returns>
    /// <c>"rtl"</c>, <c>"ltr"</c>, or <c>null</c> when the text has letters of both directions or of none.
    /// </returns>
    internal static string? OfLetters(string? text) => Of(text, marks: false);

    /// <summary>
    /// The classes of the element holding the text of a prefix or a suffix (the <c>own-direction-affix</c> mixin).
    /// </summary>
    /// <remarks>
    /// Text with letters of both directions stays in the direction of the field. Text with none is a dial code or a sign
    /// ("+98"), which reads left to right everywhere.
    /// </remarks>
    internal static string GetAffixClass(string cssPrefix, string? text)
    {
        var direction = Of(text) ?? (HasDirection(text) ? null : "ltr");

        return direction switch
        {
            "ltr" => $"bit-{cssPrefix}-afx bit-{cssPrefix}-afl",
            "rtl" => $"bit-{cssPrefix}-afx bit-{cssPrefix}-afr",
            _ => $"bit-{cssPrefix}-afx"
        };
    }

    private static bool HasDirection(string? text)
    {
        if (text is null) return false;

        foreach (var rune in text.EnumerateRunes())
        {
            if (Of(rune) is not null) return true;
        }

        return false;
    }

    private static string? Of(string? text, bool marks)
    {
        if (text is null) return null;

        string? direction = null;

        foreach (var rune in text.EnumerateRunes())
        {
            if (marks is false && rune.Value is 0x200E or 0x200F) continue;

            if (Of(rune) is not { } current) continue;

            if (direction is not null && direction != current) return null;

            direction = current;
        }

        return direction;
    }

    /// <summary>
    /// The direction of a letter or of a mark of direction, or <c>null</c> for any other character.
    /// </summary>
    /// <remarks>
    /// .NET does not publish the bidirectional class of a character, so a letter is taken as right to left when it is in
    /// one of the blocks of the right-to-left scripts (Hebrew through Arabic Extended-A, the Hebrew and Arabic presentation
    /// forms, and their counterparts outside the Basic Multilingual Plane), and as left to right otherwise. The marks of
    /// direction count as well; digits, punctuation, symbols (a flag included) and combining marks are no letters.
    /// </remarks>
    internal static string? Of(Rune rune)
    {
        var value = rune.Value;

        if (value == 0x200F) return "rtl";
        if (value == 0x200E) return "ltr";

        if (Rune.IsLetter(rune) is false) return null;

        return value is (>= 0x0590 and <= 0x08FF)
                     or (>= 0xFB1D and <= 0xFDFF)
                     or (>= 0xFE70 and <= 0xFEFF)
                     or (>= 0x10800 and <= 0x10FFF)
                     or (>= 0x1E800 and <= 0x1EFFF)
            ? "rtl"
            : "ltr";
    }
}
