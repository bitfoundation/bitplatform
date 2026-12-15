namespace Bit.BlazorUI;

/// <summary>
/// The languages registered by default.
/// </summary>
/// <remarks>
/// <para>
/// Chosen by what models actually write in chat: application languages, the data formats around
/// them, and the shell. Anything else falls back to plain text, which renders correctly and simply
/// is not coloured.
/// </para>
/// <para>
/// Each is read off the one set of languages the packages share (the ones BitCodeBlock and
/// BitCodeEditor highlight), so a snippet colors alike in all of them. A definition made from one
/// with <c>with</c> keeps the rules of the built-in it came from that it has no property for (the
/// commands of a shell, the C# of a Razor file, the directives of C#).
/// </para>
/// </remarks>
public static class BitAiBuiltInLanguages
{
    /// <summary>C# and its aliases.</summary>
    public static BitAiLanguageDefinition CSharp { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.CSharp);

    /// <summary>JavaScript and TypeScript.</summary>
    public static BitAiLanguageDefinition JavaScript { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.JavaScript);

    /// <summary>Python.</summary>
    public static BitAiLanguageDefinition Python { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Python);

    /// <summary>JSON.</summary>
    public static BitAiLanguageDefinition Json { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Json);

    /// <summary>HTML and XML.</summary>
    public static BitAiLanguageDefinition Html { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Html);

    /// <summary>Razor: HTML whose at signs bring in C#.</summary>
    public static BitAiLanguageDefinition Razor { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Razor);

    /// <summary>CSS and its preprocessors.</summary>
    public static BitAiLanguageDefinition Css { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Css);

    /// <summary>SQL.</summary>
    public static BitAiLanguageDefinition Sql { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Sql);

    /// <summary>Shell scripts and terminal commands.</summary>
    /// <remarks>
    /// The first word of a command is a function, its options (<c>-o</c>, <c>--output</c>) are
    /// attributes and its arguments plain.
    /// </remarks>
    public static BitAiLanguageDefinition Shell { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Bash);

    /// <summary>PowerShell.</summary>
    /// <remarks>
    /// Its own grammar rather than an alias of the shell: cmdlets are <c>Verb-Noun</c>, parameters
    /// and comparison operators start with a hyphen, variables with a dollar sign, strings escape
    /// with a backtick, and <c>&lt;# #&gt;</c> is a block comment.
    /// </remarks>
    public static BitAiLanguageDefinition PowerShell { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.PowerShell);

    /// <summary>Go.</summary>
    public static BitAiLanguageDefinition Go { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Go);

    /// <summary>Rust.</summary>
    public static BitAiLanguageDefinition Rust { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Rust);

    /// <summary>Java and Kotlin.</summary>
    public static BitAiLanguageDefinition Java { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Java);

    /// <summary>YAML.</summary>
    public static BitAiLanguageDefinition Yaml { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Yaml);

    /// <summary>TOML and INI.</summary>
    public static BitAiLanguageDefinition Toml { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Toml);

    /// <summary>Diff and patch output.</summary>
    public static BitAiLanguageDefinition Diff { get; } = BitAiLanguageDefinition.From(BitCodeLanguages.Diff);

    /// <summary>Every built-in language.</summary>
    public static IReadOnlyList<BitAiLanguageDefinition> All { get; } =
    [
        CSharp, JavaScript, Python, Json, Html, Razor, Css, Sql, Shell, PowerShell, Go, Rust, Java, Yaml, Toml, Diff,
    ];
}
