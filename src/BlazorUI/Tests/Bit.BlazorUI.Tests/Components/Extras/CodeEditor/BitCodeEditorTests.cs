using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Bit.BlazorUI.Tests.JsJson;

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
    private const string SetDiagnostics = "BitBlazorUI.CodeEditor.setDiagnostics";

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
        Context.JSInterop.SetupVoid(SetDiagnostics);
        Context.JSInterop.SetupVoid("BitBlazorUI.CodeEditor.foldAll");
        Context.JSInterop.SetupVoid("BitBlazorUI.CodeEditor.unfoldAll");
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

    // The script holds no word lists: the built-in language the editor is set to is handed to it, by its name or an alias,
    // from the description the packages' highlighters share.
    [TestMethod]
    public void TheBuiltInLanguageShouldBeHandedToTheScript()
    {
        Render("x", p => p.Add(x => x.Language, "cs"));

        var builtIn = SetupOptions()["builtIn"]!;
        Assert.AreEqual("csharp", (string?)builtIn["name"]);
        Assert.AreEqual("general", (string?)builtIn["mode"]);
        CollectionAssert.Contains(builtIn["keywords"]!.AsArray().Select(k => (string?)k).ToArray(), "class");
        Assert.AreEqual("@$", (string?)builtIn["stringPrefixes"]);
        Assert.IsTrue((bool)builtIn["rawStrings"]!);
        Assert.IsTrue((bool)builtIn["preprocessor"]!);
        Assert.IsTrue((bool)builtIn["capitalizedTypes"]!);
    }

    [TestMethod]
    [DataRow("razor", "markup")]
    [DataRow("xml", "markup")]
    [DataRow("patch", "diff")]
    [DataRow("py", "general")]
    public void EveryBuiltInLanguageShouldBeHandedToTheScriptInItsMode(string language, string mode)
    {
        Render("x", p => p.Add(x => x.Language, language));

        Assert.AreEqual(mode, (string?)SetupOptions()["builtIn"]!["mode"]);
    }

    // Plain text and Markdown are modes of the script's own, and a name no language has is plain text: nothing to hand.
    [TestMethod]
    [DataRow(null)]
    [DataRow("md")]
    [DataRow("text")]
    [DataRow("cobol")]
    public void NoBuiltInLanguageShouldBeHandedForOneTheScriptKnowsOrNoneHas(string? language)
    {
        Render("x", p => p.Add(x => x.Language, language));

        Assert.IsNull(SetupOptions()["builtIn"]);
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

        await component.InvokeAsync(() => component.Instance._OnEdits(0, 1, Json<int[]>([5, 0, 0, 1]), [" world", "H"], 11, true, false));

        Assert.AreEqual("Hello world", changes.Last());
        Assert.IsTrue(component.Instance.CanUndo);
        Assert.IsFalse(component.Instance.CanRedo);
    }

    [TestMethod]
    public async Task TheEditsShouldApplyToTheValueWithItsLineBreaksAsTheTextAreaHoldsThem()
    {
        var changes = new List<string?>();
        var component = Render("a\r\nb", changes: changes);

        await component.InvokeAsync(() => component.Instance._OnEdits(0, 1, Json<int[]>([3, 0]), ["c"], 4, true, false));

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

        await component.InvokeAsync(() => component.Instance._OnEdits(0, 1, Json<int[]>([3, 0]), ["!"], 4, true, false));
        Assert.AreEqual(0, changes.Count);

        await component.InvokeAsync(() => component.Instance._OnEdits(1, 1, Json<int[]>([3, 0]), ["!"], 4, true, false));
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

        await component.InvokeAsync(() => component.Instance._OnEdits(0, 1, Json<int[]>([1, 0]), ["b"], 2, true, false));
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

        await component.InvokeAsync(() => component.Instance._OnEdits(0, 1, Json<int[]>([10, 2]), ["x"], 99, true, false));

        Assert.AreEqual(1, Context.JSInterop.Invocations[Text].Count);
        Assert.AreEqual("the whole text", changes.Last());
    }

    [TestMethod]
    public async Task AWholeTextSentAsAStreamShouldBecomeTheValue()
    {
        var changes = new List<string?>();
        var component = Render("", changes: changes);

        await component.InvokeAsync(() => component.Instance._OnText(0, 1, new TextStream("پیست شده\nlarge"), true, true));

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

    [TestMethod]
    public void TheSearchPanelShouldBeRenderedClosedWithItsFieldsNamed()
    {
        var component = Render("x");

        var panel = component.Find(".bit-cde-srp");
        Assert.AreEqual("search", panel.GetAttribute("role"));
        Assert.AreEqual("Find and replace", panel.GetAttribute("aria-label"));
        Assert.IsTrue(panel.HasAttribute("hidden"));
        Assert.AreEqual("claim", panel.GetAttribute("data-bit-esc"));
        Assert.IsTrue(panel.ParentElement!.ClassList.Contains("bit-cde-bdy"));

        var find = panel.QuerySelector("input.bit-cde-sfi")!;
        Assert.AreEqual("Find", find.GetAttribute("aria-label"));
        Assert.AreEqual("Find", find.GetAttribute("placeholder"));

        var options = panel.QuerySelectorAll("button[data-option]");
        CollectionAssert.AreEqual(new[] { "matchCase", "wholeWord", "regex" }, options.Select(b => b.GetAttribute("data-option")).ToArray());
        CollectionAssert.AreEqual(new[] { "Match case", "Match whole word", "Use regular expression" }, options.Select(b => b.GetAttribute("aria-label")).ToArray());
        Assert.IsTrue(options.All(b => b.GetAttribute("aria-pressed") == "false" && b.GetAttribute("type") == "button"));

        var actions = panel.QuerySelectorAll("button[data-action]").ToDictionary(b => b.GetAttribute("data-action")!, b => b);
        CollectionAssert.AreEquivalent(new[] { "toggle", "previous", "next", "close", "replace", "replaceAll" }, actions.Keys.ToArray());
        Assert.AreEqual("Previous match", actions["previous"].GetAttribute("aria-label"));
        Assert.AreEqual("Next match", actions["next"].GetAttribute("aria-label"));
        Assert.AreEqual("Close", actions["close"].GetAttribute("aria-label"));
        Assert.AreEqual("Replace", actions["replace"].TextContent);
        Assert.AreEqual("Replace all", actions["replaceAll"].TextContent);

        var row = panel.QuerySelector(".bit-cde-srr")!;
        Assert.IsTrue(row.HasAttribute("hidden"));
        Assert.AreEqual(row.Id, actions["toggle"].GetAttribute("aria-controls"));
        Assert.AreEqual("false", actions["toggle"].GetAttribute("aria-expanded"));
        Assert.AreEqual("Toggle replace", actions["toggle"].GetAttribute("aria-label"));
        Assert.AreEqual("Replace", row.QuerySelector("input.bit-cde-sri")!.GetAttribute("aria-label"));

        var count = panel.QuerySelector(".bit-cde-scn")!;
        Assert.AreEqual("polite", count.GetAttribute("aria-live"));
        Assert.AreEqual("{0} of {1}", count.GetAttribute("data-format"));
        Assert.AreEqual("No results", count.GetAttribute("data-none"));
        Assert.AreEqual("Invalid expression", count.GetAttribute("data-invalid"));
        Assert.AreEqual("", count.TextContent);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, true)]
    public void TheSearchPanelShouldBeLeftOutWhenTurnedOffOrDisabled(bool showPanel, bool disabled)
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.ShowSearchPanel, showPanel);
            p.Add(x => x.Disabled, disabled);
        });

        Assert.AreEqual(0, component.FindAll(".bit-cde-srp").Count);
    }

    [TestMethod]
    public void AReadOnlyEditorShouldFindButHaveNothingToReplace()
    {
        var component = Render("x", p => p.Add(x => x.ReadOnly, true));

        Assert.AreEqual(1, component.FindAll(".bit-cde-srp input.bit-cde-sfi").Count);
        Assert.AreEqual(0, component.FindAll(".bit-cde-srr").Count);
        Assert.AreEqual(0, component.FindAll("[data-action=toggle]").Count);
    }

    [TestMethod]
    public void TheStringsAndTheClassStylesShouldReachThePanel()
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.Strings, new BitCodeEditorStrings { Search = "Suchen und ersetzen", Find = "Suchen", Replace = "Ersetzen", MatchCount = "{0} von {1}", NoMatches = "Keine Ergebnisse" });
            p.Add(x => x.Classes, new BitCodeEditorClassStyles { SearchPanel = "sp" });
            p.Add(x => x.Styles, new BitCodeEditorClassStyles { SearchPanel = "max-width: 20rem" });
        });

        var panel = component.Find(".bit-cde-srp");
        Assert.IsTrue(panel.ClassList.Contains("sp"));
        Assert.AreEqual("max-width: 20rem", panel.GetAttribute("style"));
        Assert.AreEqual("Suchen und ersetzen", panel.GetAttribute("aria-label"));
        Assert.AreEqual("Suchen", component.Find(".bit-cde-sfi").GetAttribute("aria-label"));
        Assert.AreEqual("Ersetzen", component.Find(".bit-cde-sri").GetAttribute("aria-label"));
        Assert.AreEqual("{0} von {1}", component.Find(".bit-cde-scn").GetAttribute("data-format"));
        Assert.AreEqual("Keine Ergebnisse", component.Find(".bit-cde-scn").GetAttribute("data-none"));
    }

    [TestMethod]
    public async Task FindAsyncShouldSendTheQueryAndItsOptionsAndHandBackTheResult()
    {
        var expected = new BitCodeEditorSearchResult(17, 3, 42, 5, false);
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.CodeEditor.find", _ => true).SetResult(Json<BitCodeEditorSearchResult>(expected));
        var component = Render("x");

        var result = await component.InvokeAsync(() => component.Instance.FindAsync("value", new() { MatchCase = true, Regex = true }, backwards: true));

        Assert.AreEqual(expected, result);
        var arguments = Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.find"].Single().Arguments;
        Assert.AreEqual("value", arguments[1]);
        var options = (JsonObject)arguments[2]!;
        Assert.IsTrue(options["matchCase"]!.GetValue<bool>());
        Assert.IsFalse(options["wholeWord"]!.GetValue<bool>());
        Assert.IsTrue(options["regex"]!.GetValue<bool>());
        Assert.AreEqual(true, arguments[3]);
    }

    [TestMethod]
    public async Task FindAsyncWithNoQueryShouldClearTheSearch()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.CodeEditor.find", _ => true).SetResult(Json<BitCodeEditorSearchResult>(BitCodeEditorSearchResult.None));
        var component = Render("x");

        var result = await component.InvokeAsync(() => component.Instance.FindAsync(null));

        Assert.IsFalse(result.HasMatches);
        Assert.AreEqual("", Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.find"].Single().Arguments[1]);
    }

    [TestMethod]
    public async Task ReplaceAsyncAndReplaceAllAsyncShouldSendTheReplacement()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.CodeEditor.replaceOne", _ => true).SetResult(Json<BitCodeEditorSearchResult>(new(2, 1, 0, 1, false)));
        Context.JSInterop.Setup<int>("BitBlazorUI.CodeEditor.replaceAll", _ => true).SetResult(4);
        var component = Render("x");

        var one = await component.InvokeAsync(() => component.Instance.ReplaceAsync("a", null, new() { WholeWord = true }));
        var all = await component.InvokeAsync(() => component.Instance.ReplaceAllAsync("a", "b"));

        Assert.AreEqual(2, one.Count);
        Assert.AreEqual(4, all);
        var replaceOne = Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.replaceOne"].Single().Arguments;
        Assert.AreEqual("a", replaceOne[1]);
        Assert.AreEqual("", replaceOne[2]);
        Assert.IsTrue(((JsonObject)replaceOne[3]!)["wholeWord"]!.GetValue<bool>());
        Assert.AreEqual("b", Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.replaceAll"].Single().Arguments[2]);
    }

    [TestMethod]
    [DataRow(true, "a")]
    [DataRow(false, "")]
    public async Task NothingShouldBeReplacedInAReadOnlyEditorOrForNoQuery(bool readOnly, string query)
    {
        var component = Render("x", p => p.Add(x => x.ReadOnly, readOnly));

        var one = await component.InvokeAsync(() => component.Instance.ReplaceAsync(query, "b"));
        var all = await component.InvokeAsync(() => component.Instance.ReplaceAllAsync(query, "b"));

        Assert.AreEqual(BitCodeEditorSearchResult.None, one);
        Assert.AreEqual(0, all);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.replaceOne"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.replaceAll"].Count);
    }

    [TestMethod]
    public void WithoutDiagnosticsNothingShouldBeSentOrDescribed()
    {
        var component = Render("x");

        Assert.AreEqual(0, Context.JSInterop.Invocations[SetDiagnostics].Count);
        Assert.AreEqual(0, component.FindAll(".bit-cde-dgd").Count);
        Assert.AreEqual(0, component.FindAll(".bit-cde-dtp").Count);
        Assert.IsFalse((component.Find("textarea").GetAttribute("aria-describedby") ?? "").Contains("-dgn"));

        // The editor's live region is there either way, empty until the script says something.
        var live = component.Find(".bit-cde-ann");
        Assert.AreEqual("status", live.GetAttribute("role"));
        Assert.AreEqual("", live.TextContent);
    }

    [TestMethod]
    public void TheDiagnosticsShouldBeSentAsRangesOfTheValue()
    {
        Render("var x = y;\nfoo(bar);", p => p.Add(x => x.Diagnostics, new BitCodeEditorDiagnostic[]
        {
            // No end: the word at the start, "y".
            new() { Line = 1, Column = 9, Message = "Unknown name" },
            // An end column on the same line: "bar", columns 5 to 7.
            new() { Line = 2, Column = 5, EndColumn = 8, Severity = BitCodeEditorDiagnosticSeverity.Warning, Message = "Unused", Code = "W1" },
            // A column past the end of its line is the end of the line.
            new() { Line = 2, Column = 99, Severity = BitCodeEditorDiagnosticSeverity.Hint, Message = "End" },
            // An end line without an end column runs to the end of that line; a line past the last is the last.
            new() { Line = 1, Column = 1, EndLine = 9, Severity = BitCodeEditorDiagnosticSeverity.Info, Message = "All" },
        }));

        var arguments = Context.JSInterop.Invocations[SetDiagnostics].Single().Arguments;
        var sent = (JsonArray)arguments[1]!;
        Assert.AreEqual(4, sent.Count);
        AssertDiagnostic(sent[0]!, 8, 9, 0, "Unknown name", null);
        AssertDiagnostic(sent[1]!, 15, 18, 1, "Unused", "W1");
        AssertDiagnostic(sent[2]!, 20, 20, 3, "End", null);
        AssertDiagnostic(sent[3]!, 0, 20, 2, "All", null);
        Assert.AreEqual(0, arguments[2]);
        Assert.AreEqual(0, arguments[3]);
    }

    private static void AssertDiagnostic(JsonNode node, int start, int end, int severity, string message, string? code)
    {
        Assert.AreEqual(start, node["start"]!.GetValue<int>());
        Assert.AreEqual(end, node["end"]!.GetValue<int>());
        Assert.AreEqual(severity, node["severity"]!.GetValue<int>());
        Assert.AreEqual(message, node["message"]!.GetValue<string>());
        Assert.AreEqual(code, node["code"]?.GetValue<string>());
    }

    [TestMethod]
    public void TheSameListShouldNotBeSentAgainButAChangedOrANewOneShould()
    {
        var list = new List<BitCodeEditorDiagnostic> { new() { Line = 1, Column = 1, Message = "a" } };
        var component = Render("abc", p => p.Add(x => x.Diagnostics, list));
        Assert.AreEqual(1, Context.JSInterop.Invocations[SetDiagnostics].Count);

        // The same list again: the script keeps what it has moved with the edits.
        component.Render(p => p.Add(x => x.Diagnostics, list));
        Assert.AreEqual(1, Context.JSInterop.Invocations[SetDiagnostics].Count);

        // The list changed in place.
        list.Add(new() { Line = 1, Column = 2, Message = "b" });
        component.Render(p => p.Add(x => x.Diagnostics, list));
        Assert.AreEqual(2, Context.JSInterop.Invocations[SetDiagnostics].Count);

        // A new list of the same diagnostics: the app read the value again.
        component.Render(p => p.Add(x => x.Diagnostics, list.ToList()));
        Assert.AreEqual(3, Context.JSInterop.Invocations[SetDiagnostics].Count);

        // None: an empty list clears them.
        component.Render(p => p.Add(x => x.Diagnostics, null));
        Assert.AreEqual(4, Context.JSInterop.Invocations[SetDiagnostics].Count);
        Assert.AreEqual(0, ((JsonArray)Context.JSInterop.Invocations[SetDiagnostics].Last().Arguments[1]!).Count);
        Assert.AreEqual(0, component.FindAll(".bit-cde-dgd").Count);
    }

    [TestMethod]
    public async Task TheDiagnosticsShouldNameTheBatchOfEditsTheValueHolds()
    {
        var component = Render("ab", p => p.Add(x => x.Diagnostics, new BitCodeEditorDiagnostic[] { new() { Message = "a" } }));

        await component.InvokeAsync(() => component.Instance._OnEdits(0, 3, Json<int[]>([2, 0]), ["c"], 3, true, false));
        component.Render(p => p.Add(x => x.Diagnostics, new BitCodeEditorDiagnostic[] { new() { Column = 3, Message = "b" } }));

        var arguments = Context.JSInterop.Invocations[SetDiagnostics].Last().Arguments;
        Assert.AreEqual(2, ((JsonArray)arguments[1]!)[0]!["start"]!.GetValue<int>());
        Assert.AreEqual(0, arguments[2]);
        Assert.AreEqual(3, arguments[3]);

        // A value set from outside starts a new epoch, with no batch of edits yet.
        component.Render(p =>
        {
            p.Add(x => x.Value, "xyz");
            p.Add(x => x.Diagnostics, new BitCodeEditorDiagnostic[] { new() { Message = "c" } });
        });

        arguments = Context.JSInterop.Invocations[SetDiagnostics].Last().Arguments;
        Assert.AreEqual(1, arguments[2]);
        Assert.AreEqual(0, arguments[3]);
    }

    [TestMethod]
    public void TheDiagnosticsShouldDescribeTheTextAreaInTheWordsOfTheStrings()
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.Language, "csharp");
            p.Add(x => x.Diagnostics, []);
            p.Add(x => x.Strings, new BitCodeEditorStrings { Error = "Fehler", DiagnosticAnnouncement = "{0} in Zeile {1}: {2}", ErrorCount = "{0} Fehler" });
            p.Add(x => x.Classes, new BitCodeEditorClassStyles { Tooltip = "tt" });
            p.Add(x => x.Styles, new BitCodeEditorClassStyles { Tooltip = "max-width: 10rem" });
        });

        // An empty list sends nothing: there was nothing before it.
        Assert.AreEqual(0, Context.JSInterop.Invocations[SetDiagnostics].Count);

        var words = component.Find(".bit-cde-dgd");
        Assert.IsTrue(words.HasAttribute("hidden"));
        Assert.AreEqual("Fehler", words.GetAttribute("data-error"));
        Assert.AreEqual("Warning", words.GetAttribute("data-warning"));
        Assert.AreEqual("Info", words.GetAttribute("data-info"));
        Assert.AreEqual("Hint", words.GetAttribute("data-hint"));
        Assert.AreEqual("{0} in Zeile {1}: {2}", words.GetAttribute("data-format"));
        Assert.AreEqual("1 error", words.GetAttribute("data-error-one"));
        Assert.AreEqual("{0} Fehler", words.GetAttribute("data-errors"));
        Assert.AreEqual("1 warning", words.GetAttribute("data-warning-one"));
        Assert.AreEqual("{0} warnings", words.GetAttribute("data-warnings"));

        var describedBy = component.Find("textarea").GetAttribute("aria-describedby")!.Split(' ');
        CollectionAssert.AreEqual(new[] { $"{component.Instance.UniqueId}-des", words.Id, $"{component.Instance.UniqueId}-tab" }, describedBy);

        var tip = component.Find(".bit-cde-bdy > .bit-cde-dtp");
        Assert.IsTrue(tip.ClassList.Contains("tt"));
        Assert.AreEqual("max-width: 10rem", tip.GetAttribute("style"));
        Assert.AreEqual("true", tip.GetAttribute("aria-hidden"));
        Assert.IsTrue(tip.HasAttribute("hidden"));
    }

    [TestMethod]
    public void TheCompletionListShouldBeRenderedClosedAndNamedInTheWordsOfTheStrings()
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.Strings, new BitCodeEditorStrings { Suggestions = "Vorschläge" });
            p.Add(x => x.Classes, new BitCodeEditorClassStyles { Completions = "cl" });
            p.Add(x => x.Styles, new BitCodeEditorClassStyles { Completions = "max-width: 20rem" });
        });

        var popup = component.Find(".bit-cde-cmp");
        Assert.IsTrue(popup.HasAttribute("hidden"));
        Assert.IsTrue(popup.ClassList.Contains("cl"));
        Assert.AreEqual("max-width: 20rem", popup.GetAttribute("style"));

        var list = popup.QuerySelector(".bit-cde-cml")!;
        Assert.AreEqual("listbox", list.GetAttribute("role"));
        Assert.AreEqual("Vorschläge", list.GetAttribute("aria-label"));
        Assert.AreEqual("", list.InnerHtml);
        Assert.IsTrue(popup.QuerySelector(".bit-cde-cdc")!.HasAttribute("hidden"));

        Assert.AreEqual("list", component.Find("textarea").GetAttribute("aria-autocomplete"));
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, true, false)]
    [DataRow(true, false, true)]
    public void CompletionsShouldBeLeftOutWhenTurnedOffReadOnlyOrDisabled(bool show, bool readOnly, bool disabled)
    {
        var component = Render("x", p =>
        {
            p.Add(x => x.ShowCompletions, show);
            p.Add(x => x.ReadOnly, readOnly);
            p.Add(x => x.Disabled, disabled);
        });

        Assert.AreEqual(0, component.FindAll(".bit-cde-cmp").Count);
        Assert.IsNull(component.Find("textarea").GetAttribute("aria-autocomplete"));
        Assert.IsFalse(SetupOptions()["completions"]!.GetValue<bool>());
    }

    [TestMethod]
    public void TheCompletionOptionsShouldReachTheScript()
    {
        Render("x", p =>
        {
            p.Add(x => x.CompletionProvider, _ => Task.FromResult<IEnumerable<BitCodeEditorCompletionItem>?>(null));
            p.Add(x => x.CompletionDelay, 350);
            p.Add(x => x.CompletionTriggers, ".:");
        });

        var options = SetupOptions();
        Assert.IsTrue(options["completions"]!.GetValue<bool>());
        Assert.IsTrue(options["completionProvider"]!.GetValue<bool>());
        Assert.AreEqual(350, options["completionDelay"]!.GetValue<int>());
        Assert.AreEqual(".:", options["completionTriggers"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task TheProviderShouldBeAskedWithTheContextAtTheCaretAndAnsweredAsJson()
    {
        BitCodeEditorCompletionContext? asked = null;
        var component = Render("first\nvar x = foo.Ba", p => p.Add(x => x.CompletionProvider, context =>
        {
            asked = context;
            return Task.FromResult<IEnumerable<BitCodeEditorCompletionItem>?>(new BitCodeEditorCompletionItem[]
            {
                new() { Label = "Bar", Kind = BitCodeEditorCompletionKind.Property, Detail = "int", Documentation = "The bar." },
                new() { Label = "Baz()", InsertText = "Baz", Kind = BitCodeEditorCompletionKind.Method },
                new() { Label = "" },
            });
        }));

        var json = await component.InvokeAsync(() => component.Instance._OnCompletions(0, 0, 20, 1, "."));

        Assert.IsNotNull(asked);
        Assert.AreEqual("first\nvar x = foo.Ba", asked.Text);
        Assert.AreEqual(20, asked.Position);
        Assert.AreEqual(2, asked.Line);
        Assert.AreEqual(15, asked.Column);
        Assert.AreEqual("Ba", asked.Word);
        Assert.AreEqual(BitCodeEditorCompletionTrigger.Character, asked.Trigger);
        Assert.AreEqual(".", asked.TriggerCharacter);

        var items = JsonNode.Parse(json!)!.AsArray();
        Assert.AreEqual(2, items.Count);
        Assert.AreEqual("Bar", items[0]!["label"]!.GetValue<string>());
        Assert.IsNull(items[0]!["insert"]);
        Assert.AreEqual("property", items[0]!["kind"]!.GetValue<string>());
        Assert.AreEqual("int", items[0]!["detail"]!.GetValue<string>());
        Assert.AreEqual("The bar.", items[0]!["doc"]!.GetValue<string>());
        Assert.AreEqual("Baz", items[1]!["insert"]!.GetValue<string>());
        Assert.AreEqual("method", items[1]!["kind"]!.GetValue<string>());
    }

    [TestMethod]
    public async Task NoProviderAFailingOneOrATextThatIsNotTheScriptsShouldAnswerNothing()
    {
        var none = Render("abc");
        Assert.IsNull(await none.InvokeAsync(() => none.Instance._OnCompletions(0, 0, 3, 2, null)));

        var asked = 0;
        var failing = Render("abc", p => p.Add(x => x.CompletionProvider, _ =>
        {
            asked++;
            throw new System.InvalidOperationException("down");
        }));
        Assert.IsNull(await failing.InvokeAsync(() => failing.Instance._OnCompletions(0, 0, 3, 2, null)));
        Assert.AreEqual(1, asked);

        // Batch 4 is one this side has not applied: its text is not the script's.
        Assert.IsNull(await failing.InvokeAsync(() => failing.Instance._OnCompletions(0, 4, 3, 2, null)));
        Assert.AreEqual(1, asked);
    }

    [TestMethod]
    public void TheFoldingOptionsShouldReachTheScript()
    {
        var component = Render("x", p => p.Add(x => x.FoldRanges, new BitCodeEditorFoldRange[]
        {
            new() { StartLine = 2, EndLine = 5 },
            // A range of one line hides nothing, and is left out.
            new() { StartLine = 7, EndLine = 7 },
        }));

        var options = SetupOptions();
        Assert.IsTrue(options["folding"]!.GetValue<bool>());
        CollectionAssert.AreEqual(new[] { 2, 5 }, options["foldRanges"]!.AsArray().Select(n => n!.GetValue<int>()).ToArray());

        // Turned off, the script is updated.
        component.Render(p => p.Add(x => x.Folding, false));
        Assert.IsFalse(((JsonObject)Context.JSInterop.Invocations[Update].Last().Arguments[1]!)["folding"]!.GetValue<bool>());
    }

    [TestMethod]
    public void TheKeyBindingsShouldReachTheScript()
    {
        var component = Render("x");
        Assert.IsNull(SetupOptions()["keyBindings"]);

        // Each command by its name, with its keys; none taken away as null.
        component.Render(p => p.Add(x => x.KeyBindings, new BitCodeEditorKeyBinding[]
        {
            new() { Command = BitCodeEditorCommand.ToggleComment, Keys = "Ctrl+K" },
            new() { Command = BitCodeEditorCommand.Undo },
        }));

        var bindings = ((JsonObject)Context.JSInterop.Invocations[Update].Last().Arguments[1]!)["keyBindings"]!.AsArray();
        Assert.AreEqual(2, bindings.Count);
        Assert.AreEqual("ToggleComment", bindings[0]!["command"]!.GetValue<string>());
        Assert.AreEqual("Ctrl+K", bindings[0]!["keys"]!.GetValue<string>());
        Assert.AreEqual("Undo", bindings[1]!["command"]!.GetValue<string>());
        Assert.IsNull(bindings[1]!["keys"]);
    }

    [TestMethod]
    public async Task FoldAllAsyncAndUnfoldAllAsyncShouldRunTheScriptsFolding()
    {
        var component = Render("x");

        await component.InvokeAsync(() => component.Instance.FoldAllAsync());
        await component.InvokeAsync(() => component.Instance.UnfoldAllAsync());

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.foldAll"].Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.unfoldAll"].Count);

        // With folding off, there is nothing to fold.
        component.Render(p => p.Add(x => x.Folding, false));
        await component.InvokeAsync(() => component.Instance.FoldAllAsync());
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.foldAll"].Count);
    }

    [TestMethod]
    public void TheLiveRegionShouldCarryTheWordsOfAFold()
    {
        var component = Render("x", p => p.Add(x => x.Strings, new BitCodeEditorStrings { Folded = "Zeilen {0} bis {1} eingeklappt" }));

        var live = component.Find(".bit-cde-ann");
        Assert.AreEqual("Zeilen {0} bis {1} eingeklappt", live.GetAttribute("data-folded"));
        Assert.AreEqual("Unfolded lines {0} to {1}", live.GetAttribute("data-unfolded"));
    }

    [TestMethod]
    public void TheLiveRegionShouldCarryTheWordsOfTheCarets()
    {
        var component = Render("x", p => p.Add(x => x.Strings, new BitCodeEditorStrings { CaretCount = "{0} Einfügemarken" }));

        var live = component.Find(".bit-cde-ann");
        Assert.AreEqual("{0} Einfügemarken", live.GetAttribute("data-carets"));
        Assert.AreEqual("1 caret", live.GetAttribute("data-caret"));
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
