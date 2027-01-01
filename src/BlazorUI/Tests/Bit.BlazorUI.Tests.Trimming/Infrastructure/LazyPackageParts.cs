namespace Bit.BlazorUI.Tests.Trimming.Infrastructure;

/// <summary>
/// What a package split out of Extras costs a trimmed WebAssembly app that lazy-loads it, part by part: its stylesheet,
/// linked as the app starts, its assembly and the ones of .NET it alone needs, downloaded when the page that uses it opens, and
/// its script modules, imported on first use (<see cref="LazySchedulingTrimmingTests"/>, <see cref="LazyPdfTrimmingTests"/>, <see cref="LazyEditorsTrimmingTests"/>,
/// <see cref="LazyPackagesTrimmingTests"/>).
/// </summary>
public static class LazyPackageParts
{
    /// <summary>
    /// Each part's files, their bytes and those of the Brotli copies the publish wrote of them, and when the app downloads
    /// them: "startup", or <paramref name="opened"/> - the page that uses the package. <paramref name="alongside"/> are the
    /// assemblies marked and downloaded with the package's.
    /// </summary>
    public static List<LazyPackagePart> Measure(PublishResult publish, string package, string stylesheet, string opened, params string[] alongside)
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
            .. alongside.Select(assembly => Part($"{assembly} assembly", opened, [RequireFrameworkAssembly(publish, assembly)])),
            Part("script modules", opened, publish.PublishedModules(package).Select(m => Asset($"scripts/modules/{m}.js"))),
        ];
    }

    /// <summary>
    /// What a package makes an app download as it starts beyond its own stylesheet: its assembly is lazy, but the trimmer keeps
    /// what it uses of the core and of .NET in assemblies that are not. Measured against the same app without the package, so
    /// it is the most the package adds: an app that uses the same components and APIs itself has them already.
    /// </summary>
    public static LazyPackageStartup MeasureStartup(PublishResult with, PublishResult without)
    {
        const string core = "Bit.BlazorUI";

        static long Brotli(string file) => new FileInfo(file + ".br").Length;

        static long Stylesheet(PublishResult publish) => Brotli(publish.GetAssetPath(core, "styles/bit.blazorui.css"));

        static (long Core, long Framework) Assemblies(PublishResult publish)
        {
            var eager = publish.BootResources("coreAssembly").Concat(publish.BootResources("assembly"))
                               .Select(a => Path.GetFileNameWithoutExtension(a))
                               .ToDictionary(a => a, a => Brotli(RequireFrameworkAssembly(publish, a)));
            Assert.IsTrue(eager.ContainsKey(core), $"The app does not start with {core}: {string.Join(", ", eager.Keys)}");

            // The app's own assembly holds the page too, which is the app's to pay for.
            return (eager[core], eager.Where(a => a.Key != core && a.Key.StartsWith("Bit.", StringComparison.Ordinal) is false).Sum(a => a.Value));
        }

        var (withCore, withFramework) = Assemblies(with);
        var (withoutCore, withoutFramework) = Assemblies(without);

        return new(withCore - withoutCore, Stylesheet(with) - Stylesheet(without), withFramework - withoutFramework);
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

/// <summary>The Brotli bytes a lazy-loaded package adds to what the app starts with, its own stylesheet aside.</summary>
public sealed record LazyPackageStartup(long CoreAssemblyBrotliBytes, long CoreStylesheetBrotliBytes, long FrameworkBrotliBytes);
