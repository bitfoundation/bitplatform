using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.BlockEditor;

/// <summary>
/// The inline formatting of BitBlockEditor (BL-49 §7) as bUnit renders it: the toolbar the script's selection reports
/// show and place, the commands handed to the script, the link panel and its addresses, and the marks a host shows and
/// reports in the model's vocabulary.
/// </summary>
[TestClass]
public class BitBlockEditorFormatTests : BunitTestContext
{
    private const string Format = "BitBlazorUI.BlockEditor.format";
    private const string Restore = "BitBlazorUI.BlockEditor.restore";

    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.setup");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.sync");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.BlockEditor.dispose");
        Context.JSInterop.SetupVoid(Format);
        Context.JSInterop.SetupVoid(Restore);
        Context.JSInterop.Setup<string[]?>("BitBlazorUI.BlockEditor.caret").SetResult(null);
    }

    private IRenderedComponent<BitBlockEditor> Render(string text = "hello world", System.Action<ComponentParameterCollectionBuilder<BitBlockEditor>>? more = null)
        => RenderComponent<BitBlockEditor>(parameters =>
        {
            parameters.Add(p => p.Value, new BitBlockDocument([new BitBlock { Id = "a", Type = "paragraph", Text = text }]));
            parameters.Add(p => p.ValueChanged, (BitBlockDocument? _) => { });
            more?.Invoke(parameters);
        });

    private static Task Select(IRenderedComponent<BitBlockEditor> component, string marks = "", string? href = null, double top = 120, double left = 30.5, double bottom = 140)
        => component.InvokeAsync(() => component.Instance._OnSelection(true, marks, href, top, left, bottom));

    // The command and value of every format call the editor made.
    private (string Command, string? Value)[] FormatCalls()
        => Context.JSInterop.Invocations[Format].Select(i => ((string)i.Arguments[1]!, (string?)i.Arguments[2])).ToArray();

    [TestMethod]
    public void TheToolbarShouldBeHiddenUntilTextIsSelected()
    {
        var component = Render();

        Assert.AreEqual(0, component.FindAll(".bit-bke-tbr").Count);
        Assert.AreEqual(0, component.FindAll(".bit-bke-lnk").Count);
    }

    [TestMethod]
    public async Task ASelectionShouldShowANamedToolbarAboveIt()
    {
        var component = Render();

        await Select(component, "bold,highlight");

        var toolbar = component.Find(".bit-bke-tbr");
        Assert.AreEqual("toolbar", toolbar.GetAttribute("role"));
        Assert.AreEqual("Text formatting", toolbar.GetAttribute("aria-label"));
        Assert.AreEqual("claim", toolbar.GetAttribute("data-bit-esc"), "Escape in the toolbar goes back to the text, so it is claimed.");
        Assert.AreEqual("top:76px;left:30.5px;", toolbar.GetAttribute("style"));

        var buttons = component.FindAll(".bit-bke-tbb");
        CollectionAssert.AreEqual(new[] { "Bold", "Italic", "Underline", "Strikethrough", "Inline code", "Highlight", "Subscript", "Superscript", "Link", "Clear formatting" },
                                  buttons.Select(b => b.GetAttribute("aria-label")).ToArray());
        CollectionAssert.AreEqual(new[] { "true", "false", "false", "false", "false", "true", "false", "false", "false", null },
                                  buttons.Select(b => b.GetAttribute("aria-pressed")).ToArray());
        CollectionAssert.AreEqual(new[] { "0", "-1", "-1", "-1", "-1", "-1", "-1", "-1", "-1", "-1" },
                                  buttons.Select(b => b.GetAttribute("tabindex")).ToArray(), "The toolbar is one tab stop.");
        Assert.AreEqual("Control+B", buttons[0].GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public async Task ASelectionNearTheTopShouldPutTheToolbarBelowIt()
    {
        var component = Render();

        await Select(component, top: 10, left: -4, bottom: 30);

        Assert.AreEqual("top:38px;left:0px;", component.Find(".bit-bke-tbr").GetAttribute("style"));
    }

    [TestMethod]
    public async Task TheToolbarShouldBePlacedTheSameWayInEveryCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            var component = Render();

            await Select(component, top: 100.25, left: 12.5);

            Assert.AreEqual("top:56.25px;left:12.5px;", component.Find(".bit-bke-tbr").GetAttribute("style"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public async Task TheToolbarShouldGoWhenTheSelectionDoes()
    {
        var component = Render();
        await Select(component);

        await component.InvokeAsync(() => component.Instance._OnSelection(false, "", null, 0, 0, 0));

        Assert.AreEqual(0, component.FindAll(".bit-bke-tbr").Count);
    }

    [TestMethod]
    public async Task AReadOnlyEditorShouldShowNoToolbar()
    {
        var component = Render(more: p => p.Add(x => x.ReadOnly, true));

        await Select(component);

        Assert.AreEqual(0, component.FindAll(".bit-bke-tbr").Count);
    }

    [TestMethod]
    public async Task AToolbarButtonShouldRunItsCommandInTheScript()
    {
        var component = Render();
        await Select(component);

        component.FindAll(".bit-bke-tbb")[1].Click();
        component.FindAll(".bit-bke-tbb")[9].Click();

        CollectionAssert.AreEqual(new[] { ("italic", (string?)null), ("removeFormat", null) }, FormatCalls());
    }

    [TestMethod,
        DataRow(BitBlockEditorCommand.Bold, "bold"),
        DataRow(BitBlockEditorCommand.Italic, "italic"),
        DataRow(BitBlockEditorCommand.Underline, "underline"),
        DataRow(BitBlockEditorCommand.StrikeThrough, "strikeThrough"),
        DataRow(BitBlockEditorCommand.InlineCode, "inlineCode"),
        DataRow(BitBlockEditorCommand.Subscript, "subscript"),
        DataRow(BitBlockEditorCommand.Superscript, "superscript"),
        DataRow(BitBlockEditorCommand.Highlight, "highlight"),
        DataRow(BitBlockEditorCommand.Unlink, "unlink"),
        DataRow(BitBlockEditorCommand.RemoveFormat, "removeFormat")
    ]
    public async Task AnInlineCommandShouldRunInTheScript(BitBlockEditorCommand command, string name)
    {
        var component = Render();

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(command));

        CollectionAssert.AreEqual(new[] { (name, (string?)null) }, FormatCalls());
        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.BlockEditor.caret");
    }

    [TestMethod]
    public async Task AnInlineCommandShouldDoNothingInAReadOnlyEditor()
    {
        var component = Render(more: p => p.Add(x => x.ReadOnly, true));

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.Bold));

        Assert.AreEqual(0, Context.JSInterop.Invocations[Format].Count);
    }

    [TestMethod,
        DataRow("example.com/docs", "https://example.com/docs"),
        DataRow(" https://bitplatform.dev ", "https://bitplatform.dev"),
        DataRow("someone@example.com", "mailto:someone@example.com"),
        DataRow("/docs#top", "/docs#top")
    ]
    public async Task CreateLinkShouldLinkToTheAddressAsItIsMeant(string typed, string href)
    {
        var component = Render();

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.CreateLink, typed));

        CollectionAssert.AreEqual(new[] { ("link", (string?)href) }, FormatCalls());
    }

    [TestMethod, DataRow("javascript:alert(1)"), DataRow("//evil.example"), DataRow("word"), DataRow("   ")]
    [DataRow("java\tscript:alert(1)"), DataRow("/\t/evil.example"), DataRow("/\n/evil.example"), DataRow("https://ex\rample.com")]
    public async Task CreateLinkShouldRefuseAnAddressTheEditorWouldNotKeep(string typed)
    {
        var component = Render();

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.CreateLink, typed));

        Assert.AreEqual(0, Context.JSInterop.Invocations[Format].Count);
    }

    [TestMethod]
    public async Task TheLinkButtonShouldOpenThePanelInPlaceOfTheToolbar()
    {
        var component = Render();
        await Select(component);

        component.FindAll(".bit-bke-tbb")[8].Click();

        Assert.AreEqual(0, component.FindAll(".bit-bke-tbr").Count);
        var panel = component.Find(".bit-bke-lnk");
        Assert.AreEqual("group", panel.GetAttribute("role"));
        Assert.AreEqual("Link", panel.GetAttribute("aria-label"));
        Assert.AreEqual("claim", panel.GetAttribute("data-bit-esc"));
        Assert.AreEqual("top:148px;left:30.5px;", panel.GetAttribute("style"));
        Assert.AreEqual("Link address", component.Find(".bit-bke-lni").GetAttribute("aria-label"));
        Assert.AreEqual("", component.Find(".bit-bke-lni").GetAttribute("value"));
        CollectionAssert.AreEqual(new[] { "Apply", "Cancel" }, component.FindAll(".bit-bke-lnb").Select(b => b.TextContent).ToArray(), "No link to remove.");
    }

    [TestMethod]
    public async Task CtrlKShouldOpenThePanelWithTheLinkOfTheSelection()
    {
        var component = Render("<a href=\"https://a.example\">hello</a>");

        await component.InvokeAsync(() => component.Instance._OnLinkRequested("https://a.example", 20, 10, 40));

        Assert.AreEqual("https://a.example", component.Find(".bit-bke-lni").GetAttribute("value"));
        Assert.AreEqual("top:48px;left:10px;", component.Find(".bit-bke-lnk").GetAttribute("style"));
        CollectionAssert.AreEqual(new[] { "Apply", "Remove link", "Cancel" }, component.FindAll(".bit-bke-lnb").Select(b => b.TextContent).ToArray());
    }

    [TestMethod]
    public async Task ApplyingAnAddressShouldLinkTheTextAndClose()
    {
        var component = Render();
        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));

        component.Find(".bit-bke-lni").Input("bitplatform.dev");
        component.Find(".bit-bke-lni").KeyDown(Key.Enter);

        CollectionAssert.AreEqual(new[] { ("link", (string?)"https://bitplatform.dev") }, FormatCalls());
        Assert.AreEqual(0, component.FindAll(".bit-bke-lnk").Count);
    }

    [TestMethod]
    public async Task AnAddressTheEditorWouldNotKeepShouldBeSaidSoAndKeepThePanelOpen()
    {
        var component = Render();
        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));

        component.Find(".bit-bke-lni").Input("javascript:alert(1)");
        component.FindAll(".bit-bke-lnb")[0].Click();

        var input = component.Find(".bit-bke-lni");
        var error = component.Find(".bit-bke-lne");
        Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        Assert.AreEqual(error.Id, input.GetAttribute("aria-describedby"));
        Assert.AreEqual("alert", error.GetAttribute("role"));
        Assert.AreEqual(0, Context.JSInterop.Invocations[Format].Count);
    }

    [TestMethod]
    public async Task RemovingTheLinkShouldUnlinkAndClose()
    {
        var component = Render("<a href=\"https://a.example\">hello</a>");
        await component.InvokeAsync(() => component.Instance._OnLinkRequested("https://a.example", 0, 0, 20));

        component.FindAll(".bit-bke-lnb")[1].Click();

        CollectionAssert.AreEqual(new[] { ("unlink", (string?)null) }, FormatCalls());
        Assert.AreEqual(0, component.FindAll(".bit-bke-lnk").Count);
    }

    [TestMethod]
    public async Task EscapeOrCancelShouldCloseThePanelAndPutTheSelectionBack()
    {
        var component = Render();
        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));

        component.Find(".bit-bke-lnk").KeyDown(Key.Escape);
        Assert.AreEqual(0, component.FindAll(".bit-bke-lnk").Count);

        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));
        component.FindAll(".bit-bke-lnb")[1].Click();
        Assert.AreEqual(0, component.FindAll(".bit-bke-lnk").Count);

        Assert.AreEqual(2, Context.JSInterop.Invocations[Restore].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations[Format].Count);
    }

    [TestMethod]
    public async Task ThePanelShouldCloseWhenTheFocusLeavesTheEditorAndNotOnASelectionReport()
    {
        var component = Render();
        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));

        // A report the script made before the panel took the focus (the caret it was opened from) leaves it open.
        await component.InvokeAsync(() => component.Instance._OnSelection(false, "", null, 0, 0, 0));
        Assert.AreEqual(1, component.FindAll(".bit-bke-lnk").Count);

        await component.InvokeAsync(() => component.Instance._OnLinkDismissed());
        Assert.AreEqual(0, component.FindAll(".bit-bke-lnk").Count);
    }

    [TestMethod]
    public async Task CreateLinkWithNoAddressShouldOpenThePanel()
    {
        var component = Render();

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(BitBlockEditorCommand.CreateLink));

        Assert.AreEqual(1, component.FindAll(".bit-bke-lnk").Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations[Format].Count);
    }

    [TestMethod]
    public void AHostShouldShowUnderlineAsTheTagTheMarksEngineReads()
    {
        var component = Render("<ins>under</ins> <mark>lit</mark> <s>gone</s>");

        var host = component.Find(".bit-bke-txt");
        Assert.AreEqual("<u>under</u> <mark>lit</mark> <s>gone</s>", host.GetAttribute("data-bke-text"));
        Assert.AreEqual("<u>under</u> <mark>lit</mark> <s>gone</s>", host.InnerHtml);
        Assert.AreEqual("<ins>under</ins> <mark>lit</mark> <s>gone</s>", component.Instance.Document.Blocks[0].Text, "The model keeps ins.");
    }

    [TestMethod]
    public void CodeShouldKeepWhatLooksLikeATagAsItsText()
    {
        var component = RenderComponent<BitBlockEditor>(parameters =>
            parameters.Add(p => p.Value, new BitBlockDocument([new BitBlock { Id = "c", Type = "code", Text = "<ins>x</ins>" }])));

        Assert.AreEqual("<ins>x</ins>", component.Find(".bit-bke-cod").GetAttribute("data-bke-text"));
    }

    [TestMethod]
    public async Task TheMarksTheScriptWritesShouldReachTheModelInItsVocabulary()
    {
        var component = Render("");

        await component.InvokeAsync(() => component.Instance._OnText("a", "<u>a</u> <strike>b</strike> <mark>c</mark> <sub>d</sub> <a href=\"https://x.example\">e</a>", 9, true));

        Assert.AreEqual("<ins>a</ins> <s>b</s> <mark>c</mark> <sub>d</sub> <a href=\"https://x.example\">e</a>", component.Instance.Value!.Blocks[0].Text);
        Assert.IsTrue(component.Instance.CanUndo, "A format reported with commit is a step of the history.");
    }

    [TestMethod]
    public async Task ClassesAndStylesShouldReachTheToolbarAndThePanel()
    {
        var component = Render(more: p =>
        {
            p.Add(x => x.Classes, new BitBlockEditorClassStyles { Toolbar = "tb", ToolbarButton = "tbb", LinkPanel = "lp" });
            p.Add(x => x.Styles, new BitBlockEditorClassStyles { Toolbar = "color: red", ToolbarButton = "color: blue", LinkPanel = "color: green" });
        });
        await Select(component);

        Assert.IsTrue(component.Find(".bit-bke-tbr").ClassList.Contains("tb"));
        Assert.AreEqual("top:76px;left:30.5px;color: red", component.Find(".bit-bke-tbr").GetAttribute("style"));
        Assert.IsTrue(component.Find(".bit-bke-tbb").ClassList.Contains("tbb"));
        Assert.AreEqual("color: blue", component.Find(".bit-bke-tbb").GetAttribute("style"));

        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));
        Assert.IsTrue(component.Find(".bit-bke-lnk").ClassList.Contains("lp"));
        Assert.AreEqual("top:28px;left:0px;color: green", component.Find(".bit-bke-lnk").GetAttribute("style"));
    }

    [TestMethod]
    public async Task TheStringsShouldNameTheToolbarAndThePanel()
    {
        var component = Render(more: p => p.Add(x => x.Strings, new BitBlockEditorStrings { TextFormatting = "Format", Bold = "Fett", LinkAddress = "Adresse", ApplyLink = "OK" }));
        await Select(component);

        Assert.AreEqual("Format", component.Find(".bit-bke-tbr").GetAttribute("aria-label"));
        Assert.AreEqual("Fett", component.Find(".bit-bke-tbb").GetAttribute("aria-label"));

        await component.InvokeAsync(() => component.Instance._OnLinkRequested(null, 0, 0, 20));
        Assert.AreEqual("Adresse", component.Find(".bit-bke-lni").GetAttribute("aria-label"));
        Assert.AreEqual("OK", component.Find(".bit-bke-lnb").TextContent);
    }
}
