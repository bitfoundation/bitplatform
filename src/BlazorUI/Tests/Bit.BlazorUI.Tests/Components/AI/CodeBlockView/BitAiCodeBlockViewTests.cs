using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.CodeBlockView;

[TestClass]
public class BitAiCodeBlockViewTests : BitAiTestBase
{
    [TestMethod]
    public void BitAiCodeBlockViewShouldRenderItsParts()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "var x = 1;")
            .Add(c => c.Language, "csharp"));

        var root = component.Find(".bit-aicbv");

        Assert.AreEqual("DIV", root.TagName);
        Assert.IsFalse(root.HasAttribute("id"), "Nothing reads the id of the root, so it renders none of its own.");
        Assert.AreEqual("csharp", root.QuerySelector(".bit-aicbv-hdr > .bit-aicbv-lng")!.TextContent);
        Assert.IsNotNull(root.QuerySelector(".bit-aicbv-hdr button"));

        var code = root.QuerySelector(".bit-aicbv-bdy > pre.bit-aicbv-pre > code.bit-aicbv-cod")!;
        Assert.IsTrue(code.ClassList.Contains("language-csharp"));
        Assert.AreEqual("var x = 1;", code.TextContent);
    }

    [TestMethod]
    public void TheLabelIsTheFileNameThenTheLanguageThenText()
    {
        Assert.AreEqual("Program.cs", RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "x")
            .Add(c => c.Language, "csharp")
            .Add(c => c.FileName, "Program.cs")).Find(".bit-aicbv-lng").TextContent);

        var plain = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "x"));

        Assert.AreEqual("text", plain.Find(".bit-aicbv-lng").TextContent);
        Assert.IsTrue(plain.Find(".bit-aicbv-cod").ClassList.Contains("language-text"));
    }

    [TestMethod]
    public void TheHeaderCanBeLeftOut()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "x")
            .Add(c => c.ShowHeader, false));

        Assert.IsEmpty(component.FindAll(".bit-aicbv-hdr"));
        Assert.IsEmpty(component.FindAll("button"));
    }

    [TestMethod]
    public void RegisteredOptionsApplyWithoutAnOptionsProvider()
    {
        Services.AddSingleton(BitAiUiOptions.Default with { ShowCodeCopy = false });

        var component = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "x"));

        Assert.IsEmpty(component.FindAll("button"));
        Assert.IsNotNull(component.Find(".bit-aicbv-hdr"));
    }

    [TestMethod]
    public void TheCodeIsHighlightedOnlyOnceItStopsStreaming()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "public int Count = 1;")
            .Add(c => c.Language, "csharp")
            .Add(c => c.Streaming, true));

        Assert.IsEmpty(component.FindAll(".bit-aicbv-cod span"));
        Assert.AreEqual("public int Count = 1;", component.Find(".bit-aicbv-cod").TextContent);

        component.Render(p => p.Add(c => c.Streaming, false));

        Assert.IsNotEmpty(component.FindAll(".bit-aicbv-kwd"));
        Assert.IsNotEmpty(component.FindAll(".bit-aicbv-num"));
        Assert.AreEqual("public int Count = 1;", component.Find(".bit-aicbv-cod").TextContent);
    }

    [TestMethod]
    public void EveryTokenKindHasAClassOfItsOwn()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "// note\nvar name = \"text\";")
            .Add(c => c.Language, "csharp"));

        Assert.AreEqual("// note", component.Find(".bit-aicbv-cmt").TextContent);
        Assert.AreEqual("\"text\"", component.Find(".bit-aicbv-str").TextContent);

        // Plain text needs no span: every span of the code is a token of a kind.
        var kinds = component.FindAll(".bit-aicbv-cod span").Select(s => s.ClassName).Distinct().ToArray();
        Assert.IsTrue(kinds.All(k => k!.StartsWith("bit-aicbv-")), string.Join(", ", kinds));
    }

    [TestMethod]
    public void LineNumbersWrapEveryLineAndLeaveTheTextAsItWas()
    {
        const string code = "/* one\ntwo */\nint x = 1;\n";

        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, code)
            .Add(c => c.Language, "csharp")
            .Add(c => c.CascadedOptions, BitAiUiOptions.Default with { ShowLineNumbers = true }));

        var lines = component.FindAll(".bit-aicbv-cod > span.bit-aicbv-lin");

        // The line break that ends the code opens no empty line of its own.
        Assert.HasCount(3, lines);
        Assert.AreEqual(code, component.Find(".bit-aicbv-cod").TextContent);
        Assert.AreEqual("/* one\n", lines[0].TextContent);

        // A comment that runs over two lines is split after the break, and each line carries its half.
        Assert.AreEqual("/* one\n", lines[0].QuerySelector(".bit-aicbv-cmt")!.TextContent);
        Assert.AreEqual("two */", lines[1].QuerySelector(".bit-aicbv-cmt")!.TextContent);
        Assert.AreEqual("1", lines[2].QuerySelector(".bit-aicbv-num")!.TextContent);
    }

    // A long block that streamed is highlighted over the renders after it closes, a slice of its lines at a time from the
    // top (in a browser running .NET, all of it at once was a task of a third of a second), and ends drawn exactly as a
    // block handed in whole is - with the line numbers on or off.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ALongBlockThatStreamedIsHighlightedASliceAtATimeAfterItCloses(bool lineNumbers)
    {
        var code = LongCode();
        var options = BitAiUiOptions.Default with { ShowLineNumbers = lineNumbers, RenderInterval = System.TimeSpan.FromMilliseconds(30) };

        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, code[..^40])
            .Add(c => c.Language, "csharp")
            .Add(c => c.Streaming, true)
            .Add(c => c.CascadedOptions, options));

        component.Render(p => p.Add(c => c.Code, code).Add(c => c.Streaming, false));

        Assert.IsEmpty(component.FindAll(".bit-aicbv-cod span:not(.bit-aicbv-lin)"), "The block closes drawn as it streamed.");
        Assert.AreEqual(code.Replace("\r\n", "\n"), component.Find(".bit-aicbv-cod").TextContent);

        // The slices reach the first line before the last.
        component.WaitForAssertion(() => Assert.IsNotEmpty(component.FindAll(".bit-aicbv-num")), System.TimeSpan.FromSeconds(5));
        var lastLineNumber = $"{LongCodeLines - 1}";
        Assert.IsFalse(component.FindAll(".bit-aicbv-num").Any(n => n.TextContent == lastLineNumber), "The last line was highlighted in the first slice.");

        component.WaitForAssertion(() => Assert.IsTrue(component.FindAll(".bit-aicbv-num").Any(n => n.TextContent == lastLineNumber)), System.TimeSpan.FromSeconds(10));

        var whole = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, code)
            .Add(c => c.Language, "csharp")
            .Add(c => c.CascadedOptions, options));

        // A token running over two lines (the comment) is drawn a span on each - with the line numbers on, as it always was.
        Assert.AreEqual(whole.Find(".bit-aicbv-cod").TextContent, component.Find(".bit-aicbv-cod").TextContent);
        Assert.AreEqual(Colored(whole), Colored(component));
        if (lineNumbers) Assert.AreEqual(whole.Find(".bit-aicbv-cod").InnerHtml, component.Find(".bit-aicbv-cod").InnerHtml);
    }

    // What every line reads beside its own text - the classes of the lines, the options - reaches the lines already drawn.
    [TestMethod]
    public void TheLinesOfABlockHighlightedASliceAtATimeDrawAChangeOfTheirClasses()
    {
        var code = LongCode();
        var options = BitAiUiOptions.Default with { ShowLineNumbers = true, RenderInterval = System.TimeSpan.FromMilliseconds(30) };

        void Draw(BitAiUiOptions uiOptions, bool streaming, string? lineClass) => Host(uiOptions, streaming, lineClass);
        IRenderedComponent<BitAiOptionsProvider> host = null!;
        void Host(BitAiUiOptions uiOptions, bool streaming, string? lineClass)
        {
            void Parameters(ComponentParameterCollectionBuilder<BitAiOptionsProvider> p) => p
                .Add(c => c.UiOptions, uiOptions)
                .AddChildContent<BitAiCodeBlockView>(v => v
                    .Add(c => c.Code, code)
                    .Add(c => c.Language, "csharp")
                    .Add(c => c.Streaming, streaming)
                    .Add(c => c.Classes, lineClass is null ? null : new BitAiCodeBlockViewClassStyles { Line = lineClass }));

            if (host is null) host = RenderComponent<BitAiOptionsProvider>(Parameters);
            else host.Render(Parameters);
        }

        Draw(options, streaming: true, lineClass: null);
        Draw(options, streaming: false, lineClass: null);
        host.WaitForAssertion(() => Assert.IsTrue(host.FindAll(".bit-aicbv-num").Any(n => n.TextContent == $"{LongCodeLines - 1}")), System.TimeSpan.FromSeconds(10));

        Draw(options, streaming: false, lineClass: "c-line");

        Assert.HasCount(LongCodeLines + 1, host.FindAll(".bit-aicbv-lin"));
        Assert.IsTrue(host.FindAll(".bit-aicbv-lin").All(l => l.ClassList.Contains("c-line")));

        Draw(options with { ShowLineNumbers = false }, streaming: false, lineClass: "c-line");

        Assert.IsEmpty(host.FindAll(".bit-aicbv-lin"));
        Assert.AreEqual(code.Replace("\r\n", "\n"), host.Find(".bit-aicbv-cod").TextContent);
    }

    // A block that was never streamed, or one drawn by a prerender - which has no frames to come - is highlighted at once.
    [TestMethod]
    public void ALongBlockHandedInWholeOrPrerenderedIsHighlightedAtOnce()
    {
        var code = LongCode();
        var whole = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, code).Add(c => c.Language, "csharp"));

        Assert.IsTrue(whole.FindAll(".bit-aicbv-num").Any(n => n.TextContent == $"{LongCodeLines - 1}"));

        Context.SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Static", isInteractive: false));
        var prerendered = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, code).Add(c => c.Language, "csharp").Add(c => c.Streaming, true));
        prerendered.Render(p => p.Add(c => c.Streaming, false));

        Assert.IsTrue(prerendered.FindAll(".bit-aicbv-num").Any(n => n.TextContent == $"{LongCodeLines - 1}"));
    }

    // The text each token class colors, in order.
    private static string Colored(IRenderedComponent<BitAiCodeBlockView> view) =>
        string.Join("|", view.FindAll(".bit-aicbv-cod span:not(.bit-aicbv-lin)").GroupBy(s => s.ClassName).OrderBy(g => g.Key).Select(g => $"{g.Key}={string.Concat(g.Select(s => s.TextContent))}"));

    private const int LongCodeLines = 120;

    // About 5 KB of C#, a number on every line - the line's own - and a comment over two lines in the middle, which the
    // slices split between them.
    private static string LongCode() =>
        string.Concat(Enumerable.Range(0, LongCodeLines).Select(i => i == 60 ? "/* a comment\r\n   over two lines */\r\n" : $"    var total{i} = Measure(sample, {i});\r\n"));

    [TestMethod]
    public void LineNumbersAlsoWrapStreamingCode()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "a\nb")
            .Add(c => c.Streaming, true)
            .Add(c => c.Classes, new() { Line = "c-line" })
            .Add(c => c.CascadedOptions, BitAiUiOptions.Default with { ShowLineNumbers = true }));

        var lines = component.FindAll(".bit-aicbv-lin");

        Assert.HasCount(2, lines);
        Assert.IsTrue(lines.All(l => l.ClassList.Contains("c-line")));
        Assert.AreEqual("a\nb", component.Find(".bit-aicbv-cod").TextContent);
    }

    // A "\r" left in the text is a character of its own, which an engine copying a selection turns into a second break
    // (Firefox), doubling every line of the code.
    [TestMethod]
    public void TheCodeIsDrawnWithLineFeedsAloneWhateverItsLineEndings()
    {
        const string code = "int a = 1;\r\nint b = 2;\r\n";

        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, code)
            .Add(c => c.Language, "csharp")
            .Add(c => c.CascadedOptions, BitAiUiOptions.Default with { ShowLineNumbers = true }));

        Assert.HasCount(2, component.FindAll(".bit-aicbv-cod > span.bit-aicbv-lin"));
        Assert.AreEqual("int a = 1;\nint b = 2;\n", component.Find(".bit-aicbv-cod").TextContent);
        var drawn = component.Find(".bit-aicbv-cod").OuterHtml;
        Assert.IsFalse(drawn.Contains('\r') || drawn.Contains("&#xD;", System.StringComparison.OrdinalIgnoreCase));
        Assert.HasCount(2, component.FindAll(".bit-aicbv-typ"));
        Assert.AreEqual("2", component.FindAll(".bit-aicbv-lin")[1].QuerySelector(".bit-aicbv-num")!.TextContent);

        // What the copy button copies is the code as it was given.
        Assert.AreEqual(code, component.FindComponent<BitAiCopyButton>().Instance.Content);
    }

    // A scrolling box holds nothing that takes the focus, and WebKit leaves it out of the tab order: the body is marked for
    // the page script (BitAiScrollStops.ts) that puts it in the tab order while it has something to scroll.
    [TestMethod]
    public void TheBodyTakesTheFocusSoAKeyboardCanScrollIt()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "x"));

        Assert.IsTrue(component.Find(".bit-aicbv-bdy").HasAttribute("data-bit-ai-scroll"));
        Assert.IsNull(component.Find(".bit-aicbv-bdy").GetAttribute("tabindex"));

        // A tab stop is announced by its name, so the body is a group named for the code it holds: its file, else its
        // language, else just code.
        Assert.AreEqual("group", component.Find(".bit-aicbv-bdy").GetAttribute("role"));
        Assert.AreEqual("Code", component.Find(".bit-aicbv-bdy").GetAttribute("aria-label"));

        component.Render(p => p.Add(c => c.Language, "csharp"));
        Assert.AreEqual("csharp code", component.Find(".bit-aicbv-bdy").GetAttribute("aria-label"));

        component.Render(p => p.Add(c => c.FileName, "Program.cs"));
        Assert.AreEqual("Program.cs", component.Find(".bit-aicbv-bdy").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void WithoutLineNumbersNoLineIsWrapped()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "a\nb")
            .Add(c => c.Language, "csharp"));

        Assert.IsEmpty(component.FindAll(".bit-aicbv-lin"));
    }

    [TestMethod]
    public void BitAiCodeBlockViewShouldApplyTheClassesAndStylesOfItsParts()
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "x")
            .Add(c => c.Class, "custom-class")
            .Add(c => c.Classes, new() { Root = "c-root", Header = "c-hdr", Label = "c-lng", Body = "c-bdy", Pre = "c-pre", Code = "c-cod" })
            .Add(c => c.Styles, new() { Root = "margin: 1px", Header = "margin: 2px" }));

        var root = component.Find(".bit-aicbv");

        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        Assert.IsTrue(root.ClassList.Contains("c-root"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px");
        Assert.IsTrue(component.Find(".bit-aicbv-hdr").ClassList.Contains("c-hdr"));
        Assert.AreEqual("margin: 2px", component.Find(".bit-aicbv-hdr").GetAttribute("style"));
        Assert.IsTrue(component.Find(".bit-aicbv-lng").ClassList.Contains("c-lng"));
        Assert.IsTrue(component.Find(".bit-aicbv-bdy").ClassList.Contains("c-bdy"));
        Assert.IsTrue(component.Find(".bit-aicbv-pre").ClassList.Contains("c-pre"));
        Assert.IsTrue(component.Find(".bit-aicbv-cod").ClassList.Contains("c-cod"));
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitAiCodeBlockViewShouldRespectVisibility(BitVisibility visibility, string? expected)
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "x")
            .Add(c => c.Visibility, visibility));

        var style = component.Find(".bit-aicbv").GetAttribute("style") ?? string.Empty;

        if (expected is null)
        {
            Assert.IsFalse(style.Contains("visibility") || style.Contains("display"));
        }
        else
        {
            StringAssert.Contains(style, expected);
        }
    }

    [TestMethod,
        DataRow(null, null),
        DataRow(BitDir.Ltr, "ltr"),
        DataRow(BitDir.Rtl, "rtl")]
    public void BitAiCodeBlockViewShouldRespectDir(BitDir? dir, string? expected)
    {
        var component = RenderComponent<BitAiCodeBlockView>(p => p
            .Add(c => c.Code, "x")
            .Add(c => c.Dir, dir));

        Assert.AreEqual(expected, component.Find(".bit-aicbv").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitAiCodeBlockViewShouldTakeTheCascadedParams()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitAiCodeBlockViewParams { Class = "cascaded", ShowHeader = false, Classes = new() { Pre = "cascaded-pre" } }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitAiCodeBlockView>(0);
                builder.AddAttribute(1, nameof(BitAiCodeBlockView.Code), "x");
                builder.CloseComponent();
            });
        });

        Assert.IsTrue(component.Find(".bit-aicbv").ClassList.Contains("cascaded"));
        Assert.IsTrue(component.Find(".bit-aicbv-pre").ClassList.Contains("cascaded-pre"));
        Assert.IsEmpty(component.FindAll(".bit-aicbv-hdr"));
        Assert.AreEqual("BitParams.BitAiCodeBlockView", new BitAiCodeBlockViewParams().Name);
    }

    [TestMethod]
    public void AShowHeaderSetOnTheBlockWinsOverTheCascadedOne()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitAiCodeBlockViewParams { ShowHeader = false } });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitAiCodeBlockView>(0);
                builder.AddAttribute(1, nameof(BitAiCodeBlockView.Code), "x");
                builder.AddAttribute(2, nameof(BitAiCodeBlockView.ShowHeader), true);
                builder.CloseComponent();
            });
        });

        Assert.IsNotNull(component.Find(".bit-aicbv-hdr"));
    }
}
