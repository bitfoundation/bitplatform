using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// BitBlockEditor edits a document of typed blocks - paragraphs, headings, list items, quotes, code, dividers, images and
/// an app's own types - bound to a <see cref="BitBlockDocument"/> the app can read, build and store, and convert to and
/// from JSON, HTML and Markdown. Each block's text is edited in place by the browser; the structure (Enter splits a
/// block, Backspace joins two, Markdown shortcuts turn one into another type), the inline formatting (a toolbar over
/// selected text, the shortcuts, links), whole blocks (selecting them, the block menu, nesting with Tab, moving with
/// Alt+Shift and the arrows, or dragging them by their handles), the slash menu that inserts blocks, images (an address,
/// an upload, a paste or a drop of a file) and the undo history are the editor's.
/// </summary>
/// <remarks>
/// Blazor renders the blocks and the editor's script owns the text inside each one (BL-49 §5): an app's atom type is a
/// real Blazor view (<see cref="BitBlockType.View"/>), and the text of every block reaches .NET as the inline HTML of
/// the model's vocabulary, sanitized.
/// </remarks>
public partial class BitBlockEditor : BitInputBase<BitBlockDocument?>
{
    private const string ParagraphType = "paragraph";

    private BitBlockDocument _doc = BitBlockDocument.Empty;
    private Dictionary<string, BitBlockType> _registry = BitBlockTypes.Resolve(null);
    // The types _registry was resolved from, as they were then: the app, or a BitParams, can change its list in place.
    private BitBlockType[] _resolvedTypes = [];
    private bool _typesResolved;
    private BitBlockEditorHistory _history = new(new(BitBlockDocument.Empty, null));
    // What each text host was last written with, so the script knows when .NET rewrote a block's text: the epoch moves
    // when the whole document is replaced, and a block's own count when an edit rewrote its text.
    private readonly Dictionary<string, int> _revs = new(StringComparer.Ordinal);
    private int _epoch;
    // The markup a text host is first rendered with, kept for as long as the block is there: the script owns the
    // host's content once it runs, so Blazor must never render different children into it.
    private readonly Dictionary<string, MarkupString> _seeds = new(StringComparer.Ordinal);
    private BitBlockCaret? _caret;
    private bool _needsSync;
    private bool _internalValueChange;
    private bool _valueChanged;
    private string? _announcement;
    private bool _announceToggle;
    private ElementReference _docRef = default!;
    private DotNetObjectReference<BitBlockEditor>? _dotnetObj;
    // The position of every block in document order, and how many there are, for the names of the text hosts.
    private readonly Dictionary<string, int> _positions = new(StringComparer.Ordinal);
    // How deep each block is: 1 at the top, 2 for a child of a block at the top.
    private readonly Dictionary<string, int> _levels = new(StringComparer.Ordinal);
    // The document the two above were counted for.
    private BitBlockDocument? _countedDoc;
    // What the blocks were last drawn from, and its version, which the gate around them renders on (UpdateBlocksKey).
    private BlocksKey _blocksKey;
    private long _blocksVersion;
    private RenderFragment? _blocksGate;
    private RenderFragment? _blocksContent;
    // Move whenever a block's text is written again, and with every parameters pass but the echo of a report.
    private int _revsVersion;
    private int _parametersVersion;
    // Whether a registered type draws its blocks with a view of the app's (the built-in types draw their own).
    private bool _hasViews;
    // What a form posts for the editor, and the document it was written from (FieldValue).
    private BitBlockDocument? _fieldDoc;
    private string? _fieldValue;
    // Whether the live region of the error is on the page (see OnParametersSetAsync).
    private bool _hasLiveRegion;



    public BitBlockEditor()
    {
        // The text hosts are uncontrolled (the script owns their content to keep the caret), so a Value set from outside
        // has to be written into them; the one the editor reports itself is already there.
        OnValueChanged += (_, _) =>
        {
            // What the editor reports itself is the document it holds; anything else - a parent replacing the value in
            // its ValueChanged handler, say - is a change from outside even while the report is going on.
            if (_internalValueChange is false || Value is null || (ReferenceEquals(Value, _doc) is false && Value.Equals(_doc) is false))
            {
                _valueChanged = true;
            }
        };
    }



    [Inject] private IJSRuntime _js { get; set; } = default!;



    /// <summary>
    /// The default values of the parameters of the editor, cascaded through a <see cref="BitParams"/>. A value set
    /// on the editor itself wins over it.
    /// </summary>
    [CascadingParameter(Name = BitBlockEditorParams.ParamName)]
    public BitBlockEditorParams? CascadingParameters { get; set; }



    /// <summary>
    /// The app's own block types, added to the built-in ones (<see cref="BitBlockTypes"/>). A type named as a built-in
    /// replaces it.
    /// </summary>
    [Parameter] public IEnumerable<BitBlockType>? BlockTypes { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the editor.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitBlockEditorClassStyles? Classes { get; set; }

    /// <summary>
    /// The message shown under the editor when its content was rejected, which turns a red frame into something the
    /// reader can act on. Setting it marks the editor invalid on its own - the same look and aria-invalid that
    /// <see cref="Invalid"/> gives it - describes the editor by it and announces it once as it appears.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about (a server response, a rule spanning two fields). An
    /// editor inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder] public string? ErrorMessage { get; set; }

    /// <summary>
    /// Marks the document as invalid, which gives a rejection by something other than the cascading EditContext - a
    /// server, a rule of the app - the same error border and aria-invalid a failing data annotation gives it. An
    /// editor failing its own field validation stays invalid regardless of this parameter.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Invalid { get; set; }

    /// <summary>
    /// The label shown above the editor, which names it for screen readers. Without one, the editor is named by the
    /// Document string.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// The text shown in an empty document's first block, until something is typed into it.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the editor, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it. The editor references them through its
    /// aria-describedby attribute, so they are read out whenever it is entered.
    /// </summary>
    /// <remarks>
    /// An <see cref="ErrorMessage"/> of the app's own wins the place while it is set. Unlike an ErrorMessage, the
    /// messages are not announced through a live region: a submit validates every field of the form at once, and a
    /// message from each of them read out in a row would bury the form under its own errors - the field that takes
    /// the focus says what is wrong with it. An editor that validates nothing
    /// (<see cref="BitInputBase{TValue}.NoValidate"/>) or is bound to nothing shows none.
    /// </remarks>
    [Parameter] public bool ShowValidationMessage { get; set; }

    /// <summary>
    /// The words of the editor that screen readers read out, in English by default.
    /// </summary>
    [Parameter] public BitBlockEditorStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the editor.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitBlockEditorClassStyles? Styles { get; set; }



    /// <summary>Whether there is a change to take back.</summary>
    public bool CanUndo => _history.CanUndo;

    /// <summary>Whether there is a change taken back to put back.</summary>
    public bool CanRedo => _history.CanRedo;

    /// <summary>
    /// The document the editor shows: the bound value as the editor holds it (every formatted text in the vocabulary's
    /// canonical form), with any change not yet reported to the binding.
    /// </summary>
    public BitBlockDocument Document => _doc;

    /// <summary>Takes back the last change.</summary>
    public async Task UndoAsync()
    {
        if (IsRendered is false) return;

        await FlushAsync();
        await ShowAsync(_history.Undo());
    }

    /// <summary>Puts back the last change taken back.</summary>
    public async Task RedoAsync()
    {
        if (IsRendered is false) return;

        await FlushAsync();
        await ShowAsync(_history.Redo());
    }

    /// <summary>
    /// Runs a command on the block that holds the caret, or the last one that held it; with none, a command that needs a
    /// block runs on the document's last one.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <param name="value">What the command takes: the type for <see cref="BitBlockEditorCommand.TurnInto"/> and
    /// <see cref="BitBlockEditorCommand.InsertBlock"/>, the address for <see cref="BitBlockEditorCommand.CreateLink"/>.</param>
    public async Task ExecuteCommandAsync(BitBlockEditorCommand command, string? value = null)
    {
        if (IsRendered is false || IsDisposing || Editable is false) return;

        switch (command)
        {
            case BitBlockEditorCommand.Undo:
                await UndoAsync();
                return;

            case BitBlockEditorCommand.Redo:
                await RedoAsync();
                return;
        }

        if (Selecting && await ExecuteOnSelectionAsync(command, value)) return;

        if (await ExecuteFormatAsync(command, value)) return;

        var epoch = _epoch;
        var (id, offset, html) = await ReadCaretAsync();
        // The document was replaced while the caret was read: the text read is the old document's.
        if (epoch != _epoch) html = null;
        id ??= _doc.Blocks.Count > 0 ? _doc.Blocks[^1].Id : null;
        if (id is null) return;

        switch (command)
        {
            case BitBlockEditorCommand.TurnInto:
                {
                    var (type, props) = BitBlockEditing.ParseTarget(value ?? ParagraphType);
                    await ApplyAsync(id, html, offset, blocks => BitBlockEditing.TurnInto(blocks, _registry, id, type, props, null), announce: true);
                    break;
                }

            case BitBlockEditorCommand.InsertBlock:
                {
                    var (type, props) = BitBlockEditing.ParseTarget(value ?? ParagraphType);
                    var block = new BitBlock { Type = type, Props = props! };
                    await ApplyAsync(id, html, offset, blocks =>
                    {
                        var inserted = BitBlockEditing.Insert(blocks, id, block);
                        // An atom has no text for the caret, so a paragraph follows it to type on in.
                        return KindOf(type) == BitBlockKind.Atom
                            ? BitBlockEditing.Insert(inserted.Blocks, block.Id, new BitBlock { Type = ParagraphType })
                            : inserted;
                    });
                    break;
                }

            default:
                if (BlockCommandName(command) is { } name) await BlockEditAsync(name, id, html, offset);
                break;
        }
    }

    /// <summary>Puts the focus in the block that last held it, or the first block.</summary>
    public override ValueTask FocusAsync() => FocusAsync(false);

    /// <summary>Puts the focus in the block that last held it, or the first block.</summary>
    public override async ValueTask FocusAsync(bool preventScroll)
    {
        if (IsRendered is false) return;

        try
        {
            await _js.BitBlockEditorFocus(_docRef, preventScroll);
        }
        catch (JSDisconnectedException) { } // the circuit dropped; nothing to focus
    }



    /// <summary>
    /// Called by the script as a block's text changes: debounced while a run of typing goes on, and at once with
    /// <paramref name="commit"/> set when the run ends (a word, a pause, another kind of input), which makes it a step of
    /// the history.
    /// </summary>
    [JSInvokable("OnText")]
    public async Task _OnText(string id, string? html, int offset, bool commit)
    {
        if (IsDisposing) return;

        var changed = SetText(id, html, offset);

        if (commit) _history.Commit();

        if (changed) await PublishAsync();
    }

    /// <summary>
    /// Called by the script as the form around the editor is submitted, once it has reported the last of the typing.
    /// Returns what the form posts for the editor.
    /// </summary>
    [JSInvokable("OnSubmit")]
    public string? _OnSubmit()
    {
        if (IsDisposing) return null;

        // The script writes the answer into the field itself, so the field is rendered with it as well.
        StateHasChanged();

        return FieldValue;
    }

    /// <summary>
    /// Called by the script for Enter: the text the block held and the caret in it as Enter was pressed (any selection
    /// still in it), which undoing the split gives back, and the text before and after the caret once the selection is
    /// taken out, the first already in the block.
    /// </summary>
    [JSInvokable("OnSplit")]
    public async Task _OnSplit(string id, string? html, int offset, string? before, string? after)
    {
        if (IsDisposing) return;

        await ApplyAsync(id, html, offset, blocks => BitBlockEditing.Split(blocks, _registry, id, before, after));
    }

    /// <summary>Called by the script for Backspace at the start of a block.</summary>
    [JSInvokable("OnMergeBackward")]
    public async Task _OnMergeBackward(string id, string? html)
    {
        if (IsDisposing) return;

        var type = Find(id)?.Type;
        await ApplyAsync(id, html, 0, blocks => BitBlockEditing.MergeBackward(blocks, _registry, id),
                         announce: type is "heading" or "quote" or "listItem");
    }

    /// <summary>Called by the script for Delete at the end of a block.</summary>
    [JSInvokable("OnMergeForward")]
    public async Task _OnMergeForward(string id, string? html, int offset)
    {
        if (IsDisposing) return;

        await ApplyAsync(id, html, offset, blocks => BitBlockEditing.MergeForward(blocks, _registry, id));
    }

    /// <summary>
    /// Called by the script for a Markdown shortcut typed at the start of a paragraph (<c># </c>, <c>- </c>, <c>1. </c>,
    /// <c>[] </c>, <c>&gt; </c>, <c>```</c>, <c>---</c>): the text with the shortcut, the type it turns the block into, and
    /// the text after it, which the block keeps.
    /// </summary>
    [JSInvokable("OnRule")]
    public async Task _OnRule(string id, string? html, int offset, string target, string? rest)
    {
        if (IsDisposing) return;

        var (type, props) = BitBlockEditing.ParseTarget(target);
        await ApplyAsync(id, html, offset, blocks => BitBlockEditing.TurnInto(blocks, _registry, id, type, props, rest ?? ""), announce: true);
    }

    /// <summary>
    /// Called by the script for a paste of more than one line of text, or of HTML: the text the block held and the caret
    /// in it as the paste came (any selection still in it), which undoing the paste gives back, the text before and after
    /// the caret once the selection is taken out, and what the clipboard held.
    /// </summary>
    [JSInvokable("OnPaste")]
    public async Task _OnPaste(string id, string? html, int offset, string? before, string? after, string? clipboardHtml, string? text)
    {
        if (IsDisposing) return;

        IReadOnlyList<BitBlock> pasted = clipboardHtml is { Length: > 0 } ? BitBlockDocument.FromHtml(clipboardHtml).Blocks : [];
        if (pasted.Count == 0 && text is { Length: > 0 }) pasted = BitBlockDocument.FromMarkdown(text).Blocks;

        await ApplyAsync(id, html, offset, blocks => BitBlockEditing.Paste(blocks, _registry, id, before, after, pasted));
    }

    /// <summary>Called by the script to leave a code block from its end (Enter on two empty lines, or Ctrl+Enter).</summary>
    [JSInvokable("OnExitCode")]
    public async Task _OnExitCode(string id, string? text)
    {
        if (IsDisposing) return;

        await ApplyAsync(id, text, (text ?? "").Length, blocks => BitBlockEditing.ExitCode(blocks, _registry, id, text));
    }

    /// <summary>Called by the script for Ctrl+Z and the browser's own undo, with the text of the block being typed in.</summary>
    [JSInvokable("OnUndo")]
    public async Task _OnUndo(string? id, string? html, int offset)
    {
        if (IsDisposing) return;

        if (id is not null) SetText(id, html, offset);
        await ShowAsync(_history.Undo());
    }

    /// <summary>Called by the script for Ctrl+Y, Ctrl+Shift+Z and the browser's own redo.</summary>
    [JSInvokable("OnRedo")]
    public async Task _OnRedo(string? id, string? html, int offset)
    {
        if (IsDisposing) return;

        if (id is not null) SetText(id, html, offset);
        await ShowAsync(_history.Redo());
    }



    protected override string RootElementClass => "bit-bke";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
    }

    protected override void OnInitialized()
    {
        // The document is prepared below with the block types, which a BitParams may fill in.
        CascadingParameters?.UpdateParameters(this);

        SetDefaultValue();

        ResolveTypes();
        Show(Prepare(Value));
        _history.Reset(new(_doc, null));
        _valueChanged = false;

        base.OnInitialized();
    }

    protected override void OnParametersSet()
    {
        CascadingParameters?.UpdateParameters(this);

        base.OnParametersSet();
    }

    protected override async Task OnParametersSetAsync()
    {
        // The live region of the error is only rendered for an editor whose ErrorMessage is written at all, even as a null for
        // now. Once there it stays, since it has to be on the page before the text meant to be announced out of it.
        _hasLiveRegion |= HasNotBeenSet(nameof(ErrorMessage)) is false || ErrorMessage.HasValue();

        if (ResolveTypes() is { } previous) Reprepare(previous);

        // Typing reports the document through the binding, and a parent bound to it renders and hands it back: that pass
        // draws no block again (the gate's key still reads the parameters the blocks are drawn from). Any other pass does,
        // and so does that one while an app's type has a view, which may read what its page changed for the report.
        if (_internalValueChange is false || ReferenceEquals(Value, _doc) is false || _hasViews) _parametersVersion++;

        if (_valueChanged)
        {
            _valueChanged = false;

            var doc = Prepare(Value);
            if (doc.Equals(_doc) is false)
            {
                // Every host is written again: the document was replaced from outside.
                _epoch++;
                _revs.Clear();
                _revsVersion++;
                Show(doc);
                _caret = null;
                ForgetSelection();
                ForgetDrag();
                CloseSlash();
                CloseImagePanel(restoreFocus: false);
                _needsSync = true;

                var state = new BitBlockEditorHistoryState(_doc, null);
                if (_history.Touched)
                {
                    _history.Record(state);
                }
                else
                {
                    _history.Reset(state);
                }
            }
        }

        await base.OnParametersSetAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            _dotnetObj = DotNetObjectReference.Create(this);
            await _js.BitBlockEditorSetup(_docRef, _dotnetObj);
        }

        await FocusLinkInputAsync();
        await FocusSlashAsync();
        await FocusImagePanelAsync();

        if (firstRender is false && _needsSync is false) return;

        _needsSync = false;
        var caret = _caret;
        _caret = null;
        var focus = _focusTarget;
        _focusTarget = null;
        PruneSeeds();

        try
        {
            await _js.BitBlockEditorSync(_docRef, caret?.Id, caret?.Offset ?? 0, focus);
        }
        catch (JSDisconnectedException) { } // the circuit dropped; the page goes with it
    }

    // The document's JSON form, which is what a form posts for the editor (its Name) and what it reads back. A document
    // nested past what the JSON form holds has none, and posts nothing rather than throwing out of the render.
    protected override string? FormatValueAsString(BitBlockDocument? value)
    {
        try
        {
            return value?.ToJson();
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    // The value as a form posts it, written once for each document, which is never changed in place.
    private string? FieldValue
    {
        get
        {
            if (ReferenceEquals(_fieldDoc, CurrentValue) is false)
            {
                _fieldDoc = CurrentValue;
                _fieldValue = FormatValueAsString(CurrentValue);
            }

            return _fieldValue;
        }
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out BitBlockDocument? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        try
        {
            result = BitBlockDocument.FromJson(value, BlockTypes);
            parsingErrorMessage = null;
            return true;
        }
        catch (System.Text.Json.JsonException e)
        {
            result = null;
            parsingErrorMessage = e.Message;
            return false;
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // The script's listeners still call back through the reference until they are removed.
        await _dotnetObj.DisposeAfterAsync(async () =>
        {
            await _js.BitBlockEditorDispose(_docRef);
        });

        await base.DisposeAsync(disposing);
    }



    private BitBlockEditorStrings ActiveStrings => Strings ?? _defaultStrings;

    private static readonly BitBlockEditorStrings _defaultStrings = new();

    private bool Editable => Disabled is false && ReadOnly is false;

    private string? LabelId => Label is null ? null : $"{_Id}-lbl";

    // Returns the registry in use before, when the types changed from ones already resolved.
    private Dictionary<string, BitBlockType>? ResolveTypes()
    {
        BitBlockType[] types = [.. BlockTypes ?? []];
        if (_typesResolved && types.AsSpan().SequenceEqual(_resolvedTypes)) return null;

        var previous = _typesResolved ? _registry : null;
        _typesResolved = true;
        _resolvedTypes = types;
        _registry = BitBlockTypes.Resolve(types);
        _hasViews = _registry.Values.Any(type => type.View is not null);
        return previous;
    }

    // The block types changed: a block of a type now known as formatted text is put into the vocabulary before it is
    // ever rendered as markup, and every host whose text or kind changed is written again. A seed already rendered is
    // kept (Blazor must never render other children into a host the script owns); a host rendered for the first time
    // is seeded from the prepared text.
    private void Reprepare(Dictionary<string, BitBlockType> previous)
    {
        static BitBlockKind Kind(Dictionary<string, BitBlockType> registry, string type)
            => registry.TryGetValue(type, out var t) ? t.Kind : BitBlockKind.Atom;

        var before = BitBlockEditing.Flatten(_doc.Blocks).ToDictionary(b => b.Id, StringComparer.Ordinal);
        var doc = Prepare(_doc);
        var rewritten = false;

        foreach (var block in BitBlockEditing.Flatten(doc.Blocks))
        {
            if (before.TryGetValue(block.Id, out var old) is false) continue;
            if (old.Text == block.Text && Kind(previous, old.Type) == KindOf(block.Type)) continue;

            Bump(block.Id);
            rewritten = true;
        }

        if (rewritten is false && ReferenceEquals(doc, _doc)) return;

        _doc = doc;
        _needsSync = true;
    }

    private BitBlockKind KindOf(string type) => _registry.TryGetValue(type, out var t) ? t.Kind : BitBlockKind.Atom;

    private BitBlock? Find(string id) => BitBlockEditing.Find(_doc.Blocks, id);

    // The document as the editor shows it: every formatted text in the vocabulary, and a paragraph to type in at the end
    // when the document has none (it is empty, or ends with a block that holds no text).
    private BitBlockDocument Prepare(BitBlockDocument? value)
    {
        var blocks = value?.Blocks ?? [];
        var normalized = Normalize(blocks);

        var last = normalized.Count > 0 ? normalized[^1] : null;
        if (last is null || KindOf(last.Type) == BitBlockKind.Atom || _registry.ContainsKey(last.Type) is false)
        {
            normalized = [.. normalized, new BitBlock { Type = ParagraphType }];
        }

        return ReferenceEquals(normalized, blocks) && value is not null ? value : new BitBlockDocument(normalized);
    }

    private IReadOnlyList<BitBlock> Normalize(IReadOnlyList<BitBlock> blocks)
    {
        List<BitBlock>? result = null;
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            var text = KindOf(block.Type) == BitBlockKind.Text && _registry.ContainsKey(block.Type)
                ? BitBlockInline.Normalize(block.Text)
                : block.Text;
            var children = Normalize(block.Children);

            if (text != block.Text || ReferenceEquals(children, block.Children) is false)
            {
                result ??= [.. blocks.Take(i)];
                result.Add(block with { Text = text, Children = children });
            }
            else
            {
                result?.Add(block);
            }
        }

        return result ?? blocks;
    }

    private void Show(BitBlockDocument doc)
    {
        _doc = doc;
    }

    // Sets a block's text as its host reported it, and follows it in the history. Returns whether it changed.
    private bool SetText(string id, string? html, int offset)
    {
        var blocks = BitBlockEditing.SetText(_doc.Blocks, _registry, id, html);
        var changed = ReferenceEquals(blocks, _doc.Blocks) is false;
        if (changed)
        {
            var doc = new BitBlockDocument(blocks);

            // The script holds the text typed into its host, so the blocks drawn and counted for the document before it
            // still stand for this one: typing draws none of them again (UpdateBlocksKey).
            if (ReferenceEquals(_blocksKey.Doc, _doc)) _blocksKey = _blocksKey with { Doc = doc };
            if (ReferenceEquals(_countedDoc, _doc)) _countedDoc = doc;

            _doc = doc;
        }

        _history.Capture(new(_doc, new(id, offset)));
        return changed;
    }

    // Runs a structure edit as one step of the history: the text the block's host holds is a step of its own first, so
    // undoing the edit gives back exactly what was typed.
    private async Task ApplyAsync(string id, string? html, int offset, Func<IReadOnlyList<BitBlock>, BitBlockEdit> edit, bool announce = false)
    {
        if (html is not null) SetText(id, html, offset);
        else _history.Capture(new(_doc, new(id, offset)));
        _history.Commit();

        var result = edit(_doc.Blocks);
        if (ReferenceEquals(result.Blocks, _doc.Blocks) is false) _doc = new BitBlockDocument(result.Blocks);

        foreach (var rewritten in result.Rewritten) Bump(rewritten);

        _caret = result.Caret;
        _needsSync = true;
        _history.Record(new(_doc, result.Caret));

        if (announce && Find(id) is { } turned)
        {
            Announce(string.Format(ActiveStrings.TurnedInto, TypeLabel(turned)));
        }

        StateHasChanged();
        await PublishAsync();
    }

    // Shows a state of the history: the blocks whose text it changes are written into their hosts again.
    private async Task ShowAsync(BitBlockEditorHistoryState? state)
    {
        if (state is null) return;

        var before = BitBlockEditing.Flatten(_doc.Blocks).ToDictionary(b => b.Id, StringComparer.Ordinal);
        foreach (var block in BitBlockEditing.Flatten(state.Document.Blocks))
        {
            if (before.TryGetValue(block.Id, out var old) && (old.Text != block.Text || old.Type != block.Type)) Bump(block.Id);
        }

        _doc = state.Document;
        _caret = state.Caret;
        ForgetSelection();
        ForgetDrag();
        CloseSlash();
        CloseImagePanel(restoreFocus: false);
        _needsSync = true;

        StateHasChanged();
        await PublishAsync();
    }

    private async Task PublishAsync()
    {
        // What went wrong with an image is old news once the document changes again; typing, which renders nothing
        // otherwise, renders it away.
        if (_error is not null)
        {
            _error = null;
            StateHasChanged();
        }
        _internalValueChange = true;
        try
        {
            await SetCurrentValueAsync(_doc);
        }
        finally
        {
            _internalValueChange = false;
        }

        // Typing renders nothing of its own, and the field a form posts has to follow it.
        if (Name.HasValue()) StateHasChanged();
    }

    // Reads the caret off the script, with the text of its block, which is taken in as typed before a command runs.
    private async Task<(string? Id, int Offset, string? Html)> ReadCaretAsync()
    {
        try
        {
            var caret = await _js.BitBlockEditorCaret(_docRef);
            if (caret is not [var id, var offset, var html]) return (null, 0, null);

            return (id, int.TryParse(offset, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at) ? at : 0, html);
        }
        catch (JSDisconnectedException)
        {
            return (null, 0, null);
        }
    }

    // Takes in what was typed but not yet reported, before an undo or a redo asked for from .NET.
    private async Task FlushAsync()
    {
        var epoch = _epoch;
        var (id, offset, html) = await ReadCaretAsync();
        if (epoch == _epoch && id is not null && html is not null && Find(id) is not null) SetText(id, html, offset);
    }

    private async Task ToggleCheckedAsync(string id, bool done)
    {
        if (Editable is false) return;

        await ApplyAsync(id, null, 0, blocks =>
            BitBlockEdit.None(BitBlockEditing.SetProp(blocks, id, "checked", done ? "true" : null), null));
    }

    private Task UpdateBlockAsync(BitBlock block)
    {
        if (Editable is false || IsDisposing) return Task.CompletedTask;

        // The view's block is put into the vocabulary as every block is: an atom keeps what it holds.
        var normalized = Normalize([block])[0];
        return ApplyAsync(block.Id, null, 0, blocks => BitBlockEdit.None(BitBlockEditing.ReplaceBlock(blocks, normalized), null));
    }

    private void Bump(string id)
    {
        _revs[id] = _revs.TryGetValue(id, out var rev) ? rev + 1 : 1;
        _revsVersion++;
    }

    private string Rev(string id)
        => FormattableString.Invariant($"{_epoch}.{(_revs.TryGetValue(id, out var rev) ? rev : 0)}");

    private MarkupString Seed(BitBlock block, BitBlockKind kind)
    {
        if (_seeds.TryGetValue(block.Id, out var seed)) return seed;

        seed = new(kind == BitBlockKind.Text ? HostText(block, kind) : BitBlockInline.Encode(block.Text));
        _seeds[block.Id] = seed;
        return seed;
    }

    private void PruneSeeds()
    {
        if (_seeds.Count <= _positions.Count) return;

        foreach (var id in _seeds.Keys.Where(id => _positions.ContainsKey(id) is false).ToList()) _seeds.Remove(id);
    }

    private void Announce(string text)
    {
        _announceToggle = _announceToggle is false;
        // A live region announces a change, so the same words twice in a row differ by a trailing space.
        _announcement = _announceToggle ? text : text + " ";
    }

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is one: a field that
    // says what is wrong with its value is a field saying the value is wrong.
    protected override bool HasError => Invalid || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app has
    // no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && ErrorMessage.HasNoValue() ? FieldValidationMessage : null;

    // Whether the error line under the editor is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => ErrorMessage.HasValue() || ShownValidationMessage is not null;

    private string ErrorMessageId => $"{_Id}-erm";

    // Before each render: the blocks are counted once per document, and the gate around them moves on when anything
    // they are drawn from changed - the document, a host's text written again, the selected blocks and the block menu on
    // them (its handle says so), the block dragged, a parameter they read, or a parameters pass but an echo.
    private void UpdateBlocksKey()
    {
        if (ReferenceEquals(_countedDoc, _doc) is false)
        {
            CountBlocks();
            _countedDoc = _doc;
        }

        var key = new BlocksKey(_doc, _epoch, _revsVersion, _anchor, _cursor, _menuOpen, _blockDrag?.BlockId, _parametersVersion,
                                Disabled, ReadOnly, IsInvalid, Placeholder, Classes, Styles, ActiveStrings, _registry);
        if (key == _blocksKey) return;

        _blocksKey = key;
        _blocksVersion++;
    }

    // The blocks behind their render gate (see _BitBlockEditorBlocksGate). Opened from here rather than written as a tag in
    // the markup: the Razor compiler takes an internal component written in C# for an HTML element there, and gates nothing.
    // The content is one delegate for the editor's life, which draws the document the editor holds when the gate renders.
    private RenderFragment BlocksGate => _blocksGate ??= builder =>
    {
        builder.OpenComponent<_BitBlockEditorBlocksGate>(0);
        builder.AddComponentParameter(1, nameof(_BitBlockEditorBlocksGate.RenderKey), _blocksVersion);
        builder.AddComponentParameter(2, nameof(_BitBlockEditorBlocksGate.ChildContent), _blocksContent ??= content => RenderBlocks(_doc.Blocks)(content));
        builder.CloseComponent();
    };

    private readonly record struct BlocksKey(BitBlockDocument? Doc, int Epoch, int Revs, string? Anchor, string? Cursor,
                                             bool MenuOpen, string? Dragged, int Parameters, bool Disabled,
                                             bool ReadOnly, bool Invalid, string? Placeholder, BitBlockEditorClassStyles? Classes,
                                             BitBlockEditorClassStyles? Styles, BitBlockEditorStrings Strings,
                                             Dictionary<string, BitBlockType>? Registry);

    // Numbers every block in document order, and notes how deep it is, for the names of the text hosts.
    private void CountBlocks()
    {
        _positions.Clear();
        _levels.Clear();
        Count(_doc.Blocks, 1);

        void Count(IReadOnlyList<BitBlock> blocks, int level)
        {
            foreach (var block in blocks)
            {
                _positions[block.Id] = _positions.Count + 1;
                _levels[block.Id] = level;
                Count(block.Children, level + 1);
            }
        }
    }

    private int Level(string id) => _levels.TryGetValue(id, out var level) ? level : 1;

    private string TypeLabel(BitBlock block)
    {
        var s = ActiveStrings;
        if (_registry.TryGetValue(block.Type, out var type) is false) return string.Format(s.UnknownBlock, block.Type);

        if (BitBlockTypes.All.Contains(type) is false) return type.SlashLabel ?? type.Name;

        return block.Type switch
        {
            "paragraph" => s.Paragraph,
            "heading" => string.Format(s.Heading, BitBlockTypes.HeadingLevel(block)),
            "listItem" => BitBlockTypes.ListStyle(block) switch
            {
                "ordered" => s.NumberedItem,
                "task" => s.TaskItem,
                _ => s.BulletItem
            },
            "quote" => s.Quote,
            "code" => BitBlockHtmlConverter.Language(block.GetProp("language")) is { } language
                ? string.Format(s.CodeLanguage, language)
                : s.Code,
            "image" => s.Image,
            "divider" => s.Divider,
            _ => type.SlashLabel ?? type.Name
        };
    }

    // A nested block's text says how deep it is: while the texts are edited, nothing else does.
    private string HostLabel(BitBlock block)
    {
        var position = _positions.TryGetValue(block.Id, out var n) ? n : 0;
        var level = Level(block.Id);
        return level > 1
            ? string.Format(ActiveStrings.NestedBlockPosition, TypeLabel(block), level, position, _positions.Count)
            : string.Format(ActiveStrings.BlockPosition, TypeLabel(block), position, _positions.Count);
    }

    // The name of a block's item of the tree while blocks are selected, where nothing it shows would name it: a text with
    // none is named by the placeholder it shows, or as empty; a divider by its type; an image (its markup, or null for one
    // with no address) by its alternative text (or the button an image with no address shows) and its caption, or by its
    // type with neither; an app's view, which is inert then, by its type's Label, or by its type; a block the editor cannot
    // show by what its note says (a browser reads no name off a note inside an item).
    private string? ItemLabel(BitBlock block, bool known, BitBlockKind kind, BitBlockType? type, string? image)
    {
        if (known is false) return UnknownLabel(block);

        if (kind == BitBlockKind.Atom)
        {
            if (type!.View is not null)
            {
                var label = type.Label?.Invoke(block);
                return string.IsNullOrWhiteSpace(label) ? TypeLabel(block) : label;
            }

            if (block.Type == "divider") return TypeLabel(block);

            if (block.Type != "image") return UnknownLabel(block);

            var shown = image is not null
                ? block.GetProp("alt")
                : Editable && IsBuiltInImage(block) ? ActiveStrings.AddImage : null;
            return BitStringJoin.Join(' ', shown, block.GetProp("caption")) ?? TypeLabel(block);
        }

        if (ShowsText(block, kind)) return null;

        // A blank placeholder names nothing, so the item is named as empty.
        var placeholder = PlaceholderOf(block);
        return string.IsNullOrWhiteSpace(placeholder) ? ActiveStrings.EmptyBlock : placeholder;
    }

    // What the note of a block the editor cannot show says.
    private string UnknownLabel(BitBlock block) => string.Format(ActiveStrings.UnknownBlock, block.Type);

    // Whether a text block shows any text. Code, and text with no tag or entity, is its own plain text; only the rest is
    // parsed, since markup alone (an empty bold, a lone line break) may show nothing.
    private static bool ShowsText(BitBlock block, BitBlockKind kind)
    {
        var text = block.Text;
        if (string.IsNullOrWhiteSpace(text)) return false;

        if (kind == BitBlockKind.Code || text.AsSpan().IndexOfAny('<', '&') < 0) return true;

        return string.IsNullOrWhiteSpace(BitBlockInline.PlainText(BitBlockInline.Parse(text))) is false;
    }

    // The class of a text host, by its type: what the stylesheet draws a heading, a quote or code with.
    private static string HostClass(BitBlock block) => block.Type switch
    {
        "paragraph" => "bit-bke-par",
        "heading" => FormattableString.Invariant($"bit-bke-h{BitBlockTypes.HeadingLevel(block)}"),
        "listItem" => "bit-bke-lit",
        "quote" => "bit-bke-qot",
        "code" => "bit-bke-cod",
        _ => "bit-bke-apt"
    };

    // What an empty host shows: the editor's placeholder in an empty document, and the type of an empty heading.
    private string? PlaceholderOf(BitBlock block)
    {
        if (block.Text.Length > 0) return null;

        if (_doc.Blocks.Count == 1 && ReferenceEquals(_doc.Blocks[0], block) && block.Type == ParagraphType) return Placeholder;

        return block.Type == "heading" ? TypeLabel(block) : null;
    }

    private static string? ImageMarkup(BitBlock block)
    {
        var html = BitRichTextEditorHtmlSanitizer.Sanitize(BitBlockHtmlConverter.ImageTag(block), null, whole: true);
        return html.Contains(" src=\"", StringComparison.Ordinal) ? html : null;
    }
}
