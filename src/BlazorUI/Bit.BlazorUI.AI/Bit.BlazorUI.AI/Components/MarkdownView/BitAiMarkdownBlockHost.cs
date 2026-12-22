namespace Bit.BlazorUI;

/// <summary>
/// Draws one top-level block, one list item, one block of a quote or one table row of a <see cref="BitAiMarkdownView"/>,
/// adding no element of its own, and draws it again only when something it draws from changed.
/// </summary>
/// <remarks>
/// A streamed document keeps the blocks the text has moved on from as the same instances (see
/// <see cref="BitAiIncrementalMarkdownParser"/>), so with each block behind a host of its own only the block still being
/// written is drawn per frame, rather than the whole answer - work that grew with the length of the answer on every
/// frame (A2 of docs/plans/Performance/06-ai.md). A list item is drawn the same way, since a list still being written
/// keeps the items the text has moved past as the same instances too, a table its rows and a quote its blocks (A4, see
/// <see cref="BitAiBlockReuse"/>). The content is the view's own fragment: the view hands a new one on every render, so it
/// is never compared, and what it draws from is handed beside it - the block, the node of it the streaming caret follows,
/// the task-list items before it (which number its checkbox ids), and a version the view moves whenever anything else
/// every block reads changed (its options, parts, citations, base parameters, loaded images).
/// </remarks>
internal sealed class BitAiMarkdownBlockHost : ComponentBase
{
    private Drawn _drawn;



    /// <summary>The block drawn: a block, a list item, or the cells of a table row.</summary>
    [Parameter] public object? Block { get; set; }

    /// <summary>The node of the block the streaming caret follows, if it follows one of this block's.</summary>
    [Parameter] public BitAiMarkdownNode? Caret { get; set; }

    /// <summary>The view's fragment that draws the block.</summary>
    [Parameter] public RenderFragment? Content { get; set; }

    /// <summary>The version of everything else of the view every block reads.</summary>
    [Parameter] public int Context { get; set; }

    /// <summary>The task-list items of the document before this block.</summary>
    [Parameter] public int TasksBefore { get; set; }



    protected override bool ShouldRender() => Current() != _drawn;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _drawn = Current();

        builder.AddContent(0, Content);
    }

    private Drawn Current() => new(Block, Caret, Context, TasksBefore);

    // The block and the caret's node compare as references: a block the parser kept is the same instance, and one it
    // parsed again is a new one, however alike.
    private readonly struct Drawn(object? block, object? caret, int context, int tasksBefore) : IEquatable<Drawn>
    {
        private readonly object? _block = block;
        private readonly object? _caret = caret;
        private readonly int _context = context;
        private readonly int _tasksBefore = tasksBefore;

        public bool Equals(Drawn other) =>
            ReferenceEquals(_block, other._block) && ReferenceEquals(_caret, other._caret) &&
            _context == other._context && _tasksBefore == other._tasksBefore;

        public override bool Equals(object? obj) => obj is Drawn other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_context, _tasksBefore);

        public static bool operator ==(Drawn left, Drawn right) => left.Equals(right);

        public static bool operator !=(Drawn left, Drawn right) => left.Equals(right) is false;
    }
}
