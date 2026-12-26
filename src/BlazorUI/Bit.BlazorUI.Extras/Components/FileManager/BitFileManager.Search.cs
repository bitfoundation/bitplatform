namespace Bit.BlazorUI;

// The search box (BL-56 §9): a search of the folder shown and of every folder in it through the provider, whose results
// stream into the list with a Location column, or - where the provider cannot search - a filter of the folder's items by name
// (W8-77's quick filter). A search is a listing of the folder shown, under the same token: one cancels the other, and a
// navigation elsewhere ends it.
public partial class BitFileManager
{
    // How long the box waits after a key before what was typed searches (its DebounceTime).
    internal const int SearchDebounceMilliseconds = 300;

    // The most folders a search reads the paths of from the provider, of those it finds its results in and knows nothing of.
    internal const int MaxLocationReads = 64;

    // The text in the box, as the user typed it or the app set it; the text in force (the search shown or under way, or the
    // filter applied), trimmed, null for none; and what the binding was last given.
    private string? _searchText;
    private string? _searchApplied;
    private string? _boundSearchText;

    // Whether the rows are the results of a search rather than the folder's items, and whether the folder searched had no
    // items of its own: an empty folder searched stays empty, rather than saying nothing matched.
    private bool _searchShown;
    private bool _scopeEmpty;

    // The text of the filter, its diacritics removed (null for none), and how many items the app's Filter kept before it: a
    // filter of a folder with none of them stays empty too.
    private string? _quickFilter;
    private int _keptCount;

    // The folders a search knows, by id - those of the path, the tree and the results, and those read for their paths - and
    // the version of the locations written from them.
    private readonly Dictionary<string, BitFileManagerItem> _knownFolders = new(StringComparer.Ordinal);
    private int _locationsVersion;

    // The files among the results that went, by id: nothing was in them.
    private readonly HashSet<string> _goneFiles = new(StringComparer.Ordinal);



    // Whether the header shows the search box: the app offers it, and there is a storage to search.
    private bool OffersSearch => Provider is not null && (Actions & BitFileManagerActions.Search) == BitFileManagerActions.Search;

    // Whether the box searches through the provider, rather than filtering the folder's items.
    private bool SearchesProvider => (Capabilities & BitFileManagerCapabilities.Search) == BitFileManagerCapabilities.Search;

    // What the box says it does, with the name of the folder it does it in.
    private string SearchPlaceholder => Format(SearchesProvider ? Words.SearchPlaceholder : Words.FilterPlaceholder, _folder?.Name ?? Words.FileManager);

    // Whether a search is under way: its rows stream in.
    private bool SearchRunning => _searchShown && _loading;

    // Whether the list's place says that the search or the filter matched nothing: there are items it matched none of.
    private bool ShowsNoResults => _rows.Count == 0 && _error is null && ((_searchShown && _scopeEmpty is false) || (_quickFilter is not null && _keptCount > 0));

    // Whether the columns hold the location of each item.
    private bool HasLocationColumn => _columns.Exists(c => c.Column.BuiltIn == BitFileManagerSortColumn.Location);

    // The text applied for a text typed: trimmed, and none for white space.
    private static string? SearchTerm(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();



    // The text the box hands over, once the user stopped typing for a moment (or pressed Enter, or cleared it).
    private async Task OnSearchTextChangedAsync(string? text)
    {
        if (IsDisposing || Disabled) return;

        _searchText = text;
        if (text != _boundSearchText)
        {
            _boundSearchText = text;
            await AssignSearchText(text);
        }

        await ApplySearchAsync();
    }

    // Down from the box goes to the list, on its current item.
    private async Task OnSearchKeyDownAsync(KeyboardEventArgs e)
    {
        if (IsDisposing || Disabled || e.Key != "ArrowDown" || e.AltKey || e.CtrlKey || e.MetaKey || e.ShiftKey || e.IsComposing) return;

        await FocusAsync();
    }

    // The binding's text, set by the app: applied now - in place of a search, or a listing, of the folder shown under way - or
    // once the folder a navigation goes to is listed (ApplyPendingSearch).
    private void TakeBoundSearchText()
    {
        if (SearchText == _boundSearchText) return;

        _boundSearchText = SearchText;
        _searchText = SearchText;

        if (_interactive && Provider is not null && _folder is { } folder && (_loading is false || _target == folder.Id)) Start(ApplySearchAsync());
    }

    // The text the box holds, once a listing or a search is in, put in force when it is not: the app's, set before the folder
    // was listed or while it was read.
    private void ApplyPendingSearch()
    {
        if (IsDisposed || _navigation is not null || SearchTerm(_searchText) == _searchApplied) return;

        Start(ApplySearchAsync());
    }

    // The text in the box, put in force: searched for through the provider, or filtering the folder's items. Returns whether it
    // was: not before the folder is listed, which applies it then.
    private async Task<bool> ApplySearchAsync()
    {
        var term = SearchTerm(_searchText);
        if (IsDisposed || Provider is null || _interactive is false || _folder is not { } folder) return false;
        if (term == _searchApplied) return true;

        _searchApplied = term;

        if (SearchesProvider)
        {
            // No text: the folder's items again, the current one kept current where it is one of them.
            if (term is null) return await NavigateCoreAsync(folder.Id, _BitFileManagerMove.Refresh, _focusId, focusList: false);

            return await NavigateCoreAsync(folder.Id, _BitFileManagerMove.Search, null, focusList: false, search: term);
        }

        ApplyFilter();
        return true;
    }

    // The filter in force, applied to the folder's items: what it hides drops out of the selection, the current item goes to
    // the first one shown when it is hidden, and the live region says how many are left.
    private void ApplyFilter()
    {
        _quickFilter = _searchApplied is { } term ? BitDiacritics.Remove(term) : null;

        BuildRows();

        var hidden = _selected.RemoveWhere(id => _rowsById.ContainsKey(id) is false) > 0;
        if (_anchorId is not null && _rowsById.ContainsKey(_anchorId) is false) _anchorId = null;

        if (_focusId is null || _rowsById.ContainsKey(_focusId) is false)
        {
            _focusId = _rows.Count > 0 ? _rows[0].Item.Id : null;
            if (_focusId is not null)
            {
                _pendingFocusId = _focusId;
                _pendingFocus = false;
            }
        }

        if (_listed && _folder is not null) Announce(FoundText(_folder));

        StateHasChanged();

        if (hidden) _ = ObserveAsync(NotifySelectionAsync());
    }

    // Whether a name holds the filter's text: culture-aware, its case and its diacritics ignored.
    private bool PassesFilter(BitFileManagerItem item) =>
        _quickFilter is not { } text || BitDiacritics.Remove(item.Name).Contains(text, StringComparison.CurrentCultureIgnoreCase);

    // What the live region says once a search is over, or a filter applied: how many items were found where, or that none was
    // (an empty folder staying empty).
    private string FoundText(BitFileManagerItem folder)
    {
        if (_rows.Count > 0) return Format(Words.SearchDone, CountText(_rows.Count), folder.Name);

        return (_searchShown ? _scopeEmpty : _keptCount == 0) ? EmptyText ?? BitStrings.Current.NoItemsFound : NoResultsText ?? BitStrings.Current.NoResultsFound;
    }

    // Leaves what the search box did: the results, the filter, and its text unless it is a newer one, still to be applied.
    // The binding hears it from the caller.
    private void ClearSearch(bool clearText)
    {
        if (clearText) _searchText = null;
        _searchApplied = null;
        _quickFilter = null;
    }

    // Whether the rows become a search's results, or the folder's items again: the columns follow (the location shows in a
    // search), and the folders a search knows are gathered.
    private void SetSearchShown(bool shown)
    {
        if (shown)
        {
            // The first search of the folder: whether it has items of its own, which an empty folder does not.
            if (_searchShown is false) _scopeEmpty = _listed && _stale is false && _keptCount == 0;
            GatherKnownFolders();
        }

        if (shown == _searchShown) return;

        _searchShown = shown;
        if (shown is false)
        {
            _knownFolders.Clear();
            _goneFiles.Clear();
        }

        ComposeColumns();
    }

    // The folders the file manager knows, whose names a result's location is written with: the path, the tree's.
    private void GatherKnownFolders()
    {
        _knownFolders.Clear();
        _locationsVersion++;

        foreach (var folder in _path) _knownFolders[folder.Id] = folder;

        foreach (var node in _nodes.Values)
        {
            _knownFolders[node.Item.Id] = node.Item;
            if (node.Folders is { } folders)
            {
                foreach (var folder in folders) _knownFolders.TryAdd(folder.Id, folder);
            }
        }
    }

    // A folder a search found, or read, or saw changed: the locations written from it are written again.
    private void KnowFolder(BitFileManagerItem folder)
    {
        if (_knownFolders.TryGetValue(folder.Id, out var known) && Equals(known, folder)) return;

        _knownFolders[folder.Id] = folder;
        _locationsVersion++;
    }

    // Whether a folder is one of the given ones, or in one of them, as far as the search knows the folders it is in: null
    // where one it does not know comes first.
    private bool? IsInAny(string? id, HashSet<string> folders)
    {
        // A store whose folders loop is read as far as the loop.
        for (var depth = 0; id is not null && depth < 256; depth++)
        {
            if (folders.Contains(id)) return true;
            if (_knownFolders.TryGetValue(id, out var folder) is false) return null;

            id = folder.ParentId;
        }

        return false;
    }

    // Where an item a search found is: the names of the folders from the root down to the one it is in, as the details pane
    // writes a location; null while a folder of them is not known.
    private string? SearchLocationOf(BitFileManagerItem item)
    {
        var names = new List<string>();
        var id = item.ParentId;

        // A store whose folders loop is read as far as the loop.
        for (var depth = 0; id is not null && depth < 256; depth++)
        {
            if (_knownFolders.TryGetValue(id, out var folder) is false) return null;

            names.Add(folder.Name);
            id = folder.ParentId;
        }

        names.Reverse();
        return string.Join(" / ", names);
    }

    // A row's location, written again only once the folders it is written from moved on.
    private void WriteLocation(_BitFileManagerRow row)
    {
        if (row.LocationVersion == _locationsVersion) return;

        row.LocationText = SearchLocationOf(row.Item);
        row.LocationVersion = _locationsVersion;
    }

    // The paths of the folders the results are in that the file manager does not know (the folders between the one searched
    // and the result, which neither the tree nor the results hold), read from the provider one folder at a time once the
    // results are in, so it never has two calls of a listing out at once. A path that cannot be read leaves its location blank.
    private async Task ReadLocationsAsync(BitFileManagerProvider provider, CancellationTokenSource cts)
    {
        var token = cts.Token;
        var asked = new HashSet<string>(StringComparer.Ordinal);
        var reads = 0;

        // The results as they are now: a change that comes while a path is read replaces them, or takes them out.
        foreach (var item in _items.ToArray())
        {
            if (reads >= MaxLocationReads) break;
            if (item.ParentId is not { } parentId || SearchLocationOf(item) is not null || asked.Add(parentId) is false) continue;

            reads++;

            IReadOnlyList<BitFileManagerItem> ancestors;
            try
            {
                ancestors = await provider.GetAncestorsAsync(item.Id, token);
            }
            catch (Exception) when (token.IsCancellationRequested is false && IsCurrent(cts))
            {
                continue;
            }

            if (IsCurrent(cts) is false) return;

            foreach (var ancestor in ancestors)
            {
                if (ancestor is { IsFolder: true }) KnowFolder(ancestor);
            }
        }
    }
}
