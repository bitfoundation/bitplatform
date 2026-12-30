namespace Bit.BlazorUI.Tests.Trimming.Infrastructure;

/// <summary>
/// What a package split out of Extras costs a trimmed WebAssembly app that lazy-loads it, part by part: its stylesheet,
/// linked as the app starts, its assembly, downloaded when the page that uses it opens, and its script modules, imported on
/// first use (<see cref="LazySchedulingTrimmingTests"/>, <see cref="LazyPdfTrimmingTests"/>, <see cref="LazyEditorsTrimmingTests"/>,
/// <see cref="LazyPackagesTrimmingTests"/>).
/// </summary>
public static class LazyPackageParts
{
    /// <summary>
    /// Each part's files, their bytes and those of the Brotli copies the publish wrote of them, and when the app downloads
    /// them: "startup", or <paramref name="opened"/> - the page that uses the package.
    /// </summary>
    public static List<LazyPackagePart> Measure(PublishResult publish, string package, string stylesheet, string opened)
    {
        var web = publish.WebRoot;

        LazyPackagePart Part(string name, string when, IEnumerable<string> files)
        {
            var paths = files.ToList();
            Assert.AreNotEqual(0, paths.Count, $"The publish has nothing of {package}'s {name}.");

            return new(name, when, [.. paths.Select(p => Path.GetRelativePath(web, p).Replace('\\', '/'))],
                       paths.Sum(p => new FileInfo(p).Length),
                       paths.Sum(p => File.Exists(p + ".br") ? new FileInfo(p + ".br").Length : new FileInfo(p).Length));
        }

        string Asset(string path) => publish.GetAssetPath(package, path);

        return
        [
            Part("stylesheet", "startup", [Asset(stylesheet)]),
            Part($"{package} assembly", opened, [RequireFrameworkAssembly(publish, package)]),
            Part("script modules", opened, publish.PublishedModules(package).Select(m => Asset($"scripts/modules/{m}.js"))),
        ];
    }

    /// <summary>
    /// The published file of an assembly, failing the test where there is none - rather than handing on a null that turns
    /// "/_framework/" + its name into a prefix every framework request matches.
    /// </summary>
    public static string RequireFrameworkAssembly(PublishResult publish, string assembly)
    {
        var path = publish.FindFrameworkAssembly(assembly);
        Assert.IsNotNull(path, $"The publish has no {assembly}.wasm in _framework.");
        return path;
    }
}

/// <summary>A part of a lazy-loaded package: its files, their bytes and Brotli bytes, and when the app downloads them.</summary>
public sealed record LazyPackagePart(string Part, string When, List<string> Files, long Bytes, long BrotliBytes);
