namespace Bit.BlazorUI;

/// <summary>
/// The one syntax highlighter of the packages: lexical, total and run on .NET, over the languages of
/// <see cref="BitCodeLanguages"/>. BitCodeBlock draws its code with it, so a block is highlighted by the render that draws
/// it - prerendered and static ones included - and so does the AI package's code block (BitAiSyntaxHighlighter).
/// </summary>
/// <remarks>
/// <para>
/// Lexical rather than syntactic, and therefore total: a fragment still being written (a half-streamed answer, a string
/// not closed yet) colors as far as it goes and nothing ever fails.
/// </para>
/// <para>
/// Only the spans of a kind are returned, in order and never overlapping: the gaps between them are plain text, so a
/// renderer walks the tokens and writes the gaps out as they are.
/// </para>
/// <para>
/// BitCodeEditor tokenizes in the browser, a line at a time as it is typed, so it keeps a tokenizer of its own
/// (BitCodeEditorTokenizer.ts) - but it reads the same <see cref="BitCodeLanguage"/> definitions, which the editor hands
/// its script, and draws the same kinds of tokens. A word list or a switch changed here changes all three.
/// </para>
/// </remarks>
internal static class BitCodeHighlighter
{
    // The kinds of tokens, from 1 (0 is plain text) in the order of the kinds of the editor's tokenizer
    // (CodeEditorTokenizer.KINDS, which numbers them one less) and of the classes BitCodeBlock draws them with.
    // BitAiTokenKind orders Function after Operator and Punctuation, so the AI package maps them by a table.
    internal const int Keyword = 1;
    internal const int Type = 2;
    internal const int String = 3;
    internal const int Number = 4;
    internal const int Comment = 5;
    internal const int Function = 6;
    internal const int Operator = 7;
    internal const int Punctuation = 8;
    internal const int Property = 9;
    internal const int Tag = 10;
    internal const int Attribute = 11;
    internal const int Constant = 12;
    internal const int Inserted = 13;
    internal const int Deleted = 14;
    internal const int Meta = 15;
    internal const int Label = 16;
    internal const int Variable = 17;

    /// <summary>
    /// The number of kinds, the largest kind included.
    /// </summary>
    internal const int KindCount = Variable;



    /// <summary>
    /// The spans of a kind in the code, in order. Empty for a language <see cref="BitCodeLanguages"/> does not know, which
    /// is then drawn as plain text.
    /// </summary>
    internal static List<BitCodeToken> Highlight(string? code, string? language) => Highlight(code, BitCodeLanguages.Find(language));

    /// <summary>
    /// The spans of a kind in the code, read as the language describes it. Empty for no language, which is then drawn as
    /// plain text.
    /// </summary>
    internal static List<BitCodeToken> Highlight(string? code, BitCodeLanguage? language)
    {
        if (string.IsNullOrEmpty(code) || language is null) return [];

        var tokens = new List<BitCodeToken>(Math.Max(8, code.Length / 6));

        switch (language.Mode)
        {
            case BitCodeLanguageMode.Diff: ScanDiff(code, tokens); break;
            case BitCodeLanguageMode.Markup: ScanMarkup(code, language.Razor, tokens); break;
            default: ScanGeneral(code, language, tokens); break;
        }

        return tokens;
    }

    private static HashSet<string> Words(params string[] words) => new(words, StringComparer.Ordinal);



    private static void ScanGeneral(string code, BitCodeLanguage language, List<BitCodeToken> tokens)
    {
        var i = 0;

        // Whether the next word is the command of a line of a shell: its first word, or the first after a pipe, a
        // separator or an opening of a subshell.
        var commandPosition = true;

        while (i < code.Length)
        {
            var c = code[i];

            if (c == '\n')
            {
                // A line ending in a backslash (or PowerShell's backtick) goes on with the arguments of its command.
                var continued = i > 0 && (code[i - 1] == '\\' || code[i - 1] == '`' || (i > 1 && code[i - 1] == '\r' && code[i - 2] is '\\' or '`'));
                commandPosition = language.Shell && continued is false;
                i++;
                continue;
            }

            if (char.IsWhiteSpace(c)) { i++; continue; }

            // Before comments, because the "//" in url(https://example.com) is not one.
            if (language.UrlFunctions && TryUrlFunction(code, i, tokens, out var urlEnd))
            {
                i = urlEnd;
                continue;
            }

            if (language.Preprocessor && c == '#' && IsLineStart(code, i) && i + 1 < code.Length && char.IsAsciiLetter(code[i + 1]))
            {
                var end = LineEnd(code, i);
                tokens.Add(new(Meta, i, end - i));
                i = end;
                continue;
            }

            if (TryLineComment(code, i, language, out var commentEnd))
            {
                tokens.Add(new(Comment, i, commentEnd - i));
                i = commentEnd;
                continue;
            }

            if (TryBlockComment(code, i, language, out var blockEnd))
            {
                tokens.Add(new(Comment, i, blockEnd - i));
                i = blockEnd;
                continue;
            }

            if (language.Lifetimes && c == '\'' && TryLifetime(code, i, out var lifetimeEnd))
            {
                tokens.Add(new(Label, i, lifetimeEnd - i));
                i = lifetimeEnd;
                continue;
            }

            if (language.VariablePrefix == c && TryVariable(code, i, out var variableEnd))
            {
                tokens.Add(new(language.Constants.Contains(code[i..variableEnd]) ? Constant : Variable, i, variableEnd - i));
                i = variableEnd;
                commandPosition = false;
                continue;
            }

            if ((language.HyphenatedCommands || language.Shell) && c == '-' && TryParameter(code, i, language, tokens, out var parameterEnd))
            {
                i = parameterEnd;
                continue;
            }

            if (language.HexColors && c == '#' && TryHexColor(code, i, out var hexEnd))
            {
                tokens.Add(new(Number, i, hexEnd - i));
                i = hexEnd;
                continue;
            }

            // A string after its prefixes (C#'s @"", $"", $@"" and $"""): verbatim when an at sign is among them.
            if (language.StringPrefixes.Contains(c) && TryPrefixedString(code, i, language, out var prefixedEnd))
            {
                tokens.Add(new(String, i, prefixedEnd - i));
                i = prefixedEnd;
                commandPosition = false;
                continue;
            }

            if (language.StringDelimiters.Contains(c))
            {
                var end = ScanString(code, i, language);

                // A quoted name followed by a colon is a key ("name": in JSON, "a key": in YAML), quotes and all, the
                // way a bare word followed by one is in these languages. A value is followed by anything else.
                var kind = language.ColonProperties && end > i + 1 && code[end - 1] == c && NextNonSpace(code, end) == ':'
                    ? Property
                    : String;

                tokens.Add(new(kind, i, end - i));
                i = end;
                commandPosition = false;
                continue;
            }

            // The words of a shell. PowerShell's are expressions as well, so past its command (a cmdlet, dotnet, git) they
            // are read as code: an operator, a member access and a number of its own.
            if (language.Shell && IsShellWordChar(c) && (language.HyphenatedCommands is false || commandPosition))
            {
                var end = i;
                while (end < code.Length && IsShellWordChar(code[end])) end++;

                // An assignment before a command (NAME=value) leaves the command still to come.
                var word = code[i..end];
                var kind = language.Constants.Contains(word) ? Constant
                         : language.Keywords.Contains(word) ? Keyword
                         : commandPosition && word.Contains('=') is false && char.IsAsciiDigit(c) is false ? Function
                         : char.IsAsciiDigit(c) && IsNumber(word) ? Number
                         : -1;

                // A Verb-Noun word is a command of PowerShell wherever it is.
                if (kind < 0 && language.HyphenatedCommands && IsVerbNoun(word)) kind = Function;

                if (kind >= 0) tokens.Add(new(kind, i, end - i));

                // A keyword (if, then, do) is followed by a command; a command or an argument by its arguments.
                commandPosition = kind == Keyword || (commandPosition && word.Contains('=') && kind != Function);
                i = end;
                continue;
            }

            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < code.Length && char.IsAsciiDigit(code[i + 1])))
            {
                var end = ScanNumber(code, i);
                tokens.Add(new(Number, i, end - i));
                i = end;
                continue;
            }

            if (language.AnnotationPrefix == c && TryAnnotation(code, i, language, tokens, out var annotationEnd))
            {
                i = annotationEnd;
                continue;
            }

            if (IsWordStart(c) || (language.HyphenatedWords && c == '-' && IsHyphenatedWordStart(code, i)))
            {
                var end = i;
                while (end < code.Length && (IsWordChar(code[end]) || (language.HyphenatedWords && code[end] == '-'))) end++;

                // Verb-Noun is a command whatever the words are, so Get-ChildItem is a function even though neither half
                // is followed by a parenthesis.
                if (language.HyphenatedCommands && end + 1 < code.Length && code[end] == '-' && char.IsLetter(code[end + 1]))
                {
                    while (end + 1 < code.Length && code[end] == '-' && char.IsLetter(code[end + 1]))
                    {
                        end++;
                        while (end < code.Length && IsWordChar(code[end])) end++;
                    }

                    tokens.Add(new(Function, i, end - i));
                    i = end;
                    continue;
                }

                var kind = Classify(code[i..end], code, end, language);
                if (kind >= 0) tokens.Add(new(kind, i, end - i));
                i = end;
                continue;
            }

            if (IsPunctuation(c))
            {
                tokens.Add(new(Punctuation, i, 1));

                if (language.Shell) commandPosition = c is ';' or '(' or '{';

                i++;
                continue;
            }

            if (IsOperator(c))
            {
                var end = i;
                while (end < code.Length && IsOperator(code[end])) end++;
                tokens.Add(new(Operator, i, end - i));

                // A pipe, an "and" or an "or" of a shell is followed by another command.
                if (language.Shell) commandPosition = code[i] is '|' or '&';

                i = end;
                continue;
            }

            i++;
        }
    }

    private static int Classify(string word, string code, int end, BitCodeLanguage language)
    {
        if (language.Constants.Contains(word)) return Constant;
        if (language.Keywords.Contains(word)) return Keyword;
        if (language.Types.Contains(word)) return Type;

        var next = NextNonSpace(code, end);
        if (next == '(') return Function;
        if (language.ColonProperties && next == ':') return Property;
        // A custom property of CSS read rather than declared, as in var(--name).
        if (language.HyphenatedWords && word.StartsWith("--", StringComparison.Ordinal)) return Variable;
        if (language.CapitalizedTypes && char.IsUpper(word[0]) && word.Length > 1) return Type;

        return -1;
    }


    private static bool IsLineStart(string code, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (code[i] == '\n') return true;
            if (code[i] is not (' ' or '\t' or '\r')) return false;
        }

        return true;
    }

    private static int LineEnd(string code, int index)
    {
        var newline = code.IndexOf('\n', index);
        var end = newline < 0 ? code.Length : newline;

        // A "\r\n" ending keeps its "\r" out of the token.
        return end > index && code[end - 1] == '\r' ? end - 1 : end;
    }

    // An annotation is its prefix and a name, or a path such as tokio::main. A bracket only introduces one at the start
    // of a line; elsewhere, as in items[index], it is an indexer. A hash may be followed by "[" or "![", which is how
    // Rust writes #[derive] and #![allow]. A CSS at-rule (@media) is a name with hyphens in it.
    // An annotation: its prefix and its name as one attribute (@Component, @media), or - in brackets - the bracket as
    // punctuation and the name as the attribute ([Parameter] at the start of a line, Rust's #[derive] and #![allow], whose
    // hash is the attribute's too). Elsewhere a bracket is an indexer (items[index]).
    private static bool TryAnnotation(string code, int start, BitCodeLanguage language, List<BitCodeToken> tokens, out int end)
    {
        var prefix = code[start];
        end = start + 1;

        if (prefix == '[' && IsLineStart(code, start) is false) return false;

        var bracket = prefix == '[' ? start : -1;
        if (prefix == '#')
        {
            var at = end < code.Length && code[end] == '!' ? end + 1 : end;
            if (at < code.Length && code[at] == '[') { bracket = at; end = at + 1; }
        }

        var nameStart = end;
        if (end >= code.Length || IsWordStart(code[end]) is false) return false;

        // A path is one name (tokio::main).
        while (end < code.Length)
        {
            if (IsWordChar(code[end]) || (language.HyphenatedWords && code[end] == '-')) end++;
            else if (MatchesAt(code, end, "::") && end + 2 < code.Length && IsWordStart(code[end + 2])) end += 2;
            else break;
        }

        if (bracket < 0)
        {
            tokens.Add(new(Attribute, start, end - start));
            return true;
        }

        if (bracket > start) tokens.Add(new(Attribute, start, bracket - start));
        tokens.Add(new(Punctuation, bracket, 1));
        tokens.Add(new(Attribute, nameStart, end - nameStart));
        return true;
    }

    // A sigil and a name, as in $name, $env:Path, $_, $1 or ${a name}. A sigil on its own is an operator.
    private static bool TryVariable(string code, int start, out int end)
    {
        end = start + 1;
        if (end >= code.Length) return false;

        if (code[end] == '{')
        {
            var close = code.IndexOf('}', end);
            if (close < 0 || code.IndexOf('\n', end, close - end) >= 0) return false;
            end = close + 1;
            return true;
        }

        if (code[end] is '_' or '$' or '?' or '^' or '@' or '#' or '!' || char.IsAsciiDigit(code[end]))
        {
            end++;
            while (end < code.Length && IsWordChar(code[end]) && code[end] != '$') end++;
            return true;
        }

        if (char.IsLetter(code[end]) is false) return false;
        while (end < code.Length && ((IsWordChar(code[end]) && code[end] != '$') || (code[end] == ':' && end + 1 < code.Length && IsWordStart(code[end + 1])))) end++;
        return true;
    }

    // A hyphen (or two) and a word, after whitespace or at the start: a keyword such as -eq when the language lists it,
    // otherwise a parameter such as -Recurse or --global.
    private static bool TryParameter(string code, int start, BitCodeLanguage language, List<BitCodeToken> tokens, out int end)
    {
        end = start + 1;
        if (language.Shell && end < code.Length && code[end] == '-') end++;
        if (end >= code.Length || char.IsLetter(code[end]) is false) return false;
        if (start > 0 && char.IsWhiteSpace(code[start - 1]) is false && code[start - 1] is not ('(' or '{' or ',' or ';' or '|')) return false;

        while (end < code.Length && (IsWordChar(code[end]) || (language.Shell && code[end] == '-' && end + 1 < code.Length && char.IsLetterOrDigit(code[end + 1])))) end++;
        var word = code[start..end];
        var kind = language.Keywords.Contains(word) ? Keyword : Attribute;
        tokens.Add(new(kind, start, end - start));
        return true;
    }

    // A Rust lifetime or loop label, such as 'a, 'static, or 'outer. A name closed by a second apostrophe, as in 'a', is
    // a character literal instead.
    private static bool TryLifetime(string code, int start, out int end)
    {
        end = start + 1;
        if (end >= code.Length || (char.IsLetter(code[end]) || code[end] == '_') is false) return false;

        while (end < code.Length && (char.IsLetterOrDigit(code[end]) || code[end] == '_')) end++;
        return end >= code.Length || code[end] != '\'';
    }

    // A color of CSS (#fff, #0065ef80) rather than the id of a selector (#main): three, four, six or eight hex digits
    // followed by no other letter.
    private static bool TryHexColor(string code, int start, out int end)
    {
        end = start + 1;
        while (end < code.Length && char.IsAsciiHexDigit(code[end])) end++;

        var length = end - start - 1;
        if (length is not (3 or 4 or 6 or 8)) return false;
        if (end < code.Length && (IsWordChar(code[end]) || code[end] == '-')) return false;

        // A selector is followed by its block or by more of the selector, a color by the rest of its value.
        var next = NextNonSpace(code, end);
        return next is not ('{' or ',') || IsInsideBlock(code, start);
    }

    private static bool IsInsideBlock(string code, int index)
    {
        var lineStart = code.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
        return code.AsSpan(lineStart, index - lineStart).IndexOf(':') >= 0;
    }

    // Reads url(...) as the function name and one string argument, quoted or not, so that neither the "//" of https://
    // nor a parenthesis inside quotes ends it early.
    private static bool TryUrlFunction(string code, int start, List<BitCodeToken> tokens, out int end)
    {
        end = start;
        if (code.AsSpan(start).StartsWith("url(", StringComparison.OrdinalIgnoreCase) is false) return false;
        if (start > 0 && (IsWordChar(code[start - 1]) || code[start - 1] == '-')) return false;

        var open = start + 3;
        var i = open + 1;
        var quote = '\0';

        while (i < code.Length && code[i] != '\n')
        {
            var c = code[i];
            if (c == '\\' && i + 1 < code.Length) { i += 2; continue; }
            if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '"' or '\'') quote = c;
            else if (c == ')') break;
            i++;
        }

        i = Math.Min(i, code.Length);

        tokens.Add(new(Function, start, 3));
        tokens.Add(new(Punctuation, open, 1));
        if (i > open + 1) tokens.Add(new(String, open + 1, i - open - 1));

        end = i;
        if (i < code.Length && code[i] == ')')
        {
            tokens.Add(new(Punctuation, i, 1));
            end = i + 1;
        }

        return true;
    }

    private static char NextNonSpace(string code, int index)
    {
        for (var i = index; i < code.Length; i++)
        {
            if (code[i] is ' ' or '\t') continue;
            return code[i];
        }

        return '\0';
    }

    private static bool TryLineComment(string code, int index, BitCodeLanguage language, out int end)
    {
        end = index;
        foreach (var marker in language.LineComments)
        {
            if (MatchesAt(code, index, marker) is false) continue;

            // The hash of a shell starts a comment only as a word of its own: the # in a URL (or in $#) does not.
            if (language.Shell && index > 0 && char.IsWhiteSpace(code[index - 1]) is false) continue;

            end = LineEnd(code, index);
            return true;
        }

        return false;
    }

    private static bool TryBlockComment(string code, int index, BitCodeLanguage language, out int end)
    {
        end = index;
        foreach (var (open, close) in language.BlockComments)
        {
            if (MatchesAt(code, index, open) is false) continue;
            var closeIndex = code.IndexOf(close, index + open.Length, StringComparison.Ordinal);
            end = closeIndex < 0 ? code.Length : closeIndex + close.Length;
            return true;
        }

        return false;
    }

    private static bool MatchesAt(string code, int index, string value) =>
        value.Length > 0 && index + value.Length <= code.Length && code.AsSpan(index, value.Length).SequenceEqual(value);

    // A string whose delimiter comes after a run of the language's string prefixes, starting at the first of them.
    private static bool TryPrefixedString(string code, int start, BitCodeLanguage language, out int end)
    {
        var p = start;
        var verbatim = false;

        while (p < code.Length && language.StringPrefixes.Contains(code[p]))
        {
            if (code[p] == '@') verbatim = true;
            p++;
        }

        end = p < code.Length && language.StringDelimiters.Contains(code[p]) ? ScanString(code, p, language, verbatim) : start;
        return end > start;
    }

    // Where a string that opens at start ends: past its closing delimiter, or at the end of its line (of the code, for one
    // that may span lines) when nothing closes it. A verbatim string (C#'s @"") reads a doubled delimiter as one and escapes
    // nothing; a raw one (C#'s """) ends at the first run of its delimiter as long as the one that opened it.
    private static int ScanString(string code, int start, BitCodeLanguage language, bool verbatim = false)
    {
        var quote = code[start];

        if (language.RawStrings && start + 2 < code.Length && code[start + 1] == quote && code[start + 2] == quote)
        {
            var run = start;
            while (run < code.Length && code[run] == quote) run++;

            var delimiter = code[start..run];
            var close = code.IndexOf(delimiter, run, StringComparison.Ordinal);
            return close < 0 ? code.Length : close + delimiter.Length;
        }

        if (verbatim)
        {
            for (var j = start + 1; j < code.Length; j++)
            {
                if (code[j] != quote) continue;
                if (j + 1 < code.Length && code[j + 1] == quote) { j++; continue; }
                return j + 1;
            }

            return code.Length;
        }

        // A tripled delimiter opens a string that runs to the matching triple across lines, in the languages that have
        // one: Python docstrings, Java or Kotlin text blocks, TOML's multi-line strings. Read as three ordinary strings,
        // the apostrophe in """It's""" would open a stray literal. Elsewhere it is no string of its own: SQL's '''' is a
        // quote, which read as a triple would run to the end of the code.
        if (language.TripleQuotedStrings && start + 2 < code.Length && code[start + 1] == quote && code[start + 2] == quote)
        {
            var triple = new string(quote, 3);
            for (var j = start + 3; j < code.Length; j++)
            {
                if (language.StringEscapes && code[j] == language.StringEscapeCharacter) { j++; continue; }
                if (MatchesAt(code, j, triple)) return j + 3;
            }

            return code.Length;
        }

        var i = start + 1;

        while (i < code.Length)
        {
            var c = code[i];

            if (language.StringEscapes && c == language.StringEscapeCharacter && i + 1 < code.Length)
            {
                i += 2;
                continue;
            }

            if (c == quote) return i + 1;
            if (c == '\n' && language.MultiLineStrings is false && quote != '`') return i > start + 1 && code[i - 1] == '\r' ? i - 1 : i;
            i++;
        }

        return code.Length;
    }

    private static int ScanNumber(string code, int start)
    {
        var i = start;
        if (i + 1 < code.Length && code[i] == '0' && (code[i + 1] is 'x' or 'X' or 'b' or 'B' or 'o' or 'O'))
        {
            i += 2;
            while (i < code.Length && (char.IsAsciiLetterOrDigit(code[i]) || code[i] == '_')) i++;
            return i;
        }

        var seenDot = false;
        var seenExponent = false;

        while (i < code.Length)
        {
            var c = code[i];
            if (char.IsAsciiDigit(c) || c == '_') { i++; continue; }
            if (c == '.' && seenDot is false && seenExponent is false && i + 1 < code.Length && char.IsAsciiDigit(code[i + 1])) { seenDot = true; i++; continue; }
            if ((c is 'e' or 'E') && seenExponent is false && i + 1 < code.Length
                && (char.IsAsciiDigit(code[i + 1]) || code[i + 1] is '+' or '-'))
            {
                seenExponent = true;
                i += 2;
                continue;
            }

            // A suffix of a literal (10f, 5m, 2L) or a unit of CSS (16px, 1.5rem, 50%).
            if (char.IsAsciiLetter(c) || c == '%') { i++; continue; }
            break;
        }

        return i;
    }

    private static bool IsNumber(string word)
    {
        foreach (var c in word)
        {
            if (char.IsAsciiDigit(c) is false && c is not ('.' or '_')) return false;
        }

        return true;
    }

    private static bool IsVerbNoun(string word)
    {
        var hyphen = word.IndexOf('-');
        return hyphen > 0 && hyphen < word.Length - 1 && char.IsAsciiLetter(word[0]) && char.IsAsciiLetter(word[hyphen + 1]);
    }

    private static bool IsWordStart(char c) => char.IsLetter(c) || c == '_' || c == '$';

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '$';

    // A custom property (--name) or a vendor prefix (-webkit-name) of CSS, never a minus before a number or a space.
    private static bool IsHyphenatedWordStart(string code, int index)
    {
        var i = index + 1;
        if (i < code.Length && code[i] == '-') i++;
        if (i >= code.Length || (char.IsLetter(code[i]) || code[i] == '_') is false) return false;
        return index == 0 || (IsWordChar(code[index - 1]) is false && code[index - 1] != '-');
    }

    // The characters of a word of a shell: a command, an argument, a path or a NAME=value.
    private static bool IsShellWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '.' or '/' or '\\' or ':' or '-' or '+' or '=' or '~' or '%' or ',' or '@';

    // A dot is punctuation, as a member access reads (a.b, a?.b), never part of a run of operators.
    private static bool IsPunctuation(char c) => c is '(' or ')' or '[' or ']' or '{' or '}' or ',' or ';' or '.';

    private static bool IsOperator(char c) =>
        c is '+' or '-' or '*' or '/' or '%' or '=' or '<' or '>' or '!' or '&' or '|' or '^' or '~' or '?' or ':' or '@' or '#';



    private static void ScanMarkup(string code, bool razor, List<BitCodeToken> tokens)
    {
        var i = 0;

        while (i < code.Length)
        {
            var open = razor ? code.IndexOfAny(['<', '@', '&'], i) : code.IndexOfAny(['<', '&'], i);
            if (open < 0) break;

            if (code[open] == '&')
            {
                var entityEnd = EntityEnd(code, open);
                if (entityEnd > open) tokens.Add(new(Constant, open, entityEnd - open));
                i = Math.Max(entityEnd, open + 1);
                continue;
            }

            if (code[open] == '@')
            {
                i = ScanRazor(code, open, tokens);
                continue;
            }

            if (MatchesAt(code, open, "<!--"))
            {
                var close = code.IndexOf("-->", open, StringComparison.Ordinal);
                var end = close < 0 ? code.Length : close + 3;
                tokens.Add(new(Comment, open, end - open));
                i = end;
                continue;
            }

            // A less-than that opens no tag (a < b in the text of a page) is text.
            if (open + 1 >= code.Length || (char.IsLetter(code[open + 1]) || code[open + 1] is '/' or '!' or '?') is false)
            {
                i = open + 1;
                continue;
            }

            var tagEnd = FindTagEnd(code, open);

            ScanTag(code, open, tagEnd, tokens);
            i = tagEnd + 1;
        }
    }

    // The end of a character reference (&amp;, &#169;, &#x2014;) starting at an ampersand, or the ampersand itself for
    // one that is not.
    private static int EntityEnd(string code, int start)
    {
        var i = start + 1;
        var digits = i < code.Length && code[i] == '#';
        var hex = digits && i + 1 < code.Length && code[i + 1] is 'x' or 'X';
        if (digits) i += hex ? 2 : 1;

        var nameStart = i;
        while (i < code.Length && (hex ? char.IsAsciiHexDigit(code[i]) : digits ? char.IsAsciiDigit(code[i]) : IsWordChar(code[i]) && code[i] != '$')) i++;

        return i > nameStart && i < code.Length && code[i] == ';' ? i + 1 : start;
    }

    // The words after an at sign that are Razor's own: the directives of a file and the statements of its markup.
    private static readonly HashSet<string> _razorDirectives = Words(
        "page", "using", "inject", "inherits", "namespace", "implements", "attribute", "layout", "typeparam", "rendermode",
        "model", "preservewhitespace", "code", "functions", "section", "if", "else", "foreach", "for", "while", "do",
        "switch", "try", "catch", "finally", "lock", "await");

    // The directives whose line is C# to its end (@using System.Text, @inject IJSRuntime JS).
    private static readonly HashSet<string> _razorLineDirectives = Words(
        "page", "using", "inject", "inherits", "namespace", "implements", "attribute", "layout", "typeparam", "rendermode",
        "model", "preservewhitespace");

    // An at sign in the markup of a Razor file: a comment (@* *@), a block of C# (@{ }, @code { }), an explicit
    // expression (@( )), a directive or a statement (@using, @if ( )), or an implicit expression (@name.Member). An at
    // sign doubled, or inside a word (an address), is text.
    private static int ScanRazor(string code, int at, List<BitCodeToken> tokens)
    {
        var next = at + 1;

        if (next >= code.Length) return next;
        if (code[next] == '@') return next + 1;
        if (at > 0 && char.IsLetterOrDigit(code[at - 1])) return next;

        var csharp = BitCodeLanguages.CSharp;

        if (code[next] == '*')
        {
            var close = code.IndexOf("*@", next + 1, StringComparison.Ordinal);
            var end = close < 0 ? code.Length : close + 2;
            tokens.Add(new(Comment, at, end - at));
            return end;
        }

        if (code[next] is '{' or '(')
        {
            var end = MatchingEnd(code, next);
            tokens.Add(new(Meta, at, 1));
            tokens.Add(new(Punctuation, next, 1));
            ScanEmbedded(code, next + 1, Math.Min(end, code.Length), csharp, tokens);
            if (end < code.Length) tokens.Add(new(Punctuation, end, 1));
            return Math.Min(end + 1, code.Length);
        }

        if (IsWordStart(code[next]) is false || code[next] == '$') return next;

        var wordEnd = next;
        while (wordEnd < code.Length && IsWordChar(code[wordEnd]) && code[wordEnd] != '$') wordEnd++;

        var word = code[next..wordEnd];

        if (_razorDirectives.Contains(word))
        {
            tokens.Add(new(Keyword, at, wordEnd - at));

            if (_razorLineDirectives.Contains(word))
            {
                var lineEnd = LineEnd(code, wordEnd);
                ScanEmbedded(code, wordEnd, lineEnd, csharp, tokens);
                return lineEnd;
            }

            var i = wordEnd;
            while (i < code.Length && code[i] is ' ' or '\t') i++;

            // @code { } and @functions { } are C# to their closing brace; the condition of a statement is C#, and its
            // body is markup again.
            if (word is "code" or "functions" && i < code.Length && code[i] == '{')
            {
                var end = MatchingEnd(code, i);
                tokens.Add(new(Punctuation, i, 1));
                ScanEmbedded(code, i + 1, Math.Min(end, code.Length), csharp, tokens);
                if (end < code.Length) tokens.Add(new(Punctuation, end, 1));
                return Math.Min(end + 1, code.Length);
            }

            if (i < code.Length && code[i] == '(')
            {
                var end = MatchingEnd(code, i);
                ScanEmbedded(code, i, Math.Min(end + 1, code.Length), csharp, tokens);
                return Math.Min(end + 1, code.Length);
            }

            return wordEnd;
        }

        // An implicit expression runs through its members and the arguments of its calls: @user.Name, @Format(date).
        var expressionEnd = wordEnd;
        while (expressionEnd + 1 < code.Length && code[expressionEnd] == '.' && IsWordStart(code[expressionEnd + 1]))
        {
            expressionEnd++;
            while (expressionEnd < code.Length && IsWordChar(code[expressionEnd])) expressionEnd++;
        }

        if (expressionEnd < code.Length && code[expressionEnd] == '(')
        {
            var end = Math.Min(MatchingEnd(code, expressionEnd) + 1, code.Length);
            tokens.Add(new(Meta, at, 1));
            ScanEmbedded(code, next, end, csharp, tokens);
            return end;
        }

        tokens.Add(new(Variable, at, expressionEnd - at));
        return expressionEnd;
    }

    // The index of the bracket closing the one at open, past the strings, characters and comments of C# in between, or
    // the length of the code when it is never closed.
    private static int MatchingEnd(string code, int open)
    {
        var opening = code[open];
        var closing = opening switch { '(' => ')', '[' => ']', _ => '}' };
        var depth = 0;

        for (var i = open; i < code.Length; i++)
        {
            var c = code[i];

            if (c is '"' or '\'')
            {
                var j = i + 1;
                while (j < code.Length && code[j] != c && code[j] != '\n') j += code[j] == '\\' ? 2 : 1;
                i = Math.Min(j, code.Length - 1);
                continue;
            }

            if (c == '/' && i + 1 < code.Length && code[i + 1] == '/')
            {
                var newline = code.IndexOf('\n', i);
                if (newline < 0) return code.Length;
                i = newline;
                continue;
            }

            if (c == '/' && i + 1 < code.Length && code[i + 1] == '*')
            {
                var close = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0) return code.Length;
                i = close + 1;
                continue;
            }

            if (c == opening) depth++;
            else if (c == closing && --depth == 0) return i;
        }

        return code.Length;
    }

    // Highlights a part of the code in another language (the C# of a Razor file), its spans moved to where it is.
    private static void ScanEmbedded(string code, int start, int end, BitCodeLanguage language, List<BitCodeToken> tokens)
    {
        if (end <= start) return;

        var part = new List<BitCodeToken>();
        ScanGeneral(code[start..end], language, part);

        foreach (var token in part)
        {
            tokens.Add(token with { Start = token.Start + start });
        }
    }

    // The end of a tag is its first greater-than outside the quotes of its attributes, so a value holding a > (an
    // arrow function of an attribute, a Razor lambda) does not end it early.
    private static int FindTagEnd(string code, int open)
    {
        var quote = '\0';

        for (var i = open + 1; i < code.Length; i++)
        {
            var c = code[i];

            if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
            if (c is '"' or '\'') { quote = c; continue; }
            if (c == '>') return i;
        }

        return code.Length - 1;
    }

    private static void ScanTag(string code, int open, int close, List<BitCodeToken> tokens)
    {
        tokens.Add(new(Punctuation, open, code[Math.Min(open + 1, code.Length - 1)] is '/' or '?' or '!' ? 2 : 1));

        var i = open + 1;
        if (i < code.Length && code[i] is '/' or '?' or '!') i++;

        var nameStart = i;
        while (i <= close && i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] is '-' or '_' or ':' or '.')) i++;
        if (i > nameStart) tokens.Add(new(Tag, nameStart, i - nameStart));

        while (i < close && i < code.Length)
        {
            var c = code[i];

            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (c == '=')
            {
                tokens.Add(new(Operator, i, 1));
                i++;
                continue;
            }

            // The slash or question mark closing the tag (/>, ?>) is one closing with its greater-than.
            if (c is '/' or '?' && i + 1 == close && code[close] == '>')
            {
                tokens.Add(new(Punctuation, i, 2));
                return;
            }

            if (c is '/' or '?')
            {
                tokens.Add(new(Punctuation, i, 1));
                i++;
                continue;
            }

            if (c is '"' or '\'')
            {
                var endQuote = code.IndexOf(c, i + 1);
                var end = endQuote < 0 || endQuote > close ? Math.Min(code.Length, close + 1) : endQuote + 1;
                tokens.Add(new(String, i, end - i));
                i = end;
                continue;
            }

            var attributeStart = i;
            while (i < close && i < code.Length && char.IsWhiteSpace(code[i]) is false && code[i] is not ('=' or '/' or '>' or '"' or '\'')) i++;
            if (i > attributeStart) tokens.Add(new(Attribute, attributeStart, i - attributeStart));
            else i++;
        }

        if (i <= close && close < code.Length && code[close] == '>')
        {
            tokens.Add(new(Punctuation, close, 1));
        }
    }

    private static void ScanDiff(string code, List<BitCodeToken> tokens)
    {
        var i = 0;

        while (i < code.Length)
        {
            var end = LineEnd(code, i);
            var length = end - i;

            if (length > 0)
            {
                var kind = code[i] switch
                {
                    '+' when MatchesAt(code, i, "+++") is false => Inserted,
                    '-' when MatchesAt(code, i, "---") is false => Deleted,
                    '@' or '+' or '-' => Meta,
                    'd' when MatchesAt(code, i, "diff ") => Meta,
                    'i' when MatchesAt(code, i, "index ") => Meta,
                    _ => -1,
                };

                if (kind >= 0) tokens.Add(new(kind, i, length));
            }

            var newline = code.IndexOf('\n', end);
            i = newline < 0 ? code.Length : newline + 1;
        }
    }
}

/// <summary>
/// One highlighted span of code: its kind (one of the kinds of <see cref="BitCodeHighlighter"/>), where it starts and how
/// long it is, in UTF-16 code units.
/// </summary>
internal readonly record struct BitCodeToken(int Kind, int Start, int Length)
{
    public int End => Start + Length;
}
