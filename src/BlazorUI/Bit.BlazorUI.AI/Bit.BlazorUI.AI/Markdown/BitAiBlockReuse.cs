namespace Bit.BlazorUI;

/// <summary>
/// What one parse of a streamed text built of the blocks that are parsed whole while they are the last one - the items of
/// its lists, the rows of its tables, the content of a quote it ends inside - handed to the next parse of the same text
/// grown longer, which takes them again where their lines are the same.
/// </summary>
/// <remarks>
/// A list, a table or a quote is one block, so one still being written is parsed again whole on every frame (see
/// <see cref="BitAiIncrementalMarkdownParser"/>), into new items, rows and blocks, which the view then draws again - work
/// that grew with the length of the block on every frame (A4 of docs/plans/Performance/06-ai.md).
/// <list type="bullet">
/// <item>An item or a row the text has moved past is built from lines that can no longer change: the text only grows,
/// and an item is built from its own lines alone, a row from its own line. So each is known by where its lines start and
/// end in the text, and one of the same span is the same item or row. Two things of the parse are shared beyond an item's
/// lines: the heading identifiers, which each heading claims in turn, and the definitions, which references resolve
/// against. An item holding a heading is never kept, so it is built again and claims its identifier as a one-shot parse
/// would; a row holds no heading. A text with a definition is parsed whole, without any of this.</item>
/// <item>A quote's content is a text of its own - its lines without their markers - that grows as the quote does. So the
/// quote the text ends inside is read by an incremental parser of its own, which keeps the blocks of the quote the text
/// has moved past as the document's parser keeps the document's (see <see cref="QuoteParser"/>).</item>
/// </list>
/// Each is taken only for the blocks of the parse's own lines - its top level - whose places in the text are known.
/// </remarks>
internal sealed class BitAiBlockReuse
{
    private Dictionary<(int Start, int End), BitAiListItemBlock> _previousItems = [];
    private Dictionary<(int Start, int End), BitAiListItemBlock> _currentItems = [];
    private Dictionary<(int Start, int End), List<List<BitAiMarkdownInline>>> _previousRows = [];
    private Dictionary<(int Start, int End), List<List<BitAiMarkdownInline>>> _currentRows = [];
    private (int Start, BitAiIncrementalMarkdownParser Parser)? _quote;
    private bool _quoteRead;

    /// <summary>The item the previous parse built from the lines of this span of the text, if it kept one.</summary>
    public BitAiListItemBlock? FindItem((int Start, int End) span) => _previousItems.GetValueOrDefault(span);

    /// <summary>Keeps an item for the next parse, unless it holds a heading.</summary>
    public void KeepItem((int Start, int End) span, BitAiListItemBlock item)
    {
        if (_previousItems.TryGetValue(span, out var kept) && ReferenceEquals(kept, item) || HoldsHeading(item.Blocks) is false)
        {
            _currentItems[span] = item;
        }
    }

    /// <summary>The cells the previous parse built from the table row of this span of the text, if it kept them.</summary>
    public List<List<BitAiMarkdownInline>>? FindRow((int Start, int End) span) => _previousRows.GetValueOrDefault(span);

    /// <summary>Keeps the cells of a table row for the next parse.</summary>
    public void KeepRow((int Start, int End) span, List<List<BitAiMarkdownInline>> cells) => _currentRows[span] = cells;

    /// <summary>
    /// The parser of the content of the quote that starts at this place in the text and that the text ends inside: the one
    /// the previous parse read it with, or a new one.
    /// </summary>
    public BitAiIncrementalMarkdownParser QuoteParser(int start, BitAiMarkdownOptions options)
    {
        if (_quote is not { } quote || quote.Start != start)
        {
            quote = (start, new BitAiIncrementalMarkdownParser(options));
            _quote = quote;
        }

        _quoteRead = true;
        return quote.Parser;
    }

    /// <summary>Forgets the parser of the quote, whose content it cannot read alone (it holds a definition).</summary>
    public void DropQuote()
    {
        _quote = null;
        _quoteRead = false;
    }

    /// <summary>Ends a parse: what it kept is what the next one finds.</summary>
    public void EndParse()
    {
        (_previousItems, _currentItems) = (_currentItems, _previousItems);
        _currentItems.Clear();
        (_previousRows, _currentRows) = (_currentRows, _previousRows);
        _currentRows.Clear();

        // The quote's parser serves the next parse only if this one read the quote with it: a quote the text has moved
        // past is parsed whole once more and then left to the stable prefix.
        if (_quoteRead is false) _quote = null;
        _quoteRead = false;
    }

    /// <summary>Forgets everything.</summary>
    public void Clear()
    {
        _previousItems.Clear();
        _currentItems.Clear();
        _previousRows.Clear();
        _currentRows.Clear();
        _quote = null;
        _quoteRead = false;
    }

    private static bool HoldsHeading(List<BitAiMarkdownBlock> blocks)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case BitAiHeadingBlock:
                    return true;

                case BitAiQuoteBlock quote when HoldsHeading(quote.Blocks):
                    return true;

                case BitAiListBlock list:
                    foreach (var item in list.Items)
                    {
                        if (HoldsHeading(item.Blocks)) return true;
                    }
                    break;
            }
        }

        return false;
    }
}
