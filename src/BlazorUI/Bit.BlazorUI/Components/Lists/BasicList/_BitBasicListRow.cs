using System.ComponentModel;

namespace Bit.BlazorUI;

/// <summary>
/// A part of <see cref="BitBasicList{TItem}"/>, rendered by the list alone: it is not meant to be used on its own. It is a
/// row of a list given an ItemKey: it renders the row's content as it is and carries its key, which only an element or a
/// component can.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class _BitBasicListRow : ComponentBase
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
}
