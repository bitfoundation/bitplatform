namespace Bit.BlazorUI;

/// <summary>
/// A render boundary of the <see cref="BitBlockEditor"/>: renders the blocks again only when the editor changed the key it
/// is given.
/// </summary>
/// <remarks>
/// The editor renders itself for state no block depends on - the toolbar over selected text, which follows a mouse
/// selection as it grows, the link and image panels' fields, the slash menu's filter, its announcements - and a render
/// of the editor runs every block's markup again. Behind this gate the blocks render only when the editor says they may
/// have changed: on a new document (an edit, a move), a block's text written again, a change of the selected blocks, the
/// block menu or the dragged block, and on parameters from its parent.
/// </remarks>
internal sealed class _BitBlockEditorBlocksGate : ComponentBase
{
    private long? _renderedKey;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The version of what the blocks depend on; they render again when it differs.</summary>
    [Parameter] public long RenderKey { get; set; }

    protected override bool ShouldRender() => _renderedKey != RenderKey;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _renderedKey = RenderKey;

        builder.AddContent(0, ChildContent);
    }
}
