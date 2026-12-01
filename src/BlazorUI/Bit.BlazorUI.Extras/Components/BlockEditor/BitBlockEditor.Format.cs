namespace Bit.BlazorUI;

// Inline formatting (BL-49 §7): the marks of the vocabulary, links, the toolbar shown over selected text and the link
// panel. The script runs every command on the selection of a text host, with the RichTextEditor's marks engine, and
// reports the text as a step of the history; .NET shows the toolbar where the script says the selection is.
public partial class BitBlockEditor
{
    // The toolbar's height and a gap: it sits this far above the selection, or below it when that is near the top.
    private const double ToolbarOffset = 44;
    private const double PopupGap = 8;

    // What the script last reported of the selection: whether the toolbar is shown, the marks on the selection, the
    // address of its link, and where it is in the root.
    private bool _toolbarShown;
    private HashSet<string> _selectionMarks = new(StringComparer.Ordinal);
    private string? _selectionHref;
    private double _selectionTop;
    private double _selectionLeft;
    private double _selectionBottom;

    private bool _linkOpen;
    private string _linkUrl = "";
    private string? _linkHref;
    private bool _linkInvalid;
    private double _linkTop;
    private double _linkLeft;
    private bool _focusLink;
    private ElementReference _linkInputRef = default!;



    /// <summary>
    /// Called by the script when what the toolbar shows changes: whether a non-empty selection of formatted text is there,
    /// the marks on it (by the script's names, separated by commas), the address of its link, and where it is, in pixels
    /// from the top-left corner of the root.
    /// </summary>
    [JSInvokable("OnSelection")]
    public Task _OnSelection(bool visible, string? marks, string? href, double top, double left, double bottom)
    {
        if (IsDisposing) return Task.CompletedTask;

        _toolbarShown = visible;
        _selectionMarks = new((marks ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        _selectionHref = href;
        _selectionTop = top;
        _selectionLeft = left;
        _selectionBottom = bottom;

        StateHasChanged();
        return Task.CompletedTask;
    }

    /// <summary>Called by the script when the focus leaves the editor from the link panel, which closes with it.</summary>
    [JSInvokable("OnLinkDismissed")]
    public Task _OnLinkDismissed()
    {
        if (IsDisposing || _linkOpen is false) return Task.CompletedTask;

        _linkOpen = false;
        StateHasChanged();
        return Task.CompletedTask;
    }

    /// <summary>Called by the script for Ctrl+K: the address of the link the selection is in, and where the selection is.</summary>
    [JSInvokable("OnLinkRequested")]
    public Task _OnLinkRequested(string? href, double top, double left, double bottom)
    {
        if (IsDisposing || Editable is false) return Task.CompletedTask;

        OpenLinkPanel(href, left, bottom);
        StateHasChanged();
        return Task.CompletedTask;
    }



    // The script's name of an inline command, or null for a command that is not one.
    private static string? FormatName(BitBlockEditorCommand command) => command switch
    {
        BitBlockEditorCommand.Bold => "bold",
        BitBlockEditorCommand.Italic => "italic",
        BitBlockEditorCommand.Underline => "underline",
        BitBlockEditorCommand.StrikeThrough => "strikeThrough",
        BitBlockEditorCommand.InlineCode => "inlineCode",
        BitBlockEditorCommand.Subscript => "subscript",
        BitBlockEditorCommand.Superscript => "superscript",
        BitBlockEditorCommand.Highlight => "highlight",
        BitBlockEditorCommand.CreateLink => "link",
        BitBlockEditorCommand.Unlink => "unlink",
        BitBlockEditorCommand.RemoveFormat => "removeFormat",
        _ => null
    };

    // Runs an inline command. Returns false for a command that is not one.
    private async Task<bool> ExecuteFormatAsync(BitBlockEditorCommand command, string? value)
    {
        if (FormatName(command) is not { } name) return false;

        if (command == BitBlockEditorCommand.CreateLink)
        {
            if (value is null)
            {
                OpenLinkPanel(_selectionHref, _selectionLeft, _selectionBottom);
                StateHasChanged();
                return true;
            }

            if (LinkAddress(value) is not { } href) return true;
            value = href;
        }

        await FormatAsync(name, value);
        return true;
    }

    private async Task FormatAsync(string name, string? value)
    {
        try
        {
            await _js.BitBlockEditorFormat(_docRef, name, value);
        }
        catch (JSDisconnectedException) { } // the circuit dropped; nothing to format
    }

    // The address a link is made with: one typed without its scheme is taken as https (or mailto for an email address),
    // and null for one the editor would not keep.
    private static string? LinkAddress(string value)
    {
        var url = BitRichTextEditor.NormalizeLinkUrl(value.Trim());
        return url.Length is > 0 and <= 2048 && BitRichTextEditor.IsAcceptableLinkUrl(url) ? url : null;
    }

    private bool ToolbarShown => _toolbarShown && _linkOpen is false && _menuOpen is false && _slashOpen is false && _imageFor is null && Editable && Selecting is false;

    private bool HasMark(string name) => _selectionMarks.Contains(name);

    private string ToolbarStyle
    {
        get
        {
            var top = _selectionTop >= ToolbarOffset ? _selectionTop - ToolbarOffset : _selectionBottom + PopupGap;
            return FormattableString.Invariant($"top:{top:0.##}px;left:{Math.Max(0, _selectionLeft):0.##}px;{Styles?.Toolbar}");
        }
    }

    private string LinkPanelStyle
        => FormattableString.Invariant($"top:{_linkTop:0.##}px;left:{_linkLeft:0.##}px;{Styles?.LinkPanel}");

    private string LinkErrorId => $"{_Id}-lnk-err";

    private void OpenLinkPanel(string? href, double left, double bottom)
    {
        _linkOpen = true;
        _linkHref = href;
        _linkUrl = href ?? "";
        _linkInvalid = false;
        _linkTop = bottom + PopupGap;
        _linkLeft = Math.Max(0, left);
        _focusLink = true;
    }

    private async Task ApplyLinkAsync()
    {
        if (Editable is false) return;

        if (LinkAddress(_linkUrl) is not { } href)
        {
            _linkInvalid = true;
            return;
        }

        _linkOpen = false;
        await FormatAsync("link", href);
    }

    private async Task RemoveLinkAsync()
    {
        if (Editable is false) return;

        _linkOpen = false;
        await FormatAsync("unlink", null);
    }

    private async Task CloseLinkAsync()
    {
        _linkOpen = false;

        try
        {
            await _js.BitBlockEditorRestore(_docRef);
        }
        catch (JSDisconnectedException) { } // the circuit dropped; nothing to put the focus back in
    }

    private async Task OnLinkPanelKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape") await CloseLinkAsync();
    }

    private async Task OnLinkInputKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter") await ApplyLinkAsync();
    }

    private async Task FocusLinkInputAsync()
    {
        if (_focusLink is false || _linkOpen is false) return;

        _focusLink = false;
        try
        {
            await _linkInputRef.FocusAsync();
        }
        catch (JSDisconnectedException) { } // the circuit dropped; nothing to focus
    }

    // A host shows underline as <u>, which is the tag the marks engine reads and writes for it; the model holds it as
    // <ins>. The canonical text holds those tags only as tags (a < in its text is escaped), so they are swapped as text.
    private static string HostText(BitBlock block, BitBlockKind kind)
        => kind == BitBlockKind.Text && block.Text.Contains("<ins>", StringComparison.Ordinal)
            ? block.Text.Replace("<ins>", "<u>", StringComparison.Ordinal).Replace("</ins>", "</u>", StringComparison.Ordinal)
            : block.Text;
}
