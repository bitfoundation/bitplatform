using System.Text.RegularExpressions;

namespace Bit.Bsync.Tests.SizeBudget;

/// <summary>Raw and Brotli bytes of a group of published files.</summary>
public sealed record SizeGroup(long Raw, long Brotli)
{
    public long Get(string encoding) => encoding switch
    {
        SizeMeasurement.Raw => Raw,
        SizeMeasurement.Brotli => Brotli,
        _ => throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "raw or brotli"),
    };

    public static SizeGroup operator -(SizeGroup left, SizeGroup right) => new(left.Raw - right.Raw, left.Brotli - right.Brotli);
}

/// <summary>One counted file: its group, its name without the publish fingerprint, and its sizes.</summary>
public sealed record SizeFile(string Group, string Name, long Raw, long Brotli);

/// <summary>
/// What one published probe makes the browser download: every file under <c>wwwroot/_framework</c> and
/// <c>wwwroot/_content</c>, except the precompressed siblings (<c>.br</c>, <c>.gz</c>), source maps (<c>.map</c>) and
/// symbols (<c>.pdb</c>), which the browser never fetches to run the app. Raw is the files' own bytes; Brotli is each
/// file's <c>.br</c> sibling as the publish wrote it (what a server that serves precompressed assets sends), or the
/// file itself where there is none. The app's own <c>index.html</c> and other root files are the same in every probe and
/// are not counted.
/// </summary>
public sealed partial class SizeMeasurement
{
    public const string Raw = "raw";
    public const string Brotli = "brotli";
    public const string Framework = "_framework";
    public const string Content = "_content";
    public const string Total = "total";

    public static readonly string[] Groups = [Framework, Content, Total];
    public static readonly string[] Encodings = [Raw, Brotli];

    private static readonly string[] NotDownloaded = [".br", ".gz", ".map", ".pdb"];

    private SizeMeasurement(IReadOnlyList<SizeFile> files)
    {
        Files = files;
        var framework = Sum(files.Where(f => f.Group == Framework));
        var content = Sum(files.Where(f => f.Group == Content));
        Totals = new Dictionary<string, SizeGroup>
        {
            [Framework] = framework,
            [Content] = content,
            [Total] = new(framework.Raw + content.Raw, framework.Brotli + content.Brotli),
        };
    }

    public IReadOnlyList<SizeFile> Files { get; }

    public IReadOnlyDictionary<string, SizeGroup> Totals { get; }

    public static SizeMeasurement Measure(string publishFolder)
    {
        var wwwroot = Path.Combine(publishFolder, "wwwroot");
        if (!Directory.Exists(Path.Combine(wwwroot, Framework)))
        {
            throw new InvalidOperationException($"{publishFolder} has no wwwroot/_framework: not a published Blazor WebAssembly app.");
        }

        var files = new List<SizeFile>();
        foreach (var group in new[] { Framework, Content })
        {
            var folder = Path.Combine(wwwroot, group);
            if (!Directory.Exists(folder))
            {
                continue;
            }

            foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (NotDownloaded.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var raw = new FileInfo(path).Length;
                var compressed = new FileInfo(path + ".br");
                var relative = Path.GetRelativePath(folder, path).Replace('\\', '/');
                files.Add(new SizeFile(group, Fingerprint().Replace(relative, string.Empty), raw, compressed.Exists ? compressed.Length : raw));
            }
        }

        return new SizeMeasurement(files);
    }

    private static SizeGroup Sum(IEnumerable<SizeFile> files)
    {
        long raw = 0, brotli = 0;
        foreach (var file in files)
        {
            raw += file.Raw;
            brotli += file.Brotli;
        }

        return new SizeGroup(raw, brotli);
    }

    /// <summary>The content hash the publish puts before the extension (<c>Bit.Bsync.k3j2h1g0f9.wasm</c>).</summary>
    [GeneratedRegex(@"\.[0-9a-z]{10}(?=\.[^./]+$)")]
    private static partial Regex Fingerprint();
}
