using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

// The row hands its item to the grid's columns, which read its properties by name (BitDataGridPropertyAccessor), so
// it carries the same annotation as BitDataGrid<TItem>: the markup cannot put an attribute on a type parameter.
/// <summary>
/// A row of <see cref="BitDataGrid{TItem}"/>, rendered by the grid alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitDataGridRow<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>
{
    // What the row was last rendered with (see ShouldRender).
    private RowRenderState _rendered;
    private TItem? _renderedItem;

    // The grid and the item are references, so every render of the grid hands each row a parameter pass, which would render
    // all of them - and every cell of each - for a selection click or an arrow key. A row renders only when the version of
    // what the rows read of the grid moved (BitDataGrid.RowsRenderVersion), or when its own state did: another item, its
    // selection, its edit, its detail or tree node, its position, the focus on it (X1.1 of
    // docs/plans/Performance/05-extras.md).
    protected override bool ShouldRender()
    {
        // The item is compared as a reference: an item whose Equals compares a key alone would hide a new one's data.
        return CurrentState() != _rendered || ReferenceEquals(Item, _renderedItem) is false;
    }

    // Noted as the markup is drawn rather than when ShouldRender is asked, which is when a render is queued: a render
    // queued by the component's own event and drawn after the grid moved on draws what it reads then, not what was
    // asked about, and a note taken at the asking would leave it to render once more for nothing.
    private void NoteRendered()
    {
        _rendered = CurrentState();
        _renderedItem = Item;
    }

    private RowRenderState CurrentState()
    {
        // Without either the markup draws nothing, which is what the default state stands for.
        if (Grid is null || Item is null) return default;

        var tree = Grid.IsTreeMode
            ? (Grid.IsTreeRowExpanded(Item) ? 1 : 0) | (Grid.IsTreeNodeLoading(Item) ? 2 : 0) | (Grid.TreeHasChildren(Item) ? 4 : 0) | (Grid.TreeLevel(Item) << 3)
            : -1;
        var editing = Grid.IsEditing(Item);

        return new(Grid.RowsRenderVersion, Grid.IsRowSelected(Item), editing, editing ? Grid.EditStateVersion : 0, Grid.IsDetailExpanded(Item),
                   tree, Grid.RowDataIndex(Item), Grid.AriaRowIndex(Item), Grid.TabStopColumn(Item), Grid.FocusRequestFor(Item));
    }

    private readonly record struct RowRenderState(int Version, bool Selected, bool Editing, int EditState, bool DetailExpanded,
                                                  int Tree, int? DataIndex, int? AriaRowIndex, int TabStop, int FocusRequest);
}
