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
    /// when all there is to read is a node of an app's own, whose text only the browser sees.
    /// </returns>
    internal static string? Of(IEnumerable<BitMarkdownNode> nodes)
    {
        string? direction = null;

        foreach (var node in nodes)
        {
            if (Of(node) is not { } current) continue;

            if (current is not "auto") return current;

            direction = current;
        }

        return direction;
    }

    /// <inheritdoc cref="Of(IEnumerable{BitMarkdownNode})"/>
    internal static string? Of(BitMarkdownNode node)
    {
        switch (node)
        {
            case BitMarkdownTextNode text: return Of(text.Text);
            case BitMarkdownCodeSpanNode code: return Of(code.Content);
            case BitMarkdownAbbreviationNode abbreviation: return Of(abbreviation.Text);
        }

        string? direction = null;

        foreach (var list in node.ChildLists)
        {
            if (Of(list) is not { } current) continue;

            if (current is not "auto") return current;

            direction = current;
        }

        return direction ?? (node.GetType().Assembly == typeof(BitMarkdownNode).Assembly ? null : "auto");
    }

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
