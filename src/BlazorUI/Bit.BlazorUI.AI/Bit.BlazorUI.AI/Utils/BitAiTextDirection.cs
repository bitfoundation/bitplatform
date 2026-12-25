namespace Bit.BlazorUI;

/// <summary>
/// The direction Markdown content reads in, from its first strongly directional character - what a browser's
/// <c>dir="auto"</c> reads off an element, worked out over the Markdown itself for a container (a list item, a quote, a
/// footnote, a table) whose blocks and cells each carry a <c>dir</c> of their own, which the browser's reading passes over.
/// </summary>
internal static class BitAiTextDirection
{
    /// <summary>
    /// The direction of the first strongly directional character of the blocks.
    /// </summary>
    /// <param name="blocks">The blocks to read.</param>
    /// <param name="rawHtmlIsMarkup">Whether raw HTML is rendered as markup (and so read as no text) rather than as text.</param>
    /// <returns><c>"rtl"</c>, <c>"ltr"</c>, or <c>null</c> when the blocks hold no strongly directional character.</returns>
    internal static string? Of(IEnumerable<BitAiMarkdownBlock> blocks, bool rawHtmlIsMarkup)
    {
        foreach (var block in blocks)
        {
            if (Of(block, rawHtmlIsMarkup) is { } dir) return dir;
        }

        return null;
    }

    /// <summary>
    /// The direction of the first strongly directional character of a table, read off its header and then its rows.
    /// </summary>
    internal static string? Of(BitAiTableBlock table, bool rawHtmlIsMarkup)
    {
        foreach (var cell in table.Header)
        {
            if (Of(cell, rawHtmlIsMarkup) is { } dir) return dir;
        }

        foreach (var row in table.Rows)
        {
            foreach (var cell in row)
            {
                if (Of(cell, rawHtmlIsMarkup) is { } dir) return dir;
            }
        }

        return null;
    }

    // Code and mathematics are rendered left to right with a dir of their own, which the browser passes over too, so they
    // are no text to read a direction from; nor is the markup of raw HTML rendered as such.
    private static string? Of(BitAiMarkdownBlock block, bool rawHtmlIsMarkup) => block switch
    {
        BitAiParagraphBlock paragraph => Of(paragraph.Inlines, rawHtmlIsMarkup),
        BitAiHeadingBlock heading => Of(heading.Inlines, rawHtmlIsMarkup),
        BitAiListBlock list => Of(list.Items.SelectMany(i => i.Blocks), rawHtmlIsMarkup),
        BitAiListItemBlock item => Of(item.Blocks, rawHtmlIsMarkup),
        BitAiQuoteBlock quote => Of(quote.Blocks, rawHtmlIsMarkup),
        BitAiFootnoteBlock footnote => Of(footnote.Blocks, rawHtmlIsMarkup),
        BitAiTableBlock table => Of(table, rawHtmlIsMarkup),
        BitAiHtmlBlock html when rawHtmlIsMarkup is false => Of(html.Html),
        _ => null,
    };

    private static string? Of(IEnumerable<BitAiMarkdownInline> inlines, bool rawHtmlIsMarkup)
    {
        foreach (var inline in inlines)
        {
            var dir = inline switch
            {
                BitAiTextInline text => Of(text.Text),
                BitAiEmphasisInline emphasis => Of(emphasis.Inlines, rawHtmlIsMarkup),
                BitAiStrikethroughInline strike => Of(strike.Inlines, rawHtmlIsMarkup),
                BitAiLinkInline link => Of(link.Inlines, rawHtmlIsMarkup),
                BitAiRawHtmlInline html when rawHtmlIsMarkup is false => Of(html.Html),
                _ => null,
            };

            if (dir is not null) return dir;
        }

        return null;
    }

    /// <summary>
    /// The direction of the first strongly directional character of a text.
    /// </summary>
    internal static string? Of(string text)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (BitTextDirection.Of(rune) is { } dir) return dir;
        }

        return null;
    }
}
