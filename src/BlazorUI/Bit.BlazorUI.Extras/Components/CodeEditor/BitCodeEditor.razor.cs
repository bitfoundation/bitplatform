using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Bit.BlazorUI;

/// <summary>
/// BitCodeEditor edits source code in a plain text area with the code highlighted under it, line numbers beside it and an
/// undo history of its own. The browser keeps typing, IME, spell-check (off), the caret, the selection and the clipboard,
/// so the editor reads and works as a native multi-line text field. Its value is a string, bound like a text field's.
/// </summary>
/// <remarks>
/// The highlighting runs in the browser, a line at a time (BL-50 §4), so typing never waits on .NET; the changes reach
/// .NET as edits rather than the whole text (§5), which keeps every message of a Blazor Server circuit small whatever the
/// size of the code.
/// </remarks>
public partial class BitCodeEditor : BitInputBase<string?>
{
    // What a built-in language and each of its aliases is called where people read it.
    private static readonly Dictionary<string, string> BuiltInNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["csharp"] = "C#", ["cs"] = "C#", ["c#"] = "C#", ["dotnet"] = "C#",
        ["javascript"] = "JavaScript", ["js"] = "JavaScript", ["jsx"] = "JavaScript", ["mjs"] = "JavaScript", ["cjs"] = "JavaScript",
        ["typescript"] = "TypeScript", ["ts"] = "TypeScript", ["tsx"] = "TypeScript",
        ["json"] = "JSON", ["jsonc"] = "JSON", ["json5"] = "JSON5",
        ["python"] = "Python", ["py"] = "Python", ["python3"] = "Python",
        ["html"] = "HTML", ["xhtml"] = "XHTML", ["xml"] = "XML", ["svg"] = "SVG", ["vue"] = "Vue", ["xaml"] = "XAML", ["csproj"] = "MSBuild", ["props"] = "MSBuild", ["targets"] = "MSBuild",
        ["razor"] = "Razor", ["cshtml"] = "Razor", ["blazor"] = "Razor",
        ["css"] = "CSS", ["scss"] = "SCSS", ["sass"] = "Sass", ["less"] = "Less",
        ["sql"] = "SQL", ["postgresql"] = "PostgreSQL", ["mysql"] = "MySQL", ["tsql"] = "T-SQL", ["sqlite"] = "SQLite", ["plsql"] = "PL/SQL",
        ["bash"] = "Bash", ["sh"] = "Shell", ["shell"] = "Shell", ["zsh"] = "Zsh", ["console"] = "Console", ["terminal"] = "Terminal", ["cli"] = "Terminal",
        ["powershell"] = "PowerShell", ["ps1"] = "PowerShell", ["pwsh"] = "PowerShell", ["ps"] = "PowerShell", ["posh"] = "PowerShell",
        ["go"] = "Go", ["golang"] = "Go",
        ["rust"] = "Rust", ["rs"] = "Rust",
        ["java"] = "Java", ["kotlin"] = "Kotlin", ["kt"] = "Kotlin", ["groovy"] = "Groovy", ["scala"] = "Scala",
        ["yaml"] = "YAML", ["yml"] = "YAML",
        ["toml"] = "TOML", ["ini"] = "INI", ["cfg"] = "INI", ["conf"] = "INI", ["properties"] = "Properties", ["editorconfig"] = "EditorConfig",
        ["markdown"] = "Markdown", ["md"] = "Markdown",
        ["diff"] = "Diff", ["patch"] = "Diff",
        ["plaintext"] = "Plain text", ["text"] = "Plain text", ["txt"] = "Plain text", ["plain"] = "Plain text",
    };

    // The most suggestions of a CompletionProvider sent to the script; the list shows the best of them for what is typed.
    private const int MaxCompletions = 1000;

    private string _text = "";
    // The textarea's first value: rendered once, then the script's (a value from .NET reaches it through setValue).
    private string _seed = "";
    // Moves with every value .NET hands the script, which sends it back with its edits: a batch built on an older value
    // is one .NET no longer holds, and is dropped.
    private int _epoch;
    private bool _internalValueChange;
    private bool _valueChanged;
    private bool _pushValue;
    private bool _needsUpdate;
    private string? _optionsKey;
    private bool _canUndo;
    private bool _canRedo;
    // The last batch of the script's edits _text holds, in the epoch: the diagnostics are sent as ranges of _text, and
    // the script moves them on through the batches after it.
    private int _batch;
    private IEnumerable<BitCodeEditorDiagnostic>? _diagnosticsRef;
    private string _diagnosticsKey = "";
    private bool _pushDiagnostics;
    // The KeyBindings as read once per parameter change, in their order: what the options key compares is what the script
    // is sent, even for a list that can be enumerated only once.
    private (string Command, string? Keys)[]? _keyBindings;
    private DotNetObjectReference<BitCodeEditor>? _dotnetObj;
    // Whether the live region of the error is on the page (see OnParametersSetAsync).
    private bool _hasLiveRegion;



    public BitCodeEditor()
    {
        // The textarea is uncontrolled (the script owns its text to keep the caret and the history), so a Value set from
        // outside has to be written into it; the one the editor reports itself is already there.
        OnValueChanged += (_, _) =>
        {
            if (_internalValueChange is false || Normalize(Value) != _text)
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
    [CascadingParameter(Name = BitCodeEditorParams.ParamName)]
    public BitCodeEditorParams? CascadingParameters { get; set; }



    /// <summary>
    /// Whether typing an opening bracket or quote closes it too (and wraps a selection in the pair), typing its closing
    /// one over the closer steps over it, and Backspace between an empty pair takes both away.
    /// </summary>
    [Parameter] public bool AutoClosePairs { get; set; } = true;

    /// <summary>
    /// Custom CSS classes for different parts of the editor.
    /// </summary>
    [Parameter, ResetClassBuilder] public BitCodeEditorClassStyles? Classes { get; set; }

    /// <summary>
    /// How long, in milliseconds, the editor waits after a letter is typed before it asks the CompletionProvider, so a
    /// word typed quickly costs one request.
    /// </summary>
    [Parameter] public int CompletionDelay { get; set; } = 200;

    /// <summary>
    /// The app's suggestions for the word at the caret - from its own symbols, a Roslyn service on its server or a
    /// language server - asked for after a typed letter (and the CompletionDelay), a CompletionTriggers character or
    /// Ctrl+Space. The list is filtered as typing goes on, and an answer the typing has moved past is dropped. Without
    /// one, the editor offers the language's keywords and the words the code already holds, with no call to .NET.
    /// </summary>
    [Parameter] public Func<BitCodeEditorCompletionContext, Task<IEnumerable<BitCodeEditorCompletionItem>?>>? CompletionProvider { get; set; }

    /// <summary>
    /// The characters that ask the CompletionProvider for suggestions as soon as they are typed, such as "." for members.
    /// </summary>
    [Parameter] public string? CompletionTriggers { get; set; }

    /// <summary>
    /// The problems the app found in the code - from its own analyzer, a service on its server or a language server - to
    /// underline, mark in the gutter and read out: F8 and Shift+F8 go to the next and the previous one, and the one at the
    /// caret is part of the editor's description. Hand a new list whenever the analysis runs, typically after a change
    /// of the value; until then the editor moves each one with the edits made after it, and drops one whose range is
    /// deleted.
    /// </summary>
    [Parameter] public IEnumerable<BitCodeEditorDiagnostic>? Diagnostics { get; set; }

    /// <summary>
    /// The message shown under the editor when its content was rejected, which turns a red frame into something the
    /// reader can act on. Setting it marks the editor invalid on its own - the same look and aria-invalid that
    /// <see cref="Invalid"/> gives it - describes the text area by it and announces it once as it appears.
    /// </summary>
    /// <remarks>
    /// It is meant for a rejection the app itself knows about (a server response, a rule spanning two fields). An
    /// editor inside an <c>EditForm</c> already gets its messages from the cascading EditContext, which
    /// <see cref="ShowValidationMessage"/> shows in this same place - giving way to this message while it is set - or
    /// the <c>ValidationMessage</c> component shows wherever the page puts it.
    /// </remarks>
    [Parameter, ResetClassBuilder] public string? ErrorMessage { get; set; }

    /// <summary>
    /// Whether ranges of lines can be folded to their first line: from a marker in the gutter, with Ctrl+Shift+[ and
    /// Ctrl+Shift+] (Cmd on a Mac), and with <see cref="FoldAllAsync"/> and <see cref="UnfoldAllAsync"/>. The editor finds
    /// the ranges in the code - between a bracket and its partner on a later line, the lines indented under one in YAML
    /// and the markup languages, the sections under a Markdown heading - beside the app's <see cref="FoldRanges"/>.
    /// </summary>
    [Parameter] public bool Folding { get; set; } = true;

    /// <summary>
    /// The app's own ranges that can be folded, by their lines, beside the ones the editor finds in the code.
    /// </summary>
    [Parameter] public IEnumerable<BitCodeEditorFoldRange>? FoldRanges { get; set; }

    /// <summary>
    /// Whether a level of indentation is written as spaces (TabSize of them) rather than as a tab character.
    /// </summary>
    [Parameter] public bool InsertSpaces { get; set; } = true;

    /// <summary>
    /// Marks the code as invalid, which gives a rejection by something other than the cascading EditContext - a
    /// server, a rule of the app - the same error border and aria-invalid a failing data annotation gives it. An
    /// editor failing its own field validation stays invalid regardless of this parameter.
    /// </summary>
    [Parameter, ResetClassBuilder] public bool Invalid { get; set; }

    /// <summary>
    /// Other keys for the editor's commands: each command named here is run by the keys given in place of its own, and by
    /// no key when they are empty. A command bound more than once is run by each of its keys. The keys that edit or move
    /// the caret, Tab and Escape are not commands.
    /// </summary>
    [Parameter] public IEnumerable<BitCodeEditorKeyBinding>? KeyBindings { get; set; }

    /// <summary>
    /// The label shown above the editor, which names it for screen readers.
    /// </summary>
    [Parameter] public string? Label { get; set; }

    /// <summary>
    /// The language the code is highlighted as, by its name or one of its aliases (csharp or cs, javascript or js,
    /// typescript or ts, python or py, json, html, xml or xaml, razor or cshtml, css or scss, sql, bash or sh, powershell
    /// or ps1, go, rust or rs, java or kotlin, yaml, toml or ini, markdown or md, diff), or one of <see cref="Languages"/>.
    /// Without one, or with a name no language has, the code is plain text. The built-ins are the languages BitCodeBlock
    /// highlights, with the same word lists.
    /// </summary>
    [Parameter] public string? Language { get; set; }

    /// <summary>
    /// The app's own languages, added to the built-in ones. A language named as a built-in, or as one of its aliases,
    /// replaces it in this editor.
    /// </summary>
    [Parameter] public IEnumerable<BitCodeEditorLanguage>? Languages { get; set; }

    /// <summary>
    /// Whether the line numbers are shown in a gutter beside the code.
    /// </summary>
    [Parameter] public bool LineNumbers { get; set; } = true;

    /// <summary>
    /// The longest code, in characters, that is highlighted: longer code is shown as plain text, which keeps a very large
    /// file quick to edit. Zero or less highlights code of any length.
    /// </summary>
    [Parameter] public int MaxHighlightLength { get; set; } = 2_000_000;

    /// <summary>
    /// The text shown while the editor is empty.
    /// </summary>
    [Parameter] public string? Placeholder { get; set; }

    /// <summary>
    /// Whether the editor offers completions as a word is typed and on Ctrl+Space: the CompletionProvider's, or the
    /// language's keywords and the code's own words. A language with no keywords (plain text) offers them on Ctrl+Space
    /// only.
    /// </summary>
    [Parameter] public bool ShowCompletions { get; set; } = true;

    /// <summary>
    /// Whether Ctrl+F (Cmd+F on a Mac) opens the editor's own search panel, and Ctrl+H the same panel with its replace
    /// box. Turn it off to leave those keys to the browser and build a search of your own with
    /// <see cref="FindAsync"/>, <see cref="ReplaceAsync"/> and <see cref="ReplaceAllAsync"/>.
    /// </summary>
    [Parameter] public bool ShowSearchPanel { get; set; } = true;

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the editor, where <see cref="ErrorMessage"/> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it. The text area references them through
    /// its aria-describedby attribute, so they are read out whenever it takes the focus.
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
    [Parameter] public BitCodeEditorStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the editor.
    /// </summary>
    [Parameter, ResetStyleBuilder] public BitCodeEditorClassStyles? Styles { get; set; }

    /// <summary>
    /// Whether Tab indents (and Shift+Tab outdents) instead of moving the focus to the next control. Escape, then Tab,
    /// still moves the focus on, so the editor never traps the keyboard.
    /// </summary>
    [Parameter] public bool TabIndents { get; set; } = true;

    /// <summary>
    /// The width of a tab and of a level of indentation, in spaces. When unset, the --bit-CodeEditor-tab-size CSS
    /// variable decides it (4 by default).
    /// </summary>
    [Parameter, ResetStyleBuilder] public int? TabSize { get; set; }

    /// <summary>
    /// Whether long lines wrap at the edge of the editor rather than scroll sideways.
    /// </summary>
    [Parameter] public bool WordWrap { get; set; }



    /// <summary>Whether there is a change to take back.</summary>
    public bool CanUndo => _canUndo;

    /// <summary>Whether there is a change taken back to put back.</summary>
    public bool CanRedo => _canRedo;

    /// <summary>Takes back the last change.</summary>
    public async Task UndoAsync()
    {
        if (IsRendered is false || IsDisposing || Editable is false) return;

        await _js.BitCodeEditorUndo(RootElement);
    }

    /// <summary>Puts back the last change taken back.</summary>
    public async Task RedoAsync()
    {
        if (IsRendered is false || IsDisposing || Editable is false) return;

        await _js.BitCodeEditorRedo(RootElement);
    }

    /// <summary>
    /// Folds every outermost range that can be folded, so the code reads as an outline. The value does not change.
    /// </summary>
    public async Task FoldAllAsync()
    {
        if (IsRendered is false || IsDisposing || Folding is false) return;

        await _js.BitCodeEditorFoldAll(RootElement);
    }

    /// <summary>
    /// Unfolds every fold.
    /// </summary>
    public async Task UnfoldAllAsync()
    {
        if (IsRendered is false || IsDisposing) return;

        await _js.BitCodeEditorUnfoldAll(RootElement);
    }

    /// <summary>
    /// Selects the next match of <paramref name="query"/> after the caret (or, with <paramref name="backwards"/>, the
    /// previous one before it), going round past either end, and scrolls it into view; the layer marks every match
    /// until the query changes. The same call again goes on to the following match. An empty query clears the marks.
    /// The focus stays where it is, so a search box of the app's own keeps it.
    /// </summary>
    public async Task<BitCodeEditorSearchResult> FindAsync(string? query, BitCodeEditorSearchOptions? options = null, bool backwards = false)
    {
        if (IsRendered is false || IsDisposing) return BitCodeEditorSearchResult.None;

        return await _js.BitCodeEditorFind(RootElement, query ?? "", SearchOptions(options), backwards);
    }

    /// <summary>
    /// Replaces the selected match of <paramref name="query"/> (or, when the selection is no match, the next one after
    /// the caret) with <paramref name="replacement"/>, as one step of the history, and selects the match after it.
    /// Returns where the search stands then. A read-only or disabled editor changes nothing.
    /// </summary>
    public async Task<BitCodeEditorSearchResult> ReplaceAsync(string? query, string? replacement, BitCodeEditorSearchOptions? options = null)
    {
        if (IsRendered is false || IsDisposing || Editable is false || string.IsNullOrEmpty(query)) return BitCodeEditorSearchResult.None;

        return await _js.BitCodeEditorReplaceOne(RootElement, query, replacement ?? "", SearchOptions(options));
    }

    /// <summary>
    /// Replaces every match of <paramref name="query"/> with <paramref name="replacement"/>, as one step of the
    /// history, and returns how many there were. A read-only or disabled editor changes nothing.
    /// </summary>
    public async Task<int> ReplaceAllAsync(string? query, string? replacement, BitCodeEditorSearchOptions? options = null)
    {
        if (IsRendered is false || IsDisposing || Editable is false || string.IsNullOrEmpty(query)) return 0;

        return await _js.BitCodeEditorReplaceAll(RootElement, query, replacement ?? "", SearchOptions(options));
    }



    /// <summary>
    /// Called by the script with a batch of the edits made since its last call (numbered from 1 in the epoch): where each
    /// started and how much it removed, in pairs, and what each inserted; the length of the text after them, and the
    /// state of the history.
    /// </summary>
    [JSInvokable("OnEdits")]
    public async Task _OnEdits(int epoch, int batch, JsonElement ranges, string[] texts, int length, bool canUndo, bool canRedo)
    {
        if (IsDisposing || epoch != _epoch) return;

        _canUndo = canUndo;
        _canRedo = canRedo;

        var text = Apply(_text, ranges.ReadArray(range => range.GetInt32()) ?? [], texts);
        if (text is null || text.Length != length)
        {
            // The edits do not add up to what the script holds: .NET's copy has drifted, so the whole text is read again.
            text = await _js.BitCodeEditorText(RootElement);
            if (epoch != _epoch) return;
        }

        _batch = batch;
        await PublishAsync(text);
    }

    /// <summary>
    /// Called by the script with the whole text, as a stream, when its batch of edits inserts more than one message
    /// should carry.
    /// </summary>
    [JSInvokable("OnText")]
    public async Task _OnText(int epoch, int batch, IJSStreamReference text, bool canUndo, bool canRedo)
    {
        if (IsDisposing || epoch != _epoch)
        {
            await text.DisposeAsync();
            return;
        }

        _canUndo = canUndo;
        _canRedo = canRedo;

        var value = await BitCodeEditorJsRuntimeExtensions.ReadText(text);
        if (epoch != _epoch) return;

        _batch = batch;
        await PublishAsync(value);
    }



    /// <summary>
    /// Called by the script for the CompletionProvider's suggestions at a caret of the text after the batch of edits it
    /// names (sent before it asks), with what made it ask (0 typing, 1 a trigger character, 2 Ctrl+Space). Answers them
    /// as JSON, or null for none.
    /// </summary>
    [JSInvokable("OnCompletions")]
    public async Task<string?> _OnCompletions(int epoch, int batch, int position, int trigger, string? character)
    {
        // A text other than the script's (a batch not applied here yet) would give suggestions for the wrong place.
        if (IsDisposing || CompletionProvider is null || epoch != _epoch || batch != _batch) return null;

        var text = _text;
        position = Math.Clamp(position, 0, text.Length);
        var lineStart = position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;
        var wordStart = position;
        while (wordStart > lineStart && IsWordChar(text[wordStart - 1])) wordStart--;

        var line = 1;
        for (var i = 0; i < lineStart; i++)
        {
            if (text[i] == '\n') line++;
        }

        var context = new BitCodeEditorCompletionContext
        {
            Text = text,
            Position = position,
            Line = line,
            Column = position - lineStart + 1,
            Word = text[wordStart..position],
            Trigger = Enum.IsDefined((BitCodeEditorCompletionTrigger)trigger) ? (BitCodeEditorCompletionTrigger)trigger : BitCodeEditorCompletionTrigger.Invoked,
            TriggerCharacter = character,
        };

        IEnumerable<BitCodeEditorCompletionItem>? items;
        try
        {
            items = await CompletionProvider(context);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // An app's provider that fails offers nothing, and typing goes on.
            return null;
        }
        if (items is null) return null;

        var result = new JsonArray();
        foreach (var item in items)
        {
            if (item is null || string.IsNullOrEmpty(item.Label)) continue;

            // Typed as JsonNode so the trim-safe Add(JsonNode) is bound, not the generic Add<T>(T).
            result.Add((JsonNode)new JsonObject
            {
                ["label"] = item.Label,
                ["insert"] = item.InsertText,
                ["kind"] = item.Kind.ToString().ToLowerInvariant(),
                ["detail"] = item.Detail,
                ["doc"] = item.Documentation,
            });
            if (result.Count >= MaxCompletions) break;
        }

        return result.ToJsonString();
    }



    protected override string RootElementClass => "bit-cde";

    protected override void RegisterCssClasses() => ClassBuilder.Register(BuildCssClasses);

    private void BuildCssClasses(BitCssParts parts)
    {
        parts.Add(Classes?.Root);
    }

    protected override void RegisterCssStyles() => StyleBuilder.Register(BuildCssStyle);

    private void BuildCssStyle(BitCssParts parts)
    {
        parts.Add(Styles?.Root);
        // A TabSize set on the component wins over the --bit-CodeEditor-tab-size variable; unset, it publishes nothing.
        if (TabSize is > 0)
        {
            parts.Add(FormattableString.Invariant($"--bit-cde-tbs:{TabSize}"));
        }
    }

    protected override void OnInitialized()
    {
        SetDefaultValue();

        _text = Normalize(Value);
        _seed = _text;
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

        _keyBindings = KeyBindings is null ? null : [.. KeyBindings.Where(b => b is not null).Select(b => (b.Command.ToString(), b.Keys))];

        var key = OptionsKey();
        if (_optionsKey is not null && key != _optionsKey) _needsUpdate = true;
        _optionsKey = key;

        if (_valueChanged)
        {
            _valueChanged = false;

            var text = Normalize(Value);
            if (text != _text)
            {
                _text = text;
                _epoch++;
                _batch = 0;
                _pushValue = true;
            }
        }

        // A list the app hands again, or changes in place, is sent; the same one again is not, so the script keeps the
        // diagnostics it has moved with the edits since. Nothing is sent for an editor that never had any.
        var diagnosticsKey = DiagnosticsKey();
        if (diagnosticsKey != _diagnosticsKey || (ReferenceEquals(Diagnostics, _diagnosticsRef) is false && diagnosticsKey.Length > 0))
        {
            _pushDiagnostics = true;
        }
        _diagnosticsKey = diagnosticsKey;
        _diagnosticsRef = Diagnostics;

        await base.OnParametersSetAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        try
        {
            if (firstRender)
            {
                _dotnetObj = DotNetObjectReference.Create(this);
                _needsUpdate = false;
                await _js.BitCodeEditorSetup(RootElement, _dotnetObj, Options());
            }

            if (_needsUpdate)
            {
                _needsUpdate = false;
                await _js.BitCodeEditorUpdate(RootElement, Options());
            }

            if (_pushValue)
            {
                _pushValue = false;
                await _js.BitCodeEditorSetValue(RootElement, _text, _epoch);
            }

            if (_pushDiagnostics)
            {
                _pushDiagnostics = false;
                await _js.BitCodeEditorSetDiagnostics(RootElement, DiagnosticsPayload(), _epoch, _batch);
            }
        }
        catch (JSDisconnectedException) { } // the circuit dropped; the page goes with it
    }

    protected override bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out string? result, [NotNullWhen(false)] out string? parsingErrorMessage)
    {
        result = value;
        parsingErrorMessage = null;
        return true;
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (IsDisposed || disposing is false) return;

        // The script's listeners still call back through the reference until they are removed.
        await _dotnetObj.DisposeAfterAsync(async () =>
        {
            await _js.BitCodeEditorDispose(RootElement);
        });

        await base.DisposeAsync(disposing);
    }



    private BitCodeEditorStrings ActiveStrings => Strings ?? new();

    private bool Editable => Disabled is false && ReadOnly is false;

    private string InputId => $"{_Id}-inp";

    // A rejection the app decided on its own, which the EditContext knows nothing about. A message is one: a field that
    // says what is wrong with its value is a field saying the value is wrong.
    protected override bool HasError => Invalid || ErrorMessage.HasValue();

    // The messages of the EditContext the error line shows (ShowValidationMessage), which only take it while the app has
    // no message of its own there. They mark nothing themselves: the EditContext already has.
    private string? ShownValidationMessage => ShowValidationMessage && ErrorMessage.HasNoValue() ? FieldValidationMessage : null;

    // Whether the error line under the editor is rendered, for the app's own message or for the EditContext's.
    private bool HasErrorLine => ErrorMessage.HasValue() || ShownValidationMessage is not null;

    private string ErrorMessageId => $"{_Id}-erm";

    private string DescriptionId => $"{_Id}-des";

    private string? InputAriaLabel => AriaLabel ?? (Label is null ? ActiveStrings.Editor : null);

    // The language as people read it: an app's own by its DisplayName or Name, a built-in by the table; none for plain text.
    private string? LanguageName
    {
        get
        {
            var name = Language?.Trim();
            if (string.IsNullOrEmpty(name)) return null;

            var own = Languages?.LastOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)
                                                 || (l.Aliases?.Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) ?? false));
            if (own is not null) return own.DisplayName ?? own.Name;

            return BuiltInNames.TryGetValue(name, out var builtIn) ? builtIn : null;
        }
    }

    private string? Description => LanguageName is { } name ? string.Format(ActiveStrings.LanguageDescription, name) : null;

    // Tab is the editor's only while it is editable and TabIndents is on, and then the way out is part of the description.
    private bool TabTaken => TabIndents && Editable;

    private string TabHintId => $"{_Id}-tab";

    // The diagnostics' part of the description (the one at the caret and the counts), written by the script, is there
    // once the app hands a list.
    private bool DiagnosticsShown => Diagnostics is not null;

    private string DiagnosticsId => $"{_Id}-dgn";

    private string? InputDescribedBy
    {
        get
        {
            return BitStringJoin.Join(' ',
                HasErrorLine ? ErrorMessageId : null,
                Description is null ? null : DescriptionId,
                DiagnosticsShown ? DiagnosticsId : null,
                TabTaken ? TabHintId : null);
        }
    }

    // The search panel is there to open while the editor can take the focus.
    private bool SearchPanelShown => ShowSearchPanel && Disabled is false;

    private string SearchPanelId => $"{_Id}-srp";

    private string ReplaceRowId => $"{_Id}-srr";

    private static JsonObject SearchOptions(BitCodeEditorSearchOptions? options) => new()
    {
        ["matchCase"] = options?.MatchCase ?? false,
        ["wholeWord"] = options?.WholeWord ?? false,
        ["regex"] = options?.Regex ?? false,
    };

    // What the diagnostics say, to tell a list changed in place from the same one again.
    private string DiagnosticsKey()
    {
        if (Diagnostics is null) return "";

        return string.Join('\u001e', Diagnostics.Where(d => d is not null).Select(d => FormattableString.Invariant(
            $"{d.Line},{d.Column},{d.EndLine},{d.EndColumn},{(int)d.Severity},{d.Code}\u001f{d.Message}")));
    }

    // The diagnostics as ranges of _text, each clamped to it: start and end offsets (a line break counting as one), the
    // severity (0 for an error to 3 for a hint), the message and the code.
    private JsonArray DiagnosticsPayload()
    {
        var result = new JsonArray();
        if (Diagnostics is null) return result;

        var text = _text;
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n') starts.Add(i + 1);
        }

        int LineStart(int line) => starts[Math.Clamp(line, 1, starts.Count) - 1];
        int LineEnd(int line)
        {
            var k = Math.Clamp(line, 1, starts.Count);
            return k < starts.Count ? starts[k] - 1 : text.Length;
        }
        int Offset(int line, int column) => Math.Clamp(LineStart(line) + Math.Max(column, 1) - 1, LineStart(line), LineEnd(line));

        foreach (var d in Diagnostics)
        {
            if (d is null) continue;

            var start = Offset(d.Line, d.Column);
            int end;
            if (d.EndLine is null && d.EndColumn is null)
            {
                // No end: the word at the start.
                end = start;
                while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '_')) end++;
            }
            else
            {
                var endLine = d.EndLine ?? d.Line;
                end = d.EndColumn is { } endColumn ? Offset(endLine, endColumn) : LineEnd(endLine);
            }

            // Typed as JsonNode so the trim-safe Add(JsonNode) is bound, not the generic Add<T>(T).
            result.Add((JsonNode)new JsonObject
            {
                ["start"] = start,
                ["end"] = Math.Max(start, end),
                ["severity"] = (int)d.Severity,
                ["message"] = d.Message ?? "",
                ["code"] = d.Code,
            });
        }

        return result;
    }

    // The list of completions is there to open while the editor can be typed into.
    private bool CompletionsShown => ShowCompletions && Editable;

    private string CompletionListId => $"{_Id}-cml";

    // What a word is made of, for completions: the script reads it the same way.
    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    // A textarea holds its line breaks as \n, whatever it was given.
    private static string Normalize(string? value) => (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n');

    // Applies the script's edits to a text, or gives null when one falls outside it. Each edit is placed in the text the
    // ones before it leave. Those of many carets come in the order of the text, one way or the other, and are put together
    // in one pass, rather than with a copy of the whole text for each.
    private static string? Apply(string text, int[] ranges, string[] texts)
    {
        if (ranges.Length != texts.Length * 2) return null;

        var length = text.Length;
        bool ascending = true, descending = true;
        for (var k = 0; k < texts.Length; k++)
        {
            var start = ranges[2 * k];
            var removed = ranges[2 * k + 1];
            if (start < 0 || removed < 0 || start > length - removed) return null;

            length += texts[k].Length - removed;
            if (k == 0) continue;

            var previous = ranges[2 * k - 2];
            ascending = ascending && start >= previous + texts[k - 1].Length;
            descending = descending && start + removed <= previous;
        }

        if (texts.Length > 2 && (ascending || descending))
        {
            var builder = new StringBuilder(length);
            int from = 0, shift = 0;
            for (var n = 0; n < texts.Length; n++)
            {
                // Taken in the order of the text. Going up it, the edits before one have moved it by what they added.
                var k = ascending ? n : texts.Length - 1 - n;
                var start = ranges[2 * k] - (ascending ? shift : 0);
                builder.Append(text, from, start - from).Append(texts[k]);
                from = start + ranges[2 * k + 1];
                shift += texts[k].Length - ranges[2 * k + 1];
            }

            return builder.Append(text, from, text.Length - from).ToString();
        }

        for (var k = 0; k < texts.Length; k++)
        {
            var start = ranges[2 * k];
            text = string.Concat(text.AsSpan(0, start), texts[k], text.AsSpan(start + ranges[2 * k + 1]));
        }

        return text;
    }

    private async Task PublishAsync(string text)
    {
        _text = text;
        _internalValueChange = true;
        try
        {
            await SetCurrentValueAsync(text);
        }
        finally
        {
            _internalValueChange = false;
        }
    }

    // What the script is set up with; a change of it after the first render is sent as an update. The languages are read as
    // what the script is sent of them, since the list, or a language in it, can be changed in place.
    private string OptionsKey() => string.Join('\u001f',
        Language, WordWrap, MaxHighlightLength, LineNumbers, LanguagesPayload()?.ToJsonString(),
        TabSize, InsertSpaces, TabIndents, AutoClosePairs,
        CompletionsShown, CompletionProvider is not null, CompletionDelay, CompletionTriggers,
        Folding, FoldRanges is null ? "" : string.Join(',', FoldRanges.Where(r => r is not null).Select(r => FormattableString.Invariant($"{r.StartLine}-{r.EndLine}"))),
        _keyBindings is null ? "" : string.Join('\u001e', _keyBindings.Select(b => $"{b.Command}={b.Keys}")));

    private JsonArray? LanguagesPayload() => Languages is null ? null : new([.. Languages.Select(l => (JsonNode?)l.ToScript())]);

    private JsonObject Options()
    {
        return new()
        {
            ["language"] = Language,
            ["languages"] = LanguagesPayload(),
            // The built-in language of that name, from the description the packages' highlighters share; the script keeps
            // none of its own but plain text and Markdown, which are modes rather than word lists.
            ["builtIn"] = BitCodeEditorLanguage.BuiltInScript(Language),
            ["wordWrap"] = WordWrap,
            ["maxHighlightLength"] = MaxHighlightLength,
            ["epoch"] = _epoch,
            ["tabSize"] = TabSize,
            ["insertSpaces"] = InsertSpaces,
            ["tabIndents"] = TabIndents,
            ["autoClosePairs"] = AutoClosePairs,
            ["completions"] = CompletionsShown,
            ["completionProvider"] = CompletionProvider is not null,
            ["completionDelay"] = Math.Max(0, CompletionDelay),
            ["completionTriggers"] = CompletionTriggers,
            ["folding"] = Folding,
            ["foldRanges"] = FoldRanges is null ? null : new JsonArray([.. FoldRanges
                .Where(r => r is not null && r.EndLine > r.StartLine)
                .SelectMany(r => new JsonNode?[] { r.StartLine, r.EndLine })]),
            ["keyBindings"] = _keyBindings is null ? null : new JsonArray([.. _keyBindings
                .Select(b => (JsonNode?)new JsonObject { ["command"] = b.Command, ["keys"] = b.Keys })]),
        };
    }
}
