namespace Bit.BlazorUI;

/// <summary>
/// How a language is read: as code, as markup or as a diff.
/// </summary>
internal enum BitCodeLanguageMode
{
    General,
    Markup,
    Diff,
}

/// <summary>
/// A language described well enough to highlight it: its words, its comments, its strings and the switches of its
/// lexical rules. Data rather than a grammar, so one description serves every highlighter of the packages: .NET's
/// (<see cref="BitCodeHighlighter"/>), the AI package's, which converts its public BitAiLanguageDefinition to one, and
/// BitCodeEditor's tokenizer in the browser, which is handed it as JSON.
/// </summary>
/// <remarks>
/// A word set matches as its comparer does: the built-ins of a language that ignores case are made with
/// <see cref="StringComparer.OrdinalIgnoreCase"/>. The switches a highlighter has no rule for are ignored by it (the
/// editor reads a Razor file as markup, CSS colors as words); <see cref="IndentOnColon"/> is the editor's alone.
/// BitCodeHighlightersTests holds the two engines to the same tokens for what both of them read.
/// </remarks>
internal sealed record BitCodeLanguage
{
    public required string Name { get; init; }
    public IReadOnlyList<string> Aliases { get; init; } = [];
    public BitCodeLanguageMode Mode { get; init; }
    public IReadOnlySet<string> Keywords { get; init; } = new HashSet<string>(StringComparer.Ordinal);
    public IReadOnlySet<string> Types { get; init; } = new HashSet<string>(StringComparer.Ordinal);
    public IReadOnlySet<string> Constants { get; init; } = new HashSet<string>(StringComparer.Ordinal);
    public IReadOnlyList<string> LineComments { get; init; } = ["//"];
    public IReadOnlyList<(string Open, string Close)> BlockComments { get; init; } = [("/*", "*/")];
    public string StringDelimiters { get; init; } = "\"'";
    public bool StringEscapes { get; init; } = true;
    public char StringEscapeCharacter { get; init; } = '\\';
    public bool MultiLineStrings { get; init; }
    // A word followed by a colon is a property, as a key of JSON is.
    public bool ColonProperties { get; init; }
    public bool IgnoreCase { get; init; }
    // An at sign (@Attribute), a bracket at the start of a line ([Attribute]) or a hash (#[derive]).
    public char? AnnotationPrefix { get; init; }
    // An apostrophe before a name is a lifetime or a label ('a, 'outer), as in Rust.
    public bool Lifetimes { get; init; }
    // url(...) holds a string even unquoted, so the "//" of an address is not a comment.
    public bool UrlFunctions { get; init; }
    // The sigil of a variable ($name, ${name}).
    public char? VariablePrefix { get; init; }
    // Verb-Noun is a command and -Name a parameter, as in PowerShell.
    public bool HyphenatedCommands { get; init; }
    // A word may hold hyphens (font-size, --custom-property), as in CSS and YAML.
    public bool HyphenatedWords { get; init; }
    public bool HexColors { get; init; }
    // A line starting with a hash and a word (#if, #region) is a directive, as in C#.
    public bool Preprocessor { get; init; }
    // The words of a shell: a command at the start of each, its options as attributes, its arguments plain.
    public bool Shell { get; init; }
    // The markup of a Razor file, whose at signs bring in C#.
    public bool Razor { get; init; }
    // A capitalized word (List, Console) is read as the name of a type.
    public bool CapitalizedTypes { get; init; } = true;
    // The characters that may come right before a string's delimiter and change how it is read (C#'s @"" and $"").
    public string StringPrefixes { get; init; } = "";
    // Three delimiters in a row open a string that runs to the next three, across lines (Python's """, Java's text blocks,
    // TOML's multi-line strings). Off where a quote is written doubled inside a string, as SQL's '''' is.
    public bool TripleQuotedStrings { get; init; }
    // A run of three or more delimiters opens a raw string that ends at the first run as long (C#'s """).
    public bool RawStrings { get; init; }
    // Enter after a colon adds a level of indentation, as YAML indents.
    public bool IndentOnColon { get; init; }
}
