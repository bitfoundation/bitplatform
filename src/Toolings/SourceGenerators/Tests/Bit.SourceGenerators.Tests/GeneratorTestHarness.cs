using System.Collections.Immutable;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.SourceGenerators.Tests;

internal static class GeneratorTestHarness
{
    // the package turns interceptors on for this namespace through its buildTransitive props
    public static readonly CSharpParseOptions ParseOptions = new CSharpParseOptions(LanguageVersion.Latest)
        .WithFeatures([new("InterceptorsNamespaces", "Bit.SourceGenerators.Generated")]);

    public static readonly CSharpParseOptions ParseOptionsWithoutInterceptors = new(LanguageVersion.Latest);

    private static readonly Lazy<ImmutableArray<MetadataReference>> References = new(() => LoadReferences(aspNetCore: true));

    private static readonly Lazy<ImmutableArray<MetadataReference>> CoreReferences = new(() => LoadReferences(aspNetCore: false));

    public static GeneratorRun Run(IIncrementalGenerator generator, params string[] sources)
    {
        return Run(generator, ImmutableDictionary<string, string>.Empty, sources);
    }

    public static GeneratorRun Run(IIncrementalGenerator generator, IReadOnlyDictionary<string, string> globalOptions, params string[] sources)
    {
        return GeneratorRun.Create(CreateDriver(generator, globalOptions), CreateCompilation(sources));
    }

    /// <summary>
    /// Runs several generators over one compilation, as a project referencing the package runs them all, with
    /// <paramref name="additionalTexts"/> standing for the .razor files the Razor SDK hands the compiler.
    /// </summary>
    public static GeneratorRun Run(IEnumerable<IIncrementalGenerator> generators, IEnumerable<string> sources, IEnumerable<AdditionalText>? additionalTexts = null, CSharpParseOptions? parseOptions = null, bool aspNetCore = true, IReadOnlyDictionary<string, string>? globalOptions = null)
    {
        return RunFiles(generators, sources.Select((source, index) => ($"Source{index}.cs", source)), additionalTexts, parseOptions, aspNetCore, globalOptions);
    }

    /// <param name="fileOptions">What the build gives an additional file, by its path, on top of the global options.</param>
    public static GeneratorRun RunFiles(IEnumerable<IIncrementalGenerator> generators, IEnumerable<(string Path, string Source)> files, IEnumerable<AdditionalText>? additionalTexts = null, CSharpParseOptions? parseOptions = null, bool aspNetCore = true, IReadOnlyDictionary<string, string>? globalOptions = null, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? fileOptions = null)
    {
        parseOptions ??= ParseOptions;

        var driver = CSharpGeneratorDriver.Create(
            [.. generators.Select(g => g.AsSourceGenerator())],
            additionalTexts: additionalTexts,
            parseOptions: parseOptions,
            optionsProvider: new TestOptionsProvider(globalOptions ?? ImmutableDictionary<string, string>.Empty, fileOptions),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        return GeneratorRun.Create(driver, CreateCompilation(files.Select(f => ParseSource(f.Source, f.Path, parseOptions)), aspNetCore));
    }

    public static CSharpCompilation CreateCompilation(params string[] sources)
    {
        return CreateCompilation(sources, ParseOptions, aspNetCore: true);
    }

    /// <param name="aspNetCore">Whether the project references ASP.NET Core, Microsoft.Extensions.DependencyInjection included, or .NET alone.</param>
    public static CSharpCompilation CreateCompilation(IEnumerable<string> sources, CSharpParseOptions parseOptions, bool aspNetCore)
    {
        return CreateCompilation(sources.Select((source, index) => ParseSource(source, $"Source{index}.cs", parseOptions)), aspNetCore);
    }

    public static CSharpCompilation CreateCompilation(IEnumerable<SyntaxTree> syntaxTrees, bool aspNetCore)
    {
        return CSharpCompilation.Create(
            "TestApp",
            syntaxTrees,
            aspNetCore ? References.Value : CoreReferences.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, warningLevel: 9999));
    }

    public static SyntaxTree ParseSource(string source, string path, CSharpParseOptions? parseOptions = null)
    {
        return CSharpSyntaxTree.ParseText(source, parseOptions ?? ParseOptions, path: path);
    }

    private static GeneratorDriver CreateDriver(IIncrementalGenerator generator, IReadOnlyDictionary<string, string> globalOptions)
    {
        return CSharpGeneratorDriver.Create(
            [generator.AsSourceGenerator()],
            parseOptions: ParseOptions,
            optionsProvider: new TestOptionsProvider(globalOptions),
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
    }

    private static ImmutableArray<MetadataReference> LoadReferences(bool aspNetCore)
    {
        string[] frameworkDirectories = aspNetCore
            ? [Path.GetDirectoryName(typeof(object).Assembly.Location)!, Path.GetDirectoryName(typeof(ComponentBase).Assembly.Location)!]
            : [Path.GetDirectoryName(typeof(object).Assembly.Location)!];

        return [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                           frameworkDirectories.Contains(Path.GetDirectoryName(path), StringComparer.OrdinalIgnoreCase))
            .Select(path => MetadataReference.CreateFromFile(path))];
    }

    private sealed class TestOptionsProvider(IReadOnlyDictionary<string, string> globalOptions, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? fileOptions = null) : AnalyzerConfigOptionsProvider
    {
        public override AnalyzerConfigOptions GlobalOptions { get; } = new TestOptions(globalOptions);

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            return fileOptions is not null && fileOptions.TryGetValue(textFile.Path, out var options)
                ? new TestOptions(globalOptions.Concat(options).GroupBy(o => o.Key).ToDictionary(g => g.Key, g => g.Last().Value))
                : GlobalOptions;
        }

        private sealed class TestOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, out string value)
            {
                return values.TryGetValue(key, out value!);
            }
        }
    }
}

internal sealed class GeneratorRun
{
    private GeneratorRun(GeneratorDriver driver, Compilation outputCompilation)
    {
        Driver = driver;
        OutputCompilation = outputCompilation;
        Results = driver.GetRunResult().Results;
    }

    public GeneratorDriver Driver { get; }

    public Compilation OutputCompilation { get; }

    public ImmutableArray<GeneratorRunResult> Results { get; }

    public GeneratorRunResult Result => Results.Single();

    public ImmutableArray<GeneratedSourceResult> GeneratedSources => [.. Results.SelectMany(r => r.GeneratedSources)];

    public ImmutableArray<Diagnostic> GeneratorDiagnostics => [.. Results.SelectMany(r => r.Diagnostics)];

    public string AllSources => string.Join(Environment.NewLine, GeneratedSources.Select(s => $"{s.HintName}:{Environment.NewLine}{s.SourceText}"));

    public ImmutableArray<Diagnostic> CompilationDiagnostics => [.. OutputCompilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning)];

    public static GeneratorRun Create(GeneratorDriver driver, Compilation compilation)
    {
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
        return new GeneratorRun(driver, outputCompilation);
    }

    public GeneratorRun RunAgain(Compilation compilation)
    {
        return Create(Driver, compilation);
    }

    public string Source(string hintNameFragment)
    {
        var matches = GeneratedSources.Where(s => s.HintName.Contains(hintNameFragment, StringComparison.Ordinal)).ToArray();
        Assert.HasCount(1, matches, $"Expected one generated source named like '{hintNameFragment}'.{Environment.NewLine}{AllSources}");
        return matches[0].SourceText.ToString();
    }

    public GeneratorRun AssertSucceeded()
    {
        foreach (var result in Results)
        {
            Assert.IsNull(result.Exception, $"The generator threw.{Environment.NewLine}{result.Exception}");
        }

        Assert.IsEmpty(GeneratorDiagnostics, Describe("The generator reported diagnostics", GeneratorDiagnostics));
        Assert.IsEmpty(CompilationDiagnostics, Describe("The compilation has errors or warnings", CompilationDiagnostics));
        return this;
    }

    public string TextAt(Diagnostic diagnostic)
    {
        var path = diagnostic.Location.GetLineSpan().Path;
        var tree = OutputCompilation.SyntaxTrees.Single(t => t.FilePath == path);
        return tree.GetText().ToString(diagnostic.Location.SourceSpan);
    }

    public Assembly Load()
    {
        using var stream = new MemoryStream();
        var emitResult = OutputCompilation.Emit(stream);
        Assert.IsTrue(emitResult.Success, Describe("The compilation failed to emit", emitResult.Diagnostics));
        return Assembly.Load(stream.ToArray());
    }

    public string Describe(string title, IEnumerable<Diagnostic> diagnostics)
    {
        return $"{title}:{Environment.NewLine}{string.Join(Environment.NewLine, diagnostics)}{Environment.NewLine}{AllSources}";
    }
}

internal sealed class TestAdditionalText(string path, string text) : AdditionalText
{
    public override string Path { get; } = path;

    public override Microsoft.CodeAnalysis.Text.SourceText GetText(CancellationToken cancellationToken = default) => Microsoft.CodeAnalysis.Text.SourceText.From(text);
}
