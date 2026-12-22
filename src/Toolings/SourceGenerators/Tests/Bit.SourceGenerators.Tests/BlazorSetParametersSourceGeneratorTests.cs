using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.SourceGenerators.Tests;

[TestClass]
public class BlazorSetParametersSourceGeneratorTests
{
    private const string Usings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Linq;
        global using System.Threading.Tasks;
        global using Microsoft.AspNetCore.Components;
        global using Microsoft.AspNetCore.Components.Rendering;
        """;

    private const string Greeting = """
        namespace TestApp.Components
        {
            public partial class Greeting : ComponentBase
            {
                private string? title;

                [Parameter] public string? Title { get => title; set { title = value; TitleSets++; } }
                [Parameter] public int Count { get; set; }
                [Parameter] public int? Limit { get; set; }
                [Parameter] public DateTime When { get; set; }

                public int TitleSets { get; private set; }

                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    builder.AddContent(0, $"{Title}|{Count}|{Limit}|{When:yyyy}|{TitleSets}");
                }
            }
        }
        """;

    private static GeneratorRun Run(params string[] sources)
    {
        return GeneratorTestHarness.Run(new BlazorSetParametersSourceGenerator(), [Usings, .. sources]);
    }

    private static Task<string> RenderAsync(GeneratorRun run, string componentType, Dictionary<string, object?>? parameters = null)
    {
        return BlazorTestRenderer.RenderAsync(run.Load().GetType(componentType, throwOnError: true)!, parameters);
    }

    [TestMethod]
    public async Task Parameters_are_assigned_by_the_generated_override_alone()
    {
        var run = Run(Greeting).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.Greeting", new()
        {
            ["Title"] = "hi",
            ["Count"] = 3,
            ["Limit"] = null,
            ["When"] = new DateTime(2026, 1, 1)
        });

        Assert.AreEqual("hi|3||2026|1", html);
        StringAssert.Contains(run.Source("Greeting"), "case \"Title\":");
    }

    [TestMethod]
    public async Task Null_for_a_value_type_parameter_assigns_its_default()
    {
        var run = Run(Greeting).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.Greeting", new() { ["Count"] = null, ["When"] = null });

        Assert.AreEqual("|0||0001|0", html);
    }

    [TestMethod]
    public async Task Cascading_parameter_is_assigned()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Themed : ComponentBase
                {
                    [CascadingParameter] public string? Theme { get; set; }
                    [Parameter] public string? Text { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Theme}|{Text}");
                    }
                }
            }
            """).AssertSucceeded();

        var html = await BlazorTestRenderer.RenderWithCascadingValueAsync("dark", run.Load().GetType("TestApp.Components.Themed")!, new Dictionary<string, object?> { ["Text"] = "hello" });

        Assert.AreEqual("dark|hello", html);
    }

    [TestMethod]
    public async Task Unmatched_attributes_reach_the_CaptureUnmatchedValues_parameter()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Box : ComponentBase
                {
                    [Parameter] public string? Title { get; set; }
                    [Parameter(CaptureUnmatchedValues = true)] public Dictionary<string, object>? Attributes { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Title}|{string.Join(",", (Attributes ?? []).Select(a => a.Key + "=" + a.Value))}");
                    }
                }
            }
            """).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.Box", new() { ["Title"] = "t", ["class"] = "big" });

        Assert.AreEqual("t|class=big", html);
    }

    [TestMethod]
    public async Task Parameter_names_are_matched_ignoring_case_like_blazor_does()
    {
        var run = Run(Greeting).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.Greeting", new() { ["title"] = "hi", ["count"] = 2 });

        StringAssert.StartsWith(html, "hi|2|");
    }

    [TestMethod]
    public async Task Init_only_parameter_is_left_to_the_base_class()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Caption : ComponentBase
                {
                    [Parameter] public string? Label { get; init; }
                    [Parameter] public int Size { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Label}|{Size}");
                    }
                }
            }
            """).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.Caption", new() { ["Label"] = "l", ["Size"] = 4 });

        Assert.AreEqual("l|4", html);
    }

    [TestMethod]
    public async Task Unknown_parameter_is_rejected_like_blazor_does()
    {
        var run = Run(Greeting).AssertSucceeded();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => RenderAsync(run, "TestApp.Components.Greeting", new() { ["Title"] = "hi", ["Nope"] = 1 }));

        StringAssert.Contains(exception.Message, "Nope");
    }

    [TestMethod]
    public async Task Derived_component_assigns_its_own_and_its_base_parameters()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class LabelBase : ComponentBase
                {
                    [Parameter] public string? Label { get; set; }
                }

                public partial class FancyLabel : LabelBase
                {
                    [Parameter] public string? Icon { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Icon}|{Label}");
                    }
                }
            }
            """).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.FancyLabel", new() { ["Icon"] = "i", ["Label"] = "l" });

        Assert.AreEqual("i|l", html);
    }

    [TestMethod]
    public void Class_with_its_own_SetParametersAsync_is_left_alone()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Manual : ComponentBase
                {
                    [Parameter] public string? Text { get; set; }

                    public override Task SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters);
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.Result.GeneratedSources);
    }

    [TestMethod]
    public async Task Generic_component_is_supported()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class ItemList<TItem> : ComponentBase
                {
                    [Parameter] public IReadOnlyList<TItem>? Items { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, string.Join(",", Items ?? []));
                    }
                }
            }
            """).AssertSucceeded();

        var html = await BlazorTestRenderer.RenderAsync(run.Load().GetType("TestApp.Components.ItemList`1")!.MakeGenericType(typeof(int)), new Dictionary<string, object?> { ["Items"] = new[] { 1, 2 } });

        Assert.AreEqual("1,2", html);
    }

    [TestMethod]
    public async Task Nested_component_is_generated_inside_its_containing_class()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public static partial class Widgets
                {
                    public partial class Badge : ComponentBase
                    {
                        [Parameter] public string? Text { get; set; }

                        protected override void BuildRenderTree(RenderTreeBuilder builder)
                        {
                            builder.AddContent(0, Text);
                        }
                    }
                }
            }
            """).AssertSucceeded();

        var html = await RenderAsync(run, "TestApp.Components.Widgets+Badge", new() { ["Text"] = "new" });

        Assert.AreEqual("new", html);
    }

    [TestMethod]
    public void Internal_component_keeps_its_accessibility()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                internal sealed partial class Secret : ComponentBase
                {
                    [Parameter] public string? Text { get; set; }
                }
            }
            """).AssertSucceeded();

        Assert.IsFalse(run.Load().GetType("TestApp.Components.Secret")!.IsPublic);
    }

    [TestMethod]
    public void Record_with_parameters_is_left_alone()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial record Options
                {
                    [Parameter] public int Size { get; set; }
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.Result.GeneratedSources);
    }

    [TestMethod]
    public async Task Component_in_the_global_namespace_is_supported()
    {
        var run = Run("""
            public partial class GlobalLabel : ComponentBase
            {
                [Parameter] public string? Text { get; set; }

                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    builder.AddContent(0, Text);
                }
            }
            """).AssertSucceeded();

        Assert.AreEqual("g", await RenderAsync(run, "GlobalLabel", new() { ["Text"] = "g" }));
    }

    [TestMethod]
    public void Obsolete_parameter_does_not_make_the_generated_code_warn()
    {
        Run("""
            namespace TestApp.Components
            {
                public partial class Legacy : ComponentBase
                {
                    [Parameter, Obsolete("Use Text")] public string? Caption { get; set; }
                    [Parameter, Obsolete] public string? Tooltip { get; set; }
                    [Parameter] public string? Text { get; set; }
                }
            }
            """).AssertSucceeded();
    }

    [TestMethod]
    public void Type_names_do_not_bind_to_namespaces_of_the_consumer()
    {
        Run("""
            namespace TestApp.System
            {
                public sealed class Marker { }
            }

            namespace TestApp.Microsoft
            {
                public sealed class Marker { }
            }

            namespace TestApp.Components
            {
                public partial class Schedule : ComponentBase
                {
                    [Parameter] public DateTime When { get; set; }
                    [Parameter] public RenderFragment? ChildContent { get; set; }
                }
            }
            """).AssertSucceeded();
    }

    [TestMethod]
    public void Partial_class_with_parameters_that_is_not_a_component_is_left_alone()
    {
        var run = Run("""
            namespace TestApp
            {
                public partial class Settings
                {
                    [Parameter] public string? Name { get; set; }
                }

                public class Plain { }

                public partial class DerivedSettings : Plain
                {
                    [Parameter] public int Size { get; set; }
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public void Component_whose_base_seals_SetParametersAsync_is_left_alone()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public class Locked : ComponentBase
                {
                    public sealed override Task SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters);
                }

                public partial class Child : Locked
                {
                    [Parameter] public string? Text { get; set; }
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public async Task Component_under_a_base_that_reads_the_parameters_itself_is_left_alone()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public abstract class Tracking : ComponentBase
                {
                    public HashSet<string> Provided { get; } = [];

                    public override Task SetParametersAsync(ParameterView parameters)
                    {
                        Provided.Clear();
                        foreach (var parameter in parameters) Provided.Add(parameter.Name);
                        return base.SetParametersAsync(parameters);
                    }
                }

                public partial class Tracked : Tracking
                {
                    [Parameter] public string? Text { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Text}|{string.Join(",", Provided)}");
                    }
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
        Assert.AreEqual("t|Text", await RenderAsync(run, "TestApp.Components.Tracked", new() { ["Text"] = "t" }));
    }

    [TestMethod]
    public async Task Derived_component_assigns_each_parameter_once()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public abstract partial class Labeled : ComponentBase
                {
                    private string? label;

                    [Parameter] public string? Label { get => label; set { label = value; Sets++; } }

                    protected int Sets { get; set; }
                }

                public partial class Badge : Labeled
                {
                    private string? icon;

                    [Parameter] public string? Icon { get => icon; set { icon = value; Sets++; } }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Icon}|{Label}|{Sets}");
                    }
                }
            }
            """).AssertSucceeded();

        Assert.AreEqual("i|l|2", await RenderAsync(run, "TestApp.Components.Badge", new() { ["Icon"] = "i", ["Label"] = "l" }));
        Assert.IsFalse(run.GeneratedSources.Any(source => source.HintName.Contains("Labeled", StringComparison.Ordinal)), "An abstract class is not overridden.");
    }

    [TestMethod]
    public async Task Inherited_parameter_the_class_cannot_assign_is_left_to_blazor()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public class Themed : ComponentBase
                {
                    [CascadingParameter] private string? Theme { get; set; }

                    protected string? CurrentTheme => Theme;
                }

                public partial class Card : Themed
                {
                    [Parameter] public string? Title { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Title}|{CurrentTheme}");
                    }
                }
            }
            """).AssertSucceeded();

        var card = run.Load().GetType("TestApp.Components.Card")!;
        Assert.AreEqual("t|dark", await BlazorTestRenderer.RenderWithCascadingValueAsync("dark", card, new Dictionary<string, object?> { ["Title"] = "t" }));
        Assert.AreEqual("t|", await BlazorTestRenderer.RenderAsync(card, new Dictionary<string, object?> { ["Title"] = "t" }));
    }

    private const string Panel = """
        namespace TestApp.Components
        {
            public partial class Panel : ComponentBase
            {
                private string? title;

                [Parameter] public string? Title { get => title; set { title = value; TitleSets++; } }
                [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? Attributes { get; set; }
                [CascadingParameter] public string? Theme { get; set; }

                public int TitleSets { get; private set; }

                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    builder.AddContent(0, $"{Title}|{string.Join(",", (Attributes ?? new Dictionary<string, object>()).Select(a => a.Key + "=" + a.Value))}|{TitleSets}");
                }
            }
        }
        """;

    [TestMethod]
    public async Task Unmatched_values_are_captured_without_blazors_assignment()
    {
        var run = Run(Panel).AssertSucceeded();

        Assert.AreEqual("t|class=big,data-x=1|1", await RenderAsync(run, "TestApp.Components.Panel", new() { ["Title"] = "t", ["class"] = "big", ["data-x"] = 1 }));
        StringAssert.Contains(run.Source("Panel"), "__unmatchedValues");
    }

    [TestMethod]
    public async Task Unmatched_values_with_the_capturing_parameter_set_explicitly_are_refused_like_blazor_does()
    {
        var run = Run(Panel).AssertSucceeded();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => RenderAsync(run, "TestApp.Components.Panel", new()
        {
            ["Attributes"] = new Dictionary<string, object> { ["id"] = "a" },
            ["class"] = "big"
        }));

        StringAssert.Contains(exception.Message, "Attributes");
    }

    [TestMethod]
    public async Task Parameter_name_in_another_case_is_not_captured()
    {
        var run = Run(Panel).AssertSucceeded();

        Assert.AreEqual("t|class=big|1", await RenderAsync(run, "TestApp.Components.Panel", new() { ["title"] = "t", ["class"] = "big" }));
    }

    [TestMethod]
    public async Task Direct_value_for_a_cascading_parameter_is_captured_like_blazor_does()
    {
        var run = Run(Panel).AssertSucceeded();

        // handed to Blazor before anything is assigned: Title's setter runs once, as it does without the generator
        Assert.AreEqual("t|Theme=dark|1", await RenderAsync(run, "TestApp.Components.Panel", new() { ["Title"] = "t", ["Theme"] = "dark" }));
        Assert.AreEqual(await RenderWithoutGeneratorAsync(Panel, "TestApp.Components.Panel", new() { ["Title"] = "t", ["Theme"] = "dark" }),
            await RenderAsync(run, "TestApp.Components.Panel", new() { ["Title"] = "t", ["Theme"] = "dark" }));
    }

    [TestMethod]
    public async Task Parameter_view_handed_to_Blazor_runs_no_setter_twice()
    {
        var run = Run(Greeting).AssertSucceeded();

        // Title comes before the name Blazor has to place, in a view the generated code hands it whole
        Assert.AreEqual(await RenderWithoutGeneratorAsync(Greeting, "TestApp.Components.Greeting", new() { ["Title"] = "hi", ["count"] = 2 }),
            await RenderAsync(run, "TestApp.Components.Greeting", new() { ["Title"] = "hi", ["count"] = 2 }));
        StringAssert.EndsWith(await RenderAsync(run, "TestApp.Components.Greeting", new() { ["Title"] = "hi", ["count"] = 2 }), "|1");
    }

    private static async Task<string> RenderWithoutGeneratorAsync(string source, string componentType, Dictionary<string, object?> parameters)
    {
        var compilation = GeneratorTestHarness.CreateCompilation([Usings, source]);
        using var stream = new MemoryStream();
        Assert.IsTrue(compilation.Emit(stream).Success);
        return await BlazorTestRenderer.RenderAsync(System.Reflection.Assembly.Load(stream.ToArray()).GetType(componentType, throwOnError: true)!, parameters);
    }

    [TestMethod]
    public async Task Derived_class_without_an_override_of_its_own_is_left_to_blazor()
    {
        var run = Run(Panel, """
            namespace TestApp.Components
            {
                public class WidePanel : Panel
                {
                    [Parameter] public int Width { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Title}|{Width}|{string.Join(",", (Attributes ?? new Dictionary<string, object>()).Select(a => a.Key + "=" + a.Value))}");
                    }
                }
            }
            """).AssertSucceeded();

        Assert.AreEqual("t|3|class=big", await RenderAsync(run, "TestApp.Components.WidePanel", new() { ["Title"] = "t", ["Width"] = 3, ["class"] = "big" }));
    }

    private const string CounterCodeBehind = """
        namespace TestApp.Components
        {
            public partial class Counter
            {
                [Parameter] public int Start { get; set; }
                [Parameter(CaptureUnmatchedValues = true)] public Dictionary<string, object>? Attributes { get; set; }
            }
        }
        """;

    // what the Razor generator compiles from Counter.razor, out of sight of the other generators
    private const string CounterRazorPart = """
        namespace TestApp.Components
        {
            public partial class Counter : ComponentBase
            {
                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    builder.AddContent(0, $"{Start}|{string.Join(",", (Attributes ?? []).Select(a => a.Key + "=" + a.Value))}");
                }
            }
        }
        """;

    // what the Razor SDK hands the compiler: the namespace a .razor file in /app/Components compiles into is TestApp.Components
    private static readonly Dictionary<string, string> RazorProject = new()
    {
        ["build_property.RootNamespace"] = "TestApp",
        ["build_property.MSBuildProjectDirectory"] = "/app/"
    };

    private static (GeneratorRun Run, CSharpCompilation Compilation) RunCodeBehind(params TestAdditionalText[] razorFiles)
    {
        return RunCodeBehind(CounterCodeBehind, CounterRazorPart, razorFiles);
    }

    private static (GeneratorRun Run, CSharpCompilation Compilation) RunCodeBehind(string codeBehind, string razorPart, params TestAdditionalText[] razorFiles)
    {
        var run = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()], [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", codeBehind)], razorFiles, globalOptions: RazorProject);
        var compilation = (CSharpCompilation)run.OutputCompilation.AddSyntaxTrees(GeneratorTestHarness.ParseSource(razorPart, "/app/obj/Counter_razor.g.cs"));
        return (run, compilation);
    }

    private static async Task<string> RenderAsync(GeneratorRun run, CSharpCompilation compilation, Dictionary<string, object?> parameters)
    {
        Assert.IsEmpty(compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning), run.Describe("The compilation has errors or warnings", compilation.GetDiagnostics()));

        using var stream = new MemoryStream();
        Assert.IsTrue(compilation.Emit(stream).Success);
        return await BlazorTestRenderer.RenderAsync(System.Reflection.Assembly.Load(stream.ToArray()).GetType("TestApp.Components.Counter")!, parameters);
    }

    // Counter.razor declaring a parameter of its own, as the Razor generator compiles it
    private const string CounterRazorPartWithStep = """
        namespace TestApp.Components
        {
            public partial class Counter : ComponentBase
            {
                [Parameter] public int Step { get; set; }

                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    builder.AddContent(0, $"{Start}|{Step}|{string.Join(",", (Attributes ?? []).Select(a => a.Key + "=" + a.Value))}");
                }
            }
        }
        """;

    [TestMethod]
    [DataRow("@code { [Parameter] public int Step { get; set; } }")]
    [DataRow("@code { [ParameterAttribute] public int Step { get; set; } }")]
    [DataRow("@code { [Microsoft.AspNetCore.Components.Parameter] public int Step { get; set; } }")]
    [DataRow("@code {\n    [\n        Parameter\n    ]\n    public int Step { get; set; }\n}")]
    [DataRow("@code { [EditorRequired,\n Parameter] public int Step { get; set; } }")]
    [DataRow("@code { [System.ComponentModel.Description(\"digits [0-9]\"), Parameter] public int Step { get; set; } }")]
    [DataRow("@code { [System.ComponentModel.Description(\"a]b\"), Parameter] public int Step { get; set; } }")]
    [DataRow("@code { [Foo(new[] { 1 }), Parameter] public int Step { get; set; } }")]
    public async Task Parameter_the_razor_file_declares_is_assigned_whatever_the_attribute_looks_like(string razor)
    {
        foreach (var codeBehind in new[] { CounterCodeBehind, CounterCodeBehind.Replace("public partial class Counter", "public partial class Counter : ComponentBase") })
        {
            var (run, compilation) = RunCodeBehind(codeBehind, CounterRazorPartWithStep, new TestAdditionalText("/app/Components/Counter.razor", razor));

            Assert.DoesNotContain("__unmatchedValues", run.Source("Counter"));
            Assert.AreEqual("5|2|class=c", await RenderAsync(run, compilation, new() { ["Start"] = 5, ["Step"] = 2, ["class"] = "c" }));
        }
    }

    [TestMethod]
    public async Task Razor_part_counts_even_when_its_namespace_cannot_be_told()
    {
        // no root namespace or project directory to name the .razor file's namespace by: it may still be the class's part
        var run = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind.Replace("public partial class Counter", "public partial class Counter : ComponentBase"))],
            [new TestAdditionalText("/app/Components/Counter.razor", "@code { [Parameter] public int Step { get; set; } }")]);
        var compilation = (CSharpCompilation)run.OutputCompilation.AddSyntaxTrees(GeneratorTestHarness.ParseSource(CounterRazorPartWithStep, "/app/obj/Counter_razor.g.cs"));

        Assert.DoesNotContain("__unmatchedValues", run.Source("Counter"));
        Assert.AreEqual("5|2|class=c", await RenderAsync(run, compilation, new() { ["Start"] = 5, ["Step"] = 2, ["class"] = "c" }));
    }

    private static GeneratorRun RunWithRazor(IEnumerable<(string Path, string Source)> files, params TestAdditionalText[] razorFiles)
    {
        return GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()], [("/app/Usings.cs", Usings), .. files], razorFiles, globalOptions: RazorProject);
    }

    [TestMethod]
    public void Nested_or_generic_class_named_after_a_razor_file_is_not_its_code_behind()
    {
        // a .razor file compiles into a top-level class with as many type parameters as it has @typeparam directives
        var nested = RunWithRazor([("/app/Components/Outer.cs", """
            namespace TestApp.Components
            {
                public partial class Outer
                {
                    public partial class Counter { [Parameter] public int Start { get; set; } }
                }
            }
            """)], new TestAdditionalText("/app/Components/Counter.razor", "<p></p>")).AssertSucceeded();
        Assert.IsEmpty(nested.GeneratedSources);

        var generic = RunWithRazor([("/app/Components/Counter.razor.cs", """
            namespace TestApp.Components
            {
                public partial class Counter<TItem> { [Parameter] public int Start { get; set; } }
            }
            """)], new TestAdditionalText("/app/Components/Counter.razor", "<p></p>")).AssertSucceeded();
        Assert.IsEmpty(generic.GeneratedSources);

        var typed = RunWithRazor([("/app/Components/Counter.razor.cs", """
            namespace TestApp.Components
            {
                public partial class Counter<TItem> { [Parameter] public int Start { get; set; } }
            }
            """)], new TestAdditionalText("/app/Components/Counter.razor", "@typeparam TItem\n<p></p>"));
        Assert.IsNotEmpty(typed.GeneratedSources);
    }

    [TestMethod]
    public void Directives_in_a_razor_comment_are_none()
    {
        Assert.IsNotEmpty(RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@* @namespace Elsewhere *@\n@* @inherits CounterBase *@\n<p>@Start</p>")).Run.GeneratedSources);
    }

    [TestMethod]
    public async Task Code_behind_in_another_folder_than_its_razor_file_is_its_part()
    {
        var run = RunWithRazor([("/app/Code/Counter.cs", CounterCodeBehind)], new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>"));
        var compilation = (CSharpCompilation)run.OutputCompilation.AddSyntaxTrees(GeneratorTestHarness.ParseSource(CounterRazorPart, "/app/obj/Counter_razor.g.cs"));

        StringAssert.Contains(run.Source("Counter"), "__unmatchedValues");
        Assert.AreEqual("5|class=c", await RenderAsync(run, compilation, new() { ["Start"] = 5, ["class"] = "c" }));
    }

    [TestMethod]
    public async Task Parameter_of_a_razor_part_in_another_folder_is_assigned()
    {
        var run = RunWithRazor([("/app/Code/Counter.cs", CounterCodeBehind.Replace("public partial class Counter", "public partial class Counter : ComponentBase"))],
            new TestAdditionalText("/app/Components/Counter.razor", "@code { [Parameter] public int Step { get; set; } }"));
        var compilation = (CSharpCompilation)run.OutputCompilation.AddSyntaxTrees(GeneratorTestHarness.ParseSource(CounterRazorPartWithStep, "/app/obj/Counter_razor.g.cs"));

        Assert.DoesNotContain("__unmatchedValues", run.Source("Counter"));
        Assert.AreEqual("5|2|class=c", await RenderAsync(run, compilation, new() { ["Start"] = 5, ["Step"] = 2, ["class"] = "c" }));
    }

    [TestMethod]
    public async Task Parameter_attribute_aliased_in_the_razor_file_itself_or_a_global_using_is_seen()
    {
        var (run, compilation) = RunCodeBehind(CounterCodeBehind, CounterRazorPartWithStep,
            new TestAdditionalText("/app/Components/Counter.razor", "@using P = Microsoft.AspNetCore.Components.ParameterAttribute\n@code { [P] public int Step { get; set; } }"));

        Assert.DoesNotContain("__unmatchedValues", run.Source("Counter"));
        Assert.AreEqual("5|2|class=c", await RenderAsync(run, compilation, new() { ["Start"] = 5, ["Step"] = 2, ["class"] = "c" }));

        var global = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Aliases.cs", "global using P = Microsoft.AspNetCore.Components.ParameterAttribute;"), ("/app/Components/Counter.razor.cs", CounterCodeBehind)],
            [new TestAdditionalText("/app/Components/Counter.razor", "@code { [P] public int Step { get; set; } }")], globalOptions: RazorProject);

        Assert.DoesNotContain("__unmatchedValues", global.Source("Counter"));
    }

    [TestMethod]
    public void Base_parameter_a_razor_part_hides_with_a_member_of_its_own_is_left_to_Blazor()
    {
        var run = RunWithRazor([("/app/Components/Fancy.razor.cs", """
            namespace TestApp.Components
            {
                public partial class LabelBase : ComponentBase
                {
                    [Parameter] public string? Title { get; set; }
                    [Parameter] public string? Text { get; set; }
                }

                public partial class Fancy : LabelBase
                {
                    [Parameter] public string? Icon { get; set; }
                }
            }
            """)], new TestAdditionalText("/app/Components/Fancy.razor", "@code { public new string? Title { get; set; } }"));

        var source = run.Source("Fancy");
        Assert.DoesNotContain("case \"Title\":", source);
        StringAssert.Contains(source, "case \"Text\":");
        StringAssert.Contains(source, "case \"Icon\":");
    }

    [TestMethod]
    public void Razor_namespace_follows_the_target_path_the_Razor_SDK_gives_and_its_folder_names()
    {
        // a linked .razor file: the Razor SDK names its namespace after its TargetPath (its Link), not where it sits
        var targetPath = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(@"Components\Counter.razor"));
        var linked = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()], [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind)],
            [new TestAdditionalText("/shared/Counter.razor", "<p>@Start</p>")],
            globalOptions: new Dictionary<string, string>(RazorProject) { ["build_metadata.AdditionalFiles.TargetPath"] = targetPath });
        Assert.IsNotEmpty(linked.GeneratedSources);

        // a folder name that starts with a digit or holds what an identifier can't, as Razor writes it into the namespace
        var sanitized = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/1st-Part.v2/Counter.razor.cs", CounterCodeBehind.Replace("TestApp.Components", "TestApp._1st_Part_v2"))],
            [new TestAdditionalText("/app/1st-Part.v2/Counter.razor", "<p>@Start</p>")], globalOptions: RazorProject);
        Assert.IsNotEmpty(sanitized.GeneratedSources);

        var dashed = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/-Part/Counter.razor.cs", CounterCodeBehind.Replace("TestApp.Components", "TestApp._Part"))],
            [new TestAdditionalText("/app/-Part/Counter.razor", "<p>@Start</p>")], globalOptions: RazorProject);
        Assert.IsNotEmpty(dashed.GeneratedSources);
    }

    [TestMethod]
    [DataRow("@code { [AppState] public int Step { get; set; } }", false)]
    [DataRow("@code { [PersistentState] public int Step { get; set; } }", false)]
    [DataRow("@code {\n    [Microsoft.AspNetCore.Components.Inject] public IServiceProvider Services { get; set; } = default!;\n    [EditorRequired, Obsolete] public int Old { get; set; }\n}", true)]
    [DataRow("@code { [JSInvokable] public void Call() { } private int[] items = new int[2]; }", true)]
    public void Razor_property_with_an_attribute_of_any_other_name_may_be_a_parameter(string razor, bool captures)
    {
        var (run, _) = RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", razor));

        Assert.AreEqual(captures, run.Source("Counter").Contains("__unmatchedValues", StringComparison.Ordinal), razor);
    }

    [TestMethod]
    [DataRow("@inject IServiceProvider Title\n@inject NavigationManager Nav\n<p>@Icon</p>")]
    [DataRow("@code { public (int, int) Title { get; set; } }")]
    [DataRow("@code { protected string? a, Title; }")]
    [DataRow("@code { private string b = \"\", Title = \"\"; }")]
    [DataRow("@code { public new List<int>Title { get; set; } = new(); }")]
    [DataRow("@code { public new class Title : System.Exception { } }")]
    [DataRow("@code { public new string /* the title */ Title { get; set; } = \"\"; }")]
    public void Base_parameter_hidden_by_an_inject_directive_or_a_tuple_member_is_left_to_Blazor(string razor)
    {
        var run = RunWithRazor([("/app/Components/Fancy.razor.cs", """
            namespace TestApp.Components
            {
                public partial class LabelBase : ComponentBase
                {
                    [Parameter] public string? Title { get; set; }
                }

                public partial class Fancy : LabelBase
                {
                    [Parameter] public string? Icon { get; set; }
                }
            }
            """)], new TestAdditionalText("/app/Components/Fancy.razor", razor));

        Assert.DoesNotContain("case \"Title\":", run.Source("Fancy"));
    }

    [TestMethod]
    public void Linked_razor_file_takes_the_imports_of_its_link_and_no_folders_of_its_own()
    {
        // Linked/Deep/Counter.razor, linked from /elsewhere: Linked/_Imports.razor's @namespace, with no folders after it
        var targetPath = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(@"Linked\Deep\Counter.razor"));
        var importsPath = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(@"Linked\_Imports.razor"));

        GeneratorRun RunLinked(string codeBehindNamespace) => GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/elsewhere/Counter.razor.cs", CounterCodeBehind.Replace("TestApp.Components", codeBehindNamespace))],
            [new TestAdditionalText("/elsewhere/Counter.razor", "<p>@Start</p>"), new TestAdditionalText("/app/Linked/_Imports.razor", "@namespace Imp.Ns")],
            globalOptions: RazorProject, fileOptions: new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["/elsewhere/Counter.razor"] = new Dictionary<string, string> { ["build_metadata.AdditionalFiles.TargetPath"] = targetPath },
                ["/app/Linked/_Imports.razor"] = new Dictionary<string, string> { ["build_metadata.AdditionalFiles.TargetPath"] = importsPath }
            });

        Assert.IsNotEmpty(RunLinked("Imp.Ns").GeneratedSources);
        Assert.IsEmpty(RunLinked("Imp.Ns.Deep").GeneratedSources);
    }

    [TestMethod]
    public void Root_namespace_is_made_an_identifier_as_Razor_makes_it()
    {
        var run = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind.Replace("TestApp.Components", "My_App.Web.Components"))],
            [new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>")],
            globalOptions: new Dictionary<string, string> { ["build_property.RootNamespace"] = "My-App.Web", ["build_property.MSBuildProjectDirectory"] = "/app" });

        Assert.IsNotEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public async Task Parameter_the_generated_code_would_get_a_diagnostic_for_is_left_to_Blazor()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                [Obsolete("gone", DiagnosticId = "LIB002")]
                public sealed class OldValue { }

                public partial class Guarded : ComponentBase
                {
                    [Parameter, Obsolete("gone", true)] public int Removed { get; set; }
                    [Parameter, Obsolete("going", DiagnosticId = "LIB001")] public int Going { get; set; }
                    #pragma warning disable EXP001, LIB002
                    [Parameter, System.Diagnostics.CodeAnalysis.Experimental("EXP001")] public int Trial { get; set; }
                    [Parameter] public OldValue? Old { get; set; }
                    #pragma warning restore EXP001, LIB002
                    [Parameter] public int Count { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Count);
                }
            }
            """).AssertSucceeded();

        var source = run.Source("Guarded");
        StringAssert.Contains(source, "case \"Count\":");
        foreach (var name in new[] { "Removed", "Going", "Trial", "Old" })
        {
            Assert.DoesNotContain($"case nameof(this.{name}):", source, name);
        }

        Assert.AreEqual("3", await RenderAsync(run, "TestApp.Components.Guarded", new() { ["Count"] = 3 }));
    }

    [TestMethod]
    public async Task Parameter_whose_setter_takes_a_DynamicallyAccessedMembers_value_is_left_to_Blazor()
    {
        var run = Run("""
            using System.Diagnostics.CodeAnalysis;

            namespace TestApp.Components
            {
                [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
                public abstract class RouteBase : ComponentBase
                {
                    [Parameter] public int Count { get; set; }
                }

                public partial class Route : RouteBase
                {
                    [Parameter, DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] public Type? Component { get; set; }
                    [Parameter] public string? TypeName { get; [param: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] set; }
                    [Parameter] public string? Title { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, $"{Component?.Name}|{TypeName}|{Title}|{Count}");
                }
            }
            """).AssertSucceeded();

        var source = run.Source("Route");
        StringAssert.Contains(source, "case \"Title\":");
        StringAssert.Contains(source, "case \"Count\":");
        Assert.DoesNotContain("case \"Component\":", source);
        Assert.DoesNotContain("case \"TypeName\":", source);

        Assert.AreEqual("String|System.String|t|3", await RenderAsync(run, "TestApp.Components.Route",
            new() { ["Component"] = typeof(string), ["TypeName"] = "System.String", ["Title"] = "t", ["Count"] = 3 }));
    }

    [TestMethod]
    public async Task Override_of_a_DynamicallyAccessedMembers_parameter_is_left_to_Blazor()
    {
        var run = Run("""
            using System.Diagnostics.CodeAnalysis;

            namespace TestApp.Components
            {
                public abstract class RoutedBase : ComponentBase
                {
                    [Parameter, DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] public virtual Type? Layout { get; set; }
                    [Parameter] public virtual string? Title { get; set; }
                }

                public abstract class RoutedMiddle : RoutedBase
                {
                    public override Type? Layout { get => base.Layout; }
                }

                public partial class Routed : RoutedMiddle
                {
                    [Parameter] public override Type? Layout { get; set; }
                    [Parameter] public override string? Title { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, $"{Layout?.Name}|{Title}");
                }
            }
            """).AssertSucceeded();

        var source = run.Source("Routed");
        StringAssert.Contains(source, "case \"Title\":");
        Assert.DoesNotContain("case \"Layout\":", source);

        Assert.AreEqual("Int32|t", await RenderAsync(run, "TestApp.Components.Routed", new() { ["Layout"] = typeof(int), ["Title"] = "t" }));
    }

    [TestMethod]
    public async Task Parameters_named_like_the_generated_codes_locals_are_assigned()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Named : ComponentBase
                {
                    [Parameter] public string? parameter { get; set; }
                    [Parameter] public string? parameters { get; set; }
                    [Parameter] public string? __parameter { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, $"{parameter}|{parameters}|{__parameter}");
                }
            }
            """).AssertSucceeded();

        Assert.AreEqual("a|b|c", await RenderAsync(run, "TestApp.Components.Named", new() { ["parameter"] = "a", ["parameters"] = "b", ["__parameter"] = "c" }));
    }

    [TestMethod]
    public async Task Value_of_the_wrong_type_or_a_throwing_setter_fails_as_Blazor_reports_it()
    {
        var component = """
            namespace TestApp.Components
            {
                public partial class Strict : ComponentBase
                {
                    [Parameter] public int Count { get; set; }
                    [Parameter] public string? Name { get => null; set => throw new ArgumentException("no names"); }
                }
            }
            """;
        var run = Run(component).AssertSucceeded();

        foreach (var parameters in new Dictionary<string, object?>[] { new() { ["Count"] = "3" }, new() { ["Name"] = "x" } })
        {
            var expected = await Assert.ThrowsAsync<InvalidOperationException>(() => RenderWithoutGeneratorAsync(component, "TestApp.Components.Strict", parameters));
            var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => RenderAsync(run, "TestApp.Components.Strict", parameters));

            Assert.AreEqual(expected.Message, actual.Message);
            Assert.AreEqual(expected.InnerException?.GetType(), actual.InnerException?.GetType());
        }
    }

    [TestMethod]
    public async Task Parameter_attribute_aliased_in_an_imports_file_is_seen()
    {
        var (run, compilation) = RunCodeBehind(CounterCodeBehind, CounterRazorPartWithStep,
            new TestAdditionalText("/app/Components/Counter.razor", "@code { [P] public int Step { get; set; } }"),
            new TestAdditionalText("/app/_Imports.razor", "@using P = Microsoft.AspNetCore.Components.ParameterAttribute"));

        Assert.DoesNotContain("__unmatchedValues", run.Source("Counter"));
        Assert.AreEqual("5|2|class=c", await RenderAsync(run, compilation, new() { ["Start"] = 5, ["Step"] = 2, ["class"] = "c" }));
    }

    [TestMethod]
    public void Razor_file_with_its_own_SetParametersAsync_is_left_alone()
    {
        Assert.IsEmpty(RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@code { public override Task SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters); }")).Run.GeneratedSources);
        Assert.IsEmpty(RunCodeBehind(CounterCodeBehind.Replace("public partial class Counter", "public partial class Counter : ComponentBase"), CounterRazorPart,
            new TestAdditionalText("/app/Components/Counter.razor", "@code { public override Task SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters); }")).Run.GeneratedSources);
        Assert.IsEmpty(RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@code { Task IComponent.SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters); }")).Run.GeneratedSources);
    }

    [TestMethod]
    public void Razor_file_that_only_mentions_SetParametersAsync_gets_the_override()
    {
        var run = RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", """
            @* public override Task SetParametersAsync(ParameterView parameters) *@
            <p title="SetParametersAsync(x)">@Start</p>
            @code {
                // public override Task SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters);
                /* Task SetParametersAsync(ParameterView parameters) */
                private string Note => "Task SetParametersAsync(ParameterView parameters)";
                private Task Again() => base.SetParametersAsync(ParameterView.Empty);
            }
            """)).Run;

        Assert.Contains("SetParametersAsync", run.Source("Counter"));
    }

    [TestMethod]
    public void Razor_file_compiled_into_another_namespace_is_not_the_code_behinds()
    {
        Assert.IsEmpty(RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@namespace TestApp.Other\n<p>@Start</p>")).Run.GeneratedSources);
        Assert.IsEmpty(RunCodeBehind(
            new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>"),
            new TestAdditionalText("/app/_Imports.razor", "@namespace Elsewhere")).Run.GeneratedSources);

        // the namespace the folders give it, or the one an _Imports.razor above it names
        Assert.IsNotEmpty(RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@namespace TestApp.Components\n<p>@Start</p>")).Run.GeneratedSources);
        Assert.IsNotEmpty(RunCodeBehind(
            new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>"),
            new TestAdditionalText("/app/_Imports.razor", "@namespace TestApp")).Run.GeneratedSources);

        // nothing to tell its namespace by
        var run = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()], [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind)],
            [new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>")]);
        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public void Component_with_a_member_named_GetType_compiles()
    {
        Run("""
            namespace TestApp.Components
            {
                public partial class Odd : ComponentBase
                {
                    [Parameter] public new string? GetType { get; set; }
                }
            }
            """).AssertSucceeded();
    }

    [TestMethod]
    public async Task Code_behind_of_a_razor_file_is_overridden()
    {
        var (run, compilation) = RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>"));

        StringAssert.Contains(run.Source("Counter"), "__unmatchedValues");
        Assert.IsEmpty(compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning), run.Describe("The compilation has errors or warnings", compilation.GetDiagnostics()));

        using var stream = new MemoryStream();
        Assert.IsTrue(compilation.Emit(stream).Success);
        var html = await BlazorTestRenderer.RenderAsync(System.Reflection.Assembly.Load(stream.ToArray()).GetType("TestApp.Components.Counter")!, new Dictionary<string, object?> { ["Start"] = 5, ["class"] = "c" });

        Assert.AreEqual("5|class=c", html);
    }

    [TestMethod]
    public void Code_behind_of_a_razor_file_that_declares_parameters_does_not_capture_unmatched_values()
    {
        var (run, compilation) = RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@code { [Parameter, EditorRequired] public int Step { get; set; } }"));

        Assert.DoesNotContain("__unmatchedValues", run.Source("Counter"));
        Assert.DoesNotContain("__isCaptureUnmatchedValuesSetExplicitly", run.Source("Counter"));
        Assert.IsEmpty(compilation.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning), run.Describe("The compilation has errors or warnings", compilation.GetDiagnostics()));
    }

    [TestMethod]
    public void Razor_file_that_only_names_a_parameter_in_code_still_captures_unmatched_values()
    {
        var (run, _) = RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@code { void Build(RenderTreeBuilder b) => b.AddComponentParameter(1, \"Parameter\", 2); }"));

        StringAssert.Contains(run.Source("Counter"), "__unmatchedValues");
    }

    [TestMethod]
    public void Code_behind_of_a_razor_file_with_another_base_class_is_left_alone()
    {
        Assert.IsEmpty(RunCodeBehind(new TestAdditionalText("/app/Components/Counter.razor", "@inherits CounterBase\n<p>@Start</p>")).Run.GeneratedSources);

        Assert.IsEmpty(RunCodeBehind(
            new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>"),
            new TestAdditionalText("/app/_Imports.razor", "@using TestApp\n@inherits AppComponentBase")).Run.GeneratedSources);
    }

    [TestMethod]
    public void Partial_class_without_a_base_class_or_a_razor_file_next_to_it_is_left_alone()
    {
        Assert.IsEmpty(RunCodeBehind().Run.GeneratedSources);
        Assert.IsEmpty(RunCodeBehind(new TestAdditionalText("/app/Pages/Counter.razor", "<p></p>")).Run.GeneratedSources);
    }

    [TestMethod]
    public void Unrelated_edit_keeps_the_generated_output_cached()
    {
        var first = Run(Greeting).AssertSucceeded();

        var second = first.RunAgain(first.OutputCompilation.RemoveSyntaxTrees(first.Result.GeneratedSources.Select(s => s.SyntaxTree))
            .AddSyntaxTrees(GeneratorTestHarness.ParseSource("namespace TestApp { public class Unrelated { } }", "Unrelated.cs")));

        var reasons = second.Result.TrackedOutputSteps.SelectMany(step => step.Value).SelectMany(step => step.Outputs).Select(output => output.Reason).ToArray();
        Assert.IsNotEmpty(reasons);
        Assert.IsTrue(reasons.All(reason => reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged), string.Join(", ", reasons));
    }

    [TestMethod]
    public async Task Razor_file_is_the_part_of_the_class_Razor_names_after_it()
    {
        // Foo-Bar.razor compiles into Foo_Bar, and a linked file into the class its Link names
        var dashed = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind.Replace("class Counter", "class Foo_Bar : ComponentBase"))],
            [new TestAdditionalText("/app/Components/Foo-Bar.razor", "@code { [Parameter] public int Step { get; set; } }")], globalOptions: RazorProject);
        Assert.DoesNotContain("__unmatchedValues", dashed.Source("Foo_Bar"));

        var withItsOwn = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind.Replace("class Counter", "class Foo_Bar : ComponentBase"))],
            [new TestAdditionalText("/app/Components/Foo-Bar.razor", "@code { public override Task SetParametersAsync(ParameterView parameters) => base.SetParametersAsync(parameters); }")], globalOptions: RazorProject);
        Assert.IsEmpty(withItsOwn.GeneratedSources);

        var targetPath = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(@"Components\Counter.razor"));
        var linked = GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Components/Counter.razor.cs", CounterCodeBehind.Replace("public partial class Counter", "public partial class Counter : ComponentBase"))],
            [new TestAdditionalText("/shared/SharedCounter.razor", "@code { [Parameter] public int Step { get; set; } }")],
            globalOptions: RazorProject, fileOptions: new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["/shared/SharedCounter.razor"] = new Dictionary<string, string> { ["build_metadata.AdditionalFiles.TargetPath"] = targetPath }
            });
        var compilation = (CSharpCompilation)linked.OutputCompilation.AddSyntaxTrees(GeneratorTestHarness.ParseSource(CounterRazorPartWithStep, "/app/obj/Counter_razor.g.cs"));
        Assert.DoesNotContain("__unmatchedValues", linked.Source("Counter"));
        Assert.AreEqual("5|2|class=c", await RenderAsync(linked, compilation, new() { ["Start"] = 5, ["Step"] = 2, ["class"] = "c" }));
    }

    [TestMethod]
    public void Base_parameter_hidden_by_an_inject_directive_of_an_imports_file_is_left_to_Blazor()
    {
        var run = RunWithRazor([("/app/Components/Fancy.razor.cs", """
            namespace TestApp.Components
            {
                public partial class LabelBase : ComponentBase
                {
                    [Parameter] public string? Title { get; set; }
                }

                public partial class Fancy : LabelBase
                {
                    [Parameter] public string? Icon { get; set; }
                }
            }
            """)], new TestAdditionalText("/app/Components/Fancy.razor", "<p>@Icon</p>"), new TestAdditionalText("/app/_Imports.razor", "@inject IServiceProvider Title"));

        Assert.DoesNotContain("case \"Title\":", run.Source("Fancy"));
    }

    private const string Themed = """
        namespace TestApp.Components
        {
            public interface ITheme { string? Theme { get; set; } }

            public partial class Themed : ComponentBase, ITheme
            {
                [CascadingParameter] string? ITheme.Theme { get; set; }
                [Parameter] public int Size { get; set; }

                protected override void BuildRenderTree(RenderTreeBuilder builder)
                {
                    builder.AddContent(0, $"{((ITheme)this).Theme}|{Size}");
                }
            }
        }
        """;

    [TestMethod]
    public async Task Parameter_that_implements_an_interface_explicitly_is_left_to_Blazor()
    {
        var run = Run(Themed).AssertSucceeded();

        Assert.AreEqual(await RenderWithoutGeneratorAsync(Themed, "TestApp.Components.Themed", new() { ["Size"] = 3 }),
            await RenderAsync(run, "TestApp.Components.Themed", new() { ["Size"] = 3 }));
    }

    [TestMethod]
    public async Task Base_parameter_of_a_type_from_an_assembly_the_project_does_not_reference_is_left_to_Blazor()
    {
        static MetadataReference Compile(string name, string source, params MetadataReference[] references)
        {
            var compilation = CSharpCompilation.Create(name, [GeneratorTestHarness.ParseSource(source, $"{name}.cs")],
                GeneratorTestHarness.CreateCompilation().References.Concat(references), new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            using var stream = new MemoryStream();
            Assert.IsTrue(compilation.Emit(stream).Success);
            return MetadataReference.CreateFromImage(stream.ToArray());
        }

        var library2 = Compile("Library2", "namespace Library2 { public class Foo { } }");
        var library1 = Compile("Library1", """
            namespace Library1
            {
                public class Box : Microsoft.AspNetCore.Components.ComponentBase
                {
                    [Microsoft.AspNetCore.Components.Parameter] public Library2.Foo? Foo { get; set; }
                    [Microsoft.AspNetCore.Components.Parameter] public string? Label { get; set; }
                }
            }
            """, library2);

        // the project references Library1 alone, as a package that doesn't flow Library2 to it
        var compilation = GeneratorTestHarness.CreateCompilation([GeneratorTestHarness.ParseSource(Usings, "Usings.cs"), GeneratorTestHarness.ParseSource("""
            namespace TestApp.Components
            {
                public partial class WideBox : Library1.Box
                {
                    [Parameter] public int Width { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Label}|{Width}");
                    }
                }
            }
            """, "WideBox.cs")], aspNetCore: true).AddReferences(library1);

        var driver = CSharpGeneratorDriver.Create([new BlazorSetParametersSourceGenerator().AsSourceGenerator()], parseOptions: GeneratorTestHarness.ParseOptions);
        var run = GeneratorRun.Create(driver, compilation).AssertSucceeded();

        var source = run.Source("WideBox");
        Assert.DoesNotContain("case \"Foo\":", source);
        StringAssert.Contains(source, "case \"Label\":");
    }

    [TestMethod]
    public void File_local_component_is_left_alone()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                file partial class Local : ComponentBase
                {
                    [Parameter] public int Size { get; set; }
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public async Task Nested_component_deriving_from_its_container_compiles_without_warnings()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Outer : ComponentBase
                {
                    [Parameter] public int Y { get; set; }
                    [Parameter(CaptureUnmatchedValues = true)] public Dictionary<string, object>? Attributes { get; set; }

                    public partial class Inner : Outer
                    {
                        [Parameter] public int X { get; set; }

                        protected override void BuildRenderTree(RenderTreeBuilder builder)
                        {
                            builder.AddContent(0, $"{X}|{Y}|{string.Join(",", (Attributes ?? []).Select(a => a.Key + "=" + a.Value))}");
                        }
                    }
                }
            }
            """).AssertSucceeded();

        Assert.AreEqual("1|2|class=c", await RenderAsync(run, "TestApp.Components.Outer+Inner", new() { ["X"] = 1, ["Y"] = 2, ["class"] = "c" }));
    }

    [TestMethod]
    public async Task Component_named_with_keywords_is_generated()
    {
        var run = Run("""
            namespace TestApp.@class
            {
                public partial class @struct : ComponentBase
                {
                    [Parameter] public int @int { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{@int}");
                    }
                }
            }
            """).AssertSucceeded();

        Assert.IsNotEmpty(run.GeneratedSources);
        Assert.AreEqual("4", await RenderAsync(run, "TestApp.class.struct", new() { ["int"] = 4 }));
    }

    [TestMethod]
    public void Ref_struct_parameter_is_left_to_Blazor()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Spanned : ComponentBase
                {
                    [Parameter] public Span<int> Values { get => default; set { } }
                    [Parameter] public int Size { get; set; }
                }
            }
            """).AssertSucceeded();

        var source = run.Source("Spanned");
        Assert.DoesNotContain("case \"Values\":", source);
        StringAssert.Contains(source, "case \"Size\":");
    }

    [TestMethod]
    public void Global_alias_of_what_is_no_attribute_or_no_parameter_one_keeps_the_capture()
    {
        string SourceWith(string aliases) => GeneratorTestHarness.RunFiles([new BlazorSetParametersSourceGenerator()],
            [("/app/Usings.cs", Usings), ("/app/Aliases.cs", aliases), ("/app/Components/Counter.razor.cs", CounterCodeBehind)],
            [new TestAdditionalText("/app/Components/Counter.razor", "<p>@Start</p>")], globalOptions: RazorProject).Source("Counter");

        StringAssert.Contains(SourceWith("""
            global using SqlP = TestApp.SqlParameter;
            global using Required = Microsoft.AspNetCore.Components.EditorRequiredAttribute;
            namespace TestApp { public class SqlParameter { } }
            """), "__unmatchedValues");

        Assert.DoesNotContain("__unmatchedValues", SourceWith("""
            global using State = TestApp.AppStateAttribute;
            namespace TestApp { public class AppStateAttribute : Attribute { } }
            """));
    }

    [TestMethod]
    public void Component_without_a_parameter_the_override_could_assign_gets_none()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Query : ComponentBase
                {
                    [Parameter, SupplyParameterFromQuery] public string? Filter { get; set; }
                    [Parameter] public int Page { get; init; }
                }
            }
            """).AssertSucceeded();

        Assert.IsEmpty(run.GeneratedSources);
    }

    [TestMethod]
    public async Task Partial_property_or_indexer_declared_first_keeps_the_override()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public partial class Sheet : ComponentBase
                {
                    public partial string? Title { get; set; }
                    [Parameter] public int Size { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Title}|{Size}");
                    }
                }

                public partial class Sheet
                {
                    private string? title;

                    [Parameter] public partial string? Title { get => title; set => title = value; }
                }
            }
            """).AssertSucceeded();

        var source = run.Source("Sheet");
        StringAssert.Contains(source, "case \"Title\":");
        StringAssert.Contains(source, "case \"Size\":");
        Assert.AreEqual("t|2", await RenderAsync(run, "TestApp.Components.Sheet", new() { ["Title"] = "t", ["Size"] = 2 }));

        // an indexer marked [Parameter], which Blazor itself refuses as it builds its setters, before the first parameter
        var indexed = Run("""
            namespace TestApp.Components
            {
                public partial class Indexed : ComponentBase
                {
                    [Parameter] public int this[int index] { get => 0; set { } }
                    [Parameter] public int Size { get; set; }
                }
            }
            """).AssertSucceeded();
        StringAssert.Contains(indexed.Source("Indexed"), "case \"Size\":");
    }

    [TestMethod]
    public async Task Type_parameter_named_with_a_keyword_and_a_method_named_nameof_compile()
    {
        var run = Run("""
            namespace TestApp.Components
            {
                public class Named : ComponentBase
                {
                    protected static string nameof(object? value) => "";
                }

                public partial class Box<@event> : Named
                {
                    [Parameter] public @event? Value { get; set; }

                    protected override void BuildRenderTree(RenderTreeBuilder builder)
                    {
                        builder.AddContent(0, $"{Value}");
                    }
                }
            }
            """).AssertSucceeded();

        Assert.AreEqual("v", await BlazorTestRenderer.RenderAsync(run.Load().GetType("TestApp.Components.Box`1", throwOnError: true)!.MakeGenericType(typeof(string)), new Dictionary<string, object?> { ["Value"] = "v" }));
    }
}
