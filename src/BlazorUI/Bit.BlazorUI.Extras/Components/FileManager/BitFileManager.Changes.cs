namespace Bit.BlazorUI;

// What changes in the storage, applied by id to what the file manager shows (BL-56 §3, §7): the items an operation returned,
// and the provider's Changed events (for one that declares BitFileManagerCapabilities.Changes). An item made is put in, one
// changed takes the place of the one of its id, one gone is taken out - in the list, in the tree and in the path - and
// applying a change twice changes nothing more, so the events of the file manager's own operations are harmless.
public partial class BitFileManager
{
    // The provider whose Changed is listened to, and the handler, made once.
    private BitFileManagerProvider? _subscribed;
    private readonly Action<BitFileManagerChange> _onChanged;

    // What the changes applied leave to do: the rows to build again, the binding to tell of the selection, and the folder
    // to go to (the shown one, or one it is in, went) or to read again (one of them moved).
    private bool _rowsDirty;
    private bool _selectionDirty;
    private string? _goneTo;
    private bool _gone;
    private bool _pathMoved;



    // Listens to the provider's changes, where it says it raises them.
    private void Subscribe()
    {
        if (ReferenceEquals(_subscribed, Provider)) return;

        Unsubscribe();

        if (_interactive && Provider is { } provider && (provider.Capabilities & BitFileManagerCapabilities.Changes) != 0)
        {
            provider.Changed += _onChanged;
            _subscribed = provider;
        }
    }

    private void Unsubscribe()
    {
        if (_subscribed is null) return;

        _subscribed.Changed -= _onChanged;
        _subscribed = null;
    }

    // A change raised on any thread, applied on the renderer's, in the order it was raised.
    private void OnProviderChanged(BitFileManagerChange change)
    {
        if (IsDisposed || change is null) return;

        var source = _subscribed;
        _ = ObserveAsync(InvokeAsync(() => ApplyChangeAsync(source, change)));
    }

    private async Task ApplyChangeAsync(BitFileManagerProvider? source, BitFileManagerChange change)
    {
        if (IsDisposed || source is null || ReferenceEquals(source, Provider) is false) return;

        switch (change.Kind)
        {
            case BitFileManagerChangeKind.Created when change.Item is { } created:
                ApplyAdded(created);
                break;
            case BitFileManagerChangeKind.Updated when change.Item is { } updated:
                ApplyUpdated(updated, change.OldFolderId);
                break;
            case BitFileManagerChangeKind.Deleted when change.ItemId is { } deleted:
                ApplyRemoved(deleted, change.FolderId);
                break;
            case BitFileManagerChangeKind.Reset:
                await ResetFromChangeAsync(change.FolderId);
                return;
            default:
                return;
        }

        await FlushChangesAsync();
        StateHasChanged();
    }

    // An item made: into the folder shown when it is that one's, and into the tree under its folder.
    private void ApplyAdded(BitFileManagerItem item)
    {
        if (item.IsFolder) TreeAdd(item);

        if (_folder is not null && _stale is false && item.ParentId == _folder.Id) PutItem(item);
    }

    // An item changed - renamed, or moved from another folder - in place of the one of its id.
    private void ApplyUpdated(BitFileManagerItem item, string? oldFolderId)
    {
        if (item.IsFolder) TreeUpdate(item, oldFolderId);

        // The folder shown, or one it is in: renamed, its path says the new name; moved, its path is read again.
        var at = PathIndex(item.Id);
        if (at >= 0)
        {
            var parentId = at > 0 ? _path[at - 1].Id : null;
            if (item.ParentId != parentId)
            {
                _pathMoved = true;
            }
            else
            {
                var path = _path.ToArray();
                path[at] = item;
                _path = path;
                _crumbs = BuildCrumbs(path);
                if (at == path.Length - 1) _folder = item;
            }
        }

        // The clipboard holds the newer instance.
        var held = _clipboard.FindIndex(c => c.Id == item.Id);
        if (held >= 0) _clipboard[held] = item;

        if (_folder is null || _stale) return;

        if (item.ParentId == _folder.Id)
        {
            PutItem(item);
        }
        else
        {
            TakeItem(item.Id);
        }
    }

    // An item gone, with everything in it.
    private void ApplyRemoved(string id, string? folderId)
    {
        TreeRemove(id, folderId);

        // The folder shown, or one it is in: the file manager goes to the folder it was in.
        var at = PathIndex(id);
        if (at >= 0)
        {
            _gone = true;
            _goneTo = at > 0 ? _path[at - 1].Id : null;
        }

        if (_clipboard.RemoveAll(c => c.Id == id) > 0) _cutIds.Remove(id);

        if (_stale is false) TakeItem(id);
    }

    // An item of the folder shown, put in, or in place of the one of its id; the same item again changes nothing.
    private void PutItem(BitFileManagerItem item)
    {
        if (_itemIndex.TryGetValue(item.Id, out var at))
        {
            if (Equals(_items[at], item)) return;
            _items[at] = item;
        }
        else
        {
            _itemIndex[item.Id] = _items.Count;
            _items.Add(item);
        }

        _rowsDirty = true;
    }

    // An item taken out of the folder shown (its place taken by the last one, since the rows are sorted anyway), and out of
    // the selection.
    private void TakeItem(string id)
    {
        if (_itemIndex.Remove(id, out var at) is false) return;

        var last = _items.Count - 1;
        if (at != last)
        {
            var moved = _items[last];
            _items[at] = moved;
            _itemIndex[moved.Id] = at;
        }

        _items.RemoveAt(last);
        _rowsDirty = true;

        if (_selected.Remove(id)) _selectionDirty = true;
        if (_anchorId == id) _anchorId = null;
    }

    // What the changes applied leave to do, done: the rows built again, the binding told of the selection, and the folder
    // shown gone to again when it, or one it is in, went or moved.
    private async Task FlushChangesAsync()
    {
        if (_rowsDirty)
        {
            _rowsDirty = false;
            BuildRows();
        }

        if (_gone)
        {
            var target = _goneTo;
            _gone = false;
            _goneTo = null;
            _pathMoved = false;
            Start(LeaveGoneFolderAsync(target, _folder?.Name));
        }
        else if (_pathMoved && _folder is not null)
        {
            _pathMoved = false;
            Start(NavigateCoreAsync(_folder.Id, _BitFileManagerMove.Refresh, _focusId, focusList: false));
        }

        if (_selectionDirty)
        {
            _selectionDirty = false;
            await NotifySelectionAsync();
        }
    }

    // The folder shown went, or one it is in did: the file manager goes to the folder it was in, and says so, as it does for a
    // folder a listing finds gone.
    private async Task<bool> LeaveGoneFolderAsync(string? target, string? goneName)
    {
        var went = await NavigateCoreAsync(target, _BitFileManagerMove.Replace, null, focusList: false);

        if (went && goneName is not null && _folder is not null)
        {
            Announce(Format(Words.FolderGone, goneName, _folder.Name));
            StateHasChanged();
        }

        return went;
    }

    // A folder made: among the subfolders of its folder's node, where they are listed; a folder not listed yet shows that it
    // has some now.
    private void TreeAdd(BitFileManagerItem folder)
    {
        if (folder.ParentId is not { } parentId || _nodes.TryGetValue(parentId, out var parent) is false) return;

        if (parent.Folders is { } folders)
        {
            var at = folders.FindIndex(f => f.Id == folder.Id);
            if (at >= 0)
            {
                if (Equals(folders[at], folder)) return;
                folders[at] = folder;
            }
            else
            {
                folders.Add(folder);
            }

            SetChildren(parent, folders);
        }
        else if (parent.Item.HasFolders is false)
        {
            parent.Item = parent.Item with { HasFolders = true };
        }

        _treeDirty = true;
    }

    // A folder changed: renamed in its place (sorted again among its siblings), or moved from one folder's node to another's.
    private void TreeUpdate(BitFileManagerItem folder, string? oldFolderId)
    {
        if (_nodes.TryGetValue(folder.Id, out var node))
        {
            if (node.Parent is null)
            {
                node.Item = folder;
                _treeDirty = true;
                return;
            }

            if (node.Parent.Item.Id == folder.ParentId)
            {
                node.Item = folder;
                if (node.Parent.Folders is { } folders)
                {
                    var at = folders.FindIndex(f => f.Id == folder.Id);
                    if (at >= 0) folders[at] = folder;
                    SetChildren(node.Parent, folders);
                }

                _treeDirty = true;
                return;
            }

            TreeRemove(folder.Id, node.Parent.Item.Id);
        }
        else if (oldFolderId is not null && oldFolderId != folder.ParentId && _nodes.TryGetValue(oldFolderId, out var oldParent) && oldParent.Folders is { } oldFolders)
        {
            if (oldFolders.RemoveAll(f => f.Id == folder.Id) > 0) SetChildren(oldParent, oldFolders);
        }

        TreeAdd(folder);
    }

    // A folder gone from the tree, with everything under it; the tree's focus inside it goes up to the folder it was in.
    private void TreeRemove(string id, string? folderId)
    {
        _nodes.TryGetValue(id, out var node);
        var parent = node?.Parent ?? (folderId is not null && _nodes.TryGetValue(folderId, out var known) ? known : null);

        if (parent is not null)
        {
            var listed = parent.Folders?.RemoveAll(f => f.Id == id) > 0;
            if (node is not null) parent.Children?.Remove(node);
            if (listed && parent.Folders is { Count: 0 }) parent.Children = [];
        }

        if (node is null) return;

        Forget(node);
        _treeDirty = true;

        if (_treeFocusId is not null && _nodes.ContainsKey(_treeFocusId) is false) _treeFocusId = parent?.Item.Id;
    }

    // A Reset: the tree lists again what it shows of the folder and of every folder under it, and the folder shown is read
    // again when it is that folder or one inside it.
    private async Task ResetFromChangeAsync(string? folderId)
    {
        if (folderId is null)
        {
            if (_rootNode is { } root) ReloadTree(root);
        }
        else if (_nodes.TryGetValue(folderId, out var node))
        {
            ReloadTree(node);
        }

        StateHasChanged();

        if (_folder is not null && _loading is false && (folderId is null || PathIndex(folderId) >= 0)) await RefreshAsync();
    }

    private void ReloadTree(_BitFileManagerNode node)
    {
        node.Revision++;
        _treeDirty = true;

        if (node.Expanded is false)
        {
            node.Folders = null;
            node.Children = null;
            return;
        }

        var expanded = node.Children?.Where(c => c.Expanded).ToList() ?? [];
        node.Listing = null;
        _ = ObserveAsync(ListFoldersAsync(node));

        foreach (var child in expanded) ReloadTree(child);
    }
}
