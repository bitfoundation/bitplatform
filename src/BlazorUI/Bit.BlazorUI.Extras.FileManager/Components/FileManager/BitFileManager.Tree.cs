using System.Globalization;

namespace Bit.BlazorUI;

// The folder tree (BL-56 §5, §11): a tree of treeitems drawn as one flat run (aria-level, aria-setsize, aria-posinset say
// where each is), whose subfolders are listed the first time a folder is expanded and taken from the list's own listing
// whenever the list shows the folder. It follows the list: the folder shown is its current one, its ancestors expanded.
public partial class BitFileManager
{
    // The root of the tree, and every folder of it that is known, by id.
    private _BitFileManagerNode? _rootNode;
    private readonly Dictionary<string, _BitFileManagerNode> _nodes = new(StringComparer.Ordinal);

    // The folders as drawn, from the root down through every expanded folder, drawn again once something moved.
    private List<_BitFileManagerNode> _treeRows = [];
    private bool _treeDirty = true;
    private int _treeGeneration;

    // What the tree's listings go by: cancelled when the provider changes or the file manager goes. The reveal under way of
    // the folder shown, which a later one takes the place of.
    private CancellationTokenSource _treeCts = new();
    private int _revealVersion;
    // Whether the tree followed the folder shown: a tree hidden while the folder changed reveals it once it is shown again.
    private bool _treeShown;

    // The tree's tab stop, the folder a key sends the focus to once it is drawn, and where a key last sent it (a key pressed
    // before the focus got there goes on from there, as the list's do).
    private string? _treeFocusId;
    private string? _pendingTreeFocus;
    private string? _treeFocusSent;
    private long _treeFocusSentAt;

    // The letters typed in the tree, and when the last of them was.
    private string _treeTyped = string.Empty;
    private long _treeTypedAt;

    // The elements of the folders drawn, which the focus is sent to.
    private readonly Dictionary<string, ElementReference> _treeRefs = new(StringComparer.Ordinal);



    private string TreeId => $"{_Id}-tre";

    private List<_BitFileManagerNode> TreeRows
    {
        get
        {
            if (_treeDirty) FlattenTree();
            return _treeRows;
        }
    }

    // The folder the Tab key lands on in the tree: the one a key or a click left current, else the folder shown, else the root.
    private string? TreeTabStop
    {
        get
        {
            var rows = TreeRows;
            if (_treeFocusId is not null && IsDrawn(_treeFocusId)) return _treeFocusId;
            if (_folder is not null && IsDrawn(_folder.Id)) return _folder.Id;
            return rows.Count > 0 ? rows[0].Item.Id : null;
        }
    }

    private bool IsDrawn(string id) => _nodes.TryGetValue(id, out var node) && IsDrawn(node);

    private bool IsDrawn(_BitFileManagerNode node) => node.Generation == _treeGeneration && node.Row >= 0;



    // The folders from the root down through every expanded one. A folder that shows up twice (one moved in the storage,
    // listed again in its new place before its old one was) is drawn once, at the first of its places.
    private void FlattenTree()
    {
        _treeDirty = false;
        var generation = ++_treeGeneration;
        var rows = new List<_BitFileManagerNode>();
        var drawn = new HashSet<string>(StringComparer.Ordinal);

        if (_rootNode is { } root)
        {
            root.Level = 1;
            root.SetSize = 1;
            root.PosInSet = 1;
            Add(root);
        }

        _treeRows = rows;

        void Add(_BitFileManagerNode node)
        {
            node.Row = rows.Count;
            node.Generation = generation;
            rows.Add(node);

            if (node.Expanded is false || node.Children is not { } children) return;

            var drawnChildren = children.Where(c => drawn.Add(c.Item.Id)).ToList();
            for (var i = 0; i < drawnChildren.Count; i++)
            {
                var child = drawnChildren[i];
                child.Level = node.Level + 1;
                child.SetSize = drawnChildren.Count;
                child.PosInSet = i + 1;
                Add(child);
            }
        }
    }

    // The folder shown, followed: it becomes the tree's current folder and tab stop, and its ancestors are expanded (listed
    // first where they were not yet).
    private void FollowInTree(IReadOnlyList<BitFileManagerItem> path)
    {
        if (ShowTree is false || _root is null || path.Count == 0)
        {
            _treeShown = false;
            return;
        }

        _treeShown = true;
        _treeFocusId = path[^1].Id;
        _treeDirty = true;
        _ = ObserveAsync(RevealAsync(path));
    }

    private async Task RevealAsync(IReadOnlyList<BitFileManagerItem> path)
    {
        var version = ++_revealVersion;
        if (EnsureRootNode() is not { } node) return;

        node.Expanded = true;
        _treeDirty = true;

        for (var i = 1; i < path.Count; i++)
        {
            if (node.Children is null) await ListFoldersAsync(node);
            if (version != _revealVersion || IsDisposed) return;

            // A folder of the path the listing did not return (the app's Filter leaves it out) ends the reveal there.
            var child = node.Children?.Find(c => c.Item.Id == path[i].Id);
            if (child is null) break;

            node.Expanded = true;
            node = child;
        }

        _treeDirty = true;
        StateHasChanged();
    }

    private _BitFileManagerNode? EnsureRootNode()
    {
        if (_root is not { } root) return null;

        if (_rootNode is null || _rootNode.Item.Id != root.Id)
        {
            _nodes.Clear();
            _rootNode = CreateNode(root, null);
            _rootNode.Expanded = true;
            _treeDirty = true;
        }

        return _rootNode;
    }

    private _BitFileManagerNode CreateNode(BitFileManagerItem item, _BitFileManagerNode? parent)
    {
        var node = new _BitFileManagerNode(item, parent);
        node.OnClick = EventCallback.Factory.Create<MouseEventArgs>(this, () => OnTreeClickAsync(node));
        node.OnToggle = EventCallback.Factory.Create<MouseEventArgs>(this, () => OnTreeToggleAsync(node));
        node.OnKeyDown = EventCallback.Factory.Create<KeyboardEventArgs>(this, e => OnTreeKeyDownAsync(node, e));
        _nodes[item.Id] = node;
        return node;
    }

    // Lists a folder's subfolders, once at a time: a second expand while it runs waits for the same listing. A failure
    // collapses the folder, says so, and goes to OnError.
    private Task ListFoldersAsync(_BitFileManagerNode node)
    {
        if (node.Listing is { IsCompleted: false } running) return running;

        var listing = ListFoldersCoreAsync(node);
        node.Listing = listing.IsCompleted ? null : listing;
        return listing;
    }

    private async Task ListFoldersCoreAsync(_BitFileManagerNode node)
    {
        if (Provider is not { } provider) return;

        var token = _treeCts.Token;
        var revision = node.Revision;
        var version = ++node.ListingVersion;
        node.Loading = true;
        StateHasChanged();

        var log = StartLogging();
        try
        {
            var folders = new List<BitFileManagerItem>();
            await foreach (var item in provider.ListFoldersAsync(node.Item.Id, token))
            {
                if (token.IsCancellationRequested || node.Revision != revision) return;
                if (item is { IsFolder: true }) folders.Add(item);
            }

            if (token.IsCancellationRequested || IsDisposed || node.Revision != revision) return;

            // What changed while they were listed, which they can be from before.
            foreach (var (id, changed) in log.Items)
            {
                folders.RemoveAll(f => f.Id == id);
                if (changed is { IsFolder: true } && changed.ParentId == node.Item.Id) folders.Add(changed);
            }

            SetChildren(node, folders);
        }
        catch (Exception) when (token.IsCancellationRequested || node.Revision != revision)
        {
            // Another provider, the file manager gone, or a newer listing of the folder: nothing of this one is drawn.
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            node.Expanded = false;
            var message = MessageOf(ex);
            Announce(message);
            await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(BitFileManagerOperationKind.List, node.Item.Id, ex, message));
        }
        finally
        {
            StopLogging(log);
            if (node.ListingVersion == version)
            {
                node.Loading = false;
                node.Listing = null;
            }
            _treeDirty = true;
            if (IsDisposed is false) StateHasChanged();
        }
    }

    // A folder's subfolders as just listed, sorted by name as the list sorts names.
    private void SetChildren(_BitFileManagerNode node, List<BitFileManagerItem> folders)
    {
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        folders.Sort((a, b) =>
        {
            var order = _BitFileManagerSorter.CompareNames(a.Name, b.Name, compare);
            return order != 0 ? order : string.CompareOrdinal(a.Id, b.Id);
        });

        // A subfolder that had no folders when it was listed, and says it has some now, is listed again once it is expanded.
        foreach (var folder in folders)
        {
            if (folder.HasFolders is true && _nodes.TryGetValue(folder.Id, out var known) && known.Folders is { Count: 0 })
            {
                known.Folders = null;
                known.Children = null;
                known.Expanded = false;
            }
        }

        node.Folders = folders;
        FilterChildren(node, folders);
    }

    // The nodes of the subfolders the Filter keeps: the ones known keep theirs (and what is expanded under them), and the
    // ones gone are forgotten with everything under them. Returns whether they are others than before.
    private bool FilterChildren(_BitFileManagerNode node, List<BitFileManagerItem> folders)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var children = new List<_BitFileManagerNode>(folders.Count);
        foreach (var folder in folders)
        {
            if (_filter is not null && _filter(folder) is false) continue;
            if (seen.Add(folder.Id) is false) continue;

            if (_nodes.TryGetValue(folder.Id, out var known) && ReferenceEquals(known.Parent, node))
            {
                known.Item = folder;
                children.Add(known);
            }
            else
            {
                children.Add(CreateNode(folder, node));
            }
        }

        var changed = node.Children is null || node.Children.SequenceEqual(children) is false;

        if (node.Children is { } old)
        {
            foreach (var gone in old)
            {
                if (seen.Contains(gone.Item.Id) is false) Forget(gone);
            }
        }

        node.Children = children;
        _treeDirty = true;
        return changed;
    }

    // Another Filter: the folders listed are filtered again, from the root down. Returns whether the tree shows others.
    private bool RefilterTree()
    {
        return _rootNode is { } root && Refilter(root);

        bool Refilter(_BitFileManagerNode node)
        {
            if (node.Folders is not { } folders) return false;

            var changed = FilterChildren(node, folders);
            foreach (var child in node.Children!) changed |= Refilter(child);
            return changed;
        }
    }

    private void Forget(_BitFileManagerNode node)
    {
        node.Revision++;
        if (_nodes.TryGetValue(node.Item.Id, out var known) && ReferenceEquals(known, node)) _nodes.Remove(node.Item.Id);
        _treeRefs.Remove(node.Item.Id);

        if (node.Children is null) return;
        foreach (var child in node.Children) Forget(child);
    }

    // The folder the list has just listed gives its node its subfolders.
    private void TakeFoldersFromListing(BitFileManagerItem folder)
    {
        if (ShowTree is false || _nodes.TryGetValue(folder.Id, out var node) is false) return;

        node.Item = folder;
        node.Revision++;
        SetChildren(node, _items.FindAll(i => i.IsFolder));
    }

    // Everything read of the tree goes: another provider, or the file manager gone.
    private void ResetTree()
    {
        _treeCts.Cancel();
        _treeCts.Dispose();
        _treeCts = new();
        _revealVersion++;
        _rootNode = null;
        _nodes.Clear();
        _treeRefs.Clear();
        _treeRows = [];
        _treeDirty = true;
        _treeShown = false;
        _treeFocusId = null;
        _pendingTreeFocus = null;
        _treeFocusSent = null;
    }

    // Shows the tree or lets it go as ShowTree says, and lets the preview go when the details pane is hidden.
    private void UpdatePanes()
    {
        if (ShowTree is false)
        {
            _treeShown = false;
        }
        else if (_treeShown is false && _path.Count > 0 && _interactive)
        {
            FollowInTree(_path);
        }

        if (ShowDetails is false && _previewItem is not null) _ = ReleasePreviewAsync();
    }

    private async Task OnTreeClickAsync(_BitFileManagerNode node)
    {
        if (IsDisposing || Disabled) return;

        _treeFocusId = node.Item.Id;
        _treeFocusSent = null;
        // The folder clicked takes the focus, so the tree's keys go on from it: WebKit leaves it where it was.
        _pendingTreeFocus = node.Item.Id;
        StateHasChanged();

        if (node.Item.Id != _folder?.Id) await NavigateCoreAsync(node.Item.Id, _BitFileManagerMove.Push, null, focusList: false);
    }

    // The expander: it takes the focus with it (the click lands in the folder's element), and expands or collapses without
    // showing the folder.
    private Task OnTreeToggleAsync(_BitFileManagerNode node)
    {
        if (IsDisposing || Disabled) return Task.CompletedTask;

        _treeFocusId = node.Item.Id;
        _treeFocusSent = null;

        if (node.Expanded && node.CanExpand)
        {
            Collapse(node);
            return Task.CompletedTask;
        }

        return ExpandAsync(node);
    }

    private async Task OnTreeKeyDownAsync(_BitFileManagerNode node, KeyboardEventArgs e)
    {
        if (IsDisposing || Disabled || e.IsComposing || e.AltKey) return;

        // A key pressed before the focus the last one sent got there goes on from there.
        if (_treeFocusSent is { } sent)
        {
            if (sent == node.Item.Id || _nodes.TryGetValue(sent, out var target) is false || IsDrawn(target) is false ||
                Environment.TickCount64 - _treeFocusSentAt > FocusArrivalMilliseconds)
            {
                _treeFocusSent = null;
            }
            else
            {
                node = target;
            }
        }

        var rows = TreeRows;
        if (IsDrawn(node) is false || rows.Count == 0) return;
        var at = node.Row;
        var key = e.Key;

        // The operations of the folder the focus is on: cut, copy and paste into it, rename and delete.
        if (e.CtrlKey || e.MetaKey)
        {
            if (e.ShiftKey) return;

            switch (key)
            {
                case "c" or "C":
                    SetClipboard([node.Item], cut: false);
                    break;
                case "x" or "X":
                    SetClipboard([node.Item], cut: true);
                    break;
                case "v" or "V":
                    await PasteAsync(node.Item, focusList: false);
                    break;
            }

            return;
        }

        switch (key)
        {
            case "F2" when e.ShiftKey is false:
                StartRename(node.Item, inTree: true);
                return;
            case "Delete" when e.ShiftKey is false:
                await RequestDeleteAsync([node.Item], focusList: false);
                return;
        }

        switch (key)
        {
            case "ArrowDown":
                FocusNode(rows[Math.Min(at + 1, rows.Count - 1)]);
                return;
            case "ArrowUp":
                FocusNode(rows[Math.Max(at - 1, 0)]);
                return;
            case "Home":
                FocusNode(rows[0]);
                return;
            case "End":
                FocusNode(rows[^1]);
                return;
            case "ArrowRight" or "ArrowLeft":
                // Right goes in (expands, then to the first subfolder), Left out (collapses, then to the folder it is in):
                // the other way round in a layout read right to left.
                var inward = (key == "ArrowRight") != await IsRtlArrowAsync(_js, key);
                if (inward)
                {
                    if (node.CanExpand && node.Expanded is false) await ExpandAsync(node);
                    else if (node.Expanded && node.Children is { Count: > 0 } children) FocusNode(children[0]);
                }
                else if (node.Expanded && node.CanExpand)
                {
                    Collapse(node);
                }
                else if (node.Parent is { } parent)
                {
                    FocusNode(parent);
                }
                return;
            case "Enter" or " " when e.ShiftKey is false:
                _treeFocusId = node.Item.Id;
                if (node.Item.Id != _folder?.Id) await NavigateCoreAsync(node.Item.Id, _BitFileManagerMove.Push, null, focusList: false);
                return;
        }

        if (key.Length == 1 && char.IsControl(key[0]) is false && char.IsWhiteSpace(key[0]) is false)
        {
            TreeTypeAhead(node, key);
        }
    }

    private async Task ExpandAsync(_BitFileManagerNode node)
    {
        node.Expanded = true;
        _treeDirty = true;
        StateHasChanged();

        if (node.Children is null) await ListFoldersAsync(node);
    }

    // A folder collapsed: the tree's tab stop, if it was inside it, comes up to it.
    private void Collapse(_BitFileManagerNode node)
    {
        node.Expanded = false;
        _treeDirty = true;

        if (_treeFocusId is { } focusId && _nodes.TryGetValue(focusId, out var focused))
        {
            for (var parent = focused.Parent; parent is not null; parent = parent.Parent)
            {
                if (ReferenceEquals(parent, node))
                {
                    _treeFocusId = node.Item.Id;
                    break;
                }
            }
        }

        StateHasChanged();
    }

    // Moves the tree's focus to a folder drawn, once the render that makes it the tab stop is made.
    private void FocusNode(_BitFileManagerNode node)
    {
        var id = node.Item.Id;
        _treeFocusId = id;
        _treeFocusSent = id;
        _treeFocusSentAt = Environment.TickCount64;
        _pendingTreeFocus = id;
        StateHasChanged();
    }

    private async Task FocusTreeNodeAsync(string id)
    {
        if (IsDrawn(id) is false || _treeRefs.TryGetValue(id, out var element) is false) return;

        try
        {
            await element.FocusAsync();
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException or InvalidOperationException) { }
    }

    // Typing jumps to the next folder drawn whose name starts with what was typed, as the list's typeahead does.
    private void TreeTypeAhead(_BitFileManagerNode node, string key)
    {
        var rows = TreeRows;
        var now = Environment.TickCount64;
        if (now - _treeTypedAt > TypeaheadMilliseconds) _treeTyped = string.Empty;
        _treeTypedAt = now;
        _treeTyped += key;

        var repeated = _treeTyped.All(c => char.ToUpperInvariant(c) == char.ToUpperInvariant(_treeTyped[0]));
        var search = repeated ? _treeTyped[..1] : _treeTyped;
        var start = repeated ? node.Row + 1 : node.Row;
        var compare = CultureInfo.CurrentCulture.CompareInfo;

        for (var k = 0; k < rows.Count; k++)
        {
            var candidate = rows[(start + k) % rows.Count];
            if (compare.IsPrefix(candidate.Item.Name, search, CompareOptions.IgnoreCase) is false) continue;

            FocusNode(candidate);
            return;
        }
    }

    // A task nothing awaits: what the app's own callbacks throw in it reaches the renderer as an event handler's would.
    private async Task ObserveAsync(Task task)
    {
        try
        {
            await task;
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            await DispatchExceptionAsync(ex);
        }
    }
}
