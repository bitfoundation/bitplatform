namespace Bit.BlazorUI;

// Renaming and new folders (BL-56 §7): a field over the item's name, in the list or in the folder tree, with the name
// selected up to its extension. What is typed is checked as it is typed (an empty name, a separator, a control character,
// . or .., a name another item of the folder has), Enter or leaving the field asks the provider, Escape gives up; the
// provider's refusal is shown in the same place. A new folder is created as "New folder" (numbered where that is taken) and
// renamed at once.
public partial class BitFileManager
{
    // The name being typed, over the item it renames.
    private _BitFileManagerRename? _renaming;



    // The id of what is wrong with the name typed, which the field is described by.
    private string RenameProblemId => $"{_Id}-rnp";

    // The item being renamed, for the tests.
    internal BitFileManagerItem? Renaming => _renaming?.Item;



    /// <summary>
    /// Creates a folder in the folder shown, as the toolbar's New folder does: named "New folder" (or "New folder (2)" where
    /// that name is taken), selected, and opened for renaming. Returns whether it was created: not without the provider's
    /// <see cref="BitFileManagerCapabilities.CreateFolder"/>, the <see cref="Actions"/> that offer it, or a folder the user
    /// may write into; nor while an operation runs, the results of a search are shown, or when the provider refused it.
    /// </summary>
    public Task<bool> CreateFolderAsync() => CreateFolderInAsync(_folder, inTree: false);



    // Starts renaming an item: its name becomes a field, which takes the focus once it is drawn.
    private bool StartRename(BitFileManagerItem item, bool inTree)
    {
        if (CanRename(item) is false) return false;

        var rename = new _BitFileManagerRename(item, inTree);
        rename.OnInput = EventCallback.Factory.Create<ChangeEventArgs>(this, e => OnRenameInput(rename, e));
        rename.OnKeyDown = EventCallback.Factory.Create<KeyboardEventArgs>(this, e => OnRenameKeyDownAsync(rename, e));
        rename.OnBlur = EventCallback.Factory.Create<FocusEventArgs>(this, () => OnRenameBlurAsync(rename));

        _renaming = rename;
        _attributesVersion++;

        if (inTree)
        {
            _treeFocusId = item.Id;
        }
        else
        {
            _focusId = item.Id;

            // The row is brought into view, so the field is drawn.
            if (IndexOf(item.Id) >= 0)
            {
                _pendingFocusId = item.Id;
                _pendingFocus = false;
            }
        }

        StateHasChanged();
        return true;
    }

    // Whether a name is being typed over the item, where it is drawn.
    private bool IsRenaming(string id, bool inTree) => _renaming is { } rename && rename.InTree == inTree && rename.Item.Id == id;

    private void OnRenameInput(_BitFileManagerRename rename, ChangeEventArgs e)
    {
        if (ReferenceEquals(_renaming, rename) is false || rename.Busy) return;

        rename.Text = e.Value as string ?? string.Empty;

        // Drawn again only when what is wrong with it changed: the field holds what is typed.
        var problem = NameProblem(rename.Item, rename.Text);
        if (problem == rename.Problem) return;

        rename.Problem = problem;
        StateHasChanged();
    }

    private async Task OnRenameKeyDownAsync(_BitFileManagerRename rename, KeyboardEventArgs e)
    {
        if (e.IsComposing || e.AltKey || e.CtrlKey || e.MetaKey) return;

        switch (e.Key)
        {
            case "Enter":
                await CommitRenameAsync(rename, byKey: true);
                break;
            case "Escape" when e.ShiftKey is false:
                EndRename(rename, focusBack: true);
                break;
        }
    }

    // Leaving the field keeps what was typed, when it can be kept; a name that cannot is given up.
    private Task OnRenameBlurAsync(_BitFileManagerRename rename)
    {
        if (ReferenceEquals(_renaming, rename) is false || rename.Busy) return Task.CompletedTask;

        return CommitRenameAsync(rename, byKey: false);
    }

    // What is wrong with a name typed for an item, as the file manager sees it: the provider decides, and says what it
    // refuses (BL-56 §3).
    private string? NameProblem(BitFileManagerItem item, string name)
    {
        if (name == item.Name) return null;

        var problem = BitFileManagerNames.Check(name) switch
        {
            BitFileManagerNameProblem.Empty => Words.NameEmpty,
            BitFileManagerNameProblem.TooLong => Words.NameTooLong,
            BitFileManagerNameProblem.Dots => Words.NameDots,
            BitFileManagerNameProblem.Spaces => Words.NameSpaces,
            BitFileManagerNameProblem.Separator => Words.NameSeparator,
            BitFileManagerNameProblem.Control => Words.NameControl,
            _ => null
        };
        if (problem is not null) return problem;

        var comparer = Provider?.NameComparer ?? StringComparer.OrdinalIgnoreCase;
        foreach (var sibling in Siblings(item.ParentId))
        {
            if (sibling.Id != item.Id && comparer.Equals(sibling.Name, name)) return Format(Words.NameTaken, sibling.Name);
        }

        return null;
    }

    // The items the file manager knows of a folder: the folder shown's, or the subfolders the tree listed of another one. The
    // results of a search hold some of a folder's items: those, with the subfolders the tree listed.
    private IReadOnlyList<BitFileManagerItem> Siblings(string? folderId)
    {
        if (folderId is null) return [];

        if (_searchShown)
        {
            var found = _items.FindAll(i => i.ParentId == folderId);
            if (_nodes.TryGetValue(folderId, out var listed) && listed.Folders is { } subfolders) found.AddRange(subfolders);
            return found;
        }

        if (folderId == _folder?.Id) return _items;
        if (_nodes.TryGetValue(folderId, out var node) && node.Folders is { } folders) return folders;

        return [];
    }

    // Asks the provider for the name typed: the item it returns takes the old one's place, sorted again, and the focus stays
    // on it. A refusal shows in the field's place, which stays open after Enter; leaving the field gives it up and says why.
    private async Task CommitRenameAsync(_BitFileManagerRename rename, bool byKey)
    {
        if (ReferenceEquals(_renaming, rename) is false || rename.Busy) return;

        var item = rename.Item;
        var name = rename.Text;

        if (name == item.Name)
        {
            EndRename(rename, focusBack: byKey);
            return;
        }

        var problem = NameProblem(item, name);
        if (problem is not null)
        {
            if (byKey is false)
            {
                EndRename(rename, focusBack: false);
                return;
            }

            rename.Problem = problem;
            StateHasChanged();
            return;
        }

        if (Provider is not { } provider || CanRename(item) is false)
        {
            EndRename(rename, focusBack: byKey);
            return;
        }

        // Busy from before the app is asked: a question of its own takes the focus, and the field's blur would commit again.
        rename.Busy = true;
        rename.Problem = null;
        StateHasChanged();

        var args = new BitFileManagerOperationEventArgs(BitFileManagerOperationKind.Rename, [item], item.ParentId, name);
        try
        {
            await OnBeforeOperation.InvokeAsync(args);
        }
        catch (Exception)
        {
            rename.Busy = false;
            StateHasChanged();
            throw;
        }

        if (args.Cancel || ReferenceEquals(_renaming, rename) is false)
        {
            EndRename(rename, focusBack: byKey);
            return;
        }

        var token = _operationsCts.Token;
        var log = StartLogging();
        BitFileManagerItem renamed;
        BitFileManagerItem? latest;
        try
        {
            renamed = await provider.RenameAsync(item.Id, name, token) ?? throw new BitFileManagerException(BitFileManagerErrorKind.Other);
            latest = await LatestAsync(provider, renamed, log, token);
        }
        catch (Exception) when (token.IsCancellationRequested || IsDisposed)
        {
            return;
        }
        catch (Exception ex)
        {
            var message = MessageOf(ex);
            rename.Busy = false;

            if (ReferenceEquals(_renaming, rename))
            {
                if (byKey)
                {
                    rename.Problem = message;
                    rename.FocusPending = true;
                    StateHasChanged();
                }
                else
                {
                    EndRename(rename, focusBack: false);
                    Announce(message);
                }
            }

            await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(BitFileManagerOperationKind.Rename, item.Id, ex, message));
            await OnOperationCompleted.InvokeAsync(new BitFileManagerOperationResult(BitFileManagerOperationKind.Rename, item.ParentId, [], [new BitFileManagerOperationFailure(item, ex, message)], [], []));
            return;
        }
        finally
        {
            StopLogging(log);
        }

        if (token.IsCancellationRequested || IsDisposed) return;

        ApplyResult(renamed, latest, item.ParentId);
        await FlushChangesAsync();
        EndRename(rename, focusBack: byKey);

        await OnOperationCompleted.InvokeAsync(new BitFileManagerOperationResult(BitFileManagerOperationKind.Rename, item.ParentId, [renamed], [], [], []));
    }

    // The field goes; after a key, the focus goes back to the item renamed.
    private void EndRename(_BitFileManagerRename rename, bool focusBack)
    {
        if (ReferenceEquals(_renaming, rename) is false) return;

        _renaming = null;
        _attributesVersion++;

        if (focusBack)
        {
            if (rename.InTree)
            {
                if (_nodes.TryGetValue(rename.Item.Id, out var node) && IsDrawn(node)) FocusNode(node);
            }
            else if (IndexOf(rename.Item.Id) >= 0)
            {
                _focusId = rename.Item.Id;
                _pendingFocusId = rename.Item.Id;
                _pendingFocus = true;
            }
        }

        StateHasChanged();
    }

    // The field, once drawn, takes the focus, with the name selected up to its extension (all of a folder's).
    private async Task EditNameAsync(_BitFileManagerRename rename)
    {
        var end = rename.Item.IsFolder ? -1 : rename.Text.LastIndexOf('.');

        try
        {
            await _js.BitFileManagerEditName(RootElement, end);
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or OperationCanceledException or ObjectDisposedException) { }
    }

    // Creates a folder in a folder: "New folder", numbered while that name is taken (the provider's Conflict included), then
    // selects it and opens it for renaming, in the list or, for one created from the tree, in the tree.
    private async Task<bool> CreateFolderInAsync(BitFileManagerItem? folder, bool inTree)
    {
        // The results of a search show no folder made among them, so it could not be renamed there: the tree makes one.
        if (IsDisposed || Provider is not { } provider || CanCreateIn(folder) is false || (inTree is false && _searchShown)) return false;

        var parent = folder!;
        var comparer = provider.NameComparer;
        var taken = new HashSet<string>(Siblings(parent.Id).Select(s => s.Name), comparer);
        var number = 1;
        var name = Words.NewFolder;
        while (taken.Contains(name)) name = BitFileManagerNames.Numbered(Words.NewFolder, ++number, isFolder: true);

        var args = new BitFileManagerOperationEventArgs(BitFileManagerOperationKind.CreateFolder, [], parent.Id, name);
        await OnBeforeOperation.InvokeAsync(args);
        if (args.Cancel || Ready is false || ReferenceEquals(provider, Provider) is false) return false;

        var token = _operationsCts.Token;
        var log = StartLogging();
        BitFileManagerItem? created = null;
        BitFileManagerItem? latest;
        try
        {
            for (var attempt = 0; created is null; attempt++)
            {
                try
                {
                    created = await provider.CreateFolderAsync(parent.Id, name, token) ?? throw new BitFileManagerException(BitFileManagerErrorKind.Other);
                }
                catch (BitFileManagerException ex) when (ex.Kind == BitFileManagerErrorKind.Conflict && attempt < 20 && token.IsCancellationRequested is false)
                {
                    name = BitFileManagerNames.Numbered(Words.NewFolder, ++number, isFolder: true);
                }
            }

            latest = await LatestAsync(provider, created, log, token);
        }
        catch (Exception) when (token.IsCancellationRequested || IsDisposed)
        {
            return false;
        }
        catch (Exception ex)
        {
            var message = MessageOf(ex);
            Announce(message);
            StateHasChanged();
            await OnError.InvokeAsync(new BitFileManagerErrorEventArgs(BitFileManagerOperationKind.CreateFolder, parent.Id, ex, message));
            await OnOperationCompleted.InvokeAsync(new BitFileManagerOperationResult(BitFileManagerOperationKind.CreateFolder, parent.Id, [], [new BitFileManagerOperationFailure(parent, ex, message)], [], []));
            return false;
        }
        finally
        {
            StopLogging(log);
        }

        if (token.IsCancellationRequested || IsDisposed) return true;

        ApplyResult(created, latest, null);

        // The app's callbacks from here on can put another provider in this one's place, which cancels the token: nothing of
        // the folder is shown then.
        await FlushChangesAsync();
        if (token.IsCancellationRequested) return true;

        if (inTree)
        {
            // The folder's node is expanded, so the new one is drawn under it.
            if (_nodes.TryGetValue(parent.Id, out var node) && node.Expanded is false) await ExpandAsync(node);
            if (token.IsCancellationRequested) return true;
        }
        else if (_rowsById.ContainsKey(created.Id))
        {
            if (SelectionMode != BitSelectionMode.None)
            {
                _selected.Clear();
                _selected.Add(created.Id);
                _anchorId = created.Id;
                await NotifySelectionAsync();
                if (token.IsCancellationRequested) return true;
            }

            _focusId = created.Id;
        }

        StateHasChanged();

        await OnOperationCompleted.InvokeAsync(new BitFileManagerOperationResult(BitFileManagerOperationKind.CreateFolder, parent.Id, [created], [], [], []));

        // Gone again, or moved elsewhere, by the time the provider answered.
        if (token.IsCancellationRequested || latest is null || latest.ParentId != parent.Id) return true;

        // Renamed at once where it can be; otherwise the focus goes to it.
        if (StartRename(latest, inTree) is false && inTree is false && IndexOf(created.Id) >= 0)
        {
            _pendingFocusId = created.Id;
            _pendingFocus = true;
            StateHasChanged();
        }

        return true;
    }

    // The field a name is typed in, over the name of the item, and what is wrong with the name under it.
    private void BuildRenameInput(RenderTreeBuilder builder, _BitFileManagerRename rename)
    {
        builder.OpenRegion(300);
        builder.OpenElement(0, "input");
        builder.AddAttribute(1, "type", "text");
        builder.AddAttribute(2, "style", Styles?.RenameInput);
        builder.AddAttribute(3, "class", Classes?.RenameInput is { Length: > 0 } css ? $"bit-flm-rni {css}" : "bit-flm-rni");
        builder.AddAttribute(4, "value", rename.Text);
        builder.AddAttribute(5, "aria-label", Words.Rename);
        builder.AddAttribute(6, "aria-invalid", rename.Problem is null ? null : "true");
        builder.AddAttribute(7, "aria-describedby", rename.Problem is null ? null : RenameProblemId);
        builder.AddAttribute(8, "aria-busy", rename.Busy ? "true" : null);
        // What is typed while the provider is asked would be lost; disabled would lose the focus as well.
        builder.AddAttribute(9, "readonly", rename.Busy);
        builder.AddAttribute(10, "maxlength", "255");
        builder.AddAttribute(11, "spellcheck", "false");
        builder.AddAttribute(12, "autocomplete", "off");
        // Escape gives up the name typed, and is the field's (One Escape does one thing, in src/BlazorUI/CLAUDE.md).
        builder.AddAttribute(13, "data-bit-esc", "claim");
        builder.AddAttribute(14, "oninput", rename.OnInput);
        builder.AddAttribute(15, "onkeydown", rename.OnKeyDown);
        builder.AddAttribute(16, "onblur", rename.OnBlur);
        // The keys and clicks of the field are its own, never the row's or the folder's it is in.
        builder.AddEventStopPropagationAttribute(17, "onkeydown", true);
        builder.AddEventStopPropagationAttribute(18, "onclick", true);
        builder.AddEventStopPropagationAttribute(19, "ondblclick", true);
        builder.AddEventStopPropagationAttribute(20, "onpointerdown", true);
        builder.CloseElement();

        if (rename.Problem is { } problem)
        {
            builder.OpenElement(21, "span");
            builder.AddAttribute(22, "id", RenameProblemId);
            builder.AddAttribute(23, "class", "bit-flm-rnw");
            builder.AddContent(24, problem);
            builder.CloseElement();
        }

        builder.CloseRegion();
    }
}
