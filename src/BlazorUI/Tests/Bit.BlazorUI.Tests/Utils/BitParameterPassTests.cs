using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Bit.BlazorUI.SourceGenerators.Component;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Pins what a parameter pass of a component leaves behind for the next one: nothing. The passes of a component fill one
/// dictionary of its own in turn and mark the parameters the markup set by their index, so a parameter or an attribute of
/// one pass must not be read as set, or splatted, by a pass that left it out.
/// </summary>
[TestClass]
public class BitParameterPassTests : BunitTestContext
{
    [TestMethod]
    public void WhatTheMarkupSet_ShouldBeAnsweredForTheCurrentPassAlone()
    {
        var component = RenderComponent<BitText>(parameters =>
        {
            parameters.Add(p => p.Typography, BitTypography.H1);
            parameters.Add(p => p.Class, "first");
        });

        var text = component.Instance;

        // One of the class's own, generated parameters, and one of BitComponentBase's
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Typography)));
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Class)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Dir)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Italic)));

        component.Render(parameters => parameters.Add(p => p.Dir, BitDir.Rtl));

        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Typography)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Class)));
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Dir)));
        Assert.IsTrue(text.HasNotBeenSet("NotAParameter"));
    }

    [TestMethod]
    public void AnAttributeOfOnePass_ShouldNotBeSplattedByThePassesAfterIt()
    {
        var host = RenderComponent<SplattingHost>(parameters => parameters.Add(p => p.AttributeName, "data-first"));

        var root = host.Find(".bit-txt");
        Assert.AreEqual("on", root.GetAttribute("data-first"));

        host.Render(parameters => parameters.Add(p => p.AttributeName, "data-second"));

        root = host.Find(".bit-txt");
        Assert.IsFalse(root.HasAttribute("data-first"));
        Assert.AreEqual("on", root.GetAttribute("data-second"));

        host.Render(parameters => parameters.Add(p => p.AttributeName, null));

        root = host.Find(".bit-txt");
        Assert.IsFalse(root.HasAttribute("data-first"));
        Assert.IsFalse(root.HasAttribute("data-second"));
    }

    [TestMethod]
    public async Task APassThatThrows_ShouldGiveTheComponentsDictionaryBackEmptied()
    {
        var component = RenderComponent<BitText>(parameters => parameters.Add(p => p.Class, "first"));

        var text = component.Instance;

        // A value of the wrong type fails its cast in the generated code of BitText, after the pass took the dictionary.
        var failing = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(BitText.Class)] = "second",
            [nameof(BitText.Typography)] = "not a typography",
        });

        await Assert.ThrowsExactlyAsync<InvalidCastException>(() => component.InvokeAsync(() => text.SetParametersAsync(failing)));

        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var isTaken = (bool)typeof(BitComponentBase).GetField("_isParametersScratchTaken", flags)!.GetValue(text)!;
        var scratch = (Dictionary<string, object?>?)typeof(BitComponentBase).GetField("_parametersScratch", flags)!.GetValue(text);

        Assert.IsFalse(isTaken);
        Assert.IsNotNull(scratch);
        Assert.AreEqual(0, scratch.Count);
    }

    [TestMethod]
    public async Task APassAwaitingInABaseClass_ShouldStopOnceANewerPassStartedInADerivedOne()
    {
        // The generated code of a library's own components counts the passes on the one counter of BitComponentBase, so
        // the hierarchy is compiled with the real generator into an assembly that sees its internals as the packages do.
        var loadContext = new AssemblyLoadContext(nameof(APassAwaitingInABaseClass_ShouldStopOnceANewerPassStartedInADerivedOne), isCollectible: true);
        try
        {
            var assembly = loadContext.LoadFromStream(CompileWithComponentGenerator(PassHierarchySource));
            var derivedType = assembly.GetType("Bit.BlazorUI.PassTests.PassDerived", throwOnError: true)!;

            IComponent component = null!;
            Context.Render(builder =>
            {
                builder.OpenComponent(0, derivedType);
                builder.AddAttribute(1, "Class", "initial");
                builder.AddAttribute(2, "BaseValue", 1);
                builder.AddAttribute(3, "DerivedValue", 1);
                builder.AddComponentReferenceCapture(4, reference => component = (IComponent)reference);
                builder.CloseComponent();
            });

            var baseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var derivedGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            derivedType.GetProperty("BaseGate")!.SetValue(component, baseGate);
            derivedType.GetProperty("DerivedGate")!.SetValue(component, derivedGate);
            var appliedClasses = (IList)derivedType.GetProperty("AppliedClasses")!.GetValue(component)!;

            // The older pass changes the base class's parameter alone, so it goes through the derived class and awaits in
            // the base one; the newer one changes the derived class's parameter and awaits there, before the base sees it.
            var olderPass = Renderer.Dispatcher.InvokeAsync(() => component.SetParametersAsync(PassParameters("older", baseValue: 2, derivedValue: 1)));
            var newerPass = Renderer.Dispatcher.InvokeAsync(() => component.SetParametersAsync(PassParameters("newer", baseValue: 2, derivedValue: 2)));

            await Renderer.Dispatcher.InvokeAsync(baseGate.SetResult);
            await olderPass;

            CollectionAssert.AreEqual(new[] { "initial" }, appliedClasses.Cast<string?>().ToArray(),
                                      "The older pass went on to apply its stale values after a newer pass had started.");

            await Renderer.Dispatcher.InvokeAsync(derivedGate.SetResult);
            await newerPass;

            CollectionAssert.AreEqual(new[] { "initial", "newer" }, appliedClasses.Cast<string?>().ToArray());
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private static ParameterView PassParameters(string @class, int baseValue, int derivedValue)
        => ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Class"] = @class,
            ["BaseValue"] = baseValue,
            ["DerivedValue"] = derivedValue,
        });

    // Two levels of a component, each awaiting a hook its test opens, and a record of every pass that reached
    // BitComponentBase and so applied its values.
    private const string PassHierarchySource = """
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using Microsoft.AspNetCore.Components;

        namespace Bit.BlazorUI.PassTests;

        public partial class PassBase : BitComponentBase
        {
            [Parameter, CallOnSetAsync(nameof(OnBaseValueSet))]
            public int BaseValue { get; set; }

            public TaskCompletionSource? BaseGate { get; set; }

            public List<string?> AppliedClasses { get; } = [];

            protected override string RootElementClass => "bit-pst";

            protected override void OnParametersSet()
            {
                AppliedClasses.Add(Class);

                base.OnParametersSet();
            }

            private async Task OnBaseValueSet()
            {
                if (BaseGate is not null) await BaseGate.Task;
            }
        }

        public partial class PassDerived : PassBase
        {
            [Parameter, CallOnSetAsync(nameof(OnDerivedValueSet))]
            public int DerivedValue { get; set; }

            public TaskCompletionSource? DerivedGate { get; set; }

            private async Task OnDerivedValueSet()
            {
                if (DerivedGate is not null) await DerivedGate.Task;
            }
        }
        """;

    // Compiled as Bit.BlazorUI.Extras with the repository's key, which is what the core opens its internals to.
    private static MemoryStream CompileWithComponentGenerator(string source)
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

        var generatedSource = string.Join("\n", generated.SyntaxTrees.Skip(1).Select(tree => tree.ToString()));
        StringAssert.Contains(generatedSource, "++SetParametersPass", "The generated code does not count its passes on the counter of BitComponentBase.");

        var stream = new MemoryStream();
        var result = generated.Emit(stream);
        Assert.IsTrue(result.Success, string.Join("\n", result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        stream.Position = 0;
        return stream;
    }

    // Writes the attribute it is given on a BitText through the render tree, as markup would: BitText takes the
    // attributes it has no parameter for as splatted ones, which bUnit cannot hand it directly.
    private sealed class SplattingHost : ComponentBase
    {
        [Parameter] public string? AttributeName { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitText>(0);
            if (AttributeName is not null) builder.AddAttribute(1, AttributeName, "on");
            builder.CloseComponent();
        }
    }
}
