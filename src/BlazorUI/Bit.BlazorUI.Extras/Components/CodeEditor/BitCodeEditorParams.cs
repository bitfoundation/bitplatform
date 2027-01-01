using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

/// <summary>
/// The parameters for <see cref="BitCodeEditor"/> component.
/// </summary>
/// <remarks>
/// What belongs here is what the editors of an application agree on: their strings (which is where a localized app sets
/// them once), the languages of its own, where the completions come from, the keys of the commands, how they indent, fold
/// and wrap, whether the messages of a form are shown under them and their look, with the read-only and required states
/// every input carries (<see cref="BitInputBaseParams{TValue}"/>). The value and its events, the language the code is in,
/// its diagnostics and fold ranges, the label, the name and what is wrong with one text (its ErrorMessage, its Invalid)
/// are left out on purpose: they are what makes one editor the one it is.
/// </remarks>
public partial class BitCodeEditorParams : BitInputBaseParams<string?>, IBitComponentParams
{
    /// <summary>
    /// Represents the parameter name used to identify the <see cref="BitCodeEditor"/> cascading parameters within <see cref="BitParams"/>.
    /// </summary>
    /// <remarks>
    /// This constant is typically used when referencing or accessing the BitCodeEditor value in
    /// parameterized APIs or configuration settings. Using this constant helps ensure consistency and reduces the risk
    /// of typographical errors.
    /// </remarks>
    public const string ParamName = $"{nameof(BitParams)}.{nameof(BitCodeEditor)}";



    // What BitParams reads of a params object by reflection is kept by its constructor rather than by the component
    // reading it, so the trimmer keeps it only for the params types an app creates.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitCodeEditorParams))]
    public BitCodeEditorParams() { }



    public string Name => ParamName;



    /// <summary>
    /// Whether typing an opening bracket or quote closes it too (and wraps a selection in the pair), typing its closing
    /// one over the closer steps over it, and Backspace between an empty pair takes both away.
    /// </summary>
    public bool? AutoClosePairs { get; set; }

    /// <summary>
    /// Custom CSS classes for different parts of the editor.
    /// </summary>
    public BitCodeEditorClassStyles? Classes { get; set; }

    /// <summary>
    /// How long, in milliseconds, the editor waits after a letter is typed before it asks the
    /// <see cref="CompletionProvider"/>, so a word typed quickly costs one request.
    /// </summary>
    public int? CompletionDelay { get; set; }

    /// <summary>
    /// The app's suggestions for the word at the caret, asked for after a typed letter (and the
    /// <see cref="CompletionDelay"/>), a <see cref="CompletionTriggers"/> character or Ctrl+Space. What it is given does not
    /// name the editor's language, so one meant for a single language goes on the editors of that language alone.
    /// </summary>
    public Func<BitCodeEditorCompletionContext, Task<IEnumerable<BitCodeEditorCompletionItem>?>>? CompletionProvider { get; set; }

    /// <summary>
    /// The characters that ask the <see cref="CompletionProvider"/> for suggestions as soon as they are typed, such as
    /// "." for members.
    /// </summary>
    public string? CompletionTriggers { get; set; }

    /// <summary>
    /// Whether ranges of lines can be folded to their first line: from a marker in the gutter, with Ctrl+Shift+[ and
    /// Ctrl+Shift+] (Cmd on a Mac), and with <c>FoldAllAsync</c> and <c>UnfoldAllAsync</c>.
    /// </summary>
    public bool? Folding { get; set; }

    /// <summary>
    /// Whether a level of indentation is written as spaces (<see cref="TabSize"/> of them) rather than as a tab
    /// character.
    /// </summary>
    public bool? InsertSpaces { get; set; }

    /// <summary>
    /// Other keys for the editor's commands: each command named here is run by the keys given in place of its own, and
    /// by no key when they are empty.
    /// </summary>
    public IEnumerable<BitCodeEditorKeyBinding>? KeyBindings { get; set; }

    /// <summary>
    /// The app's own languages, added to the built-in ones. A language named as a built-in, or as one of its aliases,
    /// replaces it.
    /// </summary>
    public IEnumerable<BitCodeEditorLanguage>? Languages { get; set; }

    /// <summary>
    /// Whether the line numbers are shown in a gutter beside the code.
    /// </summary>
    public bool? LineNumbers { get; set; }

    /// <summary>
    /// The longest code, in characters, that is highlighted: longer code is shown as plain text, which keeps a very
    /// large file quick to edit.
    /// </summary>
    public int? MaxHighlightLength { get; set; }

    /// <summary>
    /// The text shown while the editor is empty.
    /// </summary>
    public string? Placeholder { get; set; }

    /// <summary>
    /// Whether the editor offers completions as a word is typed and on Ctrl+Space: the CompletionProvider's, or the
    /// language's keywords and the code's own words.
    /// </summary>
    public bool? ShowCompletions { get; set; }

    /// <summary>
    /// Whether Ctrl+F (Cmd+F on a Mac) opens the editor's own search panel, and Ctrl+H the same panel with its replace
    /// box.
    /// </summary>
    public bool? ShowSearchPanel { get; set; }

    /// <summary>
    /// Shows the messages the cascading EditContext holds for the bound field - the ones of its data annotations or
    /// those of any other validator of the form - under the editor, where <c>ErrorMessage</c> goes, so an
    /// <c>EditForm</c> needs no <c>ValidationMessage</c> component beside it.
    /// </summary>
    public bool? ShowValidationMessage { get; set; }

    /// <summary>
    /// The words of the editor that screen readers read out, in English by default.
    /// </summary>
    public BitCodeEditorStrings? Strings { get; set; }

    /// <summary>
    /// Custom CSS styles for different parts of the editor.
    /// </summary>
    public BitCodeEditorClassStyles? Styles { get; set; }

    /// <summary>
    /// Whether Tab indents (and Shift+Tab outdents) instead of moving the focus to the next control.
    /// </summary>
    public bool? TabIndents { get; set; }

    /// <summary>
    /// The width of a tab and of a level of indentation, in spaces.
    /// </summary>
    public int? TabSize { get; set; }

    /// <summary>
    /// Whether long lines wrap at the edge of the editor rather than scroll sideways.
    /// </summary>
    public bool? WordWrap { get; set; }



    /// <summary>
    /// Updates the properties of the specified <see cref="BitCodeEditor"/> instance with any values that have been set on
    /// this object, if those properties have not already been set on the <see cref="BitCodeEditor"/> itself.
    /// </summary>
    /// <remarks>
    /// Only properties that have a value set and have not already been set on the <paramref name="bitCodeEditor"/> will be updated.
    /// This method does not overwrite existing values on <paramref name="bitCodeEditor"/>.
    /// </remarks>
    /// <param name="bitCodeEditor">
    /// The <see cref="BitCodeEditor"/> instance whose properties will be updated. Cannot be null.
    /// </param>
    public void UpdateParameters(BitCodeEditor bitCodeEditor)
    {
        if (bitCodeEditor is null) return;

        UpdateInputBaseParameters(bitCodeEditor);

        if (AutoClosePairs.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(AutoClosePairs), AutoClosePairs.Value, static c => c.AutoClosePairs, static (c, v) => c.AutoClosePairs = v);
        }

        if (Classes is not null)
        {
            bitCodeEditor.TakeFromCascade(nameof(Classes), Classes, static c => c.Classes, static (c, v) => c.Classes = v);
        }

        if (CompletionDelay.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(CompletionDelay), CompletionDelay.Value, static c => c.CompletionDelay, static (c, v) => c.CompletionDelay = v);
        }

        if (CompletionProvider is not null)
        {
            bitCodeEditor.TakeFromCascade(nameof(CompletionProvider), CompletionProvider, static c => c.CompletionProvider, static (c, v) => c.CompletionProvider = v);
        }

        if (CompletionTriggers.HasValue())
        {
            bitCodeEditor.TakeFromCascade(nameof(CompletionTriggers), CompletionTriggers, static c => c.CompletionTriggers, static (c, v) => c.CompletionTriggers = v);
        }

        if (Folding.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(Folding), Folding.Value, static c => c.Folding, static (c, v) => c.Folding = v);
        }

        if (InsertSpaces.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(InsertSpaces), InsertSpaces.Value, static c => c.InsertSpaces, static (c, v) => c.InsertSpaces = v);
        }

        if (KeyBindings is not null)
        {
            bitCodeEditor.TakeFromCascade(nameof(KeyBindings), KeyBindings, static c => c.KeyBindings, static (c, v) => c.KeyBindings = v);
        }

        if (Languages is not null)
        {
            bitCodeEditor.TakeFromCascade(nameof(Languages), Languages, static c => c.Languages, static (c, v) => c.Languages = v);
        }

        if (LineNumbers.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(LineNumbers), LineNumbers.Value, static c => c.LineNumbers, static (c, v) => c.LineNumbers = v);
        }

        if (MaxHighlightLength.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(MaxHighlightLength), MaxHighlightLength.Value, static c => c.MaxHighlightLength, static (c, v) => c.MaxHighlightLength = v);
        }

        if (Placeholder.HasValue())
        {
            bitCodeEditor.TakeFromCascade(nameof(Placeholder), Placeholder, static c => c.Placeholder, static (c, v) => c.Placeholder = v);
        }

        if (ShowCompletions.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(ShowCompletions), ShowCompletions.Value, static c => c.ShowCompletions, static (c, v) => c.ShowCompletions = v);
        }

        if (ShowSearchPanel.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(ShowSearchPanel), ShowSearchPanel.Value, static c => c.ShowSearchPanel, static (c, v) => c.ShowSearchPanel = v);
        }

        if (ShowValidationMessage.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(ShowValidationMessage), ShowValidationMessage.Value, static c => c.ShowValidationMessage, static (c, v) => c.ShowValidationMessage = v);
        }

        if (Strings is not null)
        {
            bitCodeEditor.TakeFromCascade(nameof(Strings), Strings, static c => c.Strings, static (c, v) => c.Strings = v);
        }

        if (Styles is not null)
        {
            bitCodeEditor.TakeFromCascade(nameof(Styles), Styles, static c => c.Styles, static (c, v) => c.Styles = v);
        }

        if (TabIndents.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(TabIndents), TabIndents.Value, static c => c.TabIndents, static (c, v) => c.TabIndents = v);
        }

        if (TabSize.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(TabSize), TabSize.Value, static c => c.TabSize, static (c, v) => c.TabSize = v);
        }

        if (WordWrap.HasValue)
        {
            bitCodeEditor.TakeFromCascade(nameof(WordWrap), WordWrap.Value, static c => c.WordWrap, static (c, v) => c.WordWrap = v);
        }
    }
}
