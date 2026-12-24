namespace Bit.BlazorUI;

/// <summary>
/// Draws one top-level block, one list item, one block of a quote or one table row of a <see cref="BitAiMarkdownView"/>
/// that is, or was, being written, adding no element of its own, and draws it again only when something it draws from
/// changed.
/// </summary>
/// <remarks>
/// A streamed document keeps the blocks the text has moved on from as the same instances (see
/// <see cref="BitAiIncrementalMarkdownParser"/>), so with each block behind a host of its own only the block still being
/// written is drawn per frame, rather than the whole answer - work that grew with the length of the answer on every
/// frame. A list item is drawn the same way, since a list still being written keeps the items the text has moved past
/// as the same instances too, a table its rows and a quote its blocks (see <see cref="BitAiBlockReuse"/>). What draws the
/// block is a method of the view, the same delegate on every render, and what it draws from is handed beside it - the
/// block, the node of it the streaming caret follows, the task-list items before it (which number its checkbox ids), and
/// a token the view replaces whenever anything else every block reads changed (its options, parts, citations, base
/// parameters, loaded images). So a frame allocates nothing for the blocks it does not draw. It implements
/// <see cref="IComponent"/> itself: a long answer hands every one of its hosts their parameters on every frame.
/// </remarks>
internal sealed class BitAiMarkdownBlockHost : IComponent
{
    private static readonly object _noTasks = 0;

    private readonly RenderFragment _render;
    private RenderHandle _renderHandle;
    private bool _rendered;
    private object? _renderedBlock;
    private object? _renderedCaret;
    private object? _renderedContext;
    private int _renderedTasksBefore;



    public BitAiMarkdownBlockHost()
    {
        _render = builder =>
        {
            _rendered = true;
            _renderedBlock = Block;
            _renderedCaret = Caret;
            _renderedContext = Context;
            _renderedTasksBefore = TasksBefore;

            if (Block is not null)
            {
                Draw?.Invoke(builder, Block, Owner, Caret, TasksBefore);
            }
        };
    }



    /// <summary>The block drawn: a block, a list item, or the cells of a table row.</summary>
    [Parameter] public object? Block { get; set; }

    /// <summary>The node of the block the streaming caret follows, if it follows one of this block's.</summary>
    [Parameter] public BitAiMarkdownNode? Caret { get; set; }

    /// <summary>What stands for everything else of the view every block reads: another instance once any of it changed.</summary>
    [Parameter] public object? Context { get; set; }

    /// <summary>The view's method that draws the block.</summary>
    [Parameter] public BitAiMarkdownBlockDrawing? Draw { get; set; }

    /// <summary>The table of a row, which is a new one on every frame: nothing a kept row draws of it can change.</summary>
    [Parameter] public object? Owner { get; set; }

    /// <summary>The task-list items of the document before this block.</summary>
    [Parameter] public int TasksBefore { get; set; }



    /// <summary>A number of task-list items as the parameter it is, which most often is none.</summary>
    public static object Tasks(int count) => count == 0 ? _noTasks : count;

    public void Attach(RenderHandle renderHandle) => _renderHandle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(Block): Block = parameter.Value; break;
                case nameof(Caret): Caret = (BitAiMarkdownNode?)parameter.Value; break;
                case nameof(Context): Context = parameter.Value; break;
                case nameof(Draw): Draw = (BitAiMarkdownBlockDrawing?)parameter.Value; break;
                case nameof(Owner): Owner = parameter.Value; break;
                case nameof(TasksBefore): TasksBefore = (int)parameter.Value; break;
                // Only the view renders the host, with the parameters above; anything else is ignored rather than thrown
                // on (see "A component never throws" in src/BlazorUI/CLAUDE.md).
                default: break;
            }
        }

        if (ShouldRender()) _renderHandle.Render(_render);

        return Task.CompletedTask;
    }

    // The block and the caret's node compare as references: a block the parser kept is the same instance, and one it
    // parsed again is a new one, however alike.
    private bool ShouldRender() => _rendered is false
        || _renderHandle.IsRenderingOnMetadataUpdate
        || ReferenceEquals(_renderedBlock, Block) is false
        || ReferenceEquals(_renderedCaret, Caret) is false
        || ReferenceEquals(_renderedContext, Context) is false
        || _renderedTasksBefore != TasksBefore;
}
