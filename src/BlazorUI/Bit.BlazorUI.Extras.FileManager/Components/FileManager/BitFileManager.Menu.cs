namespace Bit.BlazorUI;

// The context menu and the toolbar's actions (BL-56 §7): one menu, opened at the pointer by a right-click (or a long press),
// at the focused item by Shift+F10 or the Menu key, and by a row's More button, whose items depend on where it opens - an
// item (selected first if it was not), the list's empty space, or a folder of the tree. A narrow toolbar shows its actions
// in a More menu. An action that does not apply to what it would act on is shown disabled; one the provider or the app does
// not offer at all is not shown.
public partial class BitFileManager
{
    // The menu, opened at a point (a menu button's whose button is never shown), and what it was opened on: the provider, the
    // items its actions act on, the folder its New folder creates in, the one its Paste pastes into (the folder it was opened
    // on, where it was one), and whether it is the tree's.
    private BitMenuButton<BitMenuButtonItem>? _menu;
    private List<BitMenuButtonItem> _menuItems = [];
    private List<BitFileManagerItem> _menuTargets = [];
    private BitFileManagerItem? _menuFolder;
    private BitFileManagerItem? _menuPasteFolder;
    private BitFileManagerProvider? _menuProvider;
    private bool _menuInTree;
    private readonly Dictionary<string, BitFileManagerCommand> _menuCommands = new(StringComparer.Ordinal);

    // Whether the menu is open, and whether the narrow toolbar's More button, or the Upload button, opened it (which says so,
    // aria-expanded).
    private bool _menuOpen;
    private bool _menuFromToolbar;
    private bool _menuFromUpload;

    // Moves with every menu asked for, so one still waiting for the browser or the app when another is asked for never opens.
    private int _menuOpening;

    // The commands the app last gave, and the list they were given in.
    private IReadOnlyList<BitFileManagerCommand> _commands = [];
    private IEnumerable<BitFileManagerCommand>? _commandsGiven;



    // The keys of the context menu's items last opened, separators left out, with whether each is disabled, for the tests;
    // and one of them chosen, as a click on it does.
    internal IReadOnlyList<(string Key, bool Disabled)> MenuEntries =>
        [.. _menuItems.Where(i => i.IsSeparator is false && i.Key is not null).Select(i => (i.Key!, i.IsDisabled))];

    internal Task ChooseMenuItemAsync(string key)
    {
        var item = _menuItems.Concat(_menuItems.SelectMany(i => i.ChildItems)).FirstOrDefault(i => i.Key == key);
        return item is null || item.IsDisabled ? Task.CompletedTask : OnMenuItemAsync(item);
    }



    /// <summary>
    /// The context menu opened by the pointer or the keyboard: on an item of the list (by its index), on the list's empty
    /// space, or on a folder of the tree (by its row), at a point of the viewport.
    /// </summary>
    [JSInvokable("ContextMenu")]
    public async Task _ContextMenu(string area, int index, double x, double y)
    {
        if (IsDisposing || Disabled || _interactive is false || Provider is null) return;

        // Called from the script, where nothing awaits it: a failure of the app's own callbacks goes to the renderer.
        try
        {
            var items = area switch
            {
                "item" => await ItemMenuAtAsync(index),
                "list" => await ListMenuAsync(),
                "tree" => TreeMenuAt(index),
                _ => null
            };

            await OpenMenuAsync(items, x, y);
        }
        catch (Exception ex) when (IsDisposed is false)
        {
            await DispatchExceptionAsync(ex);
        }
    }



    // What the menu about to open acts on.
    private void SetMenuContext(List<BitFileManagerItem> targets, BitFileManagerItem? folder, BitFileManagerItem? pasteFolder, bool inTree)
    {
        _menuProvider = Provider;
        _menuTargets = targets;
        _menuFolder = folder;
        _menuPasteFolder = pasteFolder;
        _menuInTree = inTree;
    }

    // Another provider: a menu open on the old one's items closes, and lets them go.
    private void ResetMenu()
    {
        _menuOpening++;
        _menuProvider = null;
        _menuTargets = [];
        _menuFolder = null;
        _menuPasteFolder = null;
        _menuOpen = false;
        _menuFromToolbar = false;
        _menuFromUpload = false;
    }

    private async Task OpenMenuAsync(List<BitMenuButtonItem>? items, double x, double y, bool fromToolbar = false, bool fromUpload = false)
    {
        if (items is not { Count: > 0 } || _menu is null || ReferenceEquals(_menuProvider, Provider) is false) return;

        _menuItems = items;
        _menuFromToolbar = fromToolbar;
        _menuFromUpload = fromUpload;
        StateHasChanged();
        await _menu.OpenAt(x, y);
    }

    private void OnMenuOpenChanged(bool open)
    {
        _menuOpen = open;
        if (open is false)
        {
            _menuFromToolbar = false;
            _menuFromUpload = false;
        }
        StateHasChanged();
    }

    // The narrow toolbar's More button: the toolbar's actions in the menu, under the button.
    private async Task OpenOverflowAsync()
    {
        if (IsDisposing || Disabled || _interactive is false) return;

        var opening = ++_menuOpening;
        if (await ToolbarMenuPointAsync("bit-flm-ovf") is not { } point || opening != _menuOpening || Disabled) return;

        // What it acts on is what is selected as it opens, not as the button was pressed.
        var targets = Targets();
        SetMenuContext(targets, _folder, _folder, inTree: false);

        await OpenMenuAsync(OverflowItems(targets), point[0], point[1], fromToolbar: true);
    }

    // The toolbar's Upload button: files or a folder, in the menu under the button.
    private async Task OpenUploadMenuAsync()
    {
        if (IsDisposing || Disabled || _interactive is false) return;

        var opening = ++_menuOpening;
        if (await ToolbarMenuPointAsync("bit-flm-ulb") is not { } point || opening != _menuOpening || Disabled) return;

        SetMenuContext([], _folder, _folder, inTree: false);
        _menuCommands.Clear();

        await OpenMenuAsync(UploadItems(_folder), point[0], point[1], fromUpload: true);
    }

    // Where a menu of a toolbar's button opens: under it, at its start.
    private async Task<double[]?> ToolbarMenuPointAsync(string buttonClass)
    {
        double[]? point = null;
        try
        {
            point = await _js.BitFileManagerMenuPoint(RootElement, buttonClass);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException) { }

        return point is { Length: 2 } && IsDisposed is false ? point : null;
    }

    // Upload files and Upload folder, into a folder, where uploading is offered.
    private List<BitMenuButtonItem> UploadItems(BitFileManagerItem? folder)
    {
        if (OffersUpload is false) return [];

        var cannot = CanUploadInto(folder) is false;
        return
        [
            MenuItem("upload:files", Words.UploadFiles, "bit-icon bit-icon--Upload bit-icon-ex bit-icon-ex--Upload", cannot),
            MenuItem("upload:folder", Words.UploadFolder, "bit-icon bit-icon--FabricFolder bit-icon-ex bit-icon-ex--FabricFolder", cannot)
        ];
    }

    // A row's More button: the menu of the item, at the pointer.
    private async Task OnMoreClickAsync(_BitFileManagerRow row, MouseEventArgs e)
    {
        if (IsDisposing || Disabled || _interactive is false) return;

        var index = IndexOf(row.Item.Id);
        if (index < 0) return;

        await OpenMenuAsync(await ItemMenuAtAsync(index), e.ClientX, e.ClientY);
    }

    // The menu of an item of the list: the item is selected first, unless it is selected already, and is the current one.
    private async Task<List<BitMenuButtonItem>?> ItemMenuAtAsync(int index)
    {
        if (index < 0 || index >= _rows.Count) return null;

        var opening = ++_menuOpening;
        var row = _rows[index];
        if (SelectionMode != BitSelectionMode.None && _selected.Contains(row.Item.Id) is false) await SelectOnlyAsync(row);

        _focusId = row.Item.Id;
        _focusSent = null;
        if (_list is not null) await _list.ActivateIndexAsync(row.Index, focus: false);

        // The app, told of the selection, can have put another provider in this one's place, and the user can have asked for
        // another menu.
        if (opening != _menuOpening) return null;

        var targets = SelectionMode == BitSelectionMode.None ? [row.Item] : Targets();
        if (targets.Count == 0) targets = [row.Item];

        SetMenuContext(targets, _folder, targets is [{ IsFolder: true } folder] ? folder : _folder, inTree: false);

        return ItemMenu(targets, inTree: false);
    }

    // The menu of the list's empty space, which lets go of the selection.
    private async Task<List<BitMenuButtonItem>?> ListMenuAsync()
    {
        if (_folder is null) return null;

        var opening = ++_menuOpening;
        await ClearSelectionAsync();
        if (opening != _menuOpening) return null;

        SetMenuContext([], _folder, _folder, inTree: false);

        var groups = new List<List<BitMenuButtonItem>>();
        _menuCommands.Clear();

        var make = new List<BitMenuButtonItem>();
        if (Offers(BitFileManagerCapabilities.CreateFolder, BitFileManagerActions.CreateFolder))
        {
            make.Add(MenuItem("newfolder", Words.NewFolder, "bit-icon bit-icon--FabricNewFolder bit-icon-ex bit-icon-ex--FabricNewFolder", _searchShown || CanCreateIn(_folder) is false));
        }
        if (_clipboard.Count > 0 && OffersPaste)
        {
            make.Add(MenuItem("paste", Words.Paste, "bit-icon bit-icon--Paste bit-icon-ex bit-icon-ex--Paste", CanPasteInto(_menuPasteFolder) is false));
        }
        make.AddRange(UploadItems(_folder));
        groups.Add(make);

        groups.Add(
        [
            MenuItem("refresh", Words.Refresh, "bit-icon bit-icon--Refresh", false),
            ViewMenu(),
            SortMenu()
        ]);

        groups.Add(CommandItems([], _menuCommands, "cmd"));

        return Join(groups);
    }

    // The menu of a folder of the tree, which becomes the tree's current one.
    private List<BitMenuButtonItem>? TreeMenuAt(int index)
    {
        var rows = TreeRows;
        if (index < 0 || index >= rows.Count) return null;

        var node = rows[index];
        _treeFocusId = node.Item.Id;
        _treeFocusSent = null;
        _menuOpening++;

        SetMenuContext([node.Item], node.Item, node.Item, inTree: true);

        StateHasChanged();
        return ItemMenu(_menuTargets, inTree: true);
    }

    // The menu of items: Open, Open file location (a result of a search), Download (files), New folder, Paste, Upload files
    // and Upload folder (into a folder of the
    // tree; Paste into a folder of the list too), Cut, Copy, Rename and Delete, Move to and Copy to, the app's commands, and
    // Properties (of an item of the list).
    private List<BitMenuButtonItem> ItemMenu(List<BitFileManagerItem> targets, bool inTree)
    {
        var one = targets.Count == 1 ? targets[0] : null;
        var folder = one is { IsFolder: true } ? one : null;
        var groups = new List<List<BitMenuButtonItem>>();
        _menuCommands.Clear();

        var open = new List<BitMenuButtonItem>();
        if (one is not null) open.Add(MenuItem("open", Words.Open, null, false));
        if (one is not null && inTree is false && _searchShown) open.Add(MenuItem("locate", Words.OpenFileLocation, null, Disabled));
        if (OffersDownload && targets.TrueForAll(t => t.IsFolder is false))
        {
            open.Add(MenuItem("download", Words.Download, "bit-icon bit-icon--Download bit-icon-ex bit-icon-ex--Download", CanDownload(targets) is false));
        }
        if (inTree && Offers(BitFileManagerCapabilities.CreateFolder, BitFileManagerActions.CreateFolder))
        {
            open.Add(MenuItem("newfolder", Words.NewFolder, "bit-icon bit-icon--FabricNewFolder bit-icon-ex bit-icon-ex--FabricNewFolder", CanCreateIn(folder) is false));
        }
        if (folder is not null && _clipboard.Count > 0 && OffersPaste)
        {
            open.Add(MenuItem("paste", Words.Paste, "bit-icon bit-icon--Paste bit-icon-ex bit-icon-ex--Paste", CanPasteInto(_menuPasteFolder) is false));
        }
        if (inTree) open.AddRange(UploadItems(folder));
        groups.Add(open);

        groups.Add(EditItems(targets, one));

        var send = new List<BitMenuButtonItem>();
        if (Offers(BitFileManagerCapabilities.Move, BitFileManagerActions.Move))
        {
            send.Add(MenuItem("moveto", Words.MoveTo, "bit-icon bit-icon--MoveToFolder bit-icon-ex bit-icon-ex--MoveToFolder", CanMove(targets) is false));
        }
        if (Offers(BitFileManagerCapabilities.Copy, BitFileManagerActions.Copy))
        {
            send.Add(MenuItem("copyto", Words.CopyTo, null, CanCopy(targets) is false));
        }
        groups.Add(send);

        groups.Add(CommandItems(targets, _menuCommands, "cmd"));

        if (inTree is false && one is not null) groups.Add([MenuItem("properties", Words.Properties, "bit-icon bit-icon--Info", false)]);

        return Join(groups);
    }

    // Cut, Copy, Rename and Delete, where they are offered.
    private List<BitMenuButtonItem> EditItems(List<BitFileManagerItem> targets, BitFileManagerItem? one)
    {
        var items = new List<BitMenuButtonItem>();

        if (Offers(BitFileManagerCapabilities.Move, BitFileManagerActions.Move))
        {
            items.Add(MenuItem("cut", Words.Cut, "bit-icon bit-icon--Cut bit-icon-ex bit-icon-ex--Cut", CanMove(targets) is false));
        }
        if (Offers(BitFileManagerCapabilities.Copy, BitFileManagerActions.Copy))
        {
            items.Add(MenuItem("copy", Words.Copy, "bit-icon bit-icon--Copy bit-icon-ex bit-icon-ex--Copy", CanCopy(targets) is false));
        }
        if (Offers(BitFileManagerCapabilities.Rename, BitFileManagerActions.Rename))
        {
            items.Add(MenuItem("rename", Words.Rename, "bit-icon bit-icon--Rename bit-icon-ex bit-icon-ex--Rename", CanRename(one) is false));
        }
        if (Offers(BitFileManagerCapabilities.Delete, BitFileManagerActions.Delete))
        {
            items.Add(MenuItem("delete", DeleteWord, "bit-icon bit-icon--Delete", CanDelete(targets) is false));
        }

        return items;
    }

    // The word of a delete: a provider whose deletes go to a trash moves the items there.
    private string DeleteWord => (Capabilities & BitFileManagerCapabilities.Trash) != 0 ? Words.MoveToTrash : Words.Delete;

    // The View submenu: the two views, the one shown checked.
    private BitMenuButtonItem ViewMenu()
    {
        var tiles = View == BitFileManagerView.Tiles;
        return new BitMenuButtonItem
        {
            Key = "view",
            Text = Words.View,
            ChildItems =
            [
                new() { Key = "view:details", Text = Words.DetailsView, RadioGroup = "view", IsChecked = tiles is false },
                new() { Key = "view:tiles", Text = Words.TilesView, RadioGroup = "view", IsChecked = tiles }
            ]
        };
    }

    // The Sort by submenu: a column per sortable one, and the two directions, the ones in force checked - the way the tiles,
    // which have no column headers, are sorted.
    private BitMenuButtonItem SortMenu()
    {
        var children = new List<BitMenuButtonItem>();
        for (var i = 0; i < _columns.Count; i++)
        {
            var column = _columns[i].Column;
            if (column.Sortable is false) continue;

            children.Add(new() { Key = $"sort:{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}", Text = ColumnTitle(column), RadioGroup = "sort", IsChecked = IsSortedBy(column) });
        }

        children.Add(new() { IsSeparator = true });
        children.Add(new() { Key = "dir:asc", Text = Words.SortAscending, RadioGroup = "dir", IsChecked = _sort.Descending is false });
        children.Add(new() { Key = "dir:desc", Text = Words.SortDescending, RadioGroup = "dir", IsChecked = _sort.Descending });

        return new BitMenuButtonItem { Key = "sort", Text = Words.SortBy, IconName = "Sort", ChildItems = children };
    }

    // The app's commands shown in a menu for the items, each under a key of its own.
    private List<BitMenuButtonItem> CommandItems(List<BitFileManagerItem> targets, Dictionary<string, BitFileManagerCommand> commands, string prefix)
    {
        var items = new List<BitMenuButtonItem>();
        if (_commands.Count == 0) return items;

        for (var i = 0; i < _commands.Count; i++)
        {
            var command = _commands[i];
            if (command.ShowInContextMenu is false || IsCommandVisible(command, targets) is false) continue;

            var key = $"{prefix}:{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            commands[key] = command;
            items.Add(new BitMenuButtonItem { Key = key, Text = command.Text, Icon = command.Icon, IsDisabled = Disabled });
        }

        return items;
    }

    private static bool IsCommandVisible(BitFileManagerCommand command, IReadOnlyList<BitFileManagerItem> targets) =>
        command.IsVisible is not { } visible || visible(targets);

    private static BitMenuButtonItem MenuItem(string key, string text, string? icon, bool disabled) =>
        new() { Key = key, Text = text, Icon = icon is null ? null : BitIconInfo.Css(icon), IsDisabled = disabled };

    // The groups that have items, with a separator between each two.
    private static List<BitMenuButtonItem> Join(List<List<BitMenuButtonItem>> groups)
    {
        var items = new List<BitMenuButtonItem>();
        foreach (var group in groups)
        {
            if (group.Count == 0) continue;
            if (items.Count > 0) items.Add(new BitMenuButtonItem { IsSeparator = true });
            items.AddRange(group);
        }

        return items;
    }

    // An item of the context menu, done with what the menu was opened on.
    private async Task OnMenuItemAsync(BitMenuButtonItem? item)
    {
        if (item?.Key is not { } key || IsDisposing || Disabled) return;

        // The ids of another provider's items can name something else in this one.
        if (Provider is null || ReferenceEquals(_menuProvider, Provider) is false) return;

        var targets = _menuTargets;
        var one = targets.Count == 1 ? targets[0] : null;

        if (_menuCommands.TryGetValue(key, out var command))
        {
            await RunCommandAsync(command, targets);
            return;
        }

        await DoAsync(key, targets, one, _menuFolder, _menuInTree);
    }

    private async Task DoAsync(string key, List<BitFileManagerItem> targets, BitFileManagerItem? one, BitFileManagerItem? folder, bool inTree)
    {
        switch (key)
        {
            case "open" when one is not null:
                if (one.IsFolder)
                {
                    if (one.Id != _folder?.Id) await NavigateCoreAsync(one.Id, _BitFileManagerMove.Push, null, focusList: inTree is false);
                }
                else
                {
                    await OnOpen.InvokeAsync(one);
                }
                break;
            case "locate" when one is not null:
                // The folder a result of a search is in, with it current there; the search ends with the navigation.
                await NavigateCoreAsync(one.ParentId, _BitFileManagerMove.Push, one.Id, focusList: true);
                break;
            case "newfolder":
                await CreateFolderInAsync(folder, inTree);
                break;
            case "paste":
                await PasteAsync(_menuPasteFolder, focusList: inTree is false);
                break;
            case "cut":
                SetClipboard(targets, cut: true);
                break;
            case "copy":
                SetClipboard(targets, cut: false);
                break;
            case "rename" when one is not null:
                StartRename(one, inTree);
                break;
            case "delete":
                await RequestDeleteAsync(targets, focusList: inTree is false);
                break;
            case "download":
                if (CanDownload(targets)) await StartJobAsync(BitFileManagerOperationKind.Open, targets, null, null, focusList: inTree is false, fromCut: false);
                break;
            case "upload:files" or "upload:folder":
                await BrowseAsync(folder, directory: key == "upload:folder");
                break;
            case "moveto":
                OpenPicker(BitFileManagerOperationKind.Move, targets);
                break;
            case "copyto":
                OpenPicker(BitFileManagerOperationKind.Copy, targets);
                break;
            case "properties" when one is not null:
                await ShowPropertiesAsync(one);
                break;
            case "refresh":
                await RefreshAsync();
                break;
            case "view:details":
                await SetViewAsync(BitFileManagerView.Details);
                break;
            case "view:tiles":
                await SetViewAsync(BitFileManagerView.Tiles);
                break;
            case "dir:asc" or "dir:desc":
                // The direction alone: what is sorted by stays, a column that is not shown included.
                await ApplySortAsync(_sort with { Descending = key == "dir:desc" });
                break;
            default:
                if (key.StartsWith("sort:", StringComparison.Ordinal) && int.TryParse(key.AsSpan(5), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var at) && at < _columns.Count)
                {
                    await SortWithAsync(_columns[at].Column, _sort.Descending);
                }
                break;
        }
    }

    // Sorts by a column in a direction, as the Sort by menu asks.
    private Task SortWithAsync(BitFileManagerColumn column, bool descending)
    {
        if (column.Sortable is false) return Task.CompletedTask;

        return ApplySortAsync(column.BuiltIn is { } builtIn ? new BitFileManagerSort(builtIn, descending) : BitFileManagerSort.ByKey(column.SortKey!, descending));
    }

    private async Task ApplySortAsync(BitFileManagerSort sort)
    {
        if (Disabled || sort == _sort) return;

        _sort = sort;
        _boundSort = sort;
        BuildRows();
        StateHasChanged();

        await AssignSort(sort);

        var index = IndexOf(_focusId);
        if (index >= 0 && _list is not null) await _list.ActivateIndexAsync(index, focus: false);
    }

    // Properties: the item becomes the current one, in a details pane shown.
    private async Task ShowPropertiesAsync(BitFileManagerItem item)
    {
        _focusId = item.Id;

        if (ShowDetails is false)
        {
            if (await AssignShowDetails(true) is false) return;
            UpdatePanes();
        }

        StateHasChanged();
    }

    private async Task RunCommandAsync(BitFileManagerCommand command, List<BitFileManagerItem> targets)
    {
        if (Disabled || command.OnClick is not { } click) return;

        await click(targets);
    }

    // The toolbar's commands of the app's for what it acts on.
    private List<BitFileManagerCommand> ToolbarCommands(List<BitFileManagerItem> targets)
    {
        var commands = new List<BitFileManagerCommand>();
        foreach (var command in _commands)
        {
            if (command.ShowInToolbar && IsCommandVisible(command, targets)) commands.Add(command);
        }

        return commands;
    }

    // The narrow toolbar's More menu: New folder, Paste, Upload files and Upload folder, Cut, Copy, Rename, Delete, Download
    // and the app's toolbar commands, as the toolbar shows them where there is room.
    private List<BitMenuButtonItem> OverflowItems(List<BitFileManagerItem> targets)
    {
        _menuCommands.Clear();

        var one = targets.Count == 1 ? targets[0] : null;
        var make = new List<BitMenuButtonItem>();
        if (Offers(BitFileManagerCapabilities.CreateFolder, BitFileManagerActions.CreateFolder))
        {
            make.Add(MenuItem("newfolder", Words.NewFolder, "bit-icon bit-icon--FabricNewFolder bit-icon-ex bit-icon-ex--FabricNewFolder", _searchShown || CanCreateIn(_folder) is false));
        }
        if (Offers(BitFileManagerCapabilities.Move, BitFileManagerActions.Move) || Offers(BitFileManagerCapabilities.Copy, BitFileManagerActions.Copy))
        {
            make.Add(MenuItem("paste", Words.Paste, "bit-icon bit-icon--Paste bit-icon-ex bit-icon-ex--Paste", CanPasteInto(_menuPasteFolder) is false));
        }
        make.AddRange(UploadItems(_folder));

        var edits = EditItems(targets, one);
        if (OffersDownload)
        {
            edits.Add(MenuItem("download", Words.Download, "bit-icon bit-icon--Download bit-icon-ex bit-icon-ex--Download", CanDownload(targets) is false));
        }

        var commands = new List<BitMenuButtonItem>();
        for (var i = 0; i < _commands.Count; i++)
        {
            var command = _commands[i];
            if (command.ShowInToolbar is false || IsCommandVisible(command, targets) is false) continue;

            var key = $"tcmd:{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
            _menuCommands[key] = command;
            commands.Add(new BitMenuButtonItem { Key = key, Text = command.Text, Icon = command.Icon, IsDisabled = Disabled });
        }

        return Join([make, edits, commands]);
    }
}