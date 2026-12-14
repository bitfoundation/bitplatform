using System.Text.Json.Nodes;

namespace Bit.BlazorUI;

/// <summary>
/// A language <see cref="BitCodeEditor"/> highlights, described as data: its words, its comments and its strings. The
/// editor's tokenizer reads it a line at a time in the browser, so a half-written string or comment colors as far as it
/// goes and nothing ever fails on code that is still being typed.
/// </summary>
/// <remarks>
/// Hand the editor an app's own languages through <see cref="BitCodeEditor.Languages"/>; one named as a built-in (or as
/// one of its aliases) replaces it in that editor.
/// </remarks>
public class BitCodeEditorLanguage
{
    /// <summary>
    /// The name <see cref="BitCodeEditor.Language"/> selects the language by, matched without regard to case.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// The name of the language as people read it ("C#", "TypeScript"), which screen readers hear in the editor's
    /// description. Defaults to <see cref="Name"/>.
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Other names that select the language.
    /// </summary>
    public IReadOnlyList<string>? Aliases { get; set; }

    /// <summary>
    /// Words colored as keywords.
    /// </summary>
    public IReadOnlyList<string>? Keywords { get; set; }

    /// <summary>
    /// Words colored as type names.
    /// </summary>
    public IReadOnlyList<string>? Types { get; set; }

    /// <summary>
    /// Words colored as constants, such as <c>true</c>, <c>false</c> and <c>null</c>.
    /// </summary>
    public IReadOnlyList<string>? Constants { get; set; }

    /// <summary>
    /// What starts a comment that runs to the end of the line, such as <c>//</c> or <c>#</c>.
    /// </summary>
    public IReadOnlyList<string>? LineComments { get; set; }

    /// <summary>
    /// What starts a block comment, such as <c>/*</c>. A block comment may run over several lines.
    /// </summary>
    public string? BlockCommentStart { get; set; }

    /// <summary>
    /// What ends a block comment, such as <c>*/</c>.
    /// </summary>
    public string? BlockCommentEnd { get; set; }

    /// <summary>
    /// The characters that delimit a string, each one on its own: <c>"\"'"</c> for double and single quotes.
    /// </summary>
    public string? StringDelimiters { get; set; }

    /// <summary>
    /// The character that escapes the next one inside a string. Defaults to a backslash; an empty string for none.
    /// </summary>
    public string? EscapeCharacter { get; set; }

    /// <summary>
    /// Whether a string may run over several lines.
    /// </summary>
    public bool MultilineStrings { get; set; }

    /// <summary>
    /// Whether words are matched without regard to case, as in SQL.
    /// </summary>
    public bool IgnoreCase { get; set; }

    /// <summary>
    /// Whether a word or a string followed by a colon is a property, as the keys of JSON and YAML are.
    /// </summary>
    public bool ColonProperties { get; set; }

    /// <summary>
    /// Whether a word may hold hyphens, as CSS properties and YAML keys do.
    /// </summary>
    public bool HyphenatedWords { get; set; }

    /// <summary>
    /// The character that starts a variable, such as <c>$</c>: it and the name after it are colored as a variable.
    /// </summary>
    public string? VariablePrefix { get; set; }

    /// <summary>
    /// The character that starts an annotation or attribute, such as <c>@</c>. A <c>[</c> counts only at the start of a
    /// line, the way C# writes attributes.
    /// </summary>
    public string? AnnotationPrefix { get; set; }

    /// <summary>
    /// Whether the language is markup (tags, attributes, entities and comments, as HTML and XML are written), which the
    /// word lists and string settings then do not apply to.
    /// </summary>
    public bool Markup { get; set; }

    /// <summary>
    /// The bracket pairs, each opening character followed by its closing one: <c>"()[]{}"</c> when unset, none for an
    /// empty string. The editor marks a bracket's partner, closes a pair as its opening bracket is typed, and indents
    /// after an opening one.
    /// </summary>
    public string? Brackets { get; set; }

    /// <summary>
    /// Whether Enter after a colon adds a level of indentation, as YAML and Python are indented.
    /// </summary>
    public bool IndentOnColon { get; set; }

    // The form the script reads (CodeEditorLanguageData): a markup language is a mode of its own there.
    internal JsonObject ToScript() => new()
    {
        ["name"] = Name,
        ["aliases"] = Array(Aliases),
        ["mode"] = Markup ? "markup" : "general",
        ["keywords"] = Array(Keywords),
        ["types"] = Array(Types),
        ["constants"] = Array(Constants),
        ["lineComments"] = Array(LineComments),
        ["blockCommentStart"] = BlockCommentStart,
        ["blockCommentEnd"] = BlockCommentEnd,
        ["stringDelimiters"] = StringDelimiters,
        ["escapeCharacter"] = EscapeCharacter,
        ["multilineStrings"] = MultilineStrings,
        ["ignoreCase"] = IgnoreCase,
        ["colonProperties"] = ColonProperties,
        ["hyphenatedWords"] = HyphenatedWords,
        ["variablePrefix"] = VariablePrefix,
        ["annotationPrefix"] = AnnotationPrefix,
        ["brackets"] = Brackets,
        ["indentOnColon"] = IndentOnColon,
    };

    // The built-in language of a name or an alias in the same form, or null for a name no built-in has (plain text and
    // Markdown are the script's own). It is the description the packages' highlighters share (BitCodeLanguages), which the
    // script holds no copy of: Markup and Razor read as its markup mode, and the rules it has no counterpart for (the C# of
    // a Razor file, CSS hex colors) are left out.
    internal static JsonObject? BuiltInScript(string? name) => BitCodeLanguages.Find(name) is { } language ? ToScript(language) : null;

    private static JsonObject ToScript(BitCodeLanguage language) => new()
    {
        ["name"] = language.Name,
        ["aliases"] = Array(language.Aliases),
        ["mode"] = language.Mode switch { BitCodeLanguageMode.Markup => "markup", BitCodeLanguageMode.Diff => "diff", _ => "general" },
        ["keywords"] = Array(language.Keywords),
        ["types"] = Array(language.Types),
        ["constants"] = Array(language.Constants),
        ["lineComments"] = Array(language.LineComments),
        ["blockCommentStart"] = language.BlockComments.Count > 0 ? language.BlockComments[0].Open : null,
        ["blockCommentEnd"] = language.BlockComments.Count > 0 ? language.BlockComments[0].Close : null,
        ["stringDelimiters"] = language.StringDelimiters,
        ["escapeCharacter"] = language.StringEscapes ? language.StringEscapeCharacter.ToString() : "",
        ["multilineStrings"] = language.MultiLineStrings,
        ["ignoreCase"] = language.IgnoreCase,
        ["colonProperties"] = language.ColonProperties,
        ["hyphenatedWords"] = language.HyphenatedWords,
        ["variablePrefix"] = language.VariablePrefix?.ToString(),
        ["annotationPrefix"] = language.AnnotationPrefix?.ToString(),
        ["indentOnColon"] = language.IndentOnColon,
        ["preprocessor"] = language.Preprocessor,
        ["stringPrefixes"] = language.StringPrefixes,
        ["rawStrings"] = language.RawStrings,
        ["hyphenatedCommands"] = language.HyphenatedCommands,
        ["urlFunctions"] = language.UrlFunctions,
        ["capitalizedTypes"] = language.CapitalizedTypes,
        ["tripleQuotedStrings"] = language.TripleQuotedStrings,
        ["lifetimes"] = language.Lifetimes,
        ["shell"] = language.Shell,
    };

    private static JsonArray? Array(IEnumerable<string>? words) => words is null ? null : new([.. words.Select(w => (JsonNode?)JsonValue.Create(w))]);
}
