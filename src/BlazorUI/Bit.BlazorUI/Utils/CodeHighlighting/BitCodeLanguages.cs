namespace Bit.BlazorUI;

/// <summary>
/// The languages the packages highlight, each under its name and its aliases (case ignored): what BitCodeBlock and the AI
/// package's code block color on .NET and what BitCodeEditor's tokenizer colors in the browser. The one place their word
/// lists and switches are written.
/// </summary>
internal static class BitCodeLanguages
{
    /// <summary>C#.</summary>
    internal static BitCodeLanguage CSharp { get; } = new()
    {
        Name = "csharp",
        Aliases = ["cs", "c#", "dotnet"],
        Keywords = Words(
            "abstract", "as", "async", "await", "base", "break", "case", "catch", "checked", "class", "const",
            "continue", "delegate", "do", "else", "enum", "event", "explicit", "extern", "file", "finally", "fixed",
            "for", "foreach", "get", "goto", "if", "implicit", "in", "init", "interface", "internal", "is", "lock",
            "namespace", "new", "operator", "out", "override", "params", "partial", "private", "protected", "public",
            "readonly", "record", "ref", "required", "return", "sealed", "set", "sizeof", "stackalloc", "static",
            "struct", "switch", "this", "throw", "try", "typeof", "unchecked", "unsafe", "using", "virtual",
            "volatile", "when", "where", "while", "with", "yield", "nameof", "not", "and", "or"),
        Types = Words(
            "bool", "byte", "char", "decimal", "double", "dynamic", "float", "int", "long", "nint", "nuint",
            "object", "sbyte", "short", "string", "uint", "ulong", "ushort", "var", "void", "Task", "ValueTask",
            "List", "Dictionary", "IEnumerable", "IAsyncEnumerable", "Span"),
        Constants = Words("true", "false", "null", "default"),
        AnnotationPrefix = '[',
        Preprocessor = true,
        StringPrefixes = "@$",
        RawStrings = true,
    };

    /// <summary>JavaScript and TypeScript.</summary>
    internal static BitCodeLanguage JavaScript { get; } = new()
    {
        Name = "javascript",
        Aliases = ["js", "jsx", "typescript", "ts", "tsx", "mjs", "cjs"],
        Keywords = Words(
            "as", "async", "await", "break", "case", "catch", "class", "const", "continue", "debugger", "declare",
            "default", "delete", "do", "else", "enum", "export", "extends", "finally", "for", "from", "function",
            "get", "if", "implements", "import", "in", "instanceof", "interface", "let", "new", "of", "private",
            "protected", "public", "readonly", "return", "satisfies", "set", "static", "super", "switch", "this",
            "throw", "try", "type", "typeof", "var", "void", "while", "yield", "namespace"),
        Types = Words(
            "any", "bigint", "boolean", "never", "number", "object", "string", "symbol", "unknown", "Array", "Map",
            "Promise", "Record", "Set", "Date", "RegExp", "Error"),
        Constants = Words("true", "false", "null", "undefined", "NaN", "Infinity"),
        StringDelimiters = "\"'`",
        AnnotationPrefix = '@',
    };

    /// <summary>Python.</summary>
    internal static BitCodeLanguage Python { get; } = new()
    {
        Name = "python",
        Aliases = ["py", "python3"],
        Keywords = Words(
            "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del", "elif", "else",
            "except", "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "match", "nonlocal",
            "not", "or", "pass", "raise", "return", "try", "while", "with", "yield"),
        Types = Words("bool", "bytes", "dict", "float", "frozenset", "int", "list", "set", "str", "tuple", "type"),
        Constants = Words("True", "False", "None", "self", "cls"),
        LineComments = ["#"],
        BlockComments = [],
        AnnotationPrefix = '@',
        TripleQuotedStrings = true,
    };

    /// <summary>JSON.</summary>
    internal static BitCodeLanguage Json { get; } = new()
    {
        Name = "json",
        Aliases = ["jsonc", "json5"],
        Constants = Words("true", "false", "null"),
        StringDelimiters = "\"",
        ColonProperties = true,
        CapitalizedTypes = false,
    };

    /// <summary>HTML, XML and the XML of XAML and MSBuild.</summary>
    internal static BitCodeLanguage Html { get; } = new()
    {
        Name = "html",
        Aliases = ["xml", "svg", "xhtml", "vue", "xaml", "csproj", "props", "targets"],
        Mode = BitCodeLanguageMode.Markup,
        LineComments = [],
        BlockComments = [("<!--", "-->")],
    };

    /// <summary>Razor: HTML with C# brought in by its at signs.</summary>
    internal static BitCodeLanguage Razor { get; } = new()
    {
        Name = "razor",
        Aliases = ["cshtml", "blazor"],
        Mode = BitCodeLanguageMode.Markup,
        LineComments = [],
        BlockComments = [("<!--", "-->")],
        Razor = true,
    };

    /// <summary>CSS and its preprocessors.</summary>
    internal static BitCodeLanguage Css { get; } = new()
    {
        Name = "css",
        Aliases = ["scss", "sass", "less"],
        Keywords = Words("important"),
        Constants = Words("inherit", "initial", "unset", "revert", "none", "auto", "currentColor", "currentcolor", "transparent"),
        ColonProperties = true,
        UrlFunctions = true,
        HyphenatedWords = true,
        HexColors = true,
        AnnotationPrefix = '@',
        VariablePrefix = '$',
        CapitalizedTypes = false,
    };

    /// <summary>SQL.</summary>
    internal static BitCodeLanguage Sql { get; } = new()
    {
        Name = "sql",
        Aliases = ["postgresql", "mysql", "tsql", "sqlite", "plsql"],
        Keywords = WordsIgnoringCase(
            "select", "from", "where", "insert", "into", "values", "update", "set", "delete", "create", "alter",
            "drop", "table", "index", "view", "join", "inner", "left", "right", "full", "outer", "on", "group", "by",
            "order", "having", "limit", "offset", "union", "all", "distinct", "as", "and", "or", "not", "in",
            "exists", "between", "like", "case", "when", "then", "else", "end", "with", "returning", "primary",
            "foreign", "key", "references", "constraint", "default", "cascade", "begin", "commit", "rollback", "is"),
        Types = WordsIgnoringCase(
            "int", "integer", "bigint", "text", "varchar", "nvarchar", "boolean", "bit", "timestamp", "date",
            "datetime", "numeric", "decimal", "uuid", "jsonb"),
        Constants = WordsIgnoringCase("null", "true", "false"),
        LineComments = ["--"],
        IgnoreCase = true,
        CapitalizedTypes = false,
    };

    /// <summary>The shell: Bash and the commands of a terminal.</summary>
    internal static BitCodeLanguage Bash { get; } = new()
    {
        Name = "bash",
        Aliases = ["sh", "shell", "zsh", "console", "terminal", "cli"],
        Keywords = Words(
            "if", "then", "else", "elif", "fi", "for", "while", "until", "do", "done", "case", "esac", "function",
            "return", "export", "local", "source", "alias", "unset", "exit", "trap", "shift", "declare", "readonly",
            "in", "sudo"),
        Constants = Words("true", "false"),
        LineComments = ["#"],
        BlockComments = [],
        MultiLineStrings = true,
        VariablePrefix = '$',
        Shell = true,
        CapitalizedTypes = false,
    };

    /// <summary>PowerShell.</summary>
    internal static BitCodeLanguage PowerShell { get; } = new()
    {
        Name = "powershell",
        Aliases = ["ps1", "pwsh", "ps", "posh"],
        Keywords = WordsIgnoringCase(
            "begin", "break", "catch", "class", "continue", "data", "define", "do", "dynamicparam", "else",
            "elseif", "end", "enum", "exit", "filter", "finally", "for", "foreach", "from", "function", "hidden",
            "if", "in", "inlinescript", "param", "process", "return", "static", "switch", "throw", "trap", "try",
            "until", "using", "var", "while", "workflow", "-eq", "-ne", "-gt", "-ge", "-lt", "-le", "-like",
            "-notlike", "-match", "-notmatch", "-contains", "-notcontains", "-in", "-notin", "-replace", "-split",
            "-join", "-and", "-or", "-not", "-xor", "-is", "-isnot", "-as", "-band", "-bor", "-bxor", "-bnot",
            "-shl", "-shr", "-f", "-ceq", "-ieq", "-cne", "-ine", "-clike", "-ilike", "-cmatch", "-imatch"),
        Types = WordsIgnoringCase(
            "string", "int", "long", "bool", "double", "decimal", "char", "byte", "array", "hashtable",
            "pscustomobject", "psobject", "datetime", "timespan", "guid", "switch", "object", "void", "scriptblock",
            "regex", "xml", "uri", "version", "ordered"),
        Constants = WordsIgnoringCase("$true", "$false", "$null"),
        LineComments = ["#"],
        BlockComments = [("<#", "#>")],
        StringEscapeCharacter = '`',
        MultiLineStrings = true,
        IgnoreCase = true,
        AnnotationPrefix = '[',
        VariablePrefix = '$',
        HyphenatedCommands = true,
        Shell = true,
        CapitalizedTypes = false,
    };

    /// <summary>Go.</summary>
    internal static BitCodeLanguage Go { get; } = new()
    {
        Name = "go",
        Aliases = ["golang"],
        Keywords = Words(
            "break", "case", "chan", "const", "continue", "default", "defer", "else", "fallthrough", "for", "func",
            "go", "goto", "if", "import", "interface", "map", "package", "range", "return", "select", "struct",
            "switch", "type", "var"),
        Types = Words(
            "bool", "byte", "complex64", "complex128", "error", "float32", "float64", "int", "int8", "int16", "int32",
            "int64", "rune", "string", "uint", "uint8", "uint16", "uint32", "uint64", "uintptr", "any"),
        Constants = Words("true", "false", "nil", "iota"),
        StringDelimiters = "\"`'",
    };

    /// <summary>Rust.</summary>
    internal static BitCodeLanguage Rust { get; } = new()
    {
        Name = "rust",
        Aliases = ["rs"],
        Keywords = Words(
            "as", "async", "await", "break", "const", "continue", "crate", "dyn", "else", "enum", "extern", "fn",
            "for", "if", "impl", "in", "let", "loop", "match", "mod", "move", "mut", "pub", "ref", "return", "self",
            "static", "struct", "super", "trait", "type", "unsafe", "use", "where", "while"),
        Types = Words(
            "bool", "char", "f32", "f64", "i8", "i16", "i32", "i64", "i128", "isize", "str", "String", "u8", "u16",
            "u32", "u64", "u128", "usize", "Vec", "Option", "Result", "Box"),
        Constants = Words("true", "false", "None", "Some", "Ok", "Err"),
        AnnotationPrefix = '#',
        Lifetimes = true,
    };

    /// <summary>Java and the languages of its platform.</summary>
    internal static BitCodeLanguage Java { get; } = new()
    {
        Name = "java",
        Aliases = ["kotlin", "kt", "groovy", "scala"],
        Keywords = Words(
            "abstract", "assert", "break", "case", "catch", "class", "const", "continue", "default", "do", "else",
            "enum", "extends", "final", "finally", "for", "if", "implements", "import", "instanceof", "interface",
            "native", "new", "package", "private", "protected", "public", "return", "static", "strictfp", "super",
            "switch", "synchronized", "this", "throw", "throws", "transient", "try", "val", "var", "volatile",
            "while", "fun", "when"),
        Types = Words(
            "boolean", "byte", "char", "double", "float", "int", "long", "short", "void", "String", "Integer",
            "Boolean", "List", "Map", "Set", "Optional"),
        Constants = Words("true", "false", "null"),
        AnnotationPrefix = '@',
        TripleQuotedStrings = true,
    };

    /// <summary>YAML.</summary>
    internal static BitCodeLanguage Yaml { get; } = new()
    {
        Name = "yaml",
        Aliases = ["yml"],
        Constants = Words("true", "false", "null", "yes", "no", "on", "off", "~"),
        LineComments = ["#"],
        BlockComments = [],
        ColonProperties = true,
        HyphenatedWords = true,
        CapitalizedTypes = false,
        IndentOnColon = true,
    };

    /// <summary>TOML and INI files.</summary>
    internal static BitCodeLanguage Toml { get; } = new()
    {
        Name = "toml",
        Aliases = ["ini", "cfg", "conf", "properties", "editorconfig"],
        Constants = Words("true", "false"),
        LineComments = ["#", ";"],
        BlockComments = [],
        ColonProperties = true,
        CapitalizedTypes = false,
        TripleQuotedStrings = true,
    };

    /// <summary>A diff or a patch.</summary>
    internal static BitCodeLanguage Diff { get; } = new()
    {
        Name = "diff",
        Aliases = ["patch"],
        Mode = BitCodeLanguageMode.Diff,
        LineComments = [],
        BlockComments = [],
        StringDelimiters = "",
    };

    /// <summary>
    /// Every language, in the order above.
    /// </summary>
    internal static IReadOnlyList<BitCodeLanguage> All { get; } =
        [CSharp, JavaScript, Python, Json, Html, Razor, Css, Sql, Bash, PowerShell, Go, Rust, Java, Yaml, Toml, Diff];

    private static readonly Dictionary<string, BitCodeLanguage> _byName = CreateIndex();

    /// <summary>
    /// The language of a name or an alias, case and surrounding white space ignored; <see langword="null"/> for one no
    /// language has.
    /// </summary>
    internal static BitCodeLanguage? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;

        return _byName.TryGetValue(name.Trim(), out var language) ? language : null;
    }

    private static Dictionary<string, BitCodeLanguage> CreateIndex()
    {
        var index = new Dictionary<string, BitCodeLanguage>(StringComparer.OrdinalIgnoreCase);

        foreach (var language in All)
        {
            index[language.Name] = language;

            foreach (var alias in language.Aliases) index[alias] = language;
        }

        return index;
    }

    private static HashSet<string> Words(params string[] words) => new(words, StringComparer.Ordinal);

    private static HashSet<string> WordsIgnoringCase(params string[] words) => new(words, StringComparer.OrdinalIgnoreCase);
}
