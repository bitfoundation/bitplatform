using System.Globalization;
using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// Folds the diacritics of a text away for the searches that ignore them, which fold every item of a list per
/// keystroke and every one they highlight per render.
/// </summary>
internal static class BitDiacritics
{
    // The scripts whose letters carry marks (Latin, Greek, Cyrillic, Hebrew, Arabic, the Indic ones, kana) are all
    // below this, so what a letter folds to is worked out once and a text of them is read off a table from then on.
    private const char TableEnd = '\u3100';

    // '\0' stands for a letter nobody has asked about yet. Two threads filling the same one write the same answer.
    private static char[]? _table;

    /// <summary>
    /// The text with the diacritic of each character removed. It is folded one character at a time on purpose: the
    /// result then has exactly as many characters as the original, so an index found in it still points at the same
    /// place in the text a highlight has to cut.
    /// </summary>
    public static string Remove(string text)
    {
        // ASCII has no diacritics to fold.
        if (Ascii.IsValid(text)) return text;

        return string.Create(text.Length, text, static (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                span[i] = Fold(source[i]);
            }
        });
    }

    private static char Fold(char c)
    {
        if (char.IsAscii(c)) return c;
        if (c >= TableEnd) return Decompose(c);

        var table = _table ??= new char[TableEnd];
        var folded = table[c];

        if (folded == '\0')
        {
            table[c] = folded = Decompose(c);
        }

        return folded;
    }

    private static char Decompose(char c)
    {
        // A lone surrogate half (one of the two chars an emoji is made of) is not a valid string of its own, so
        // normalizing it would throw.
        if (char.IsSurrogate(c)) return c;

        foreach (var decomposed in c.ToString().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(decomposed) == UnicodeCategory.NonSpacingMark) continue;

            return decomposed;
        }

        return c;
    }
}
