using System.Diagnostics;

namespace Bit.BlazorUI;

// What changes in the storage, applied by id to what the file manager shows (BL-56 §3, §7): the items an operation returned,
// and the provider's Changed events (for one that declares BitFileManagerCapabilities.Changes). An item made is put in, one
// changed takes the place of the one of its id, one gone is taken out - in the list, in the tree and in the path - and
// applying a change twice changes nothing more, so the events of the file manager's own operations are harmless. The results
// of a search are what it found: one changed takes the place of the one of its id wherever it went, one gone is taken out,
// and nothing made is put in, which a search again finds.
public partial class BitFileManager
{
    // How many times an item an operation returned is read again, for the changes that keep coming to it meanwhile.
    private const int MaxLatestReads = 3;

    // The provider whose Changed is listened to, and the handler, made for that provider alone.
    private BitFileManagerProvider? _subscribed;
    private Action<BitFileManagerChange>? _onChanged;

    // What changed since each listing or operation under way began, which what it returns can be older than.
    private readonly List<ChangeLog> _changeLogs = [];

    // What the changes applied leave to do: the rows to build again, the binding to tell of the selection, and the folder
    // to go to (the shown one, or one it is in, went) or to read again (one of them moved), or the search to run again.
    private bool _rowsDirty;
    private bool _selectionDirty;
    private string? _goneTo;
    private bool _gone;
    private bool _pathMoved;
    private bool _searchAgain;

    // How long a change is left to the drawing of the job that is running: past it, the job is busy with one item, and the
    // change is drawn without it. Longer than the job takes between two drawings (FlushTicks), which has them first.
    private static readonly TimeSpan LeftChangesDelay = TimeSpan.FromMilliseconds(200);

    // When the oldest change a running job was left to draw was applied - none once they are drawn - and whether one waits
    // to draw them if the job does not.
    private long? _changeLeftAt;
    private bool _drawingLeft;



    // Listens to the provider's changes, where it says it raises them.
    private void Subscribe()
    {
        if (ReferenceEquals(_subscribed, Provider)) return;

        Unsubscribe();

        if (_interactive && Provider is { } provider && (provider.Capabilities & BitFileManagerCapabilities.Changes) != 0)
        {
            // It names its provider: one raising a change as it is let go of still calls it, after another took its place.
            _onChanged = change => OnProviderChanged(provider, change);
            provider.Changed += _onChanged;
            _subscribed = provider;
        }
    }

    private void Unsubscribe()
    {
        if (_subscribed is null) return;

        _subscribed.Changed -= _onChanged;
        _subscribed = null;
        _onChanged = null;
    }

    // A change raised on any thread, applied on the renderer's, in the order it was raised.
    private void OnProviderChanged(BitFileManagerProvider source, BitFileManagerChange change)
    {
        if (IsDisposed || change is null) return;

        _ = ObserveAsync(InvokeAsync(() => ApplyChangeAsync(source, change)));
    }

    private async Task ApplyChangeAsync(BitFileManagerProvider source, BitFileManagerChange change)
    {
        if (IsDisposed || ReferenceEquals(source, Provider) is false) return;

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

        // A job of the file manager's own draws the list between its items, a tenth of a second apart, and again once it is
        // over: a change - its own, which a provider raises item by item, among them - is left to that rather than build and
        // draw the rows once per item, which on WebAssembly is what kept the page busy (BL-56 §10). Not while the job waits
        // for the user's answer to a conflict, which can be a long time. The folder shown gone or moved does not wait either:
        // by then the user can have opened another one, which would be left for it.
        if (Working && _conflict is null && _gone is false && _pathMoved is false)
        {
            _changeLeftAt ??= Stopwatch.GetTimestamp();
            await DrawLeftChangesAsync();
            return;
        }

        await FlushChangesAsync();
        StateHasChanged();
    }

    // Draws the changes left to a running job that has not drawn them after a moment: one item of it - a large upload, a
    // folder the storage takes its time to delete - can take minutes, and what others do meanwhile is shown.
    private async Task DrawLeftChangesAsync()
    {
        if (_drawingLeft) return;

        _drawingLeft = true;
        try
        {
            while (IsDisposed is false && _changeLeftAt is { } left)
            {
                var wait = LeftChangesDelay - Stopwatch.GetElapsedTime(left);
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait);
                    continue;
                }

                await FlushChangesAsync();
                StateHasChanged();
            }
        }
        finally
        {
            _drawingLeft = false;
        }
    }

    // Keeps what changes from now on, until StopLogging.
    private ChangeLog StartLogging()
    {
        var log = new ChangeLog();
        _changeLogs.Add(log);
        return log;
    }

    private void StopLogging(ChangeLog? log)
    {
        if (log is not null) _changeLogs.Remove(log);
    }

    private void LogChange(string id, BitFileManagerItem? item)
    {
        foreach (var log in _changeLogs) log.Items[id] = item;
    }

    // What changed while the folder was listed, or searched, over the items the listing returned, which can be from before
    // it: the rows are built by the caller. Returns whether a search has to run again to tell what is gone (TakeResults).
    private bool TakeLoggedChanges(ChangeLog log, BitFileManagerItem folder)
    {
        var again = false;

        if (_searchShown)
        {
            // The items changed first, the folders among them whether they are results or not: they say what is still in a
            // folder gone, and where each result is.
            var gone = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (id, item) in log.Items)
            {
                if (item is null)
                {
                    gone.Add(id);
                    continue;
                }

                if (item.IsFolder) KnowFolder(item);
                if (_itemIndex.ContainsKey(id)) PutItem(item);
            }

            again = TakeResults(gone);
        }
        else
        {
            foreach (var (id, item) in log.Items)
            {
                if (item is not null && item.ParentId == folder.Id)
                {
                    PutItem(item);
                }
                else
                {
                    TakeItem(id);
                }
            }
        }

        _rowsDirty = false;
        return again;
    }

    // The item an operation returned, as it is now; null for one gone. It is the one returned, unless the provider said
    // meanwhile that it changed: which of the two is newer cannot be told, so the item is read again.
    private async Task<BitFileManagerItem?> LatestAsync(BitFileManagerProvider provider, BitFileManagerItem result, ChangeLog log, CancellationToken token)
    {
        BitFileManagerItem? latest = result;

        for (var reads = 0; ; reads++)
        {
            var changed = log.Items.Remove(result.Id, out var last);
            var reset = log.Resets.Count > 0;
            log.Resets.Clear();

            // The operation's own change, more often than not.
            if (reset is false && (changed is false || Equals(last, latest))) return latest;

            if (reads == MaxLatestReads) return changed ? last : latest;

            try
            {
                latest = await provider.GetItemAsync(result.Id, token);
            }
            catch (Exception)
            {
                // The operation is done all the same: what the provider last said of the item stands, said while it was read
                // again included.
                return log.Items.Remove(result.Id, out var newer) ? newer : changed ? last : latest;
            }
        }
    }

    // What an operation returned, as LatestAsync read it, applied to what is shown.
    private void ApplyResult(BitFileManagerItem result, BitFileManagerItem? latest, string? oldFolderId)
    {
        if (latest is null)
        {
            ApplyRemoved(result.Id, result.ParentId);
        }
        else
        {
            ApplyUpdated(latest, oldFolderId);
        }
    }

    // An item made: into the folder shown when it is that one's, and into the tree under its folder.
    private void ApplyAdded(BitFileManagerItem item)
    {
        LogChange(item.Id, item);

        if (item.IsFolder) TreeAdd(item);

        if (_folder is not null && _stale is false && _searchShown is false && item.ParentId == _folder.Id) PutItem(item);
    }

    // An item changed - renamed, or moved from another folder - in place of the one of its id.
    private void ApplyUpdated(BitFileManagerItem item, string? oldFolderId)
    {
        LogChange(item.Id, item);

        if (item.IsFolder) TreeUpdate(item, oldFolderId);

        if (item.Id == _root?.Id) _root = item;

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

        if (_searchShown)
        {
            // A folder the locations are written from, renamed or moved: they are written again (and sorted by again).
            if (item.IsFolder && _knownFolders.ContainsKey(item.Id))
            {
                KnowFolder(item);
                if (_sort.Key is null && _sort.Column == BitFileManagerSortColumn.Location) _rowsDirty = true;
            }

            // A result keeps its place among the results, wherever it went.
            if (_stale is false && _itemIndex.ContainsKey(item.Id)) PutItem(item);
            return;
        }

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
        LogChange(id, null);

        TreeRemove(id, folderId);

        // The folder shown, or one it is in: the file manager goes to the folder it was in.
        var at = PathIndex(id);
        if (at >= 0)
        {
            _gone = true;
            _goneTo = at > 0 ? _path[at - 1].Id : null;
        }

        if (_clipboard.RemoveAll(c => c.Id == id) > 0) _cutIds.Remove(id);

        if (_stale) return;

        if (_searchShown)
        {
            if (TakeResults([id])) _searchAgain = true;
        }
        else
        {
            TakeItem(id);
        }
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

    // Items gone, taken out of the results of a search with everything in them, which the provider does not say item by item.
    // Returns whether a result is left that can be in one of them, a folder it is in not being known: only a search again
    // tells.
    private bool TakeResults(HashSet<string> gone)
    {
        // A result that is a file has nothing in it, and is remembered as one: its delete is applied again, by the event of a
        // delete of the file manager's own, once it is no result any more.
        var folders = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in gone)
        {
            if (_itemIndex.TryGetValue(id, out var at) && _items[at].IsFolder is false) _goneFiles.Add(id);
            if (_goneFiles.Contains(id) is false) folders.Add(id);

            TakeItem(id);
        }

        if (folders.Count == 0) return false;

        var unknown = false;
        var inside = new List<string>();
        foreach (var item in _items)
        {
            var isIn = IsInAny(item.ParentId, folders);
            if (isIn is true) inside.Add(item.Id);
            if (isIn is null) unknown = true;
        }

        foreach (var id in inside) TakeItem(id);

        return unknown;
    }

    // What the changes applied leave to do, done: the rows built again, the binding told of the selection, the folder shown
    // gone to again when it, or one it is in, went or moved, and the search run again when it cannot tell what is gone (one
    // under way does so itself, at its end).
    private async Task FlushChangesAsync()
    {
        _changeLeftAt = null;

        var searchAgain = _searchAgain && _searchShown && _loading is false;
        _searchAgain = false;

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
        else if (searchAgain)
        {
            Start(RefreshAsync());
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

    // Whether a Reset of the folder (null for all of them) reaches what the list shows: the folder shown is that folder or one
    // inside it, or, in a search, holds it - or may hold it, where the folders it is in are not known.
    private bool ResetReachesList(string? folderId) =>
        folderId is null || PathIndex(folderId) >= 0 ||
        (_searchShown && _folder is { } folder && IsInAny(folderId, [folder.Id]) is not false);

    // A Reset: the tree lists again what it shows of the folder and of every folder under it, and the list is read again when
    // it reaches it: at once, or once the listing under way, which logs it, is over.
    private async Task ResetFromChangeAsync(string? folderId)
    {
        foreach (var log in _changeLogs) log.Resets.Add(folderId);

        if (folderId is null)
        {
            if (_rootNode is { } root) ReloadTree(root);
        }
        else if (_nodes.TryGetValue(folderId, out var node))
        {
            ReloadTree(node);
        }

        StateHasChanged();

        if (_folder is not null && _loading is false && ResetReachesList(folderId)) await RefreshAsync();
    }

    // An expanded folder is listed again at once, and so is every expanded one under it; a collapsed one forgets what it held,
    // everything under it included, and is listed again once it is expanded.
    private void ReloadTree(_BitFileManagerNode node)
    {
        var children = node.Children?.ToList() ?? [];

        node.Revision++;
        node.Listing = null;
        _treeDirty = true;

        if (node.Expanded is false)
        {
            foreach (var child in children) Forget(child);
            node.Folders = null;
            node.Children = null;

            // One said to have no folders can have some now: it can be expanded again, to find out.
            if (node.Item.HasFolders is false)
            {
                node.Item = node.Item with { HasFolders = null };
                if (node.Parent?.Folders is { } siblings && siblings.FindIndex(f => f.Id == node.Item.Id) is >= 0 and var at) siblings[at] = node.Item;
            }

            return;
        }

        _ = ObserveAsync(ListFoldersAsync(node));

        foreach (var child in children) ReloadTree(child);
    }



    // What changed while a listing or an operation was under way: each item as it was last said to be (null for one gone),
    // by id, and the folders reset (null for all of them).
    private sealed class ChangeLog
    {
        public Dictionary<string, BitFileManagerItem?> Items { get; } = new(StringComparer.Ordinal);

        public List<string?> Resets { get; } = [];
    }
}
