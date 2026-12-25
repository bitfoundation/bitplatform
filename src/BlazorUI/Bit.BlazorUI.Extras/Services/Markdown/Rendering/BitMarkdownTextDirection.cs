using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// The direction Markdown content reads in, from its first strongly directional character: what a browser's
/// <c>dir="auto"</c> reads off an element, worked out over the parsed document for a block (a list, a quote, a table)
/// whose own blocks each carry a <c>dir</c>, which the browser's reading passes over.
/// </summary>
internal static class BitMarkdownTextDirection
{
    /// <summary>
    /// The direction of the first strongly directional character of the nodes.
    /// </summary>
    /// <returns>
    /// <c>"rtl"</c> or <c>"ltr"</c>; <c>null</c> when the nodes hold no such character (a number, a rule); and <c>"auto"</c>
    /// when all there is to read is a node an app draws itself, whose text only the browser sees.
    /// </returns>
    internal static string? Of(IEnumerable<BitMarkdownNode> nodes, BitMarkdownRenderer renderer)
    {
        string? direction = null;

        foreach (var node in nodes)
        {
            if (Of(node, renderer) is not { } current) continue;

            if (current is not "auto") return current;

            direction = current;
        }

        return direction;
    }

    /// <inheritdoc cref="Of(IEnumerable{BitMarkdownNode}, BitMarkdownRenderer)"/>
    internal static string? Of(BitMarkdownNode node, BitMarkdownRenderer renderer)
    {
        string? direction = Of(GetText(node));

        if (direction is not null) return direction;

        foreach (var list in node.ChildLists)
        {
            if (Of(list, renderer) is not { } current) continue;

            if (current is not "auto") return current;

            direction = current;
        }

        return direction ?? (renderer.IsDrawnByTheApp(node) ? "auto" : null);
    }

    /// <summary>
    /// Whether a text with no letters in it would be reordered by the direction around it: a sign, a bracket or a second
    /// number trades places with the number beside it in a right-to-left block (<c>-5</c> reads <c>5-</c>), which a single
    /// number does not.
    /// </summary>
    internal static bool IsReorderable(IEnumerable<BitMarkdownNode> nodes)
    {
        foreach (var c in string.Concat(GetTexts(nodes)).AsSpan().Trim())
        {
            if (char.IsDigit(c) is false) return true;
        }

        return false;
    }

    private static IEnumerable<string?> GetTexts(IEnumerable<BitMarkdownNode> nodes)
    {
        foreach (var node in nodes)
        {
            // A formula keeps its own order, but trades places with what is beside it.
            yield return node is BitMarkdownMathNode ? "$" : GetText(node);

            foreach (var list in node.ChildLists)
            {
                foreach (var text in GetTexts(list)) yield return text;
            }
        }
    }

    // Math is not among them: it is written with a direction of its own, which the browser's reading passes over.
    private static string? GetText(BitMarkdownNode node) => node switch
    {
        BitMarkdownTextNode text => text.Text,
        BitMarkdownCodeSpanNode code => code.Content,
        BitMarkdownAbbreviationNode abbreviation => abbreviation.Text,
        _ => null
    };

    /// <summary>
    /// The direction of the first strongly directional character of a text, or <c>null</c> when it has none.
    /// </summary>
    internal static string? Of(string? text)
    {
        if (text is null) return null;

        foreach (var rune in text.EnumerateRunes())
        {
            if (BitTextDirection.Of(rune) is { } direction) return direction;
        }

        return null;
    }
}
