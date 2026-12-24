using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Bit.BlazorUI;

/// <summary>
/// Lays a value out over a mask, and reads it back out of a text the mask has been laid over: the engine behind the
/// formatting of BitPhoneInput and of the Mask of BitTextField.
/// </summary>
/// <remarks>
/// A mask is a run of slots and literals. A slot is a character of the mask that names a token - '#', say - and takes
/// one character of the raw value that the token accepts (a digit, for '#'); every other character of the mask is a
/// literal, inserted for the user. With an escape character, the character after it is a literal even when it names a
/// token (<c>\A</c> is the letter A itself), and the escape character is not written. The raw value holds only what went
/// into the slots; the formatted text, the raw value with the literals laid around it.
/// </remarks>
internal static class BitMask
{
    /// <summary>The character that makes the next character of a mask of BitTextField a literal.</summary>
    public const char Escape = '\\';

    /// <summary>The tokens of a mask whose only slot is '#', a digit: the masks of BitPhoneInput.</summary>
    public static readonly IReadOnlyDictionary<char, Func<char, bool>> DigitTokens = new Dictionary<char, Func<char, bool>>
    {
        ['#'] = char.IsAsciiDigit,
    };

    /// <summary>
    /// The tokens of the masks of BitTextField: '#' is a digit, 'A' a letter and '*' a letter or a digit. Its script
    /// knows the same three, which is what lets it keep the caret in place as the text is laid out again.
    /// </summary>
    public static readonly IReadOnlyDictionary<char, Func<char, bool>> TextTokens = new Dictionary<char, Func<char, bool>>
    {
        ['#'] = char.IsAsciiDigit,
        ['A'] = char.IsLetter,
        ['*'] = char.IsLetterOrDigit,
    };

    // A masked field formats its value on every render and every keystroke, and a phone input every keystroke, each
    // time stripping the layout off and laying it on again - so a mask is parsed once and its layout kept, per mask,
    // token set and escape. An app has few masks (a field's Mask, a pattern per country), but one put together at run
    // time from data could make any number, so past MaxCachedLayouts a mask is parsed for the call alone, as it always
    // was. A token set is told apart by its reference: the two above are the only ones, and neither ever changes. The
    // layout used last on the thread is checked first, by reference alone: a field hands the same mask string to every
    // call, and the strip and the lay-out of one keystroke follow each other, where hashing the key cost more than the
    // walk over the text did.
    private const int MaxCachedLayouts = 1024;
    private static readonly ConcurrentDictionary<(string Mask, IReadOnlyDictionary<char, Func<char, bool>> Tokens, char? Escape), Layout> _layouts = new();
    [ThreadStatic] private static Layout? _lastLayout;

    // The longest text put together on the stack; a longer one is put together in an array.
    private const int StackLimit = 256;

    /// <summary>
    /// Lays the raw value out over the mask: every slot takes the next character of the raw value its token accepts,
    /// skipping one it does not, and every literal is copied as it is - but only while there is raw value left to place,
    /// so a half typed value never grows a trailing literal.
    /// </summary>
    /// <param name="raw">The value that goes into the slots.</param>
    /// <param name="mask">The mask to lay it out over.</param>
    /// <param name="tokens">The slot characters of the mask, each with what it accepts.</param>
    /// <param name="appendOverflow">
    /// Whether what is left of the raw value once the mask runs out is appended as it is, so a value longer than the mask
    /// is formatted as far as the mask goes and kept whole beyond it; otherwise it is dropped.
    /// </param>
    /// <param name="escape">The character that makes the next character of the mask a literal, if the mask has one.</param>
    public static string Apply(string raw, string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, bool appendOverflow, char? escape = null)
    {
        if (raw.Length == 0) return raw;

        var units = GetLayout(mask, tokens, escape).Units;

        // Every unit writes one character at most, and the overflow no more than the whole raw value.
        var length = units.Length + raw.Length;
        var buffer = length <= StackLimit ? stackalloc char[length] : new char[length];
        var position = 0;
        var next = 0;

        foreach (var (c, accepts) in units)
        {
            if (next >= raw.Length) break;

            if (accepts is not null)
            {
                // A character the slot does not take has no place in the value, so it is passed over for the next one.
                while (next < raw.Length && accepts(raw[next]) is false) next++;

                if (next >= raw.Length) break;

                buffer[position++] = raw[next++];
            }
            else
            {
                buffer[position++] = c;
            }
        }

        if (appendOverflow && next < raw.Length)
        {
            raw.AsSpan(next).CopyTo(buffer[position..]);
            position += raw.Length - next;
        }

        return ToText(buffer[..position], raw);
    }

    /// <summary>
    /// Reads the raw value back out of a text the mask has already been laid over.
    /// </summary>
    /// <remarks>
    /// Walking the text and the mask side by side is what tells a character the mask inserted apart from one the user
    /// typed, which the characters alone cannot say for a mask holding a literal a slot would also take ("0## ### ####"):
    /// laying such a mask over its own result would otherwise keep the '0' the last formatting inserted and grow the value
    /// by a character per keystroke.
    /// </remarks>
    /// <param name="text">The formatted text.</param>
    /// <param name="mask">The mask it was laid out over.</param>
    /// <param name="tokens">The slot characters of the mask, each with what it accepts.</param>
    /// <param name="escape">The character that makes the next character of the mask a literal, if the mask has one.</param>
    public static string Strip(string text, string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, char? escape = null)
    {
        if (text.Length == 0) return text;

        var layout = GetLayout(mask, tokens, escape);
        var units = layout.Units;
        var buffer = text.Length <= StackLimit ? stackalloc char[text.Length] : new char[text.Length];
        var position = 0;
        var maskIndex = 0;
        var textIndex = 0;

        while (textIndex < text.Length)
        {
            var c = text[textIndex];

            // Past the end of the mask there is nothing left but what did not fit in it.
            if (maskIndex >= units.Length)
            {
                if (layout.AcceptedByAny(c))
                {
                    buffer[position++] = c;
                }

                textIndex++;
            }
            else if (units[maskIndex].Accepts is { } accepts)
            {
                // A character the slot does not take is one the text carries of its own, so it is dropped without
                // spending the slot it was found on.
                if (accepts(c))
                {
                    buffer[position++] = c;
                    maskIndex++;
                }

                textIndex++;
            }
            else if (c == units[maskIndex].Char)
            {
                // A literal of the mask, in the very place the mask puts it: it belongs to the layout, not the value.
                textIndex++;
                maskIndex++;
            }
            else if (layout.AcceptedByAny(c))
            {
                // The text has not been laid out this far yet, so the literal it is missing is stepped over and the
                // same character is measured against what the mask has after it.
                maskIndex++;
            }
            else
            {
                textIndex++;
            }
        }

        return ToText(buffer[..position], text);
    }

    private static Layout GetLayout(string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, char? escape)
    {
        if (_lastLayout is { } last && ReferenceEquals(last.Mask, mask) && ReferenceEquals(last.Tokens, tokens) && last.Escape == escape) return last;

        var key = (mask, tokens, escape);

        if (_layouts.TryGetValue(key, out var layout)) return _lastLayout = layout;

        layout = new Layout(mask, tokens, escape);

        if (_layouts.Count < MaxCachedLayouts) _layouts.TryAdd(key, layout);

        return _lastLayout = layout;
    }

    // The text put together, or the one it was put together from when it came out the same: a raw value typed with
    // no literal in it, a value that fills a mask of slots alone.
    private static string ToText(ReadOnlySpan<char> value, string source)
        => value.SequenceEqual(source) ? source : new string(value);

    // A mask parsed: the run of characters it writes, each a slot (with what its token accepts) or a literal, and what
    // the tokens accept between them.
    private sealed class Layout
    {
        public readonly (char Char, Func<char, bool>? Accepts)[] Units;

        private readonly Func<char, bool>[] _accepts;

        public readonly string Mask;
        public readonly IReadOnlyDictionary<char, Func<char, bool>> Tokens;
        public readonly char? Escape;

        public Layout(string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, char? escape)
        {
            Mask = mask;
            Tokens = tokens;
            Escape = escape;

            var units = new List<(char, Func<char, bool>?)>(mask.Length);

            for (var i = 0; i < mask.Length; i++)
            {
                var c = mask[i];

                // An escape at the very end has nothing to escape, so it is the literal it is.
                if (escape is { } e && c == e && i + 1 < mask.Length)
                {
                    units.Add((mask[++i], null));
                }
                else
                {
                    units.Add((c, tokens.TryGetValue(c, out var accepts) ? accepts : null));
                }
            }

            Units = [.. units];
            _accepts = [.. tokens.Values];
        }

        public bool AcceptedByAny(char c)
        {
            foreach (var accepts in _accepts)
            {
                if (accepts(c)) return true;
            }

            return false;
        }
    }
}
