namespace Bit.BlazorUI;

// The slash menu (BL-49 §12): a slash typed in a text, at its start or after a space, opens the editors' shared menu
// (_BitEditorMenu) under it, filled from the block types; a pick turns the block into the type picked, or puts an atom
// after it. The filter box takes the focus, so what is typed next filters the list rather than going on in the text,
// and the slash stays in the text until a pick takes it out.
public partial class BitBlockEditor
{
    private bool _slashOpen;
    private string _slashFilter = "";
    private IReadOnlyList<SlashItem> _slashAll = [];
    private IReadOnlyList<SlashItem> _slashItems = [];
    // The block the slash was typed in, where the slash is in its text, and its text with the slash taken out.
    private string? _slashFor;
    private int _slashAt;
    private string? _slashWithout;
    private double _slashTop;
    private double _slashLeft;
    private bool _focusSlash;
    private _BitEditorMenu<SlashItem>? _slashMenu;

    // The classes the slash menu is drawn with, which the editor's stylesheet styles.
    private static readonly _BitEditorMenuClasses SlashClasses = new("bit-bke-sin", "bit-bke-sll", "bit-bke-sli", "bit-bke-sla", "bit-bke-sle");

    private static readonly RenderFragment OrderedListIcon = BitBlockTypes.Glyph(BitRichTextEditorIcons.OrderedList);
    private static readonly RenderFragment TaskListIcon = BitBlockTypes.Glyph(BitRichTextEditorIcons.TaskList);

    // One item of the slash menu: the type it picks (a type name, or type:argument as a command takes it), what it shows,
    // and the words its filter finds it by.
    private sealed record SlashItem(string Target, string Label, string Keywords, RenderFragment? Icon);



    /// <summary>
    /// Called by the script for a slash typed at the start of a text or after a space: the text with the slash and the
    /// caret right after it, the text with the slash taken out, and where the caret is, in pixels from the top-left corner
    /// of the root.
    /// </summary>
    [JSInvokable("OnSlash")]
    public async Task _OnSlash(string id, string? html, int offset, string? without, double left, double bottom)
    {
        if (IsDisposing || Editable is false || Selecting || Find(id) is not { } block || KindOf(block.Type) != BitBlockKind.Text) return;

        // The slash is a step of its own: undoing a pick gives it back.
        await TakeTextAsync(id, html, offset);

        _slashFor = id;
        _slashAt = Math.Max(0, offset - 1);
        _slashWithout = without ?? "";
        _slashTop = bottom + PopupGap / 2;
        _slashLeft = Math.Max(0, left);
        _slashAll = [.. SlashItems()];
        _slashItems = _slashAll;
        _slashFilter = "";
        _slashOpen = true;
        _focusSlash = true;
        _linkOpen = false;

        StateHasChanged();
    }

    /// <summary>Called by the script when the focus leaves the slash menu for somewhere else, which closes it.</summary>
    [JSInvokable("OnSlashDismissed")]
    public Task _OnSlashDismissed()
    {
        if (IsDisposing || _slashOpen is false) return Task.CompletedTask;

        CloseSlash();
        StateHasChanged();
        return Task.CompletedTask;
    }



    private string SlashStyle
        => FormattableString.Invariant($"top:{_slashTop:0.##}px;left:{_slashLeft:0.##}px;{Styles?.SlashMenu}");

    // The items of the slash menu, in the order of the registry: the built-in types as the block menu offers them (three
    // heading levels, three kinds of list), and every other type with a SlashLabel as one item. A type an app registered
    // under a built-in's name is the app's, offered by its own label.
    private IEnumerable<SlashItem> SlashItems()
    {
        var s = ActiveStrings;
        foreach (var type in _registry.Values)
        {
            var words = $"{type.SlashLabel} {type.SlashKeywords}";

            if (ReferenceEquals(type, BitBlockTypes.Paragraph))
            {
                yield return new("paragraph", s.Paragraph, words, type.Icon);
            }
            else if (ReferenceEquals(type, BitBlockTypes.Heading))
            {
                // Each level, and each kind of list below, is found by its own words, not by the other ones'.
                for (var level = 1; level <= 3; level++)
                {
                    yield return new(FormattableString.Invariant($"heading:{level}"), string.Format(s.Heading, level), FormattableString.Invariant($"{type.SlashLabel} title h{level}"), type.Icon);
                }
            }
            else if (ReferenceEquals(type, BitBlockTypes.ListItem))
            {
                yield return new("listItem", s.BulletList, $"{type.SlashLabel} bullet unordered", type.Icon);
                yield return new("listItem:ordered", s.NumberedList, $"{type.SlashLabel} ordered numbered", OrderedListIcon);
                yield return new("listItem:task", s.TaskList, $"{type.SlashLabel} task todo checklist checkbox", TaskListIcon);
            }
            else if (ReferenceEquals(type, BitBlockTypes.Quote))
            {
                yield return new("quote", s.Quote, words, type.Icon);
            }
            else if (ReferenceEquals(type, BitBlockTypes.Code))
            {
                yield return new("code", s.Code, words, type.Icon);
            }
            else if (ReferenceEquals(type, BitBlockTypes.Image))
            {
                yield return new("image", s.Image, words, type.Icon);
            }
            else if (ReferenceEquals(type, BitBlockTypes.Divider))
            {
                yield return new("divider", s.Divider, words, type.Icon);
            }
            else if (type.SlashLabel is { Length: > 0 } label)
            {
                yield return new(type.Name, label, words, type.Icon);
            }
        }
    }

    // Each keystroke hands the menu a new list, which moves its highlight back to the top. The label is matched first,
    // then the type's own words, so a type is found by the word people know it by too ("hr", "todo").
    private void OnSlashFilterInput(string filter)
    {
        _slashFilter = filter;
        var term = filter.Trim();
        _slashItems = term.Length == 0
            ? _slashAll
            : [.. _slashAll.Where(i => i.Label.Contains(term, StringComparison.OrdinalIgnoreCase)
                                    || i.Keywords.Contains(term, StringComparison.OrdinalIgnoreCase))];
    }

    // Escape in the filter box: back to the text, right after the slash, which stays.
    private void OnSlashClose()
    {
        var id = _slashFor;
        var at = _slashAt;
        CloseSlash();

        if (id is not null && Find(id) is not null)
        {
            _caret = new(id, at + 1);
            _needsSync = true;
        }
    }

    private void CloseSlash()
    {
        _slashOpen = false;
        _slashFor = null;
        _slashWithout = null;
        _slashFilter = "";
        _slashAll = [];
        _slashItems = [];
        _focusSlash = false;
    }

    private async Task PickSlashAsync(SlashItem item)
    {
        if (Editable is false || _slashOpen is false || _slashFor is not { } id) return;

        var without = _slashWithout;
        var at = _slashAt;
        CloseSlash();

        if (Find(id) is null) return;

        var (type, props) = BitBlockEditing.ParseTarget(item.Target);

        _history.Commit();
        var (edit, atom) = BitBlockEditing.Slash(_doc.Blocks, _registry, id, without, at, type, props);
        _doc = new BitBlockDocument(BitBlockEditing.WithTail(edit.Blocks, _registry));
        foreach (var rewritten in edit.Rewritten) Bump(rewritten);
        _caret = edit.Caret;
        _needsSync = true;
        _history.Record(new(_doc, edit.Caret));

        if (atom is null)
        {
            if (Find(id) is { } turned) Announce(string.Format(ActiveStrings.TurnedInto, TypeLabel(turned)));
        }
        else
        {
            Announce(string.Format(ActiveStrings.Inserted, TypeLabel(atom)));

            // An image is nothing until it has an address: the panel asks for one, and gives the caret back after it.
            if (IsBuiltInImage(atom)) OpenImagePanel(atom.Id, edit.Caret);
        }

        await PublishAsync();
    }

    // Moves the focus into the filter box on the render that opened the menu. The script has already put it there as the
    // menu appeared (with what was typed meanwhile); this also has the box keep the arrows and Enter from the browser.
    private async Task FocusSlashAsync()
    {
        if (_focusSlash is false || _slashMenu is null) return;

        _focusSlash = false;
        await _slashMenu.FocusAsync();
    }
}
