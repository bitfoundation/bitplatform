using System.Text;
using System.Reflection;
using System.Collections.Frozen;
using Bit.Bonboarding.Demo.Server.Dtos;
using System.Text.RegularExpressions;

namespace Bit.Bonboarding.Demo.Server.Services;

/// <summary>
/// Serves the hand-written material the MCP tools hand out: the library's README (its reference
/// guide), its shipped stylesheet, and every source file of this demo - the pages are working tours,
/// and the hosting files are the wiring of a real Blazor Web App.
/// <para>
/// All of them are embedded into this assembly by the .csproj rather than read from disk, so the
/// MCP server keeps working from a published, single-folder deployment where the repository is
/// nowhere to be found.
/// </para>
/// </summary>
public static partial class BonboardingSourceCatalog
{
    private const string ReadmeResource = "BonboardingDocs/README.md";
    private const string StylesheetResource = "BonboardingDocs/bit-bonboarding.css";
    private const string SourcePrefix = "BonboardingSource/";

    private static readonly Assembly _assembly = typeof(BonboardingSourceCatalog).Assembly;

    private static readonly Lazy<string> _readme = new(() => ReadResource(ReadmeResource) ?? string.Empty);
    private static readonly Lazy<string> _stylesheet = new(() => ReadResource(StylesheetResource) ?? string.Empty);
    private static readonly Lazy<string[]> _readmeLines = new(() => Readme.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'));
    private static readonly Lazy<BonboardingGuideSectionDto[]> _guideSections = new(BuildGuideSections);
    private static readonly Lazy<FrozenDictionary<string, string>> _sourceFiles = new(BuildSourceFiles);
    private static readonly Lazy<BonboardingSourceFileDto[]> _sourceFileList = new(BuildSourceFileList);

    /// <summary>The library's README, in full.</summary>
    public static string Readme => _readme.Value;

    /// <summary>The library's stylesheet as it is written (not minified), comments and all.</summary>
    public static string Stylesheet => _stylesheet.Value;

    /// <summary>
    /// The guide's sections, as the index GetBonboardingGuideSection answers with when it is called
    /// without a heading. Plain text rather than a list of objects: an index is read, not parsed,
    /// and the same list as JSON costs twice the characters to say the same thing.
    /// </summary>
    public static string RenderGuideIndex()
    {
        var builder = new StringBuilder();

        builder.AppendLine("# Bit.Bonboarding reference guide").AppendLine();
        builder.AppendLine("The library's README, section by section. Call `GetBonboardingGuideSection(heading: \"...\")` for one of them; ")
               .AppendLine("a section's line count is there so a heading that runs to hundreds of lines is a deliberate choice rather than a surprise.")
               .AppendLine();

        foreach (var section in GuideSections)
        {
            builder.AppendLine($"{(section.Level == 2 ? "-" : "  -")} {section.Heading} ({section.Lines} lines)");
        }

        return builder.ToString();
    }

    /// <summary>
    /// The files GetBonboardingSourceFile can hand out, as the index it answers with when it is called
    /// without a path.
    /// </summary>
    public static string RenderSourceIndex()
    {
        var builder = new StringBuilder();

        builder.AppendLine("# Bit.Bonboarding source files").AppendLine();
        builder.AppendLine("Working code this server can hand out verbatim. Call `GetBonboardingSourceFile(path: \"...\")` for one.").AppendLine();

        foreach (var group in SourceFiles.GroupBy(file => file.Kind))
        {
            builder.AppendLine($"## {group.Key}").AppendLine();

            foreach (var file in group)
            {
                builder.Append($"- `{file.Path}` ({file.Lines} lines)");
                if (file.Description is not null) builder.Append($" - {file.Description}");
                builder.AppendLine();
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    /// <summary>Every heading of the README, in reading order.</summary>
    public static BonboardingGuideSectionDto[] GuideSections => _guideSections.Value;

    /// <summary>Every embedded source file, keyed by the path the tools expose.</summary>
    public static BonboardingSourceFileDto[] SourceFiles => _sourceFileList.Value;

    /// <summary>
    /// The README text under <paramref name="heading"/>, including its sub-sections. Matching is
    /// case- and punctuation-insensitive so "conditional branching flows" finds
    /// "Conditional and branching flows".
    /// </summary>
    public static string? GetGuideSection(string heading) => ReadGuideSection(heading, ownTextOnly: false);

    /// <summary>
    /// The README text under <paramref name="heading"/> up to its first sub-section: what the section
    /// says itself, as opposed to <see cref="GetGuideSection"/>, which reads its sub-sections too.
    /// </summary>
    public static string? GetGuideSectionOwnText(string heading) => ReadGuideSection(heading, ownTextOnly: true);

    private static string? ReadGuideSection(string heading, bool ownTextOnly)
    {
        if (string.IsNullOrWhiteSpace(heading)) return null;

        var lines = _readmeLines.Value;
        var normalized = NormalizeHeading(heading);

        int start = -1, level = 0;
        var fenced = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (IsCodeFence(lines[i]))
            {
                fenced = fenced is false;
                continue;
            }

            if (fenced) continue;

            if (TryReadHeading(lines[i], out var lineLevel, out var text) is false) continue;

            if (start < 0)
            {
                if (NormalizeHeading(text) != normalized) continue;

                start = i;
                level = lineLevel;
                continue;
            }

            // The section ends at the next heading of the same or a higher rank - and its own text at its first
            // sub-section too, a heading of a rank GuideSections lists.
            if (lineLevel > level && (ownTextOnly is false || lineLevel > 3)) continue;

            return string.Join('\n', lines[start..i]).TrimEnd();
        }

        return start < 0 ? null : string.Join('\n', lines[start..]).TrimEnd();
    }

    /// <summary>The content of an embedded source file, or null when the path is unknown.</summary>
    public static string? GetSourceFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        return _sourceFiles.Value.GetValueOrDefault(Normalize(path));
    }

    private static string? ReadResource(string name)
    {
        using var stream = _assembly.GetManifestResourceStream(name);
        if (stream is null) return null;

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        return reader.ReadToEnd();
    }

    private static BonboardingGuideSectionDto[] BuildGuideSections()
    {
        var lines = _readmeLines.Value;
        var headings = new List<(int Index, int Level, string Text)>();

        var fenced = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (IsCodeFence(lines[i]))
            {
                fenced = fenced is false;
                continue;
            }

            if (fenced) continue;

            if (TryReadHeading(lines[i], out var level, out var text) && level is 2 or 3)
            {
                headings.Add((i, level, text));
            }
        }

        var sections = new List<BonboardingGuideSectionDto>(headings.Count);
        string? parent = null;

        for (int i = 0; i < headings.Count; i++)
        {
            var (index, level, text) = headings[i];

            if (level == 2) parent = text;

            // The section runs until the next heading of the same or a higher rank.
            var end = lines.Length;
            for (int j = i + 1; j < headings.Count; j++)
            {
                if (headings[j].Level > level) continue;
                end = headings[j].Index;
                break;
            }

            sections.Add(new BonboardingGuideSectionDto
            {
                Heading = text,
                Level = level,
                Parent = level == 2 ? null : parent,
                Lines = end - index
            });
        }

        return [.. sections];
    }

    private static FrozenDictionary<string, string> BuildSourceFiles()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var resource in _assembly.GetManifestResourceNames())
        {
            var normalized = Normalize(resource);

            if (normalized.StartsWith(SourcePrefix, StringComparison.OrdinalIgnoreCase) is false) continue;

            var content = ReadResource(resource);
            if (content is null) continue;

            files[normalized[SourcePrefix.Length..]] = content;
        }

        return files.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private static BonboardingSourceFileDto[] BuildSourceFileList()
    {
        return [.. _sourceFiles.Value
            .Select(file => new BonboardingSourceFileDto
            {
                Path = file.Key,
                Kind = KindOf(file.Key),
                Description = DescribeSource(file.Value),
                Lines = CountLines(file.Value)
            })
            .OrderBy(file => KindOrder(file.Kind))
            .ThenBy(file => file.Path, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// What a file is for: a demo page is a working tour to copy, the hosting files are the wiring
    /// every app needs once, and the rest is the fake product UI the tours point at.
    /// </summary>
    private static string KindOf(string path)
    {
        if (path.StartsWith("Demo/Client/Pages/", StringComparison.OrdinalIgnoreCase)) return "Page";
        if (path.StartsWith("Demo/Server/", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("Demo/Client/Extensions/", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("Demo/Client/Program.cs", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("Demo/Client/Routes.razor", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("Demo/Client/_Imports.razor", StringComparison.OrdinalIgnoreCase)) return "Hosting";

        return "Shared";
    }

    private static int KindOrder(string kind) => kind switch
    {
        "Page" => 0,
        "Hosting" => 1,
        _ => 2
    };

    /// <summary>
    /// The number of lines in a file. A trailing newline ends the last line rather than starting
    /// another one, so a file that has one is not reported a line longer than it is.
    /// </summary>
    private static int CountLines(string content)
    {
        if (content.Length == 0) return 0;

        var newlines = content.Count(c => c == '\n');

        return content[^1] == '\n' ? newlines : newlines + 1;
    }

    /// <summary>
    /// A one-line description of a source file, taken from whatever the file itself already says:
    /// its leading razor/C# comment, or - for a page - the subtitle of its title block, or its &lt;PageTitle&gt;.
    /// </summary>
    private static string? DescribeSource(string content)
    {
        var leadingComment = LeadingRazorCommentRegex().Match(content);
        if (leadingComment.Success) return Summarize(leadingComment.Groups["text"].Value);

        // A comment the file opens with describes the file; an XML summary further down describes
        // one type inside it (Program.cs ends with one about the partial Program class).
        var lineComment = LeadingLineCommentRegex().Match(content);
        if (lineComment.Success) return Summarize(lineComment.Value.Replace("//", " ", StringComparison.Ordinal));

        var summary = XmlSummaryRegex().Match(content);
        if (summary.Success)
        {
            // An XML summary is markup: <paramref name="Slug"/> and friends are noise in a listing.
            var text = summary.Groups["text"].Value.Replace("///", " ", StringComparison.Ordinal);

            return Summarize(XmlTagRegex().Replace(text, string.Empty));
        }

        // A demo page opens with its title block, whose subtitle says what the page shows.
        var intro = IntroSubtitleRegex().Match(content);
        if (intro.Success) return Summarize(XmlTagRegex().Replace(intro.Groups["text"].Value, string.Empty));

        var title = PageTitleRegex().Match(content);
        if (title.Success) return Summarize(title.Groups["text"].Value);

        // Nothing at the top of the file said what it is - the first commentary in it will do
        // (the demo pages explain their tours right above the markup that declares them).
        var comment = RazorCommentRegex().Match(content);

        return comment.Success ? Summarize(comment.Groups["text"].Value) : null;
    }

    private static string? Summarize(string text)
    {
        text = WhitespaceRegex().Replace(text, " ").Trim();
        if (text.Length == 0) return null;

        // The first sentence is the description; the rest is the file's own commentary.
        var stop = text.IndexOf(". ", StringComparison.Ordinal);
        if (stop > 0) text = text[..(stop + 1)];

        return text.Length <= 220 ? text : $"{text[..217]}...";
    }

    /// <summary>
    /// A Markdown code fence. A '#' line inside one is a shell comment or a C# preprocessor
    /// directive, not a heading, and must not start or end a guide section.
    /// </summary>
    private static bool IsCodeFence(string line)
    {
        var text = line.TrimStart();

        return text.StartsWith("```", StringComparison.Ordinal) || text.StartsWith("~~~", StringComparison.Ordinal);
    }

    private static bool TryReadHeading(string line, out int level, out string text)
    {
        level = 0;
        text = string.Empty;

        while (level < line.Length && line[level] == '#') level++;

        if (level is 0 or > 6 || level >= line.Length || line[level] != ' ') return false;

        text = line[(level + 1)..].Trim();

        return text.Length > 0;
    }

    /// <summary>Reduces a heading to its comparable core, so "multi page tours" finds "## Multi-page tours".</summary>
    private static string NormalizeHeading(string heading)
    {
        var builder = new StringBuilder(heading.Length);

        foreach (var c in heading)
        {
            if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    private static string Normalize(string path) => path.Replace('\\', '/').Trim('/');

    [GeneratedRegex(@"^\s*@\*(?<text>.*?)\*@", RegexOptions.Singleline)]
    private static partial Regex LeadingRazorCommentRegex();

    [GeneratedRegex(@"@\*(?<text>.*?)\*@", RegexOptions.Singleline)]
    private static partial Regex RazorCommentRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex XmlTagRegex();

    [GeneratedRegex(@"///\s*<summary>(?<text>.*?)</summary>", RegexOptions.Singleline)]
    private static partial Regex XmlSummaryRegex();

    [GeneratedRegex(@"<div class=""bb-intro"">\s*<h1>.*?</h1>\s*<p[^>]*>(?<text>.*?)</p>", RegexOptions.Singleline)]
    private static partial Regex IntroSubtitleRegex();

    [GeneratedRegex(@"<PageTitle>(?<text>.*?)</PageTitle>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex PageTitleRegex();

    [GeneratedRegex(@"^\s*(//[^\n]*\n)+")]
    private static partial Regex LeadingLineCommentRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
