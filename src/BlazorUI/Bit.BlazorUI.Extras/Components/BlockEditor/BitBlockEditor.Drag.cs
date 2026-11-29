using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

// Dragging blocks with the pointer (BL-49 §11), on BitSortable's browser layer (BL-51): the script registers the document
// and every list of children with it, as lists whose items are the blocks and whose handle is the grip beside each one,
// and its calls about them come here, named by the block whose children the list holds (null for the document). The
// block moves in the page as it is dragged, without a step of the history; the drop makes the move one step, and Escape,
// or a release outside the document, puts the document back as it was.
public partial class BitBlockEditor
{
    private BlockDrag? _blockDrag;
    private int _lastBlockDrag;



    /// <summary>
    /// Called by the browser layer as the pointer picks up the block of <paramref name="key"/> by its handle, from the list
    /// of <paramref name="list"/>'s children. Answers the lists that take the drag (a <c>BitSortableStartResult</c>):
    /// every list of the document but those inside the block; <c>null</c> when it cannot be dragged.
    /// </summary>
    [JSInvokable("OnBlockDragStart")]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(BitSortableStartResult))]
    public object? _OnBlockDragStart(string? list, string key, string input)
    {
        if (IsDisposing || Editable is false || Find(key) is not { } block) return null;

        // A drag whose end never came is over: the document goes back as it was.
        if (_blockDrag is not null) PutBack();

        var inside = BitBlockEditing.Flatten([block]).Select(b => b.Id).ToHashSet(StringComparer.Ordinal);
        var lists = new List<string> { SortListId(null) };
        foreach (var b in BitBlockEditing.Flatten(_doc.Blocks))
        {
            if (b.Children.Count > 0 && inside.Contains(b.Id) is false) lists.Add(SortListId(b.Id));
        }

        // What was typed is a step of its own, and the menus close: the drag acts on the blocks as they are.
        _history.Commit();
        _menuOpen = false;
        _menuCaret = null;
        CloseSlash();

        _blockDrag = new(++_lastBlockDrag, key, _doc, inside);
        Announce(string.Format(ActiveStrings.PickedUp, TypeLabel(block)));
        StateHasChanged();

        return new BitSortableStartResult { Lists = [.. lists], Drag = _blockDrag.Id };
    }

    /// <summary>
    /// Called by the browser layer as the pointer reaches drop position <paramref name="index"/> of the list of
    /// <paramref name="list"/>'s children: 1 when the block moved there, 0 when it is there already, -1 when it cannot go
    /// there (the list is inside the block, or the drag <paramref name="drag"/> is over).
    /// </summary>
    [JSInvokable("OnBlockDragOver")]
    public int _OnBlockDragOver(string? list, int index, int drag)
    {
        if (IsDisposing || DragOf(drag) is not { } current || Editable is false) return -1;
        if (list is not null && current.Inside.Contains(list)) return -1;

        if (BitBlockEditing.MoveTo(_doc.Blocks, current.BlockId, list, index) is not { } moved) return 0;

        _doc = new BitBlockDocument(moved);
        current.Moved = true;
        // A block moved into another list is a new element there, whose text is written again.
        _needsSync = true;
        StateHasChanged();
        return 1;
    }

    /// <summary>
    /// Called by the browser layer as the drag <paramref name="drag"/> ends: <c>drop</c> keeps the move as one step of the
    /// history and selects the block; <c>cancel</c> (Escape), <c>release</c> (outside the document) and <c>abandon</c> put
    /// it back. Answers what the browser layer announces, which is nothing: the editor announces in its own live region.
    /// </summary>
    [JSInvokable("OnBlockDragEnd")]
    public async Task<string?> _OnBlockDragEnd(string? list, string how, int drag)
    {
        if (IsDisposing || DragOf(drag) is not { } current) return null;

        if (how != "drop" || current.Moved is false || Editable is false || Find(current.BlockId) is not { } block)
        {
            PutBack();
            return null;
        }

        _blockDrag = null;
        _doc = new BitBlockDocument(BitBlockEditing.WithTail(_doc.Blocks, _registry));
        _history.Commit();
        _history.Record(new(_doc, null));

        Select(current.BlockId, current.BlockId, announce: false, render: false);
        Announce(string.Format(ActiveStrings.Moved, TypeLabel(block), Position(block.Id), BitBlockEditing.Flatten(_doc.Blocks).Count()));

        StateHasChanged();
        await PublishAsync();
        return null;
    }



    // The id of the list of a block's children (the document's for null), as the browser layer knows it: unique on the page.
    private string SortListId(string? parent) => parent is null ? $"{_Id}-srt" : $"{_Id}-srt-{parent}";

    private BlockDrag? DragOf(int drag) => _blockDrag is { } current && current.Id == drag ? current : null;

    private bool IsDragged(string id) => _blockDrag?.BlockId == id;

    // Ends the drag in progress with the document as it was when it started.
    private void PutBack()
    {
        if (_blockDrag is not { } current) return;

        _blockDrag = null;
        if (current.Moved)
        {
            _doc = current.Origin;
            _needsSync = true;
        }

        if (Find(current.BlockId) is { } block) Announce(string.Format(ActiveStrings.PutBack, TypeLabel(block)));
        StateHasChanged();
    }

    // Forgets the drag in progress without a word: the document it acts on was replaced.
    private void ForgetDrag() => _blockDrag = null;



    private sealed class BlockDrag(int id, string blockId, BitBlockDocument origin, HashSet<string> inside)
    {
        public int Id { get; } = id;

        public string BlockId { get; } = blockId;

        // The document as the drag found it, which a drag that is not dropped puts back.
        public BitBlockDocument Origin { get; } = origin;

        // The block and every block inside it, whose lists the block cannot go into.
        public HashSet<string> Inside { get; } = inside;

        public bool Moved { get; set; }
    }
}
