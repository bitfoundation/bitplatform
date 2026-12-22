using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

// The cell reads its item through its column's property accessor, so it carries the same annotation as
// BitDataGrid<TItem>: the markup cannot put an attribute on a type parameter.
/// <summary>
/// A cell of <see cref="BitDataGrid{TItem}"/>, rendered by the grid alone: it is not meant to be used on its own.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public partial class _BitDataGridCell<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TItem>
{
    // What the cell was last rendered with (see ShouldRender).
    private CellRenderState _rendered;
    private TItem? _renderedItem;
    private BitDataGridColumn<TItem>? _renderedColumn;

    // A row that renders hands each of its cells a parameter pass, with content that is a new fragment every time, which
    // would render all of them for a change to the row alone (its selection, the focus moving along it). A cell renders
    // only when the version of what the rows read of the grid moved (BitDataGrid.RowsRenderVersion), or when what it draws
    // did: its item, its column, its place, its class, style and tooltip, its edit, its tab stop, the focus coming to it,
    // the tree node its first cell toggles, and the detail's state it says (X1.1 of docs/plans/Performance/05-extras.md).
    protected override bool ShouldRender()
    {
        // The item is compared as a reference: an item whose Equals compares a key alone would hide a new one's data.
        return CurrentState() != _rendered || ReferenceEquals(Item, _renderedItem) is false || ReferenceEquals(Column, _renderedColumn) is false;
    }

    // Noted as the markup is drawn rather than when ShouldRender is asked, which is when a render is queued: a render
    // queued by the component's own event and drawn after the grid moved on draws what it reads then, not what was
    // asked about, and a note taken at the asking would leave it to render once more for nothing.
    private void NoteRendered()
    {
        _rendered = CurrentState();
        _renderedItem = Item;
        _renderedColumn = Column;
    }

    private CellRenderState CurrentState()
    {
        // Without one of the three the markup draws nothing, which is what the default state stands for.
        if (Grid is null || Column is null || Item is null) return default;

        var tree = Grid.IsTreeMode && ColIndex == 0
            ? (Grid.IsTreeRowExpanded(Item) ? 1 : 0) | (Grid.IsTreeNodeLoading(Item) ? 2 : 0) | (Grid.TreeHasChildren(Item) ? 4 : 0) | (Grid.TreeLevel(Item) << 3)
            : -1;

        return new(Grid.RowsRenderVersion, ColIndex, ColSpan, CssClass, Style, Title, Editing, Grid.IsEditing(Item) ? Grid.EditStateVersion : 0,
                   Grid.CellNavigationActive ? Grid.CellTabIndex(Item, ColIndex) : 1, Grid.ShouldFocusCell(Item, ColIndex) ? Grid.FocusRequest : 0, tree, Expanded);
    }

    private readonly record struct CellRenderState(int Version, int ColIndex, int ColSpan, string? CssClass, string? Style, string? Title, bool Editing,
                                                   int EditState, int TabIndex, int FocusRequest, int Tree, string? Expanded);
}
