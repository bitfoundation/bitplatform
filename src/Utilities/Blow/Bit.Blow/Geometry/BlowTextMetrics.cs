namespace Bit.Blow;

/// <summary>
/// A cheap estimate of how wide a run of text will be drawn.
/// </summary>
/// <remarks>
/// SVG cannot size a rectangle to the text inside it, and asking the browser for the real
/// measurement would mean a JS round-trip per label on every render - far too expensive for
/// something drawn once per edge. So the backing plate behind an edge label is sized from an
/// estimate, at the font size the label's inline style sets (11px when it sets none, or one that
/// cannot be resolved without the page, such as <c>calc()</c>; relative sizes are taken against a
/// 16px page font). The per-character widths are those of a proportional sans-serif face at a
/// normal weight. Labels are drawn in the page's font family, so on a page whose font is
/// monospace, serif, condensed or wide the text can run past the plate or leave it loose. Getting
/// it wrong is only cosmetic, and <c>BlowEdge.LabelBgPaddingX</c> is there to tune the result for
/// such a font; a <c>font-family</c> in the label's style (or on <c>.bit-blow-edge-label</c>)
/// brings back a face the estimate fits.
/// </remarks>
public static class BlowTextMetrics
{
    /// <summary>Font size the built-in edge label stylesheet draws labels at.</summary>
    public const double DefaultLabelFontSize = 11;

    /// <summary>
    /// Estimated rendered width of <paramref name="text"/> in pixels. Characters are weighted
    /// by rough advance width - an 'i' is not an 'm', and a CJK glyph is a full em - which is
    /// far closer than treating every character alike.
    /// </summary>
    public static double EstimateWidth(string? text, double fontSize = DefaultLabelFontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;

        // By code point rather than by UTF-16 unit, so an emoji (two surrogates) counts once.
        var ems = 0.0;
        foreach (var rune in text.EnumerateRunes()) ems += AdvanceEms(rune);
        return ems * fontSize;
    }

    /// <summary>
    /// The font size relative sizes (<c>em</c>, <c>rem</c>, <c>%</c>, <c>larger</c>, the size
    /// keywords, <c>inherit</c>) are resolved against: the browser's default. An inline size on
    /// the label replaces the stylesheet's 11px and resolves against the canvas around it, which
    /// sets no font size of its own.
    /// </summary>
    private const double PageFontSize = 16;

    /// <summary>The largest size read from a style, far beyond any label, so the plate stays finite.</summary>
    private const double MaxFontSize = 10_000;

    /// <summary>
    /// The font size an inline <paramref name="style"/> gives a label, in pixels, from its last
    /// valid <c>font-size</c> or <c>font</c> declaration; null when it sets none, or when the
    /// size that applies is one this cannot resolve (<c>calc()</c>, <c>var()</c>, <c>vw</c>,
    /// <c>ex</c>, a system font, ...). A declaration the browser would drop as invalid (a
    /// <c>font</c> shorthand without a family, a negative size) is skipped the same way.
    /// Relative sizes are resolved against a 16px page font.
    /// </summary>
    internal static double? FontSizeFromStyle(string? style)
    {
        if (string.IsNullOrWhiteSpace(style)) return null;

        double? size = null;
        foreach (var declaration in style.Split(';'))
        {
            var colon = declaration.IndexOf(':');
            if (colon < 0) continue;

            var name = declaration[..colon].Trim();
            var value = declaration[(colon + 1)..].Replace("!important", "", StringComparison.OrdinalIgnoreCase)
                .Trim().ToLowerInvariant();

            bool valid;
            double? declared;
            if (name.Equals("font-size", StringComparison.OrdinalIgnoreCase))
            {
                valid = TryReadFontSize(value, out declared);
            }
            else if (name.Equals("font", StringComparison.OrdinalIgnoreCase))
            {
                valid = TryReadFontShorthand(value, out declared);
            }
            else
            {
                continue;
            }

            // The browser drops an invalid declaration and keeps the earlier size, but a valid one
            // replaces it even when this cannot resolve it - then the default plate is the best guess.
            if (valid) size = declared;
        }

        return size is { } px ? Math.Min(px, MaxFontSize) : null;
    }

    /// <summary>
    /// Reads a <c>font-size</c> value. Returns whether the browser would accept it, and the size
    /// in pixels when this can resolve it.
    /// </summary>
    private static bool TryReadFontSize(string value, out double? size)
    {
        size = null;
        if (value.Length == 0) return false;

        // calc(), var(), clamp() and the like: computed by the browser.
        if (value.Contains('(')) return true;

        if (value.Any(char.IsWhiteSpace)) return false;

        return TryReadCssWideKeyword(value, out size) || TryReadSize(value, out size);
    }

    /// <summary>
    /// Reads the size out of a <c>font</c> shorthand:
    /// <c>[style || variant || weight || stretch] size [/ line-height] family</c>, or a system font.
    /// Returns whether the browser would accept it, and the size in pixels when this can resolve it.
    /// </summary>
    private static bool TryReadFontShorthand(string value, out double? size)
    {
        size = null;
        if (value.Length == 0) return false;

        if (value.Contains('(')) return true;

        if (TryReadCssWideKeyword(value, out size)) return true;

        // caption, icon, ...: the platform's own font, at a size this cannot know.
        if (value is "caption" or "icon" or "menu" or "message-box" or "small-caption" or "status-bar") return true;

        // Spaces around the slash are optional, so split it off either way.
        var tokens = value.Replace("/", " / ").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < tokens.Length; i++)
        {
            // A line-height with no size before it.
            if (tokens[i] == "/") return false;

            if (!TryReadSize(tokens[i], out var found)) continue;

            // The size is the first one, and what follows "/" is the line-height, never the size.
            var family = i + 1;
            if (family < tokens.Length && tokens[family] == "/") family += 2;

            // The family is required: without one the browser drops the whole declaration.
            if (family >= tokens.Length) return false;

            size = found;
            return true;
        }

        return false;
    }

    /// <summary>
    /// <c>inherit</c>, <c>initial</c> and <c>unset</c> all give the page's font size here;
    /// <c>revert</c> goes back to the stylesheet, which this leaves to the default.
    /// </summary>
    private static bool TryReadCssWideKeyword(string value, out double? size)
    {
        size = value is "inherit" or "initial" or "unset" ? PageFontSize : null;
        return size is not null || value is "revert" or "revert-layer";
    }

    /// <summary>
    /// Reads one font size token: a size keyword or a non-negative length or percentage. Returns
    /// whether it is one, and its size in pixels when this can resolve it.
    /// </summary>
    private static bool TryReadSize(string token, out double? size)
    {
        size = token switch
        {
            "xx-small" => PageFontSize * 9 / 16,
            "x-small" => PageFontSize * 10 / 16,
            "small" => PageFontSize * 13 / 16,
            "medium" => PageFontSize,
            "large" => PageFontSize * 18 / 16,
            "x-large" => PageFontSize * 24 / 16,
            "xx-large" => PageFontSize * 2,
            "xxx-large" => PageFontSize * 3,
            "smaller" => PageFontSize / 1.2,
            "larger" => PageFontSize * 1.2,
            _ => null,
        };
        if (size is not null) return true;

        var unitStart = token.Length;
        while (unitStart > 0 && (char.IsAsciiLetterLower(token[unitStart - 1]) || token[unitStart - 1] == '%')) unitStart--;

        // IsFinite turns away an exponent that overflows to infinity.
        if (!double.TryParse(token.AsSpan(0, unitStart), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var number)
            || !double.IsFinite(number) || number < 0)
        {
            return false;
        }

        var unit = token[unitStart..];
        if (unit.Length == 0)
        {
            // A plain number is a size only when it is 0; otherwise it is a font-weight.
            if (number != 0) return false;
            size = 0;
            return true;
        }

        double? scale = unit switch
        {
            "px" => 1,
            "pt" => 4.0 / 3,
            "pc" => 16,
            "in" => 96,
            "cm" => 96 / 2.54,
            "mm" => 96 / 25.4,
            "q" => 96 / 101.6,
            "em" or "rem" => PageFontSize,
            "%" => PageFontSize / 100,
            _ => null,
        };
        if (scale is { } s)
        {
            size = number * s;
            return true;
        }

        return unit switch
        {
            // An angle is the oblique slant in the shorthand, never a size.
            "deg" or "grad" or "rad" or "turn" => false,
            // ex, ch, vw, cqh, lh, ...: a length, but one that depends on the page.
            _ => true,
        };
    }

    /// <summary>Rough advance width of one character, as a fraction of the font size.</summary>
    private static double AdvanceEms(System.Text.Rune rune)
    {
        // Combining accents sit on the previous character and take no room of their own.
        var category = System.Text.Rune.GetUnicodeCategory(rune);
        if (category is System.Globalization.UnicodeCategory.NonSpacingMark
            or System.Globalization.UnicodeCategory.EnclosingMark
            or System.Globalization.UnicodeCategory.Format)
        {
            return 0;
        }

        if (IsWide(rune.Value)) return 1.0;

        if (!rune.IsAscii) return 0.6;

        return (char)rune.Value switch
        {
            ' ' => 0.28,
            'i' or 'j' or 'l' or 'I' or '|' or '!' or '.' or ',' or ':' or ';' or '\'' or '`' => 0.3,
            'f' or 'r' or 't' or '(' or ')' or '[' or ']' or '{' or '}' or '-' => 0.36,
            'm' or 'w' or 'M' or 'W' or '@' => 0.9,
            >= 'A' and <= 'Z' => 0.68,
            >= '0' and <= '9' => 0.56,
            _ => 0.55,
        };
    }

    /// <summary>
    /// The scripts and symbols drawn a full em wide: Hangul, CJK and their punctuation, the
    /// full-width forms, and emoji. Everything else above ASCII - accented Latin, Greek,
    /// Cyrillic, dashes, curly quotes - is ordinary proportional text.
    /// </summary>
    private static bool IsWide(int cp) =>
        cp is >= 0x1100 and <= 0x115F       // Hangul Jamo
            or >= 0x2E80 and <= 0x303E      // CJK radicals, symbols and punctuation
            or >= 0x3041 and <= 0x33FF      // Kana, Bopomofo, CJK compatibility
            or >= 0x3400 and <= 0x4DBF      // CJK extension A
            or >= 0x4E00 and <= 0x9FFF      // CJK unified ideographs
            or >= 0xA000 and <= 0xA4CF      // Yi
            or >= 0xAC00 and <= 0xD7A3      // Hangul syllables
            or >= 0xF900 and <= 0xFAFF      // CJK compatibility ideographs
            or >= 0xFE30 and <= 0xFE4F      // CJK compatibility forms
            or >= 0xFF00 and <= 0xFF60      // Full-width forms
            or >= 0xFFE0 and <= 0xFFE6
            or >= 0x1F300 and <= 0x1FAFF    // Emoji and pictographs
            or >= 0x20000 and <= 0x3FFFD;   // CJK extensions B onwards
}
