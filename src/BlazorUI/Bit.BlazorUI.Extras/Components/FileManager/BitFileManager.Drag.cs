namespace Bit.BlazorUI;

// Dragging (BL-56 §7, §8). Items of the list, or a folder of the tree, dragged onto a folder - a row, a tile, a folder of the
// tree, or the list's empty space for the folder shown - move there, or are copied with Ctrl (Option on macOS) held; files
// dragged from the desktop land the same way, as an upload. The script decides where a drag would land, draws it, scrolls
// the list near its edges and expands a folder of the tree the drag rests on; .NET hears which items a drag carries and
// where they were let go of. Dragging is never the only way: cut and paste, and Move to, do all it does.
public partial class BitFileManager
{
    // The items a drag of the user's carries, from when it started, and the provider they are of.
    private List<BitFileManagerItem> _dragItems = [];
    private BitFileManagerProvider? _dragProvider;



    /// <summary>
    /// A drag started: on an item of the list (by its index), which brings the selection along when it is selected and is
    /// selected on its own otherwise, or on a folder of the tree (by its row).
    /// </summary>
    [JSInvokable("DragStart")]
    public async Task _DragStart(string area, int index)
    {
        _dragItems = [];
        _dragProvider = Provider;

        if (IsDisposing || Disabled || _interactive is false || Provider is null) return;

        // Called from the script, where nothing awaits it: a failure of the app's own callbacks goes to the renderer.
        try
        {
            if (area == "tree")
            {
                var nodes = TreeRows;
                if (index >= 0 && index < nodes.Count && IsRoot(nodes[index].Item) is false) _dragItems = [nodes[index].Item];
                return;
            }

            if (area != "item" || index < 0 || index >= _rows.Count) return;

            var row = _rows[index];
            if (SelectionMode != BitSelectionMode.None && _selected.Contains(row.Item.Id))
            {
                _dragItems = Targets();
                return;
            }

            // An item not selected is dragged alone, and selected, as Explorer and Finder do.
            _dragItems = [row.Item];
            if (SelectionMode != BitSelectionMode.None) await SelectOnlyAsync(row);
            _focusId = row.Item.Id;
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    /// <summary>
    /// The items a drag carries let go of onto a folder: an item of the list (by its index), a folder of the tree (by its
    /// row), or the list's empty space (the folder shown); copied rather than moved when <paramref name="copy"/> is set.
    /// </summary>
    [JSInvokable("DropItems")]
    public async Task _DropItems(string area, int index, bool copy)
    {
        var items = _dragItems;
        _dragItems = [];

        if (IsDisposing || Disabled || items.Count == 0 || ReferenceEquals(_dragProvider, Provider) is false) return;

        try
        {
            if (DropFolderAt(area, index) is not { } folder || Allows(folder, BitFileManagerPermissions.Write) is false) return;

            if ((copy ? CanCopy(items) : CanMove(items)) is false) return;

            // Moved into the folder they are all in already, the items stay where they are, and nothing is said.
            if (copy is false && items.TrueForAll(i => i.ParentId == folder.Id)) return;

            var kind = copy ? BitFileManagerOperationKind.Copy : BitFileManagerOperationKind.Move;
            await StartJobAsync(kind, items, folder, ChainOf(folder), focusList: area != "tree", fromCut: false);
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    /// <summary>
    /// Files from the desktop let go of, or pasted, onto the file manager: where they go, before the input that takes them
    /// hands them over - a folder of the list (by its index) or of the tree (by its row), or the folder shown. The files
    /// come with the same <paramref name="key"/>, however long the input takes to read a folder of them.
    /// </summary>
    [JSInvokable("FileDrop")]
    public void _FileDrop(string area, int index, int key)
    {
        if (IsDisposing) return;

        // The inputs take nothing while an upload reads the files they hold.
        if (InputsBusy)
        {
            Announce(Words.JobRunning);
            StateHasChanged();
            return;
        }

        if ((DropFolderAt(area, index) ?? _folder) is { } folder) _drops[key] = folder;
    }

    /// <summary>
    /// A drag rested on a collapsed folder of the tree (by its row), which expands.
    /// </summary>
    [JSInvokable("DragExpand")]
    public async Task _DragExpand(int index)
    {
        if (IsDisposing || Disabled || _interactive is false) return;

        var nodes = TreeRows;
        if (index < 0 || index >= nodes.Count || nodes[index] is not { Expanded: false, CanExpand: true } node) return;

        try
        {
            await ExpandAsync(node);
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            await DispatchExceptionAsync(ex);
        }
    }



    // The folder a drag lands in: a folder of the list or of the tree, or the folder shown; null for an item that is not one.
    private BitFileManagerItem? DropFolderAt(string area, int index)
    {
        switch (area)
        {
            case "item" when index >= 0 && index < _rows.Count:
                return _rows[index].Item is { IsFolder: true } item ? item : null;
            case "tree":
                var nodes = TreeRows;
                return index >= 0 && index < nodes.Count ? nodes[index].Item : null;
            case "list":
                return _folder;
            default:
                return null;
        }
    }

    // What the root tells the script of the drags: which of moving and copying a drag of items does (m, c or both), whether
    // files dropped are uploaded, and whether the folder shown takes them.
    private string? DragEffects
    {
        get
        {
            if (_interactive is false || Disabled || Provider is null) return null;

            var move = Offers(BitFileManagerCapabilities.Move, BitFileManagerActions.Move);
            var copy = Offers(BitFileManagerCapabilities.Copy, BitFileManagerActions.Copy);
            return move && copy ? "mc" : move ? "m" : copy ? "c" : null;
        }
    }

    // Whether an item can be dragged: it moves or copies, and no name is typed over it.
    private bool IsDraggable(BitFileManagerItem item, string? effects, bool renaming) =>
        effects is not null && renaming is false && IsRoot(item) is false &&
        ((effects.Contains('m') && Allows(item, BitFileManagerPermissions.Move)) || (effects.Contains('c') && Allows(item, BitFileManagerPermissions.Copy)));
}
