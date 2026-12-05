using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CodeEditor;

/// <summary>
/// BitCodeEditor as bUnit renders it: the text area and what names and describes it, the gutter, the options the script
/// is set up and updated with, and the edits the script reports - applied to the bound value, dropped when they build on
/// a value .NET no longer holds, and read again as a stream when they do not add up.
/// </summary>
[TestClass]
public class BitCodeEditorTests : BunitTestContext
{
    private const string Setup = "BitBlazorUI.CodeEditor.setup";
    private const string Update = "BitBlazorUI.CodeEditor.update";
    private const string SetValue = "BitBlazorUI.CodeEditor.setValue";
    private const string Text = "BitBlazorUI.CodeEditor.text";

    private JSRuntimeInvocationHandler<IJSStreamReference?> _text = default!;

    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid(Setup);
        Context.JSInterop.SetupVoid(Update);
        Context.JSInterop.SetupVoid(SetValue);
        Context.JSInterop.SetupVoid("BitBlazorUI.CodeEditor.undo");
        Context.JSInterop.SetupVoid("BitBlazorUI.CodeEditor.redo");
        Context.JSInterop.SetupVoid("BitBlazorUI.CodeEditor.dispose");
        _text = Context.JSInterop.Setup<IJSStreamReference?>(Text, _ => true);
    }

    private IRenderedComponent<BitCodeEditor> Render(string? value, System.Action<ComponentParameterCollectionBuilder<BitCodeEditor>>? more = null, List<string?>? changes = null)
        => RenderComponent<BitCodeEditor>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => changes?.Add(v));
            more?.Invoke(parameters);
        });

    private JsonObject SetupOptions() => (JsonObject)Context.JSInterop.Invocations[Setup].Single().Arguments[2]!;

    [TestMethod]
    public void TheTextAreaShouldHoldTheValueAndBeNamedWithoutALabel()
    {
        var component = Render("let x = 1;");

        Assert.IsTrue(component.Find("div").ClassList.Contains("bit-cde"));
        var input = component.Find("textarea.bit-cde-inp");
        Assert.AreEqual("let x = 1;", input.GetAttribute("value"));
        Assert.AreEqual("Code editor", input.GetAttribute("aria-label"));
        Assert.AreEqual("off", input.GetAttribute("wrap"));
        Assert.AreEqual("false", input.GetAttribute("spellcheck"));
        Assert.AreEqual("Tab indents. Press Escape, then Tab, to move on.", component.Find($"#{input.GetAttribute("aria-describedby")}").TextContent);
        Assert.AreEqual("true", component.Find(".bit-cde-lay").GetAttribute("aria-hidden"));
        Assert.AreEqual("true", component.Find(".bit-cde-gut").GetAttribute("aria-hidden"));
        Assert.AreEqual("ltr", component.Find(".bit-cde-bdy").GetAttribute("dir"));
    }

    [TestMethod]
    public void ALabelShouldNameTheTextArea()
    {
        var component = Render(null, p => p.Add(x => x.Label, "Query"));

        var input = component.Find("textarea");
        var label = component.Find("label.bit-cde-lbl");
        Assert.AreEqual(input.Id, label.GetAttribute("for"));
        Assert.AreEqual("Query", label.TextContent);
        Assert.IsNull(input.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void AnAriaLabelShouldWinOverTheDefaultName()
    {
        var component = Render(null, p => p.Add(x => x.AriaLabel, "Script"));

        Assert.AreEqual("Script", component.Find("textarea").GetAttribute("aria-label"));
    }

    [DataTestMethod]
    [DataRow("cs", "C# code")]
    [DataRow("CSharp", "C# code")]
    [DataRow("ts", "TypeScript code")]
    [DataRow("yml", "YAML code")]
    [DataRow("razor", "Razor code")]
    public void TheLanguageShouldDescribeTheTextArea(string language, string description)
    {
        var component = Render(null, p => p.Add(x => x.Language, language));

        var id = component.Find("textarea").GetAttribute("aria-describedby")!.Split(' ')[0];
        var span = component.Find($"#{id}");
        Assert.AreEqual(description, span.TextContent);
        Assert.IsTrue(span.HasAttribute("hidden"));
    }

    [TestMethod]
    public void ALanguageNobodyKnowsShouldDescribeNothing()
    {
        var component = Render(null, p =>
        {
            p.Add(x => x.Language, "cobol");
            p.Add(x => x.TabIndents, false);
        });

        Assert.IsNull(component.Find("textarea").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void AnAppLanguageShouldBeDescribedByItsDisplayNameAndSentToTheScript()
    {
        var log = new BitCodeEditorLanguage { Name = "log", DisplayName = "Log", Aliases = ["logs"], Keywords = ["INFO"], LineComments = ["#"], StringDelimiters = "\"" };
        var component = Render(null, p =>
        {
            p.Add(x => x.Language, "logs");
            p.Add(x => x.Languages, [log]);
            p.Add(x => x.Strings, new BitCodeEditorStrings { LanguageDescription = "Code: {0}" });
        });

        var id = component.Find("textarea").GetAttribute("aria-describedby")!.Split(' ')[0];
        Assert.AreEqual("Code: Log", component.Find($"#{id}").TextContent);

        var sent = (JsonObject)SetupOptions()["languages"]![0]!;
        Assert.AreEqual("log", (string?)sent["name"]);
        Assert.AreEqual("general", (string?)sent["mode"]);
        Assert.AreEqual("INFO", (string?)sent["keywords"]![0]);
        Assert.AreEqual("#", (string?)sent["lineComments"]![0]);
        Assert.AreEqual("\"", (string?)sent["stringDelimiters"]);
        Assert.AreEqual("logs", (string?)sent["aliases"]![0]);
    }

    [TestMethod]
    public void AMarkupLanguageShouldBeSentInMarkupMode()
    {
        var component = Render(null, p => p.Add(x => x.Languages, [new BitCodeEditorLanguage { Name = "tpl", Markup = true }]));

        Assert.AreEqual("markup", (string?)SetupOptions()["languages"]![0]!["mode"]);
    }

    [TestMethod]
    public void TheScriptShouldBeSetUpWithTheOptions()
    {
        Render("x", p =>
        {
            p.Add(x => x.Language, "json");
            p.Add(x => x.WordWrap, true);
            p.Add(x => x.MaxHighlightLength, 100);
        });

        var options = SetupOptions();
        Assert.AreEqual("json", (string?)options["language"]);
        Assert.IsTrue((bool)options["wordWrap"]!);
        Assert.AreEqual(100, (int)options["maxHighlightLength"]!);
        Assert.AreEqual(0, (int)options["epoch"]!);
        Assert.IsNull(options["languages"]);
        Assert.IsNull(options["tabSize"]);
        Assert.IsTrue((bool)options["insertSpaces"]!);
        Assert.IsTrue((bool)options["tabIndents"]!);
        Assert.IsTrue((bool)options["autoClosePairs"]!);
    }

    [TestMethod]
    public void TheIndentationOptionsShouldReachTheScript()
    {
        Render("x", p =>
        {
            p.Add(x => x.TabSize, 2);
            p.Add(x => x.InsertSpaces, false);
            p.Add(x => x.TabIndents, false);
            p.Add(x => x.AutoClosePairs, false);
        });

        var options = SetupOptions();
        Assert.AreEqual(2, (int)options["tabSize"]!);
        Assert.IsFalse((bool)options["insertSpaces"]!);
        Assert.IsFalse((bool)options["tabIndents"]!);
        Assert.IsFalse((bool)options["autoClosePairs"]!);
    }

    [TestMethod]
    public void ATabSizeShouldBePublishedOnTheRootAndNoneWhileUnset()
    {
        var component = Render("x");
        Assert.IsFalse((component.Find(".bit-cde").GetAttribute("style") ?? "").Contains("--bit-cde-tbs"));

        component.Render(p => p.Add(x => x.TabSize, 2));

        Assert.IsTrue(component.Find(".bit-cde").GetAttribute("style")!.Contains("--bit-cde-tbs:2"));
        Assert.AreEqual(2, (int)((JsonObject)Context.JSInterop.Invocations[Update].Single().Arguments[1]!)["tabSize"]!);
    }

    [DataTestMethod]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    public void TheTabHintShouldDescribeTheTextAreaOnlyWhileTabIndents(bool readOnly, bool tabOff, bool described)
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.ReadOnly, readOnly);
            p.Add(x => x.TabIndents, !tabOff);
        });

        var ids = component.Find("textarea").GetAttribute("aria-describedby");
        Assert.AreEqual(described, ids is not null);
        Assert.AreEqual(described ? 1 : 0, component.FindAll(".bit-cde-des").Count);
    }

    [TestMethod]
    public void ADisabledEditorShouldNotBeDescribedAsTakingTab()
    {
        var component = Render("x", p => p.Add(x => x.Disabled, true));

        Assert.IsNull(component.Find("textarea").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void TheLanguageAndTheTabHintShouldBothDescribeTheTextArea()
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.Language, "json");
            p.Add(x => x.Strings, new BitCodeEditorStrings { TabHint = "Escape, Tab" });
        });

        var ids = component.Find("textarea").GetAttribute("aria-describedby")!.Split(' ');
        Assert.AreEqual(2, ids.Length);
        Assert.AreEqual("JSON code", component.Find($"#{ids[0]}").TextContent);
        Assert.AreEqual("Escape, Tab", component.Find($"#{ids[1]}").TextContent);
    }

    [TestMethod]
    public void TheBracketsAndTheColonIndentOfAnAppLanguageShouldReachTheScript()
    {
        Render(null, p => p.Add(x => x.Languages, [new BitCodeEditorLanguage { Name = "py", Brackets = "()[]", IndentOnColon = true }]));

        var sent = SetupOptions()["languages"]![0]!;
        Assert.AreEqual("()[]", (string?)sent["brackets"]);
        Assert.IsTrue((bool)sent["indentOnColon"]!);
    }

    [TestMethod]
    public void WordWrapShouldLetTheTextAreaWrap()
    {
        var component = Render(null, p => p.Add(x => x.WordWrap, true));

        Assert.AreEqual("soft", component.Find("textarea").GetAttribute("wrap"));
    }

    [TestMethod]
    public void WithoutLineNumbersThereShouldBeNoGutter()
    {
        var component = Render(null, p => p.Add(x => x.LineNumbers, false));

        Assert.AreEqual(0, component.FindAll(".bit-cde-gut").Count);
    }

    [TestMethod]
    public void ChangingTheLanguageShouldUpdateTheScript()
    {
        var component = Render("x", p => p.Add(x => x.Language, "json"));
        Assert.AreEqual(0, Context.JSInterop.Invocations[Update].Count);

        component.Render(p => p.Add(x => x.Language, "yaml"));

        var update = Context.JSInterop.Invocations[Update].Single();
        Assert.AreEqual("yaml", (string?)((JsonObject)update.Arguments[1]!)["language"]);
    }

    [TestMethod]
    public void ARenderWithTheSameOptionsShouldNotUpdateTheScript()
    {
        var component = Render("x", p => p.Add(x => x.Language, "json"));

        component.Render(p => p.Add(x => x.Placeholder, "Type"));

        Assert.AreEqual(0, Context.JSInterop.Invocations[Update].Count);
    }

    [TestMethod]
    public void DisabledShouldDisableTheTextArea()
    {
        var component = Render("x", p => p.Add(x => x.Disabled, true));

        var input = component.Find("textarea");
        Assert.IsTrue(input.HasAttribute("disabled"));
        Assert.IsTrue(input.HasAttribute("readonly"));
        Assert.AreEqual("true", input.GetAttribute("aria-disabled"));
        Assert.IsTrue(component.Find(".bit-cde").ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    public void ReadOnlyShouldMakeTheTextAreaReadOnly()
    {
        var component = Render("x", p => p.Add(x => x.ReadOnly, true));

        var input = component.Find("textarea");
        Assert.IsTrue(input.HasAttribute("readonly"));
        Assert.IsFalse(input.HasAttribute("disabled"));
        Assert.IsNull(input.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void ThePlaceholderAndTheNameShouldReachTheTextArea()
    {
        var component = Render(null, p =>
        {
            p.Add(x => x.Placeholder, "SELECT ...");
            p.Add(x => x.Name, "query");
            p.Add(x => x.Required, true);
        });

        var input = component.Find("textarea");
        Assert.AreEqual("SELECT ...", input.GetAttribute("placeholder"));
        Assert.AreEqual("query", input.GetAttribute("name"));
        Assert.IsTrue(input.HasAttribute("required"));
        Assert.AreEqual("true", input.GetAttribute("aria-required"));
    }

    [TestMethod]
    public void TheClassesAndStylesShouldReachTheirParts()
    {
        var component = Render(null, p =>
        {
            p.Add(x => x.Label, "L");
            p.Add(x => x.Classes, new BitCodeEditorClassStyles { Root = "r", Label = "l", Body = "b", Gutter = "g", Input = "i" });
            p.Add(x => x.Styles, new BitCodeEditorClassStyles { Root = "color: red", Body = "margin: 1px", Gutter = "width: 3rem", Input = "padding: 0" });
        });

        Assert.IsTrue(component.Find(".bit-cde").ClassList.Contains("r"));
        Assert.IsTrue(component.Find(".bit-cde-lbl").ClassList.Contains("l"));
        Assert.IsTrue(component.Find(".bit-cde-bdy").ClassList.Contains("b"));
        Assert.IsTrue(component.Find(".bit-cde-gut").ClassList.Contains("g"));
        Assert.IsTrue(component.Find(".bit-cde-inp").ClassList.Contains("i"));
        Assert.IsTrue(component.Find(".bit-cde").GetAttribute("style")!.Contains("color: red"));
        Assert.AreEqual("margin: 1px", component.Find(".bit-cde-bdy").GetAttribute("style"));
        Assert.AreEqual("width: 3rem", component.Find(".bit-cde-gut").GetAttribute("style"));
        Assert.AreEqual("padding: 0", component.Find(".bit-cde-inp").GetAttribute("style"));
    }

    [TestMethod]
    public async Task TheEditsShouldReachTheBoundValue()
    {
        var changes = new List<string?>();
        var component = Render("hello", changes: changes);

        await component.InvokeAsync(() => component.Instance._OnEdits(0, [5, 0, 0, 1], [" world", "H"], 11, true, false));

        Assert.AreEqual("Hello world", changes.Last());
        Assert.IsTrue(component.Instance.CanUndo);
        Assert.IsFalse(component.Instance.CanRedo);
    }

    [TestMethod]
    public async Task TheEditsShouldApplyToTheValueWithItsLineBreaksAsTheTextAreaHoldsThem()
    {
        var changes = new List<string?>();
        var component = Render("a\r\nb", changes: changes);

        await component.InvokeAsync(() => component.Instance._OnEdits(0, [3, 0], ["c"], 4, true, false));

        Assert.AreEqual("a\nbc", changes.Last());
    }

    [TestMethod]
    public async Task EditsBuiltOnAnOlderValueShouldBeDropped()
    {
        var changes = new List<string?>();
        var component = Render("one", changes: changes);

        component.Render(p => p.Add(x => x.Value, "two"));

        var push = Context.JSInterop.Invocations[SetValue].Single();
        Assert.AreEqual("two", push.Arguments[1]);
        Assert.AreEqual(1, push.Arguments[2]);

        await component.InvokeAsync(() => component.Instance._OnEdits(0, [3, 0], ["!"], 4, true, false));
        Assert.AreEqual(0, changes.Count);

        await component.InvokeAsync(() => component.Instance._OnEdits(1, [3, 0], ["!"], 4, true, false));
        Assert.AreEqual("two!", changes.Last());
    }

    [TestMethod]
    public async Task TheValueTheEditorReportedShouldNotBePushedBack()
    {
        string? value = "a";
        var component = RenderComponent<BitCodeEditor>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, (string? v) => value = v);
        });

        await component.InvokeAsync(() => component.Instance._OnEdits(0, [1, 0], ["b"], 2, true, false));
        component.Render(p => p.Add(x => x.Value, value));

        Assert.AreEqual("ab", value);
        Assert.AreEqual(0, Context.JSInterop.Invocations[SetValue].Count);
    }

    [TestMethod]
    public async Task EditsThatDoNotAddUpShouldBeReadAgainAsAStream()
    {
        var changes = new List<string?>();
        var component = Render("abc", changes: changes);
        _text.SetResult(new TextStream("the whole text"));

        await component.InvokeAsync(() => component.Instance._OnEdits(0, [10, 2], ["x"], 99, true, false));

        Assert.AreEqual(1, Context.JSInterop.Invocations[Text].Count);
        Assert.AreEqual("the whole text", changes.Last());
    }

    [TestMethod]
    public async Task AWholeTextSentAsAStreamShouldBecomeTheValue()
    {
        var changes = new List<string?>();
        var component = Render("", changes: changes);

        await component.InvokeAsync(() => component.Instance._OnText(0, new TextStream("پیست شده\nlarge"), true, true));

        Assert.AreEqual("پیست شده\nlarge", changes.Last());
        Assert.IsTrue(component.Instance.CanRedo);
    }

    [TestMethod]
    public async Task UndoAndRedoShouldRunTheScriptsHistory()
    {
        var component = Render("x");

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        await component.InvokeAsync(() => component.Instance.RedoAsync());

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.undo"].Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.redo"].Count);
    }

    [TestMethod]
    public async Task AReadOnlyEditorShouldNotUndo()
    {
        var component = Render("x", p => p.Add(x => x.ReadOnly, true));

        await component.InvokeAsync(() => component.Instance.UndoAsync());

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.undo"].Count);
    }

    // A stream of a text's UTF-8 bytes, as the script hands one over.
    private sealed class TextStream(string text) : IJSStreamReference
    {
        private readonly byte[] _bytes = Encoding.UTF8.GetBytes(text);

        public long Length => _bytes.Length;

        public ValueTask<Stream> OpenReadStreamAsync(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
            => ValueTask.FromResult<Stream>(new MemoryStream(_bytes));

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
