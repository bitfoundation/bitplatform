namespace Bit.BlazorUI;

// Blocks as blocks (BL-49 §6, §8, §11): the selection of whole blocks, the block menu, nesting and moving. A selection
// runs from an anchor block to a cursor block in document order, each with what it holds. While blocks are selected the
// document is a tree of them and holds the focus, and the script sends the keys pressed on it here.
public partial class BitBlockEditor
{
    private string? _anchor;
    private string? _cursor;
    private (BitBlockDocument? Doc, string? Anchor, string? Cursor, List<string> Ids, HashSet<string> Set) _selectionCache = (null, null, null, [], []);
    // What the next sync puts the focus on: the document ("doc") or the block menu ("menu").
    private string? _focusTarget;
    private bool _menuOpen;
    // The caret the block menu was opened from (Ctrl+/ in a text), which it gives back when it closes; null when it was
    // opened on a selection.
    private BitBlockCaret? _menuCaret;
    // The selection the copy below was written for, by its list of ids (a new one for every change of the selection).
    private List<string>? _clipFor;
    private (string? Text, string? Html) _clip;



    /// <summary>
    /// Called by the script to select blocks from <paramref name="anchor"/> to <paramref name="cursor"/>: Escape in a text
    /// (both its block), a drag across blocks, Shift and an arrow at the edge of a text, a Shift+click (no anchor: the one
    /// there is stays). The text of the host it came from, if any, is taken in first.
    /// </summary>
    [JSInvokable("OnSelectBlocks")]
    public async Task _OnSelectBlocks(string? id, string? html, int offset, string? anchor, string cursor)
    {
        if (IsDisposing || Editable is false) return;

        await TakeTextAsync(id, html, offset);

        anchor ??= _anchor ?? cursor;
        if (Find(anchor) is null || Find(cursor) is null) return;

        Select(anchor, cursor);
    }

    /// <summary>
    /// Called by the script for a block key pressed in a text, with the text its host holds and the caret: Tab
    /// (<c>indent</c>), Shift+Tab (<c>outdent</c>), Alt+Shift+Up / Down (<c>moveUp</c>, <c>moveDown</c>), Ctrl+/ (<c>menu</c>)
    /// and Ctrl+A over the whole text (<c>all</c>).
    /// </summary>
    [JSInvokable("OnBlockCommand")]
    public async Task _OnBlockCommand(string id, string? html, int offset, string command)
    {
        if (IsDisposing || Editable is false || Find(id) is null) return;

        switch (command)
        {
            case "menu":
                await TakeTextAsync(id, html, offset);
                Select(id, id, announce: false, render: false);
                OpenMenu(new(id, offset));
                break;

            case "all":
                await TakeTextAsync(id, html, offset);
                SelectAll();
                break;

            default:
                await BlockEditAsync(command, id, html, offset);
                break;
        }
    }

    /// <summary>
    /// Called by the script for a key pressed on the document while blocks are selected: <c>clear</c> (Escape),
    /// <c>up</c> / <c>down</c>, <c>extendUp</c> / <c>extendDown</c> (with Shift), <c>edit</c> (Enter), <c>delete</c>,
    /// <c>indent</c> / <c>outdent</c> (Tab), <c>moveUp</c> / <c>moveDown</c> (Alt+Shift), <c>all</c>, <c>menu</c>,
    /// <c>undo</c> / <c>redo</c>; and for <c>release</c> (a press went into a text) and <c>dismiss</c> (the focus left the
    /// block menu).
    /// </summary>
    [JSInvokable("OnBlockKey")]
    public async Task _OnBlockKey(string key)
    {
        if (IsDisposing) return;

        if (key == "dismiss")
        {
            if (_menuOpen is false) return;

            _menuOpen = false;
            _menuCaret = null;
            StateHasChanged();
            return;
        }

        if (Editable is false || SelectedIds.Count == 0) return;

        switch (key)
        {
            case "clear":
                ClearSelection(announce: true, focusDocument: true);
                break;

            case "release":
                ClearSelection(announce: false);
                break;

            case "up":
            case "down":
            case "extendUp":
            case "extendDown":
                Step(key is "up" or "extendUp", key.StartsWith("extend", StringComparison.Ordinal));
                break;

            case "first":
            case "last":
            case "extendFirst":
            case "extendLast":
                StepToEnd(key is "first" or "extendFirst", key.StartsWith("extend", StringComparison.Ordinal));
                break;

            case "parent":
            case "child":
                StepInOrOut(key == "child");
                break;

            case "edit":
                EditSelection();
                break;

            case "all":
                SelectAll();
                break;

            case "menu":
                OpenMenu(null);
                break;

            case "undo":
            case "redo":
                ClearSelection(announce: false);
                if (key == "undo") await UndoAsync();
                else await RedoAsync();
                break;

            default:
                await BlockEditAsync(key, null, null, 0);
                break;
        }
    }

    /// <summary>
    /// Called by the script for a paste while blocks are selected: the clipboard's HTML, or its text read as Markdown, as
    /// blocks after the selection, which then selects them.
    /// </summary>
    [JSInvokable("OnPasteBlocks")]
    public async Task _OnPasteBlocks(string? html, string? text)
    {
        if (IsDisposing || Editable is false) return;

        var roots = SelectedRoots();
        if (roots.Count == 0) return;

        IReadOnlyList<BitBlock> pasted = html is { Length: > 0 } ? BitBlockDocument.FromHtml(html).Blocks : [];
        if (pasted.Count == 0 && text is { Length: > 0 }) pasted = BitBlockDocument.FromMarkdown(text).Blocks;
        if (pasted.Count == 0) return;

        _history.Commit();
        _doc = new BitBlockDocument(BitBlockEditing.WithTail(BitBlockEditing.InsertAfter(_doc.Blocks, roots[^1].Id, Normalize(pasted)), _registry));
        _history.Record(new(_doc, null));

        Select(pasted[0].Id, pasted[^1].Id);
        await PublishAsync();
    }



    private List<string> SelectedIds => Selection().Ids;

    private bool IsSelected(string id) => Selection().Set.Contains(id);

    private (BitBlockDocument? Doc, string? Anchor, string? Cursor, List<string> Ids, HashSet<string> Set) Selection()
    {
        if (_anchor is null || _cursor is null || Editable is false) return (null, null, null, [], []);

        var cache = _selectionCache;
        if (ReferenceEquals(cache.Doc, _doc) && cache.Anchor == _anchor && cache.Cursor == _cursor) return cache;

        var ids = BitBlockEditing.Range(_doc.Blocks, _anchor, _cursor);
        return _selectionCache = (_doc, _anchor, _cursor, ids, new HashSet<string>(ids, StringComparer.Ordinal));
    }

    private List<BitBlock> SelectedRoots() => BitBlockEditing.Roots(_doc.Blocks, SelectedIds);

    // The selected blocks as Markdown and HTML, which a copy of them writes; written once per selection.
    private (string? Text, string? Html) Clip
    {
        get
        {
            var ids = SelectedIds;
            if (ids.Count == 0) return (null, null);
            if (ReferenceEquals(_clipFor, ids)) return _clip;

            var selected = new BitBlockDocument(SelectedRoots());
            _clipFor = ids;
            return _clip = (selected.ToMarkdown(BlockTypes), selected.ToHtml(BlockTypes));
        }
    }

    private bool Selecting => SelectedIds.Count > 0;

    private string? DocRole => Selecting ? "tree" : null;

    // The document is in the tab order while blocks are selected (the hosts are not), and takes the focus the selection
    // leaves it with otherwise.
    private string? DocTabIndex => Selecting ? "0" : (Editable ? "-1" : null);

    private string? DocEscapeClaim => Selecting ? "claim" : null;

    // A text host acts on every plain Escape pressed in it: it selects its block.
    private string? HostEscapeClaim => Editable && Selecting is false ? "claim" : null;

    private string? ActiveDescendant => Selecting && _cursor is not null ? BlockElementId(_cursor) : null;

    private string BlockElementId(string id)
        => FormattableString.Invariant($"{_Id}-blk-{(_positions.TryGetValue(id, out var n) ? n : 0)}");

    private string BlockLabel(IReadOnlyList<BitBlock> blocks)
        => blocks.Count == 1 ? TypeLabel(blocks[0]) : string.Format(ActiveStrings.BlockCount, blocks.Count);

    // Every change of state goes before the StateHasChanged that renders it: outside a .NET event handler (a call from the
    // script) it renders, and syncs, at once.
    private void Select(string anchor, string cursor, bool announce = true, bool render = true)
    {
        _anchor = anchor;
        _cursor = cursor;
        _menuOpen = false;
        _menuCaret = null;
        _focusTarget = "doc";
        _needsSync = true;

        if (announce)
        {
            Announce(string.Format(ActiveStrings.Selected, BlockLabel(SelectedRoots())));
        }

        if (render) StateHasChanged();
    }

    private void SelectAll()
    {
        var flat = BitBlockEditing.Flatten(_doc.Blocks).ToList();
        if (flat.Count > 0) Select(flat[0].Id, flat[^1].Id);
    }

    private void ClearSelection(bool announce, bool focusDocument = false)
    {
        if (_anchor is null) return;

        ForgetSelection();
        if (focusDocument) _focusTarget = "doc";
        _needsSync = true;
        if (announce) Announce(ActiveStrings.SelectionCleared);
        StateHasChanged();
    }

    private void ForgetSelection()
    {
        _anchor = _cursor = null;
        _menuOpen = false;
        _menuCaret = null;
    }

    // Up and Down move the selection to the block before or after the cursor in document order; with Shift they extend it.
    private void Step(bool up, bool extend)
    {
        var flat = BitBlockEditing.Flatten(_doc.Blocks).Select(b => b.Id).ToList();
        var next = flat.IndexOf(_cursor!) + (up ? -1 : 1);
        if (next < 0 || next >= flat.Count) return;

        if (extend) Select(_anchor!, flat[next]);
        else Select(flat[next], flat[next]);
    }

    // Home and End move the selection to the first or the last block of the document; with Shift they extend it.
    private void StepToEnd(bool first, bool extend)
    {
        var flat = BitBlockEditing.Flatten(_doc.Blocks).ToList();
        var to = first ? flat[0].Id : flat[^1].Id;
        if (to == _cursor && (extend || _anchor == _cursor)) return;

        if (extend) Select(_anchor!, to);
        else Select(to, to);
    }

    // The arrow that reads forward selects the cursor's first child, the other its parent, as they move in a tree.
    private void StepInOrOut(bool intoChild)
    {
        if (_cursor is null) return;

        string? to;
        if (intoChild)
        {
            to = Find(_cursor) is { Children.Count: > 0 } block ? block.Children[0].Id : null;
        }
        else
        {
            to = BitBlockEditing.Flatten(_doc.Blocks).FirstOrDefault(b => b.Children.Any(c => c.Id == _cursor))?.Id;
        }

        if (to is not null) Select(to, to);
    }

    // Enter on a selection goes back to editing: the caret at the end of the cursor's text, or the image panel on an image.
    private void EditSelection()
    {
        if (_cursor is null || Find(_cursor) is not { } block) return;

        if (IsBuiltInImage(block))
        {
            OpenImagePanel(block.Id, null);
            StateHasChanged();
            return;
        }

        var kind = KindOf(block.Type);
        if (kind == BitBlockKind.Atom || _registry.ContainsKey(block.Type) is false) return;

        ForgetSelection();
        _caret = new(block.Id, BitBlockEditing.Length(kind, block.Text));
        _needsSync = true;
        StateHasChanged();
    }

    private void OpenMenu(BitBlockCaret? from)
    {
        _menuOpen = true;
        _menuCaret = from;
        _focusTarget = "menu";
        _needsSync = true;
        StateHasChanged();
    }

    // Escape in the block menu: back to the text it was opened from, or to the selection.
    private void CloseMenu()
    {
        if (_menuOpen is false) return;

        _menuOpen = false;
        if (_menuCaret is { } caret)
        {
            ForgetSelection();
            _caret = caret;
        }
        else
        {
            _focusTarget = "doc";
        }

        _menuCaret = null;
        _needsSync = true;
        StateHasChanged();
    }

    private void OnHandleClick(string id)
    {
        if (Editable is false || Find(id) is null) return;

        if (_menuOpen && _cursor == id && _anchor == id)
        {
            CloseMenu();
            return;
        }

        Select(id, id, render: false);
        OpenMenu(null);
    }

    private void OnMenuKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape") CloseMenu();
    }

    private async Task MenuActionAsync(string action)
    {
        if (Editable is false || _menuOpen is false) return;

        var back = _menuCaret;
        var image = MenuImage;
        _menuOpen = false;
        _menuCaret = null;

        if (action == "image")
        {
            if (image is not null) OpenImagePanel(image.Id, null);
            StateHasChanged();
            return;
        }

        if (action.StartsWith("turn:", StringComparison.Ordinal))
        {
            await TurnSelectionIntoAsync(action[5..]);
        }
        else
        {
            await BlockEditAsync(action, null, null, 0);
        }

        // Opened from a text: back to it, unless it went.
        if (back is { } caret && action != "delete" && Find(caret.Id) is not null)
        {
            ForgetSelection();
            _caret = caret;
            _focusTarget = null;
            _needsSync = true;
            StateHasChanged();
        }
    }

    // Takes in the text a host reported along with a block key, as a step of its own.
    private async Task TakeTextAsync(string? id, string? html, int offset)
    {
        if (id is not null && html is not null && Find(id) is not null && SetText(id, html, offset)) await PublishAsync();

        _history.Commit();
    }

    // The script's name of a block command, or null for a command that is not one.
    private static string? BlockCommandName(BitBlockEditorCommand command) => command switch
    {
        BitBlockEditorCommand.MoveUp => "moveUp",
        BitBlockEditorCommand.MoveDown => "moveDown",
        BitBlockEditorCommand.Indent => "indent",
        BitBlockEditorCommand.Outdent => "outdent",
        BitBlockEditorCommand.Duplicate => "duplicate",
        BitBlockEditorCommand.Delete => "delete",
        _ => null
    };

    // Runs a command on the selected blocks. Returns false for a command that does not act on them.
    private async Task<bool> ExecuteOnSelectionAsync(BitBlockEditorCommand command, string? value)
    {
        if (BlockCommandName(command) is { } name)
        {
            await BlockEditAsync(name, null, null, 0);
            return true;
        }

        if (command == BitBlockEditorCommand.TurnInto)
        {
            await TurnSelectionIntoAsync(value ?? ParagraphType);
            return true;
        }

        if (command == BitBlockEditorCommand.InsertBlock)
        {
            var roots = SelectedRoots();
            var (type, props) = BitBlockEditing.ParseTarget(value ?? ParagraphType);
            var block = new BitBlock { Type = type, Props = props! };
            IReadOnlyList<BitBlock> inserted = KindOf(type) == BitBlockKind.Atom ? [block, new BitBlock { Type = ParagraphType }] : [block];

            _history.Commit();
            _doc = new BitBlockDocument(BitBlockEditing.InsertAfter(_doc.Blocks, roots[^1].Id, inserted));
            ForgetSelection();
            _caret = new(inserted[^1].Id, 0);
            _needsSync = true;
            _history.Record(new(_doc, _caret));

            StateHasChanged();
            await PublishAsync();
            return true;
        }

        // The inline commands have no text selection to act on.
        return FormatName(command) is not null;
    }

    // Turns every selected block of text or code into the target type; blocks with no text of their own stay as they are.
    private async Task TurnSelectionIntoAsync(string target)
    {
        var (type, props) = BitBlockEditing.ParseTarget(target);
        var blocks = _doc.Blocks;
        var rewritten = new HashSet<string>(StringComparer.Ordinal);
        string? first = null;

        foreach (var id in SelectedIds)
        {
            if (BitBlockEditing.Find(blocks, id) is not { } block || KindOf(block.Type) == BitBlockKind.Atom || _registry.ContainsKey(block.Type) is false) continue;

            var edit = BitBlockEditing.TurnInto(blocks, _registry, id, type, props is null ? null : new Dictionary<string, string>(props), null);
            blocks = edit.Blocks;
            rewritten.UnionWith(edit.Rewritten);
            first ??= id;
        }

        _focusTarget = "doc";
        _needsSync = true;

        if (first is null || ReferenceEquals(blocks, _doc.Blocks))
        {
            StateHasChanged();
            return;
        }

        _history.Commit();
        _doc = new BitBlockDocument(BitBlockEditing.WithTail(blocks, _registry));
        foreach (var id in rewritten) Bump(id);
        _history.Record(new(_doc, null));

        if (Find(first) is { } turned) Announce(string.Format(ActiveStrings.TurnedInto, TypeLabel(turned)));

        StateHasChanged();
        await PublishAsync();
    }

    // Runs a block edit (indent, outdent, moveUp, moveDown, duplicate, delete) as one step of the history: on the caret's
    // block, with what its host holds, or with no id on the selected blocks.
    private async Task BlockEditAsync(string command, string? id, string? html, int offset)
    {
        List<string> ids = id is null ? SelectedIds : [id];
        if (ids.Count == 0) return;

        var caret = id is null ? (BitBlockCaret?)null : new BitBlockCaret(id, offset);
        if (id is not null && html is not null) SetText(id, html, offset);
        else if (caret is { } at) _history.Capture(new(_doc, at));
        _history.Commit();

        var roots = BitBlockEditing.Roots(_doc.Blocks, ids);
        var label = BlockLabel(roots);
        List<BitBlock>? copies = null;

        BitBlockEdit? edit;
        switch (command)
        {
            case "indent":
                edit = BitBlockEditing.Indent(_doc.Blocks, _registry, ids, caret);
                break;

            case "outdent":
                edit = BitBlockEditing.Outdent(_doc.Blocks, _registry, ids, caret);
                break;

            case "moveUp":
            case "moveDown":
                edit = BitBlockEditing.Move(_doc.Blocks, _registry, ids, command == "moveUp", caret);
                break;

            case "duplicate":
                var duplicated = BitBlockEditing.Duplicate(_doc.Blocks, ids, caret);
                edit = duplicated?.Edit;
                copies = duplicated?.Copies;
                break;

            case "delete":
                edit = BitBlockEditing.Delete(_doc.Blocks, _registry, ids);
                break;

            default:
                edit = null;
                break;
        }

        if (edit is null)
        {
            if (id is null) _focusTarget = "doc";
            _needsSync = true;
            StateHasChanged();
            return;
        }

        var blocks = command == "delete" ? BitBlockEditing.WithTail(edit.Blocks, _registry) : edit.Blocks;
        _doc = new BitBlockDocument(blocks);

        var next = edit.Caret;
        if (command == "delete" && next is null)
        {
            var text = BitBlockEditing.Flatten(blocks).FirstOrDefault(b => KindOf(b.Type) != BitBlockKind.Atom && _registry.ContainsKey(b.Type));
            if (text is not null) next = new(text.Id, 0);
        }

        if (id is not null || command == "delete")
        {
            ForgetSelection();
            _caret = next;
        }
        else
        {
            if (copies is { Count: > 0 })
            {
                _anchor = copies[0].Id;
                _cursor = copies[^1].Id;
            }

            _focusTarget = "doc";
        }

        _needsSync = true;
        _history.Record(new(_doc, next));

        Announce(command switch
        {
            "indent" => string.Format(ActiveStrings.Indented, label),
            "outdent" => string.Format(ActiveStrings.Outdented, label),
            "duplicate" => string.Format(ActiveStrings.Duplicated, label),
            "delete" => string.Format(ActiveStrings.Deleted, label),
            _ => string.Format(ActiveStrings.Moved, label, Position(roots[0].Id), BitBlockEditing.Flatten(_doc.Blocks).Count())
        });

        StateHasChanged();
        await PublishAsync();
    }

    private int Position(string id)
    {
        var n = 0;
        foreach (var block in BitBlockEditing.Flatten(_doc.Blocks))
        {
            n++;
            if (block.Id == id) return n;
        }

        return 0;
    }

    // The block a menu item turns the selection into, and the words it shows.
    private IEnumerable<(string Target, string Label)> TurnIntoItems()
    {
        var s = ActiveStrings;
        yield return ("paragraph", s.Paragraph);
        yield return ("heading:1", string.Format(s.Heading, 1));
        yield return ("heading:2", string.Format(s.Heading, 2));
        yield return ("heading:3", string.Format(s.Heading, 3));
        yield return ("listItem", s.BulletList);
        yield return ("listItem:ordered", s.NumberedList);
        yield return ("listItem:task", s.TaskList);
        yield return ("quote", s.Quote);
        yield return ("code", s.Code);
    }

    private bool Nests(BitBlock block) => _registry.TryGetValue(block.Type, out var type) && type.Nests;

    private string? BlockStyle(bool selected, bool dragged)
    {
        var style = Styles?.Block;
        if (selected && Styles?.SelectedBlock is { } own) style += own;
        if (dragged && Styles?.DraggedBlock is { } drag) style += drag;
        return style;
    }

    // Six dots, the grip of a block.
    private static readonly MarkupString HandleIcon = new(
        "<svg viewBox=\"0 0 16 16\" aria-hidden=\"true\" focusable=\"false\"><circle cx=\"5.5\" cy=\"3.5\" r=\"1.25\"/><circle cx=\"10.5\" cy=\"3.5\" r=\"1.25\"/><circle cx=\"5.5\" cy=\"8\" r=\"1.25\"/><circle cx=\"10.5\" cy=\"8\" r=\"1.25\"/><circle cx=\"5.5\" cy=\"12.5\" r=\"1.25\"/><circle cx=\"10.5\" cy=\"12.5\" r=\"1.25\"/></svg>");
}
