using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Bit.BlazorUI.SourceGenerators.Component;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Compiles components with the real component generator, for the tests of what it writes into them.
/// </summary>
internal static class ComponentGeneratorCompiler
{
    // Compiled as Bit.BlazorUI.Extras with the repository's key, which is what the core opens its internals to.
    public static Assembly Compile(string source, out string generatedSource, AssemblyLoadContext? loadContext = null)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                                                                                     .Where(path => path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                                                                                     .Select(path => MetadataReference.CreateFromFile(path));

        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
            .WithCryptoKeyFile(Path.GetFullPath(Path.Combine(SourceFiles.Root, "..", "AssemblyOriginatorKeyFile.snk")))
            .WithStrongNameProvider(new DesktopStrongNameProvider());

        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var compilation = CSharpCompilation.Create("Bit.BlazorUI.Extras", [CSharpSyntaxTree.ParseText(source, parseOptions)], references, options);

        CSharpGeneratorDriver.Create([new ComponentSourceGenerator().AsSourceGenerator()], parseOptions: parseOptions)
                             .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out _);

        generatedSource = string.Join("\n", generated.SyntaxTrees.Skip(1).Select(tree => tree.ToString()));

        var stream = new MemoryStream();
        var result = generated.Emit(stream);
        Assert.IsTrue(result.Success, string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        stream.Position = 0;
        return (loadContext ?? AssemblyLoadContext.Default).LoadFromStream(stream);
    }
}
