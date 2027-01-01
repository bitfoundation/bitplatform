using AngleSharp.Dom;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Bit.BlazorUI.Tests.JsJson;

namespace Bit.BlazorUI.Tests.Components.Extras.RichTextEditor;

[TestClass]
public class BitRichTextEditorTests : BunitTestContext
{
    [TestMethod]
    public void BitEditorMenuShouldRenderUnclassedPartsWithoutItsClasses()
    {
        // A missing parameter draws the parts without classes, never a NullReferenceException.
        var component = RenderComponent<_BitEditorMenu<string>>(parameters =>
        {
            parameters.Add(p => p.Id, "menu");
            parameters.Add(p => p.EmptyText, "Nothing");
        });

        Assert.AreEqual(1, component.FindAll("input[role=combobox]").Count);
        Assert.AreEqual("Nothing", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitEditorMenuShouldTreatNoItemsAsAnEmptyList()
    {
        var component = RenderComponent<_BitEditorMenu<string>>(parameters =>
        {
            parameters.Add(p => p.Items, null);
            parameters.Add(p => p.EmptyText, "Nothing");
        });

        Assert.IsEmpty(component.FindAll("[role=option]"));
        Assert.AreEqual("Nothing", component.Find("[role=status]").TextContent);
        Assert.IsFalse(component.Find("input").HasAttribute("aria-activedescendant"));

        // The keys that move through the list and pick from it find nothing to act on.
        component.Find("input").KeyDown(Key.Down);
        component.Find("input").KeyDown(Key.Up);
        component.Find("input").KeyDown(Key.Enter);
    }

    [TestMethod]
    public void BitEditorMenuShouldShowAnItemsTextWithoutItsTemplateAndNoIdsWithoutItsId()
    {
        string? picked = null;
        var component = RenderComponent<_BitEditorMenu<string>>(parameters =>
        {
            parameters.Add(p => p.Items, ["bold", "italic"]);
            parameters.Add(p => p.OnPick, (string item) => picked = item);
        });

        var options = component.FindAll("[role=option]");
        Assert.AreSequenceEqual(["bold", "italic"], options.Select(o => o.TextContent).ToList());
        Assert.IsFalse(options.Any(o => o.HasAttribute("id")), "no Id, no ids that would collide with another menu's");
        Assert.IsFalse(component.Find("[role=listbox]").HasAttribute("id"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-controls"));

        component.Find("input").KeyDown(Key.Down);
        component.Find("input").KeyDown(Key.Enter);
        Assert.AreEqual("italic", picked);
    }

    private void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.initialize");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.updateOptions");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.enableToolbarRoving");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.setHtml");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.exec");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.execBlock");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.dispose");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.createLink");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.updateLink");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.insertImageUrl");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.updateImage");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.insertHtml");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.alignImage");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.insertText");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.insertTable");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.tableOp");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.clearFind");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.selectAll");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.setBlockDirection");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.applyColor");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.clearColor");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.applyFont");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.applySlashCommand");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.applyMention");
        Context.JSInterop.SetupVoid("BitBlazorUI.EditorMenu.bindKeys");
        Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.setFullScreen");
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.getHtml", _ => true).SetResult("<p>html</p>");
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.getText", _ => true).SetResult("text");
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.getSelectedText", _ => true).SetResult("selected");
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.htmlToText", _ => true).SetResult("source text");
        Context.JSInterop.Setup<bool>("BitBlazorUI.RichTextEditor.insertMedia", _ => true).SetResult(true);
        Context.JSInterop.Setup<bool>("BitBlazorUI.RichTextEditor.validateHtml", _ => true).SetResult(true);
        Context.JSInterop.Setup<int>("BitBlazorUI.RichTextEditor.find", _ => true).SetResult(3);
        Context.JSInterop.Setup<int>("BitBlazorUI.RichTextEditor.findStep", _ => true).SetResult(2);
        Context.JSInterop.Setup<int>("BitBlazorUI.RichTextEditor.replaceCurrent", _ => true).SetResult(2);
        Context.JSInterop.Setup<int>("BitBlazorUI.RichTextEditor.replaceAll", _ => true).SetResult(3);
    }

    // The setup payload is an internal type, so its values are read reflectively rather than by
    // referencing the type from the test assembly.
    private static object? SetupOption(object options, string name)
        => options.GetType().GetProperty(name)?.GetValue(options);

    private int InvokeCount(string identifier) => Context.JSInterop.Invocations[identifier].Count;

    private object LastSetupOptions()
        => Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.initialize"].Last().Arguments[2]!;

    private static IElement ButtonByLabel(IRenderedComponent<BitRichTextEditor> component, string ariaLabel)
        => component.Find($"button[aria-label='{ariaLabel}']");

    private static IElement ButtonByText(IRenderedComponent<BitRichTextEditor> component, string selector, string text)
        => component.FindAll(selector).First(b => b.TextContent.Trim() == text);


    // ---------------------------------------------------------------- rendering

    [TestMethod]
    public void BitRichTextEditorShouldRenderEditorAndToolbar()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        Assert.IsNotNull(component.Find(".bit-rte"));
        Assert.IsNotNull(component.Find(".bit-rte-edt"));
        Assert.IsNotNull(component.Find(".bit-rte-tlb"));

        // The editing surface must expose itself as a multiline textbox, or assistive technology
        // announces a plain group with no editing affordance.
        var editor = component.Find(".bit-rte-edt");
        Assert.AreEqual("textbox", editor.GetAttribute("role"));
        Assert.AreEqual("true", editor.GetAttribute("aria-multiline"));
        Assert.AreEqual("true", editor.GetAttribute("contenteditable"));
        Assert.AreEqual("toolbar", component.Find(".bit-rte-tlb").GetAttribute("role"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitRichTextEditorShouldRenderOnlyValidAttributeNames(bool readOnly)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
        });

        // A Razor comment written inside a tag is emitted as an attribute named after its text, which
        // the browser refuses in setAttribute - taking the whole circuit down on the first render.
        var invalid = component.FindAll("*")
            .SelectMany(e => e.Attributes)
            .Select(a => a.Name)
            .Where(n => System.Text.RegularExpressions.Regex.IsMatch(n, "^[a-zA-Z_:][-a-zA-Z0-9_:.]*$") is false)
            .ToArray();
        Assert.AreEqual(0, invalid.Length, string.Join(", ", invalid));
    }

    [TestMethod]
    public void BitRichTextEditorShouldHideToolbar()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowToolbar, false);
        });

        Assert.AreEqual(0, component.FindAll(".bit-rte-tlb").Count);
    }

    [TestMethod]
    public void BitRichTextEditorShouldApplyClassesAndReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitRichTextEditorClassStyles
            {
                Editor = "custom-editor",
                Toolbar = "custom-toolbar",
                Root = "custom-root",
                Group = "custom-group",
                Button = "custom-button",
                Count = "custom-count"
            });
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.ShowCount, true);
        });

        var root = component.Find(".bit-rte");
        Assert.IsTrue(root.ClassList.Contains("custom-root"));
        Assert.IsTrue(root.ClassList.Contains("bit-rte-ro"));
        Assert.IsTrue(component.Find(".bit-rte-edt").ClassList.Contains("custom-editor"));
        Assert.IsTrue(component.Find(".bit-rte-tlb").ClassList.Contains("custom-toolbar"));
        Assert.IsTrue(component.Find(".bit-rte-grp").ClassList.Contains("custom-group"));
        Assert.IsTrue(component.Find(".bit-rte-btn").ClassList.Contains("custom-button"));
        Assert.IsTrue(component.Find(".bit-rte-cnt").ClassList.Contains("custom-count"));
        // Note: the Source hook only renders inside the HTML source-view textarea, which requires
        // toggling into source view (a JS-bridged action) and is covered separately.
    }

    [TestMethod]
    public void BitRichTextEditorShouldApplyStyles()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Styles, new BitRichTextEditorClassStyles
            {
                Root = "border-color: red",
                Toolbar = "background: blue",
                Editor = "color: green"
            });
        });

        StringAssert.Contains(component.Find(".bit-rte").GetAttribute("style"), "border-color: red");
        StringAssert.Contains(component.Find(".bit-rte-tlb").GetAttribute("style"), "background: blue");
        StringAssert.Contains(component.Find(".bit-rte-edt").GetAttribute("style"), "color: green");
    }

    [TestMethod]
    public void BitRichTextEditorShouldRenderPlaceholder()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Placeholder, "Type here");
        });

        Assert.AreEqual("Type here", component.Find(".bit-rte-edt").GetAttribute("data-placeholder"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldApplyHeightAndMaxHeight()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Height, "12rem");
            parameters.Add(p => p.MaxHeight, "20rem");
        });

        // The sizes set the public variables on the instance, which both the surface and the source view read.
        var style = component.Find(".bit-rte").GetAttribute("style");
        StringAssert.Contains(style, "--bit-RichTextEditor-height:12rem");
        StringAssert.Contains(style, "--bit-RichTextEditor-max-height:20rem");
        Assert.IsNull(component.Find(".bit-rte-edt").GetAttribute("style"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldLeaveTheSizesToTheStylesheetWhenNotSet()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        // Unset sizes declare nothing, so a --bit-RichTextEditor-height set on :root or an ancestor applies.
        var style = component.Find(".bit-rte").GetAttribute("style") ?? "";
        Assert.IsFalse(style.Contains("--bit-RichTextEditor-height"));
        Assert.IsFalse(style.Contains("--bit-RichTextEditor-max-height"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldApplySpellCheck()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();
        Assert.AreEqual("true", component.Find(".bit-rte-edt").GetAttribute("spellcheck"));

        component.Render(parameters => parameters.Add(p => p.SpellCheck, false));
        Assert.AreEqual("false", component.Find(".bit-rte-edt").GetAttribute("spellcheck"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldUseAriaLabelForTheEditingSurface()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Article body");
        });

        // AriaLabel has to name the editing surface (the thing focus lands on), not the wrapper.
        Assert.AreEqual("Article body", component.Find(".bit-rte-edt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldFallBackToTheDefaultEditorLabel()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        Assert.AreEqual("Rich text editor", component.Find(".bit-rte-edt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldDescribeTheSurfaceByTheCountFooter()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
        });

        var describedBy = component.Find(".bit-rte-edt").GetAttribute("aria-describedby");
        Assert.IsFalse(string.IsNullOrEmpty(describedBy));
        Assert.AreEqual($"{component.Find(".bit-rte-cnt").GetAttribute("id")} {component.Find(".bit-rte-hint").Id}", describedBy);
    }

    [TestMethod]
    public void BitRichTextEditorShouldDescribeTheSurfaceByTheHelpHintAloneWithoutAFooter()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        Assert.AreEqual(component.Find(".bit-rte-hint").Id, component.Find(".bit-rte-edt").GetAttribute("aria-describedby"));
    }


    // ---------------------------------------------------------------- disabled / readonly

    [TestMethod]
    public void BitRichTextEditorShouldLockTheSurfaceWhenReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
        });

        var editor = component.Find(".bit-rte-edt");
        Assert.AreEqual("false", editor.GetAttribute("contenteditable"));
        Assert.AreEqual("true", editor.GetAttribute("aria-readonly"));
        Assert.IsTrue(component.FindAll(".bit-rte-tlb .bit-rte-btn").All(b => b.HasAttribute("disabled")));
    }

    [TestMethod]
    public void BitRichTextEditorShouldLockTheSurfaceWhenDisabled()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
        });

        // Disabled=true must lock editing exactly like ReadOnly; painting the disabled class
        // while leaving the surface editable would let a "disabled" editor be typed into.
        var root = component.Find(".bit-rte");
        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        Assert.IsTrue(root.ClassList.Contains("bit-rte-ro"));

        var editor = component.Find(".bit-rte-edt");
        Assert.AreEqual("false", editor.GetAttribute("contenteditable"));
        Assert.AreEqual("true", editor.GetAttribute("aria-readonly"));
        Assert.IsTrue(component.FindAll(".bit-rte-tlb .bit-rte-btn").All(b => b.HasAttribute("disabled")));
    }

    [TestMethod]
    public void BitRichTextEditorShouldTellTheBridgeAboutTheEffectiveReadOnlyState()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        // The bridge refuses paste/drop/typing on this flag, so it must reflect Disabled too and
        // not only the ReadOnly parameter.
        Assert.AreEqual(true, SetupOption(LastSetupOptions(), "ReadOnly"));
        Assert.AreEqual(0, component.FindAll(".bit-rte-src").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNotRunCommandsWhileReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync("bold"));

        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
    }


    // ---------------------------------------------------------------- toolbar composition

    [TestMethod]
    public void BitRichTextEditorShouldRenderToolbarGroups()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
        });

        // The Inline group must render as a single toolbar group of exactly five toggle buttons -
        // bold, italic, underline, strikethrough, inline code (in that order) - with no other
        // groups or non-button controls (color/font selectors, url/find inputs) leaking in.
        Assert.AreEqual(1, component.FindAll(".bit-rte-tlb .bit-rte-grp").Count);

        var buttons = component.FindAll(".bit-rte-tlb .bit-rte-btn");
        Assert.AreEqual(5, buttons.Count);
        CollectionAssert.AreEqual(
            new[] { "Bold", "Italic", "Underline", "Strikethrough", "Inline code" },
            buttons.Select(b => b.GetAttribute("aria-label")).ToArray());
        foreach (var button in buttons)
        {
            Assert.AreEqual("button", button.GetAttribute("type"));
        }

        // No selectors, color pickers, or text inputs belong to the inline-only toolbar.
        Assert.AreEqual(0, component.FindAll(".bit-rte-tlb input").Count);
        Assert.AreEqual(0, component.FindAll(".bit-rte-tlb select").Count);
    }

    [TestMethod]
    public void BitRichTextEditorShouldRenderNoGroupsForToolbarNone()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.None);
        });

        Assert.AreEqual(0, component.FindAll(".bit-rte-tlb .bit-rte-grp").Count);
    }

    [TestMethod]
    public void BitRichTextEditorShouldOfferEveryHeadingLevelAndBlockFormat()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.BlockFormat);
        });

        var options = component.FindAll(".bit-rte-sel option").Select(o => o.GetAttribute("value")).ToArray();
        CollectionAssert.AreEqual(
            new[] { "p", "h1", "h2", "h3", "h4", "h5", "h6", "blockquote", "pre" },
            options);
    }

    [TestMethod]
    public void BitRichTextEditorShouldRenderJustifyInTheAlignmentGroup()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Alignment);
        });

        CollectionAssert.AreEqual(
            new[] { "Align left", "Align center", "Align right", "Justify" },
            component.FindAll(".bit-rte-btn").Select(b => b.GetAttribute("aria-label")).ToArray());
    }

    [TestMethod]
    public void BitRichTextEditorShouldRenderTaskListInTheListsGroup()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Lists);
        });

        CollectionAssert.AreEqual(
            new[] { "Bullet list", "Numbered list", "Task list" },
            component.FindAll(".bit-rte-btn").Select(b => b.GetAttribute("aria-label")).ToArray());
    }

    [TestMethod]
    public void BitRichTextEditorShouldDisableTableOperationsOutsideATable()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Table);
        });

        // Only "Insert table" works with the caret outside a table; the structural operations have
        // nothing to act on, so they must be disabled rather than silently no-op.
        Assert.IsFalse(ButtonByLabel(component, "Insert table").HasAttribute("disabled"));
        Assert.IsTrue(ButtonByLabel(component, "Delete row").HasAttribute("disabled"));
        Assert.IsTrue(ButtonByLabel(component, "Split cell").HasAttribute("disabled"));
        Assert.IsTrue(ButtonByLabel(component, "Delete table").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldEnableTableOperationsInsideATable()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Table);
        });

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { InTable = true })).Wait();

        Assert.IsFalse(ButtonByLabel(component, "Delete row").HasAttribute("disabled"));
        Assert.IsFalse(ButtonByLabel(component, "Merge cells").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldOrderToolbarEntries()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.History | BitRichTextEditorToolbar.Inline | BitRichTextEditorToolbar.Lists);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                // "nope" is unknown and must be skipped; History is omitted and must be appended.
                Order = [BitRichTextEditorToolbarConfig.GroupIds.Lists, "nope", BitRichTextEditorToolbarConfig.GroupIds.Inline]
            });
        });

        var firstButtonOfEachGroup = component.FindAll(".bit-rte-grp")
            .Select(g => g.QuerySelector("button")!.GetAttribute("aria-label"))
            .ToArray();

        CollectionAssert.AreEqual(new[] { "Bullet list", "Bold", "Undo" }, firstButtonOfEachGroup);
    }

    [TestMethod]
    public void BitRichTextEditorShouldRenderCustomToolbarItemsLast()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = "today", Label = "Today", AriaLabel = "Insert today", OnActivate = _ => Task.CompletedTask }
                ]
            });
        });

        var last = component.FindAll(".bit-rte-tlb .bit-rte-btn").Last();
        Assert.AreEqual("Insert today", last.GetAttribute("aria-label"));
        Assert.AreEqual("Today", last.TextContent);
    }

    [TestMethod]
    public async Task BitRichTextEditorCustomToolbarItemShouldReflectIsActiveAndKeepTheSelection()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = "callout", Label = "Callout", IsActive = s => s.Block == "blockquote", OnActivate = _ => Task.CompletedTask },
                    new() { Id = "today", Label = "Today", OnActivate = _ => Task.CompletedTask }
                ]
            });
        });

        var callout = ButtonByLabel(component, "Callout");
        Assert.AreEqual("false", callout.GetAttribute("aria-pressed"));
        Assert.IsFalse(callout.ClassList.Contains("bit-rte-act"));
        // A plain action has no pressed state to announce.
        Assert.IsFalse(ButtonByLabel(component, "Today").HasAttribute("aria-pressed"));

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState { Block = "blockquote" }));

        callout = ButtonByLabel(component, "Callout");
        Assert.AreEqual("true", callout.GetAttribute("aria-pressed"));
        Assert.IsTrue(callout.ClassList.Contains("bit-rte-act"));
        Assert.AreEqual("blockquote", component.Instance.SelectionState.Block);

        // Pressing it must not take the focus and the selection out of the text, like every built-in button.
        static string[] Prevented(AngleSharp.Dom.IElement e)
            => e.Attributes.Select(a => a.Name).Where(n => n.Contains("preventdefault", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.AreNotEqual(0, Prevented(callout).Length);
        CollectionAssert.AreEqual(Prevented(ButtonByLabel(component, "Bold")), Prevented(callout));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldReportAFailingCustomToolbarAction()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.None);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = "boom", Label = "Boom", OnActivate = _ => throw new InvalidOperationException("nope") }
                ]
            });
        });

        await ButtonByLabel(component, "Boom").ClickAsync(new());

        // A host callback that throws must surface as a recoverable editor error, not tear the
        // component down or leak the exception detail into the message.
        Assert.IsNotNull(error);
        Assert.AreEqual("custom-action-failed", error!.Code);
        Assert.IsFalse(error.Message.Contains("nope"));
        Assert.IsNotNull(component.Find(".bit-rte-err"));
    }

    // A custom toolbar item the editor cannot use is left off the toolbar - never thrown on, which would take the page
    // down - while the rest of the toolbar, a valid item next to it included, renders.
    private static int CustomButtons(IRenderedComponent<BitRichTextEditor> component)
        => component.FindAll(".bit-rte-btn").Count(b => b.TextContent.Trim() is "X" or "A" or "B" or "Ok");

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void BitRichTextEditorShouldRejectABlankCustomItemId(string id)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.None);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = id, Label = "X", OnActivate = _ => Task.CompletedTask },
                    new() { Id = "ok", Label = "Ok", OnActivate = _ => Task.CompletedTask }
                ]
            });
        });

        Assert.AreEqual(1, CustomButtons(component));
        Assert.IsNotNull(ButtonByLabel(component, "Ok"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldRejectDuplicateCustomItemIds()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.None);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = "dup", Label = "A", OnActivate = _ => Task.CompletedTask },
                    new() { Id = "DUP", Label = "B", OnActivate = _ => Task.CompletedTask }
                ]
            });
        });

        // The first of the id is kept, the later one left out.
        Assert.AreEqual(1, CustomButtons(component));
        Assert.IsNotNull(ButtonByLabel(component, "A"));
        Assert.IsEmpty(component.FindAll("button[aria-label='B']"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldRejectACustomItemIdThatShadowsABuiltInGroup()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.None);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = BitRichTextEditorToolbarConfig.GroupIds.History, Label = "X", OnActivate = _ => Task.CompletedTask }
                ]
            });
        });

        Assert.AreEqual(0, CustomButtons(component));
    }

    [TestMethod]
    public void BitRichTextEditorShouldRejectACustomItemWithoutAName()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.None);
            parameters.Add(p => p.ToolbarConfig, new BitRichTextEditorToolbarConfig
            {
                CustomItems =
                [
                    new() { Id = "x", OnActivate = _ => Task.CompletedTask },
                    new() { Id = "ok", Label = "Ok", OnActivate = _ => Task.CompletedTask }
                ]
            });
        });

        Assert.IsEmpty(component.FindAll("button[aria-label='x']"));
        Assert.IsNotNull(ButtonByLabel(component, "Ok"));
    }


    // ---------------------------------------------------------------- selection state

    [TestMethod]
    public void BitRichTextEditorShouldReflectTheSelectionStateOnToggleButtons()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
        });

        Assert.AreEqual("false", ButtonByLabel(component, "Bold").GetAttribute("aria-pressed"));

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { Bold = true, InlineCode = true })).Wait();

        var bold = ButtonByLabel(component, "Bold");
        Assert.AreEqual("true", bold.GetAttribute("aria-pressed"));
        Assert.IsTrue(bold.ClassList.Contains("bit-rte-act"));
        Assert.IsTrue(ButtonByLabel(component, "Inline code").ClassList.Contains("bit-rte-act"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldShowTheActiveColorsInThePickers()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Color);
        });

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { ForeColor = "#123456", BackColor = "#abcdef" })).Wait();

        var pickers = component.FindAll("input[type=color]");
        Assert.AreEqual("#123456", pickers[0].GetAttribute("value"));
        Assert.AreEqual("#abcdef", pickers[1].GetAttribute("value"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldPreselectTheActiveFont()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Font);
            parameters.Add(p => p.FontFamilies, new[] { "Georgia", "Verdana" });
            parameters.Add(p => p.FontSizes, new[] { "12px", "16px" });
        });

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { FontName = "Georgia", FontSize = "16px" })).Wait();

        var selects = component.FindAll(".bit-rte-sel");
        Assert.AreEqual("Georgia", selects[0].GetAttribute("value"));
        Assert.AreEqual("16px", selects[1].GetAttribute("value"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldFallBackToThePlaceholderOptionsForValuesItDoesNotOffer()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.BlockFormat | BitRichTextEditorToolbar.Font);
            parameters.Add(p => p.FontFamilies, new[] { "Georgia" });
        });

        // A list item's block, and a font inherited from the page, are values none of the options carry.
        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { Block = "li", FontName = "Segoe UI", FontSize = "13px" })).Wait();

        var selects = component.FindAll(".bit-rte-sel");
        Assert.AreEqual("p", selects[0].GetAttribute("value"));
        Assert.AreEqual("", selects[1].GetAttribute("value"));
        Assert.AreEqual("", selects[2].GetAttribute("value"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldUseTheSuppliedFontOptions()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Font);
            parameters.Add(p => p.FontFamilies, new[] { "Georgia" });
            parameters.Add(p => p.FontSizes, new[] { "42px" });
        });

        var values = component.FindAll(".bit-rte-sel option").Select(o => o.GetAttribute("value")).ToArray();
        CollectionAssert.AreEqual(new[] { "", "Georgia", "", "42px" }, values);
    }


    // ---------------------------------------------------------------- links

    [TestMethod]
    public async Task BitRichTextEditorShouldCreateALinkFromTheLinkPanel()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = "https://example.com" });
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = "Example" });
        await component.Find(".bit-rte-bar input[type=checkbox]").ChangeAsync(new() { Value = true });
        await ButtonByText(component, ".bit-rte-bar button", "Apply").ClickAsync(new());

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.createLink");
        Assert.AreEqual("https://example.com", invocation.Arguments[1]);
        Assert.AreEqual(true, invocation.Arguments[2]);
        Assert.AreEqual("Example", invocation.Arguments[3]);
        // The panel closes once the link is applied.
        Assert.AreEqual(0, component.FindAll(".bit-rte-bar").Count);
    }

    [TestMethod]
    [DataRow("example.com", "https://example.com")]
    [DataRow("example.com/docs", "https://example.com/docs")]
    [DataRow("example.com:8443", "https://example.com:8443")]
    [DataRow("example.com:8443/docs", "https://example.com:8443/docs")]
    [DataRow("https://example.com", "https://example.com")]
    [DataRow("/relative/path", "/relative/path")]
    [DataRow("#anchor", "#anchor")]
    [DataRow("mailto:a@b.com", "mailto:a@b.com")]
    [DataRow("john@example.com", "mailto:john@example.com")]
    [DataRow("john@example.com?subject=Hi", "mailto:john@example.com?subject=Hi")]
    [DataRow("user@example.com/docs", "https://user@example.com/docs")]
    public async Task BitRichTextEditorShouldNormalizeAcceptedLinkUrls(string typed, string expected)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = typed });
        await ButtonByText(component, ".bit-rte-bar button", "Apply").ClickAsync(new());

        Assert.AreEqual(expected, Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.createLink").Arguments[1]);
    }

    [TestMethod]
    [DataRow("javascript:alert(1)")]
    [DataRow("//evil.example.com")]
    [DataRow("\\\\evil.example.com")]
    [DataRow("/\\evil.example.com")]
    [DataRow("ftp://example.com")]
    [DataRow("   ")]
    public async Task BitRichTextEditorShouldRejectUnsafeLinkUrls(string typed)
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = typed });
        await ButtonByText(component, ".bit-rte-bar button", "Apply").ClickAsync(new());

        Assert.IsNotNull(error);
        Assert.AreEqual("invalid-url", error!.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.createLink"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldUpdateAnExistingLinkInsteadOfCreatingOne()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { InLink = true, LinkHref = "https://old.example.com" }));

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());

        // The panel prefills the existing href and offers Remove instead of a link-text field.
        Assert.AreEqual("https://old.example.com", component.Find(".bit-rte-bar input[type=url]").GetAttribute("value"));
        Assert.AreEqual(0, component.FindAll(".bit-rte-bar input[type=text]").Count);

        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = "https://new.example.com" });
        await ButtonByText(component, ".bit-rte-bar button", "Apply").ClickAsync(new());

        Assert.AreEqual("https://new.example.com",
            Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.updateLink").Arguments[1]);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.createLink"));
    }


    // ---------------------------------------------------------------- images

    [TestMethod]
    public async Task BitRichTextEditorShouldInsertAnImageWithItsAlternativeText()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        await ButtonByLabel(component, "Insert image").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = "https://example.com/a.png" });
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = "A picture" });
        await ButtonByText(component, ".bit-rte-bar button", "Insert").ClickAsync(new());

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertImageUrl");
        Assert.AreEqual("https://example.com/a.png", invocation.Arguments[1]);
        Assert.AreEqual("A picture", invocation.Arguments[2]);
    }

    [TestMethod]
    [DataRow("javascript:alert(1)")]
    [DataRow("ftp://example.com/a.png")]
    [DataRow("data:text/html;base64,AAAA")]
    [DataRow("data:image/pngfoo,AAAA")]
    public async Task BitRichTextEditorShouldRejectUnsafeImageUrls(string typed)
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await ButtonByLabel(component, "Insert image").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = typed });
        await ButtonByText(component, ".bit-rte-bar button", "Insert").ClickAsync(new());

        Assert.IsNotNull(error);
        Assert.AreEqual("invalid-url", error!.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.insertImageUrl"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldAcceptADataImageUrl()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        await ButtonByLabel(component, "Insert image").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = "data:image/png;base64,AAAA" });
        await ButtonByText(component, ".bit-rte-bar button", "Insert").ClickAsync(new());

        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertImageUrl");
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldEmbedADroppedImageAsADataUrlWithoutAnUploadCallback()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("a.png", "image/png", "AAAA"));

        Assert.AreEqual("data:image/png;base64,AAAA", url);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldShowAndAnnounceAnUploadWhileItRuns()
    {
        SetupJsInterop();

        var upload = new TaskCompletionSource<string?>();
        var component = RenderComponent<BitRichTextEditor>(parameters =>
            parameters.Add(p => p.OnImageUpload, _ => upload.Task));

        Assert.AreEqual(0, component.FindAll(".bit-rte-upl").Count);

        var resolving = component.InvokeAsync(() => component.Instance._ResolveImageUrl("a.png", "image/png", "AAAA"));

        component.WaitForAssertion(() => Assert.AreEqual("Uploading image…", component.Find(".bit-rte-upl").TextContent));
        Assert.AreEqual("true", component.Find(".bit-rte-edt").GetAttribute("aria-busy"));
        Assert.AreEqual("Uploading image…", component.Find(".bit-rte-ann").TextContent);

        upload.SetResult("https://cdn.example.com/a.png");
        Assert.AreEqual("https://cdn.example.com/a.png", await resolving);

        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-rte-upl").Count));
        Assert.IsFalse(component.Find(".bit-rte-edt").HasAttribute("aria-busy"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNormalizeTheReportedImageMimeType()
    {
        SetupJsInterop();

        BitRichTextEditorImageUpload? received = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnImageUpload, new Func<BitRichTextEditorImageUpload, Task<string?>>(u =>
            {
                received = u;
                return Task.FromResult<string?>("https://cdn.example.com/a.png");
            }));
        });

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("a.png", "IMAGE/PNG; charset=utf-8", "AAAA"));

        // The client-reported content type is never handed on verbatim: it is matched against the
        // known set and passed through in its canonical form.
        Assert.AreEqual("https://cdn.example.com/a.png", url);
        Assert.IsNotNull(received);
        Assert.AreEqual("image/png", received!.ContentType);
        Assert.AreEqual("a.png", received.FileName);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRejectAnUnsupportedImageMimeType()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("a.exe", "application/octet-stream", "AAAA"));

        Assert.IsNull(url);
        Assert.IsNotNull(error);
        Assert.AreEqual("invalid-image", error!.Code);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRejectAnOversizedImage()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        // Just past the 10 MB limit once the base64 padding is accounted for.
        var oversized = new string('A', 4 * (10 * 1024 * 1024 / 3 + 16));
        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("big.png", "image/png", oversized));

        Assert.IsNull(url);
        Assert.IsNotNull(error);
        Assert.AreEqual("file-too-large", error!.Code);
        Assert.AreEqual("\"big.png\" exceeds the 10 MB limit.", error.Message);
    }

    [TestMethod]
    public async Task BitRichTextEditorMaxImageSizeShouldLowerTheLimitOnBothSides()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var uploaded = false;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.MaxImageSize, 512 * 1024);
            parameters.Add(p => p.OnImageUpload, _ => { uploaded = true; return Task.FromResult<string?>("https://cdn/x.png"); });
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        // The bridge is told the limit, so a file past it is refused before it is even read.
        Assert.AreEqual(512L * 1024, SetupOption(LastSetupOptions(), "MaxImageBytes"));

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("photo.png", "image/png", new string('A', 4 * (600 * 1024 / 3))));

        Assert.IsNull(url);
        Assert.IsFalse(uploaded, "An image past the limit reached the upload handler.");
        Assert.AreEqual("\"photo.png\" exceeds the 512 KB limit.", error!.Message);

        // Zero or less is no limit to keep: the default comes back.
        component.Render(parameters => parameters.Add(p => p.MaxImageSize, 0));
        Assert.AreEqual(10L * 1024 * 1024, component.Instance.MaxImageSize);
    }

    [TestMethod]
    public async Task BitRichTextEditorClientErrorsShouldBeLocalized()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Localizer, new TestLocalizer(new()
            {
                ["image-too-large"] = "«{0}» supera el límite de {1}.",
                ["too-many-images"] = "Solo {0} imágenes {9}.",
            }));
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await component.InvokeAsync(() => component.Instance._OnClientError("file-too-large", "image-too-large", "\"{0}\" exceeds the {1} limit.", ["a.png", "10 MB"]));
        Assert.AreEqual("file-too-large", error!.Code);
        Assert.AreEqual("«a.png» supera el límite de 10 MB.", error.Message);
        Assert.AreEqual("«a.png» supera el límite de 10 MB.", component.Find(".bit-rte-err").TextContent);

        // A key the localizer does not know keeps the English template.
        await component.InvokeAsync(() => component.Instance._OnClientError("invalid-url", "links-not-allowed", "Links are not allowed by the current policy.", []));
        Assert.AreEqual("Links are not allowed by the current policy.", error.Message);

        // A translation whose placeholders do not fit the values falls back to the English rather than throwing.
        await component.InvokeAsync(() => component.Instance._OnClientError("too-many-files", "too-many-images", "Only {0} images can be inserted per drop.", ["20"]));
        Assert.AreEqual("Only 20 images can be inserted per drop.", error.Message);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldReportAnUploadThatReturnsNoUrl()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
            parameters.Add(p => p.OnImageUpload, new Func<BitRichTextEditorImageUpload, Task<string?>>(
                _ => Task.FromResult<string?>(null)));
        });

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("a.png", "image/png", "AAAA"));

        Assert.IsNull(url);
        Assert.IsNotNull(error);
        Assert.AreEqual("upload-failed", error!.Code);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldReportAThrowingUploadWithoutLeakingDetail()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
            parameters.Add(p => p.OnImageUpload, new Func<BitRichTextEditorImageUpload, Task<string?>>(
                _ => throw new InvalidOperationException("storage credentials")));
        });

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("a.png", "image/png", "AAAA"));

        Assert.IsNull(url);
        Assert.IsNotNull(error);
        Assert.AreEqual("upload-failed", error!.Code);
        Assert.IsFalse(error.Message.Contains("credentials"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRefuseDataImageUrlsWhenThePolicyForbidsThem()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("");

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.SanitizationPolicy, new BitRichTextEditorSanitizationPolicy
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "p" },
                AllowedAttributes = new Dictionary<string, ISet<string>>(StringComparer.OrdinalIgnoreCase),
                AllowedUriSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "https" },
                AllowDataImageUris = false
            });
        });

        var url = await component.InvokeAsync(() =>
            component.Instance._ResolveImageUrl("a.png", "image/png", "AAAA"));

        Assert.IsNull(url);
    }

    [TestMethod]
    public void BitRichTextEditorImageUploadShouldCopyItsContent()
    {
        var bytes = new byte[] { 1, 2, 3 };
        var upload = new BitRichTextEditorImageUpload("a.png", "image/png", bytes);

        bytes[0] = 9;

        // The payload is defensively copied in both directions, so neither the caller's array nor
        // a consumer's copy can mutate what the upload carries.
        Assert.AreEqual(1, upload.Content[0]);
        upload.Content[0] = 8;
        Assert.AreEqual(1, upload.Content[0]);
    }

    [TestMethod]
    public void BitRichTextEditorImageUploadShouldRejectNullMembers()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new BitRichTextEditorImageUpload(null!, "image/png", []));
        Assert.ThrowsExactly<ArgumentNullException>(() => new BitRichTextEditorImageUpload("a.png", null!, []));
        Assert.ThrowsExactly<ArgumentNullException>(() => new BitRichTextEditorImageUpload("a.png", "image/png", null!));
    }


    // ---------------------------------------------------------------- media embeds

    [TestMethod]
    [DataRow("https://www.youtube.com/watch?v=abc123", "youtube-nocookie.com/embed/abc123")]
    [DataRow("https://youtu.be/abc123", "youtube-nocookie.com/embed/abc123")]
    [DataRow("https://www.youtube.com/embed/abc123", "youtube-nocookie.com/embed/abc123")]
    [DataRow("https://vimeo.com/12345", "player.vimeo.com/video/12345")]
    [DataRow("https://cdn.example.com/clip.mp4", "<video")]
    [DataRow("https://cdn.example.com/song.mp3", "<audio")]
    public async Task BitRichTextEditorShouldBuildTheExpectedMediaEmbed(string url, string expected)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Media);
        });

        await ButtonByLabel(component, "Embed media").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = url });
        await ButtonByText(component, ".bit-rte-bar button", "Embed").ClickAsync(new());

        var html = (string)Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertMedia").Arguments[1]!;
        StringAssert.Contains(html, expected);
    }

    [TestMethod]
    [DataRow("https://youtube.com.evil.test/watch?v=abc123", "media-not-allowed")]
    [DataRow("https://example.com/page", "media-not-allowed")]
    [DataRow("ftp://example.com/clip.mp4", "invalid-url")]
    [DataRow("not a url", "invalid-url")]
    public async Task BitRichTextEditorShouldRejectAnUnsupportedMediaUrl(string url, string expectedCode)
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Media);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await ButtonByLabel(component, "Embed media").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=url]").InputAsync(new() { Value = url });
        await ButtonByText(component, ".bit-rte-bar button", "Embed").ClickAsync(new());

        Assert.IsNotNull(error);
        Assert.AreEqual(expectedCode, error!.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.insertMedia"));
    }


    // ---------------------------------------------------------------- tables

    [TestMethod]
    public async Task BitRichTextEditorShouldInsertATableOfTheChosenSize()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Table);
        });

        await ButtonByLabel(component, "Insert table").ClickAsync(new());
        await component.FindAll(".bit-rte-num")[0].InputAsync(new() { Value = "4" });
        await component.FindAll(".bit-rte-num")[1].InputAsync(new() { Value = "3" });
        await ButtonByText(component, ".bit-rte-bar button", "Insert").ClickAsync(new());

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertTable");
        Assert.AreEqual(4, invocation.Arguments[1]);
        Assert.AreEqual(3, invocation.Arguments[2]);
        Assert.AreEqual(true, invocation.Arguments[3]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRejectAnOutOfRangeTableSize()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Table);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await ButtonByLabel(component, "Insert table").ClickAsync(new());
        await component.FindAll(".bit-rte-num")[0].InputAsync(new() { Value = "500" });
        await ButtonByText(component, ".bit-rte-bar button", "Insert").ClickAsync(new());

        Assert.IsNotNull(error);
        Assert.AreEqual("invalid-table", error!.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.insertTable"));
    }

    [TestMethod]
    [DataRow("Insert row above", "addRowBefore")]
    [DataRow("Insert row below", "addRow")]
    [DataRow("Insert column before", "addColBefore")]
    [DataRow("Insert column after", "addCol")]
    [DataRow("Delete row", "delRow")]
    [DataRow("Delete column", "delCol")]
    [DataRow("Toggle header row", "headerRow")]
    [DataRow("Merge cells", "merge")]
    [DataRow("Split cell", "split")]
    [DataRow("Delete table", "delTable")]
    public async Task BitRichTextEditorShouldForwardTheTableOperation(string label, string op)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Table);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { InTable = true }));

        await ButtonByLabel(component, label).ClickAsync(new());

        Assert.AreEqual(op, Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.tableOp").Arguments[1]);
    }


    // ---------------------------------------------------------------- find & replace

    [TestMethod]
    public async Task BitRichTextEditorShouldReportTheMatchPositionWhileStepping()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find);
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = "fox" });

        // The first search lands on match 1 of 3 (the bridge is stubbed to find three).
        Assert.AreEqual("1 of 3", component.Find(".bit-rte-find-count").TextContent.Trim());

        await ButtonByLabel(component, "Next match").ClickAsync(new());
        Assert.AreEqual("2 of 3", component.Find(".bit-rte-find-count").TextContent.Trim());

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.findStep");
        Assert.AreEqual(1, invocation.Arguments[1]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldForwardTheFindOptions()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find);
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = "fox" });
        await component.Find("input[aria-label='Match case']").ChangeAsync(new() { Value = true });
        await component.Find("input[aria-label='Whole word']").ChangeAsync(new() { Value = true });

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.find"].Last();
        Assert.AreEqual("fox", invocation.Arguments[1]);
        Assert.AreEqual(true, invocation.Arguments[2]);
        Assert.AreEqual(true, invocation.Arguments[3]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldReplaceAllMatches()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find);
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.FindAll(".bit-rte-bar input[type=text]")[0].InputAsync(new() { Value = "fox" });
        await component.FindAll(".bit-rte-bar input[type=text]")[1].InputAsync(new() { Value = "cat" });
        await ButtonByText(component, ".bit-rte-bar button", "All").ClickAsync(new());

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.replaceAll");
        Assert.AreEqual("fox", invocation.Arguments[1]);
        Assert.AreEqual("cat", invocation.Arguments[2]);
        Assert.AreEqual("3 replaced", component.Find(".bit-rte-find-count").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRejectAnOverlongSearchTerm()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = new string('x', 1001) });

        Assert.IsNotNull(error);
        Assert.AreEqual("invalid-find", error!.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.find"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldClearTheFindHighlightsWhenThePanelCloses()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find);
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = "fox" });
        await ButtonByLabel(component, "Find and replace").ClickAsync(new());

        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.clearFind");
        Assert.AreEqual(0, component.FindAll(".bit-rte-bar").Count);
    }


    // ---------------------------------------------------------------- emoji

    [TestMethod]
    public async Task BitRichTextEditorShouldFilterTheEmojiPickerByKeyword()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Emoji);
        });

        await ButtonByLabel(component, "Insert emoji").ClickAsync(new());
        Assert.IsTrue(component.FindAll(".bit-rte-emoji-head").Count > 1);

        await component.Find(".bit-rte-emoji-panel input").InputAsync(new() { Value = "rocket" });

        var shown = component.FindAll(".bit-rte-emoji");
        Assert.AreEqual(1, shown.Count);
        Assert.AreEqual("🚀", shown[0].TextContent);

        await shown[0].ClickAsync(new());
        Assert.AreEqual("🚀", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertText").Arguments[1]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldSayWhenNoEmojiMatches()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Emoji);
        });

        await ButtonByLabel(component, "Insert emoji").ClickAsync(new());
        await component.Find(".bit-rte-emoji-panel input").InputAsync(new() { Value = "zzzzzz" });

        Assert.AreEqual(0, component.FindAll(".bit-rte-emoji").Count);
        Assert.IsNotNull(component.Find(".bit-rte-emoji-empty"));
    }


    // ---------------------------------------------------------------- slash menu

    [TestMethod]
    public async Task BitRichTextEditorShouldOpenAndApplyASlashCommand()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance._OnSlashTrigger());

        Assert.IsNotNull(component.Find(".bit-rte-slash"));
        var items = component.FindAll(".bit-rte-slash-item");
        Assert.AreEqual(10, items.Count);
        Assert.AreEqual("Heading 1", items[0].TextContent);

        await items[0].ClickAsync(new());

        Assert.AreEqual("h1", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.applySlashCommand").Arguments[1]);
        Assert.AreEqual(0, component.FindAll(".bit-rte-slash").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldFilterTheSlashMenuByKeyword()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance._OnSlashTrigger());
        // "todo" is not in any label; it only reaches the task list through the keyword table.
        await component.Find(".bit-rte-slash input").InputAsync(new() { Value = "todo" });

        var items = component.FindAll(".bit-rte-slash-item");
        Assert.AreEqual(1, items.Count);
        Assert.AreEqual("Task list", items[0].TextContent);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldWalkTheSlashMenuWithTheKeyboard()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance._OnSlashTrigger());

        string Selected() => component.Find(".bit-rte-slash-item-sel").TextContent;
        string ActiveDescendant() => component.Find(".bit-rte-slash input").GetAttribute("aria-activedescendant")!;

        // The highlight starts at the top, wraps both ways, and the filter box names it as its active descendant.
        Assert.AreEqual("Heading 1", Selected());
        await component.Find(".bit-rte-slash input").KeyDownAsync(Key.Up);
        Assert.AreEqual("Divider", Selected());
        await component.Find(".bit-rte-slash input").KeyDownAsync(Key.Down);
        await component.Find(".bit-rte-slash input").KeyDownAsync(Key.Down);
        Assert.AreEqual("Heading 2", Selected());
        Assert.AreEqual(component.Find(".bit-rte-slash-item-sel").Id, ActiveDescendant());
        StringAssert.EndsWith(ActiveDescendant(), "-slash-item-1");

        // A new filter starts the highlight at the top of what it matches, whatever was highlighted before.
        await component.Find(".bit-rte-slash input").InputAsync(new() { Value = "list" });
        Assert.AreEqual("Bulleted list", Selected());
        await component.Find(".bit-rte-slash input").KeyDownAsync(Key.Down);
        await component.Find(".bit-rte-slash input").KeyDownAsync(Key.Enter);

        Assert.AreEqual("insertOrderedList", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.applySlashCommand").Arguments[1]);
        Assert.AreEqual(0, component.FindAll(".bit-rte-slash").Count);

        // Opened again, it starts afresh: no filter, every command, the first one highlighted.
        await component.InvokeAsync(() => component.Instance._OnSlashTrigger());
        Assert.AreEqual("", component.Find(".bit-rte-slash input").GetAttribute("value"));
        Assert.AreEqual(10, component.FindAll(".bit-rte-slash-item").Count);
        Assert.AreEqual("Heading 1", Selected());
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldFocusTheSlashFilterAndHoldItsNavigationKeys()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance._OnSlashTrigger());

        // The shared menu's script keeps the browser from acting on the arrows and Enter in the filter box it focused.
        component.WaitForAssertion(() => Context.JSInterop.VerifyInvoke("BitBlazorUI.EditorMenu.bindKeys"));
        Assert.IsInstanceOfType<ElementReference>(Context.JSInterop.VerifyInvoke("BitBlazorUI.EditorMenu.bindKeys").Arguments[0]);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.bindSlashKeys"].Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNotOpenTheSlashMenuWhileReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        await component.InvokeAsync(() => component.Instance._OnSlashTrigger());

        Assert.AreEqual(0, component.FindAll(".bit-rte-slash").Count);
    }


    // ---------------------------------------------------------------- shortcuts

    [TestMethod]
    [DataRow("b", false, "bold")]
    [DataRow("i", false, "italic")]
    [DataRow("u", false, "underline")]
    [DataRow("z", false, "undo")]
    [DataRow("y", false, "redo")]
    [DataRow("x", true, "strikeThrough")]
    [DataRow("e", false, "inlineCode")]
    [DataRow("7", true, "insertOrderedList")]
    [DataRow("8", true, "insertUnorderedList")]
    [DataRow("9", true, "insertTaskList")]
    public async Task BitRichTextEditorShouldRunTheBuiltInShortcuts(string key, bool shift, string command)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut(key, true, shift, false));

        Assert.IsTrue(handled);
        Assert.AreEqual(command, Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.exec").Arguments[1]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldOpenTheLinkPanelFromItsShortcut()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut("k", true, false, false));

        // "link" is the one shortcut command that opens UI instead of running an editing command.
        Assert.IsTrue(handled);
        Assert.IsNotNull(component.Find(".bit-rte-bar input[type=url]"));
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldOpenTheLinkPanelWithoutAToolbar()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowToolbar, false);
            parameters.Add(p => p.ShowQuickToolbar, true);
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut("k", true, false, false));

        // A chrome-free surface still needs to be able to link: the panel is opened by the shortcut
        // and the floating selection toolbar, not only by a toolbar button.
        Assert.IsTrue(handled);
        Assert.IsNotNull(component.Find(".bit-rte-bar input[type=url]"));
        Assert.AreEqual(0, component.FindAll(".bit-rte-tlb").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldOfferTheLinkButtonOnTheQuickToolbarWithoutAToolbar()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowToolbar, false);
            parameters.Add(p => p.ShowQuickToolbar, true);
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState
        {
            HasSelection = true,
            SelectionTop = 90,
            SelectionLeft = 20,
            SelectionHeight = 18
        }));

        var quick = component.Find(".bit-rte-quick");
        Assert.IsNotNull(quick.QuerySelector("button[aria-label='Insert or edit link']"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNotClaimTheLinkShortcutWithoutTheLinkGroup()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
        });

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut("k", true, false, false));

        // The panel lives in the toolbar, so with the link group off the keystroke must fall
        // through to the browser instead of being swallowed for a panel that cannot appear.
        Assert.IsFalse(handled);
        Assert.AreEqual(0, component.FindAll(".bit-rte-bar").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldPreferACustomShortcutOverTheBuiltInOne()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string> { ["CTRL+B"] = "italic" });
        });

        await component.InvokeAsync(() => component.Instance._OnShortcut("b", true, false, false));

        Assert.AreEqual("italic", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.exec").Arguments[1]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldReportAnUnknownShortcutCommand()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string> { ["ctrl+j"] = "launchMissiles" });
        });

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut("j", true, false, false));

        Assert.IsFalse(handled);
        Assert.IsNotNull(error);
        Assert.AreEqual("unknown-shortcut", error!.Code);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNotHandleShortcutsWhileReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut("b", true, false, false));

        // Reporting it as handled would suppress the browser default for a command that never runs.
        Assert.IsFalse(handled);
    }

    [TestMethod]
    public void BitRichTextEditorShouldAdvertiseItsOwnedShortcutCombos()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string>
            {
                ["ctrl+j"] = "justifyFull",
                ["ctrl+q"] = "notACommand"
            });
        });

        var combos = (string[])SetupOption(LastSetupOptions(), "ShortcutKeys")!;

        CollectionAssert.Contains(combos, "ctrl+b");
        CollectionAssert.Contains(combos, "ctrl+j");
        // A combo mapped to an unknown command must not be advertised as owned, or the bridge
        // would suppress a browser default for a keystroke nothing handles.
        CollectionAssert.DoesNotContain(combos, "ctrl+q");
        // The list is sorted so an unchanged configuration serializes identically each render.
        CollectionAssert.AreEqual(combos.OrderBy(c => c, StringComparer.Ordinal).ToArray(), combos);
    }

    [TestMethod]
    public void BitRichTextEditorShouldNotAdvertiseTheLinkShortcutWithLinksOff()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string>
            {
                ["ctrl+l"] = "link"
            });
        });

        var combos = (string[])SetupOption(LastSetupOptions(), "ShortcutKeys")!;

        // _OnShortcut declines "link" with the link group off, so the bridge must not swallow
        // the browser default for it - neither the ctrl+k default nor a custom binding.
        CollectionAssert.DoesNotContain(combos, "ctrl+k");
        CollectionAssert.DoesNotContain(combos, "ctrl+l");
        CollectionAssert.Contains(combos, "ctrl+b");
    }

    [TestMethod]
    public void BitRichTextEditorShouldKeepARemappedCtrlKOwnedWithLinksOff()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string>
            {
                ["Ctrl+K"] = "bold"
            });
        });

        var combos = (string[])SetupOption(LastSetupOptions(), "ShortcutKeys")!;

        CollectionAssert.Contains(combos, "ctrl+k");
    }


    // ---------------------------------------------------------------- bridge callbacks

    [TestMethod]
    public async Task BitRichTextEditorShouldRaiseChangeAndBindingOnContentChange()
    {
        SetupJsInterop();

        string? changed = null;
        string? bound = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<string?>(this, v => changed = v));
            parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, v => bound = v));
        });

        await component.InvokeAsync(() => component.Instance._OnContentChanged(
            "<p>typed</p>", Json(new BitRichTextEditorContentFacts(true, false, 5, 1))));

        Assert.AreEqual("<p>typed</p>", changed);
        Assert.AreEqual("<p>typed</p>", bound);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldShowTheCountsFromTheContentFacts()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
        });

        await component.InvokeAsync(() => component.Instance._OnFactsChanged(
            Json(new BitRichTextEditorContentFacts(true, false, 10, 2))));

        var footer = component.Find(".bit-rte-cnt").TextContent;
        StringAssert.Contains(footer, "2 words");
        StringAssert.Contains(footer, "10/10");
        // Reaching the cap is called out rather than silently swallowing further input.
        Assert.IsNotNull(component.Find(".bit-rte-cnt-over"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldCountOneWordInTheSingular()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
        });

        await component.InvokeAsync(() => component.Instance._OnFactsChanged(
            Json(new BitRichTextEditorContentFacts(true, false, 1, 1))));

        // Each count is a full template rather than a number glued to a word, so one word does not
        // read "1 words" - and a translator keeps control of the plural.
        var footer = component.Find(".bit-rte-cnt").TextContent;
        StringAssert.Contains(footer, "1 word ");
        StringAssert.Contains(footer, "1 char");
        Assert.IsFalse(footer.Contains("1 words"));
        Assert.IsFalse(footer.Contains("1 chars"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRaiseFocusAndBlur()
    {
        SetupJsInterop();

        var focused = false;
        var blurred = false;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnFocus, EventCallback.Factory.Create(this, () => focused = true));
            parameters.Add(p => p.OnBlur, EventCallback.Factory.Create(this, () => blurred = true));
        });

        await component.InvokeAsync(() => component.Instance._OnFocused());
        await component.InvokeAsync(() => component.Instance._OnBlurred());

        Assert.IsTrue(focused);
        Assert.IsTrue(blurred);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldSurfaceACommandFailureWithoutBridgeDetail()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await component.InvokeAsync(() => component.Instance._OnCommandError("bold", "NS_ERROR_FAILURE"));

        Assert.IsNotNull(error);
        Assert.AreEqual("command-failed", error!.Code);
        StringAssert.Contains(error.Message, "bold");
        Assert.IsFalse(error.Message.Contains("NS_ERROR_FAILURE"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldSurfaceClientErrors()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await component.InvokeAsync(() => component.Instance._OnClientError("file-too-large", "image-too-large", "Too big.", null));

        Assert.IsNotNull(error);
        Assert.AreEqual("file-too-large", error!.Code);
        Assert.AreEqual("Too big.", component.Find(".bit-rte-err").TextContent);
        Assert.AreEqual("alert", component.Find(".bit-rte-err").GetAttribute("role"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldTrackAnExternalFullScreenExit()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.FullScreen);
        });

        await component.InvokeAsync(() => component.Instance._OnFullScreenChanged(true));
        Assert.IsTrue(component.Find(".bit-rte").ClassList.Contains("bit-rte-fsc"));

        await component.InvokeAsync(() => component.Instance._OnFullScreenChanged(false));
        Assert.IsFalse(component.Find(".bit-rte").ClassList.Contains("bit-rte-fsc"));
    }


    // ---------------------------------------------------------------- imperative API

    [TestMethod]
    public async Task BitRichTextEditorShouldGetHtml()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        var html = await component.Instance.GetHtmlAsync();

        Assert.AreEqual("<p>html</p>", html);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldGetText()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        var text = await component.Instance.GetTextAsync();

        Assert.AreEqual("text", text);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldGetTheSelectedText()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        Assert.AreEqual("selected", await component.Instance.GetSelectedTextAsync());
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldExecuteCommand()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.Instance.ExecuteCommandAsync("bold");

        // Assert the exact forwarded command (Arguments: [editor, command, value]) so a wrong
        // command string can't slip through - merely verifying the invoke happened wouldn't.
        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.exec");
        Assert.AreEqual("bold", invocation.Arguments[1]);
    }

    [TestMethod]
    [DataRow(BitRichTextEditorCommand.Bold, "bold")]
    [DataRow(BitRichTextEditorCommand.StrikeThrough, "strikeThrough")]
    [DataRow(BitRichTextEditorCommand.InsertOrderedList, "insertOrderedList")]
    [DataRow(BitRichTextEditorCommand.JustifyFull, "justifyFull")]
    [DataRow(BitRichTextEditorCommand.InsertHorizontalRule, "insertHorizontalRule")]
    [DataRow(BitRichTextEditorCommand.Undo, "undo")]
    public async Task BitRichTextEditorShouldRunATypedCommandAsTheCommandOfItsName(BitRichTextEditorCommand command, string name)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(command));
        Assert.AreEqual(name, Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.exec").Arguments[1]);

        // The string overload takes the same name to the same command.
        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(name));
        Assert.AreEqual(2, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
        Assert.AreEqual(name, Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.exec"][1].Arguments[1]);
    }

    // A command that takes a value goes the way the toolbar's own control does, through the policy checks that come
    // with it, never straight to the engine.
    [TestMethod]
    [DataRow(BitRichTextEditorCommand.FormatBlock, "h2", "BitBlazorUI.RichTextEditor.execBlock", "h2")]
    [DataRow(BitRichTextEditorCommand.ForeColor, "#ff0000", "BitBlazorUI.RichTextEditor.applyColor", "fore")]
    [DataRow(BitRichTextEditorCommand.BackColor, "#ff0000", "BitBlazorUI.RichTextEditor.applyColor", "back")]
    [DataRow(BitRichTextEditorCommand.FontName, "Georgia", "BitBlazorUI.RichTextEditor.applyFont", "family")]
    [DataRow(BitRichTextEditorCommand.FontSize, "18px", "BitBlazorUI.RichTextEditor.applyFont", "size")]
    [DataRow(BitRichTextEditorCommand.CreateLink, "https://bitplatform.dev", "BitBlazorUI.RichTextEditor.createLink", "https://bitplatform.dev")]
    public async Task BitRichTextEditorShouldRunACommandWithAValueThroughItsControl(BitRichTextEditorCommand command, string value, string identifier, string first)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(command, value));

        var invocation = Context.JSInterop.VerifyInvoke(identifier);
        Assert.AreEqual(first, invocation.Arguments[1]);
        if (invocation.Arguments.Count > 2 && identifier != "BitBlazorUI.RichTextEditor.createLink") Assert.AreEqual(value, invocation.Arguments[2]);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
    }

    [TestMethod]
    [DataRow("insertParagraph")]
    [DataRow("selectAll")]
    [DataRow("insertHtml")]
    [DataRow("Bold")]
    [DataRow("")]
    public async Task BitRichTextEditorShouldRefuseACommandNameItDoesNotHave(string name)
    {
        SetupJsInterop();
        BitRichTextEditorError? error = null;

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync(name));

        Assert.AreEqual("command-failed", error?.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRefuseATypedCommandThatIsNoMember()
    {
        SetupJsInterop();
        BitRichTextEditorError? error = null;

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await component.InvokeAsync(() => component.Instance.ExecuteCommandAsync((BitRichTextEditorCommand)999));

        Assert.AreEqual("command-failed", error?.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
    }

    // Every command reaches a case of the script's engine (or, for undo and redo, its history), so none of them is
    // refused there as a name it does not know.
    [TestMethod]
    public void BitRichTextEditorShouldHaveAScriptCaseForEveryCommand()
    {
        var script = SourceFiles.Read("Bit.BlazorUI.Extras.Editors", "Components", "RichTextEditor", "BitRichTextEditor.ts");

        foreach (var command in Enum.GetValues<BitRichTextEditorCommand>())
        {
            var name = command.ToString();
            name = char.ToLowerInvariant(name[0]) + name[1..];
            var handled = script.Contains($"case '{name}':", StringComparison.Ordinal)
                || script.Contains($"command === '{name}'", StringComparison.Ordinal);
            Assert.IsTrue(handled, $"BitRichTextEditor.ts has no case for '{name}'.");
        }
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldInsertTextAndHtml()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance.InsertTextAsync("hello"));
        await component.InvokeAsync(() => component.Instance.InsertHtmlAsync("<b>hi</b>"));

        Assert.AreEqual("hello", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertText").Arguments[1]);
        Assert.AreEqual("<b>hi</b>", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertHtml").Arguments[1]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldUndoRedoAndSelectAll()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.InvokeAsync(() => component.Instance.UndoAsync());
        await component.InvokeAsync(() => component.Instance.RedoAsync());
        await component.InvokeAsync(() => component.Instance.SelectAllAsync().AsTask());

        var commands = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.exec"]
            .Select(i => i.Arguments[1]).ToArray();
        CollectionAssert.AreEqual(new object[] { "undo", "redo" }, commands);
        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.selectAll");
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldFollowItsHistoryInCanUndoCanRedoAndTheButtons()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();
        var undo = () => ButtonByLabel(component, "Undo");
        var redo = () => ButtonByLabel(component, "Redo");

        // Nothing to undo until the bridge says so, and both buttons say it the way every disabled control does.
        Assert.IsFalse(component.Instance.CanUndo);
        Assert.IsFalse(component.Instance.CanRedo);
        Assert.IsTrue(undo().HasAttribute("disabled"));
        Assert.AreEqual("true", undo().GetAttribute("aria-disabled"));
        Assert.IsTrue(redo().HasAttribute("disabled"));

        await component.InvokeAsync(() => component.Instance._OnHistoryChanged(true, false));
        Assert.IsTrue(component.Instance.CanUndo);
        Assert.IsFalse(component.Instance.CanRedo);
        Assert.IsFalse(undo().HasAttribute("disabled"));
        Assert.IsNull(undo().GetAttribute("aria-disabled"));
        Assert.IsTrue(redo().HasAttribute("disabled"));

        await component.InvokeAsync(() => component.Instance._OnHistoryChanged(false, true));
        Assert.IsTrue(undo().HasAttribute("disabled"));
        Assert.IsFalse(redo().HasAttribute("disabled"));

        // A read-only editor offers neither, whatever the history holds.
        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));
        Assert.IsTrue(component.Instance.CanRedo);
        Assert.IsTrue(redo().HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldSetAndClearHtmlThroughTheApi()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("<p>clean</p>");

        string? bound = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, v => bound = v));
        });

        await component.InvokeAsync(() => component.Instance.SetHtmlAsync("<p>dirty</p>"));

        // SetHtmlAsync must route through the sanitizer and publish the cleaned markup, not the
        // markup it was handed.
        Assert.AreEqual("<p>clean</p>", bound);
        Assert.AreEqual("<p>clean</p>", Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.setHtml"].Last().Arguments[1]);

        await component.InvokeAsync(() => component.Instance.ClearAsync());
        Assert.AreEqual("", bound);
    }

    [TestMethod]
    public void BitRichTextEditorShouldSetupOnFirstRender()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.initialize");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.enableToolbarRoving");
    }

    [TestMethod]
    public void BitRichTextEditorShouldFocusOnFirstRenderWhenAutoFocusIsSet()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, true);
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.focus");
    }

    [TestMethod]
    public void BitRichTextEditorShouldNotFocusOnFirstRenderByDefault()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>();

        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.focus"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldDisposeJsInterop()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        await component.Instance.DisposeAsync();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.dispose");
    }

    [TestMethod]
    public async Task BitRichTextEditorDisposeShouldKeepItsDotNetReferenceUntilTheScriptIsDisposed()
    {
        SetupJsInterop();

        // The script answers later, the way it does in a browser: until its listeners are off an edit still calls back
        // through the reference the editor was set up with.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.dispose", _ => true);

        var component = RenderComponent<BitRichTextEditor>();

        var initialize = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.RichTextEditor.initialize");
        var reference = (DotNetObjectReference<BitRichTextEditor>)initialize.Arguments[1]!;
        var editor = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, dispose.Invocations);
        Assert.AreSame(editor, reference.Value);

        dispose.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldIgnoreWhatItsBridgeSendsWhileItIsBeingDisposed()
    {
        SetupJsInterop();

        // A blur in the round trip of the disposal flushes the pending notify and then reports itself, both through
        // the reference that is alive until the bridge is disposed - for an editor that is going away and has already
        // let go of its form.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.RichTextEditor.dispose", _ => true);
        string? changed = null;
        string? bound = null;
        var blurred = false;

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create<string?>(this, v => changed = v));
            parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, v => bound = v));
            parameters.Add(p => p.OnBlur, EventCallback.Factory.Create(this, () => blurred = true));
        });

        var editor = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        await component.InvokeAsync(() => editor._OnContentChanged("<p>typed</p>", Json(new BitRichTextEditorContentFacts(true, false, 5, 1))));
        await component.InvokeAsync(() => editor._OnBlurred());

        dispose.SetVoidResult();
        await disposal;

        Assert.IsNull(changed);
        Assert.IsNull(bound);
        Assert.IsFalse(blurred);
    }


    // ---------------------------------------------------------------- options plumbing

    [TestMethod]
    public void BitRichTextEditorShouldSendTheBridgeOptions()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceMs, 500);
            parameters.Add(p => p.MaxLength, 42);
            parameters.Add(p => p.PasteAsPlainText, true);
            parameters.Add(p => p.AutoLink, false);
        });

        var options = LastSetupOptions();
        Assert.AreEqual(500, SetupOption(options, "Debounce"));
        Assert.AreEqual(42, SetupOption(options, "MaxLength"));
        Assert.AreEqual(true, SetupOption(options, "PlainTextPaste"));
        Assert.AreEqual(false, SetupOption(options, "AutoLink"));
        // The selection rectangle is a layout read on every selection change, so the bridge is told
        // whether anything needs it.
        Assert.AreEqual(false, SetupOption(options, "QuickToolbar"));
        Assert.AreEqual(false, SetupOption(options, "HasUpload"));
        Assert.IsNull(SetupOption(options, "Policy"));
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, 0)]
    [DataRow(250, 250)]
    public void BitRichTextEditorShouldClampANegativeDebounce(int given, int expected)
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceMs, given);
        });

        // A negative interval is meaningless to the bridge timer, so it is normalized rather than
        // being forwarded as-is.
        Assert.AreEqual(expected, SetupOption(LastSetupOptions(), "Debounce"));
    }

    [TestMethod]
    [DataRow(-5)]
    [DataRow(-1)]
    public void BitRichTextEditorShouldRejectANegativeMaxLength(int given)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.MaxLength, given);
            parameters.Add(p => p.ShowCount, true);
        });

        Assert.IsNull(component.Instance.MaxLength);
        Assert.IsNull(SetupOption(LastSetupOptions(), "MaxLength"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldPushChangedOptionsToTheBridge()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceMs, 200);
        });

        var before = InvokeCount("BitBlazorUI.RichTextEditor.updateOptions");

        // Re-rendering with the same values must not talk to the bridge again...
        component.Render(parameters => parameters.Add(p => p.DebounceMs, 200));
        var unchanged = InvokeCount("BitBlazorUI.RichTextEditor.updateOptions");
        Assert.AreEqual(before, unchanged);

        // ...but a real change must.
        component.Render(parameters => parameters.Add(p => p.DebounceMs, 800));
        Assert.IsTrue(Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.updateOptions"].Count > unchanged);
    }


    // ---------------------------------------------------------------- sanitization

    [TestMethod]
    public void BitRichTextEditorShouldInvokeSanitizeBridgeWhenPolicyIsSet()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("<p>clean</p>");

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.SanitizationPolicy, BitRichTextEditorSanitizationPolicy.Default);
        });

        // Capture how many times the sanitize bridge was invoked during setup so the assertion
        // below proves the *update* path invokes it again, not an earlier render.
        var before = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.sanitizeHtml"].Count;

        // A value change after initialization routes through the sanitization bridge.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, "<p><script>alert(1)</script>dirty</p>");
        });

        var after = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.sanitizeHtml"].Count;
        Assert.IsTrue(after > before, "The Value update should route through the sanitize bridge.");
    }

    [TestMethod]
    public void BitRichTextEditorShouldInvokeSanitizeBridgeWhenPolicyIsNull()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("<p>clean</p>");

        // No SanitizationPolicy is set, so the component relies on the bridge's secure default
        // allowlist; non-empty Value updates must still route through the sanitize bridge.
        var component = RenderComponent<BitRichTextEditor>();

        var before = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.sanitizeHtml"].Count;

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, "<p><script>alert(1)</script>dirty</p>");
        });

        var after = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.sanitizeHtml"].Count;
        Assert.IsTrue(after > before, "The Value update should route through the sanitize bridge even without an explicit policy.");
    }

    [TestMethod]
    public void BitRichTextEditorShouldWriteTheSanitizedValueBackToTheBinding()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("<p>clean</p>");

        string? bound = null;
        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Value, "<p><script>alert(1)</script>clean</p>");
            parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, v => bound = v));
        });

        // The bound value must never keep markup the editor refused to render.
        Assert.AreEqual("<p>clean</p>", bound);
    }

    [TestMethod]
    public void BitRichTextEditorShouldRecleanTheContentWhenThePolicyTightens()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("<p>clean</p>");

        var component = RenderComponent<BitRichTextEditor>();
        var before = Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.sanitizeHtml"].Count;

        component.Render(parameters =>
        {
            parameters.Add(p => p.SanitizationPolicy, new BitRichTextEditorSanitizationPolicy
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "p" },
                AllowedAttributes = new Dictionary<string, ISet<string>>(StringComparer.OrdinalIgnoreCase),
                AllowedUriSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "https" }
            });
        });

        // A tightened allowlist has to clean what is already loaded, not just future input.
        Assert.IsTrue(Context.JSInterop.Invocations["BitBlazorUI.RichTextEditor.sanitizeHtml"].Count > before);
        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.updateOptions");
    }

    [TestMethod]
    public void BitRichTextEditorShouldKeepAValueItCannotSanitizeOutOfTheEditorWithoutFailingTheParameterPass()
    {
        SetupJsInterop();

        // The generated SetParametersAsync awaits the Value hook, so a bridge that is gone - the circuit, the interop
        // itself, a call that timed out, a runtime disposed first - would otherwise fail the whole parameter pass of
        // the page.
        foreach (var exception in new Exception[]
                 {
                     new JSDisconnectedException("circuit gone"),
                     new JSException("interop unavailable"),
                     new TaskCanceledException("interop call timed out"),
                     new ObjectDisposedException("JSRuntime")
                 })
        {
            Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetException(exception);

            string? bound = null;
            var component = RenderComponent<BitRichTextEditor>(parameters =>
            {
                parameters.Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, v => bound = v));
            });
            var pushed = InvokeCount("BitBlazorUI.RichTextEditor.setHtml");

            component.Render(parameters => parameters.Add(p => p.Value, "<p><script>alert(1)</script>dirty</p>"));

            // Nothing unsanitized reaches the editor or the binding: the editor keeps its content and the page its value.
            Assert.AreEqual(pushed, InvokeCount("BitBlazorUI.RichTextEditor.setHtml"), exception.GetType().Name);
            Assert.IsNull(bound, exception.GetType().Name);
            Assert.AreEqual("<p><script>alert(1)</script>dirty</p>", component.Instance.Value, exception.GetType().Name);
        }
    }

    [TestMethod]
    public void BitRichTextEditorShouldSendTheLowercasedPolicyToTheBridge()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("");

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.SanitizationPolicy, new BitRichTextEditorSanitizationPolicy
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "P", "STRONG" },
                AllowedAttributes = new Dictionary<string, ISet<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["A"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "HREF" }
                },
                AllowedUriSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "HTTPS" }
            });
        });

        // The bridge compares lowercase names, so the payload is normalized on the way out.
        var policy = SetupOption(LastSetupOptions(), "Policy")!;
        CollectionAssert.AreEqual(new[] { "p", "strong" }, (string[])SetupOption(policy, "AllowedTags")!);
        CollectionAssert.AreEqual(new[] { "https" }, (string[])SetupOption(policy, "AllowedUriSchemes")!);
        var attributes = (Dictionary<string, string[]>)SetupOption(policy, "AllowedAttributes")!;
        CollectionAssert.AreEqual(new[] { "href" }, attributes["a"]);
    }

    [TestMethod]
    public void BitRichTextEditorDefaultPolicyShouldKeepTheFormattingItProduces()
    {
        var policy = BitRichTextEditorSanitizationPolicy.Default;

        // Alignment, indentation, colors and font sizes are all emitted as style/align attributes
        // by the formatting commands; dropping them would show formatting the saved value lacks.
        Assert.IsTrue(policy.AllowedAttributes["*"].Contains("style"));
        Assert.IsTrue(policy.AllowedAttributes["*"].Contains("align"));
        // Column resizing writes a width attribute onto the cell.
        Assert.IsTrue(policy.AllowedAttributes["td"].Contains("width"));
        // Checklists are plain list items carrying their state in data-checked.
        Assert.IsTrue(policy.AllowedAttributes["li"].Contains("data-checked"));
        // Media embeds are on by default; the sanitize pass pairs the tag with a host allowlist,
        // so an iframe only survives when it points at an approved embed host over https.
        Assert.IsTrue(policy.AllowedTags.Contains("iframe"));
        Assert.IsTrue(policy.AllowedAttributes["iframe"].Contains("allowfullscreen"));
        Assert.IsNotNull(policy.AllowedIframeHosts);
        CollectionAssert.Contains(policy.AllowedIframeHosts!.ToArray(), "www.youtube-nocookie.com");
        CollectionAssert.Contains(policy.AllowedIframeHosts!.ToArray(), "player.vimeo.com");
    }

    [TestMethod]
    public void BitRichTextEditorShouldLeaveTheEmbedHostsToTheBridgeWhenAPolicyNamesNone()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("");

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.SanitizationPolicy, new BitRichTextEditorSanitizationPolicy
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "p", "iframe" },
                AllowedAttributes = new Dictionary<string, ISet<string>>(StringComparer.OrdinalIgnoreCase),
                AllowedUriSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "https" }
            });
        });

        // A policy that lists the iframe tag without saying where from sends no host list, which is
        // what makes the bridge fall back to its built-in approved embed hosts rather than framing
        // anything the scheme allowlist happens to accept.
        var policy = SetupOption(LastSetupOptions(), "Policy")!;
        Assert.IsNull(SetupOption(policy, "AllowedIframeHosts"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldSendTheLowercasedEmbedHosts()
    {
        SetupJsInterop();
        Context.JSInterop.Setup<string>("BitBlazorUI.RichTextEditor.sanitizeHtml", _ => true).SetResult("");

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.SanitizationPolicy, new BitRichTextEditorSanitizationPolicy
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "p", "iframe" },
                AllowedAttributes = new Dictionary<string, ISet<string>>(StringComparer.OrdinalIgnoreCase),
                AllowedUriSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "https" },
                AllowedIframeHosts = ["Player.Vimeo.COM", "maps.example.com"]
            });
        });

        var policy = SetupOption(LastSetupOptions(), "Policy")!;
        CollectionAssert.AreEqual(new[] { "player.vimeo.com", "maps.example.com" },
            (string[])SetupOption(policy, "AllowedIframeHosts")!);
    }

    [TestMethod]
    public void BitRichTextEditorDefaultPolicyShouldBeAFreshInstanceEachTime()
    {
        var first = BitRichTextEditorSanitizationPolicy.Default;
        first.AllowedTags.Add("marquee");

        // Callers are told they may mutate the default; that must not leak into the next editor.
        Assert.IsFalse(BitRichTextEditorSanitizationPolicy.Default.AllowedTags.Contains("marquee"));
    }


    // ---------------------------------------------------------------- content facts

    [TestMethod]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, true, false)]
    public void BitRichTextEditorContentFactsShouldClassifyEmptiness(bool hasText, bool hasEmbedded, bool expectedEmpty)
    {
        // An image-only or table-only document is not empty even though it has no text.
        var facts = new BitRichTextEditorContentFacts(hasText, hasEmbedded, 0, 0);

        Assert.AreEqual(expectedEmpty, facts.IsEmpty);
    }


    // ---------------------------------------------------------------- selection toolbar

    [TestMethod]
    public void BitRichTextEditorShouldNotShowTheQuickToolbarByDefault()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { HasSelection = true })).Wait();

        Assert.AreEqual(0, component.FindAll(".bit-rte-quick").Count);
    }

    [TestMethod]
    public void BitRichTextEditorShouldShowTheQuickToolbarOnlyWhileSomethingIsSelected()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowQuickToolbar, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-rte-quick").Count);

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { HasSelection = true, SelectionTop = 120, SelectionLeft = 40, SelectionHeight = 18 })).Wait();

        var bar = component.Find(".bit-rte-quick");
        Assert.AreEqual("toolbar", bar.GetAttribute("role"));

        // It is anchored above the selection and formatted with an invariant decimal separator, so
        // the declaration is not dropped under a comma-decimal culture.
        StringAssert.Contains(bar.GetAttribute("style"), "top:76px");
        StringAssert.Contains(bar.GetAttribute("style"), "left:40px");

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState())).Wait();
        Assert.AreEqual(0, component.FindAll(".bit-rte-quick").Count);
    }

    [TestMethod]
    public void BitRichTextEditorShouldFlipTheQuickToolbarBelowASelectionNearTheTop()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowQuickToolbar, true);
        });

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { HasSelection = true, SelectionTop = 4, SelectionHeight = 20 })).Wait();

        // Placing it above would put the bar off the top of the component, so it goes below instead.
        StringAssert.Contains(component.Find(".bit-rte-quick").GetAttribute("style"), "top:32px");
    }

    [TestMethod]
    public void BitRichTextEditorShouldHideTheQuickToolbarWhileReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowQuickToolbar, true);
            parameters.Add(p => p.ReadOnly, true);
        });

        component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { HasSelection = true })).Wait();

        Assert.AreEqual(0, component.FindAll(".bit-rte-quick").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorQuickToolbarShouldRunTheCommand()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowQuickToolbar, true);
            parameters.Add(p => p.ShowToolbar, false);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { HasSelection = true }));

        await component.Find(".bit-rte-quick button[aria-label='Bold']").ClickAsync(new());

        Assert.AreEqual("bold", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.exec").Arguments[1]);
    }


    // ---------------------------------------------------------------- image alignment

    [TestMethod]
    public void BitRichTextEditorShouldDisableImageAlignmentWithoutASelectedImage()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        Assert.IsTrue(ButtonByLabel(component, "Float image left").HasAttribute("disabled"));
        Assert.IsTrue(ButtonByLabel(component, "Center image").HasAttribute("disabled"));
        Assert.IsTrue(ButtonByLabel(component, "Float image right").HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldAlignTheSelectedImage()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { ImageSelected = true }));

        await ButtonByLabel(component, "Float image right").ClickAsync(new());

        Assert.AreEqual("right", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.alignImage").Arguments[1]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldClearTheAlignmentWhenTheActiveOneIsClickedAgain()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { ImageSelected = true, ImageAlign = "center" }));

        Assert.AreEqual("true", ButtonByLabel(component, "Center image").GetAttribute("aria-pressed"));

        await ButtonByLabel(component, "Center image").ClickAsync(new());

        // Clicking the active alignment puts the image back inline rather than reapplying it.
        Assert.AreEqual("none", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.alignImage").Arguments[1]);
    }


    // ---------------------------------------------------------------- mentions

    private static Func<string, Task<IReadOnlyList<BitRichTextEditorMention>>> People(params string[] names)
        => term => Task.FromResult<IReadOnlyList<BitRichTextEditorMention>>(
            names.Where(n => string.IsNullOrEmpty(term) || n.Contains(term, StringComparison.OrdinalIgnoreCase))
                 .Select((n, i) => new BitRichTextEditorMention(i.ToString(), n))
                 .ToArray());

    [TestMethod]
    public void BitRichTextEditorShouldOnlyWatchForMentionsWhenALookupIsSupplied()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>();
        Assert.AreEqual(false, SetupOption(LastSetupOptions(), "Mentions"));

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, People("Ada"));
        });
        Assert.AreEqual(true, SetupOption(LastSetupOptions(), "Mentions"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldOpenTheMentionMenuAndFilterIt()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, People("Ada Lovelace", "Alan Turing", "Grace Hopper"));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());

        Assert.AreEqual(3, component.FindAll(".bit-rte-mention-menu .bit-rte-slash-item").Count);

        await component.Find(".bit-rte-mention-menu input").InputAsync(new() { Value = "grace" });

        var items = component.FindAll(".bit-rte-mention-menu .bit-rte-slash-item");
        Assert.AreEqual(1, items.Count);
        StringAssert.Contains(items[0].TextContent, "Grace Hopper");
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldInsertThePickedMention()
    {
        SetupJsInterop();

        BitRichTextEditorMention? picked = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, People("Ada Lovelace"));
            parameters.Add(p => p.OnMentionSelected, EventCallback.Factory.Create<BitRichTextEditorMention>(this, m => picked = m));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());
        await component.Find(".bit-rte-mention-menu .bit-rte-slash-item").ClickAsync(new());

        var html = (string)Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.applyMention").Arguments[1]!;
        // The id has to reach the markup, or the host cannot resolve the mention when reading back.
        StringAssert.Contains(html, "data-mention-id=\"0\"");
        StringAssert.Contains(html, "@Ada Lovelace");
        Assert.IsNotNull(picked);
        Assert.AreEqual("Ada Lovelace", picked!.Display);
        // The menu closes once a mention is picked.
        Assert.AreEqual(0, component.FindAll(".bit-rte-mention-menu").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldEscapeMentionMarkup()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, new Func<string, Task<IReadOnlyList<BitRichTextEditorMention>>>(
                _ => Task.FromResult<IReadOnlyList<BitRichTextEditorMention>>(
                    [new BitRichTextEditorMention("\" onerror=\"x", "<script>alert(1)</script>")])));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());
        await component.Find(".bit-rte-mention-menu .bit-rte-slash-item").ClickAsync(new());

        var html = (string)Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.applyMention").Arguments[1]!;
        // Host-supplied text is data, so neither the id nor the display name may break out of the
        // attribute or the element they are written into.
        Assert.IsFalse(html.Contains("<script>"));
        Assert.IsFalse(html.Contains("onerror=\"x"));
        StringAssert.Contains(html, "&lt;script&gt;");
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNavigateTheMentionMenuWithTheKeyboard()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, People("Ada", "Alan", "Grace"));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());

        await component.Find(".bit-rte-mention-menu input").KeyDownAsync(Key.Down);
        Assert.AreEqual("true", component.FindAll(".bit-rte-mention-menu .bit-rte-slash-item")[1].GetAttribute("aria-selected"));

        await component.Find(".bit-rte-mention-menu input").KeyDownAsync(Key.Enter);
        Assert.AreEqual(0, component.FindAll(".bit-rte-mention-menu").Count);
        Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.applyMention");
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldCloseTheMentionMenuOnEscape()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, People("Ada"));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());
        await component.Find(".bit-rte-mention-menu input").KeyDownAsync(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-rte-mention-menu").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorMentionMenuShouldClaimTheEscapeThatDismissesIt()
    {
        SetupJsInterop();

        // The search box carries data-bit-esc (Utils.claimEscape) while the suggestions are open, so a dialog around
        // the editor stays open on the press that dismisses them.
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnMentionSearch, People("Ada"));
        });

        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());

        var input = component.Find(".bit-rte-mention-menu input");
        Assert.AreEqual("claim", input.GetAttribute("data-bit-esc"));

        await input.KeyDownAsync(Key.Escape);

        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldReportAFailingMentionLookup()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
            parameters.Add(p => p.OnMentionSearch, new Func<string, Task<IReadOnlyList<BitRichTextEditorMention>>>(
                _ => throw new InvalidOperationException("directory offline")));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());

        Assert.IsNotNull(error);
        Assert.AreEqual("mention-search-failed", error!.Code);
        Assert.IsFalse(error.Message.Contains("directory offline"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNotOpenTheMentionMenuWhileReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.OnMentionSearch, People("Ada"));
        });

        await component.InvokeAsync(() => component.Instance._OnMentionTrigger());

        Assert.AreEqual(0, component.FindAll(".bit-rte-mention-menu").Count);
    }

    [TestMethod]
    public void BitRichTextEditorDefaultPolicyShouldKeepAMentionIntact()
    {
        var policy = BitRichTextEditorSanitizationPolicy.Default;

        // A mention is a span carrying the host's id; dropping the attribute would turn a saved
        // mention back into plain text on reload.
        Assert.IsTrue(policy.AllowedAttributes["span"].Contains("data-mention-id"));
        Assert.IsTrue(policy.AllowedAttributes["*"].Contains("class"));
    }


    // ---------------------------------------------------------------- localization

    [TestMethod]
    public void BitRichTextEditorShouldUseTheLocalizerForLabels()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
            parameters.Add(p => p.Localizer, new TestLocalizer(new() { ["bold-label"] = "Gras", ["toolbar"] = "Mise en forme" }));
        });

        Assert.AreEqual("Mise en forme", component.Find(".bit-rte-tlb").GetAttribute("aria-label"));
        Assert.IsNotNull(component.Find("button[aria-label='Gras']"));
        // A key the localizer does not know falls back to the built-in English text.
        Assert.IsNotNull(component.Find("button[aria-label='Italic']"));
    }

    // ---------------------------------------------------------------- panels

    [TestMethod]
    public async Task BitRichTextEditorShouldPrefillWhetherAnExistingLinkOpensInANewTab()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { InLink = true, LinkHref = "https://example.com", LinkNewTab = true }));

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());

        // Opening the panel on a new-tab link must show it as such; otherwise pressing Apply after
        // editing the URL would silently drop the target the author chose.
        Assert.IsTrue(component.Find(".bit-rte-bar input[type=checkbox]").HasAttribute("checked"));

        await ButtonByText(component, ".bit-rte-bar button", "Apply").ClickAsync(new());
        Assert.AreEqual(true, Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.updateLink").Arguments[2]);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldNotPrefillTheNewTabStateOfASameTabLink()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { InLink = true, LinkHref = "https://example.com" }));

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());

        Assert.IsFalse(component.Find(".bit-rte-bar input[type=checkbox]").HasAttribute("checked"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldCloseTheFindPanelWhenAnotherToolOpens()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find | BitRichTextEditorToolbar.Link);
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.Find(".bit-rte-bar input[type=text]").InputAsync(new() { Value = "fox" });
        var clearedBefore = InvokeCount("BitBlazorUI.RichTextEditor.clearFind");

        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());

        // The panels share one strip under the toolbar, so opening another tool closes find - and
        // closing it has to take its highlight markup out of the content with it.
        Assert.AreEqual(0, component.FindAll("input[aria-label='Replace with']").Count);
        Assert.IsNotNull(component.Find(".bit-rte-bar input[type=url]"));
        Assert.IsTrue(InvokeCount("BitBlazorUI.RichTextEditor.clearFind") > clearedBefore);
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldCloseTheOtherPanelsWhenFindOpens()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find | BitRichTextEditorToolbar.Image);
        });

        await ButtonByLabel(component, "Insert image").ClickAsync(new());
        await ButtonByLabel(component, "Find and replace").ClickAsync(new());

        Assert.AreEqual(0, component.FindAll("input[aria-label='Image URL']").Count);
        Assert.IsNotNull(component.Find("input[aria-label='Find']"));
    }


    [TestMethod]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void BitRichTextEditorShouldDisableTheSourceViewToggleWhenLocked(bool readOnly, bool isEnabled)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Source);
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        // Both ways of locking the editor keep source view out of reach, so the button must look
        // the way it behaves rather than being enabled for a toggle that refuses to run.
        Assert.IsTrue(ButtonByLabel(component, "HTML source view").HasAttribute("disabled"));
    }


    [TestMethod]
    public async Task BitRichTextEditorSourceViewShouldBeBoundToTheBrowsersText()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Source);
        });

        await ButtonByLabel(component, "HTML source view").ClickAsync(new());

        component.AssertBoundToTheBrowsersText(Renderer, "bit-rte-src");
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldCloseTheOpenPanelsWhenSourceViewOpens()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Find | BitRichTextEditorToolbar.Source);
        });

        await ButtonByLabel(component, "Find and replace").ClickAsync(new());
        await component.Find("input[aria-label='Find']").InputAsync(new() { Value = "fox" });

        await ButtonByLabel(component, "HTML source view").ClickAsync(new());
        Assert.IsNotNull(component.Find("textarea.bit-rte-src"));

        // Coming back must not restore a panel still holding the previous search and its
        // highlights: the panels belong to the rendered view, so entering source view closes them.
        await ButtonByLabel(component, "HTML source view").ClickAsync(new());
        Assert.AreEqual(0, component.FindAll("input[aria-label='Find']").Count);
        Assert.IsTrue(InvokeCount("BitBlazorUI.RichTextEditor.clearFind") > 0);
    }


    // ---------------------------------------------------------------- accessibility

    [TestMethod]
    public void BitRichTextEditorShouldGiveAReadOnlySurfaceATabStop()
    {
        SetupJsInterop();

        // An editable surface is focusable through contenteditable itself...
        var editable = RenderComponent<BitRichTextEditor>();
        Assert.IsFalse(editable.Find(".bit-rte-edt").HasAttribute("tabindex"));

        // ...but a read-only one is a plain div, so without a tab stop its content could not be
        // reached, scrolled or read out from the keyboard at all.
        var readOnly = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });
        Assert.AreEqual("0", readOnly.Find(".bit-rte-edt").GetAttribute("tabindex"));

        // A disabled component takes no focus at all.
        var disabled = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });
        Assert.IsFalse(disabled.Find(".bit-rte-edt").HasAttribute("tabindex"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldExposeThePlaceholderToAssistiveTechnology()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Placeholder, "Write something...");
        });

        // The placeholder is drawn by CSS from data-placeholder, which a screen reader never sees.
        var editor = component.Find(".bit-rte-edt");
        Assert.AreEqual("Write something...", editor.GetAttribute("data-placeholder"));
        Assert.AreEqual("Write something...", editor.GetAttribute("aria-placeholder"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldAnnounceTheShortcutOfAToolbarButton()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline | BitRichTextEditorToolbar.History);
        });

        Assert.AreEqual("Control+B", ButtonByLabel(component, "Bold").GetAttribute("aria-keyshortcuts"));
        Assert.AreEqual("Control+Shift+X", ButtonByLabel(component, "Strikethrough").GetAttribute("aria-keyshortcuts"));
        Assert.AreEqual("Control+Z", ButtonByLabel(component, "Undo").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void BitRichTextEditorShouldAnnounceTheCustomShortcutInsteadOfTheDefault()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Inline);
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string>
            {
                ["ctrl+shift+b"] = "bold",
                ["ctrl+i"] = "underline"
            });
        });

        // What is announced has to be what actually runs the command...
        Assert.AreEqual("Control+Shift+B", ButtonByLabel(component, "Bold").GetAttribute("aria-keyshortcuts"));
        // ...and a default whose key the host has taken over for something else announces nothing.
        Assert.IsFalse(ButtonByLabel(component, "Italic").HasAttribute("aria-keyshortcuts"));
        Assert.AreEqual("Control+I", ButtonByLabel(component, "Underline").GetAttribute("aria-keyshortcuts"));
    }


    // ---------------------------------------------------------------- block-format shortcuts

    [TestMethod]
    public async Task BitRichTextEditorShouldRunABlockFormatShortcut()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string> { ["ctrl+alt+1"] = "h1" });
        });

        var handled = await component.InvokeAsync(() => component.Instance._OnShortcut("1", true, false, true));

        // A block name is a paragraph format, so it runs through the block path rather than being
        // rejected as an unknown editing command.
        Assert.IsTrue(handled);
        Assert.AreEqual("h1", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.execBlock").Arguments[1]);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.exec"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldToggleABlockFormatShortcutBackToAParagraph()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string> { ["ctrl+alt+1"] = "h1" });
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { Block = "h1" }));

        await component.InvokeAsync(() => component.Instance._OnShortcut("1", true, false, true));

        // Pressing the chord on the block it already produces goes back to a normal paragraph,
        // exactly as the toolbar's own block buttons do.
        Assert.AreEqual("p", Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.execBlock").Arguments[1]);
    }

    [TestMethod]
    public void BitRichTextEditorShouldAdvertiseABlockShortcutAsOwned()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.KeyboardShortcuts, new Dictionary<string, string>
            {
                ["ctrl+alt+1"] = "h1",
                ["ctrl+alt+0"] = "p"
            });
        });

        var combos = (string[])SetupOption(LastSetupOptions(), "ShortcutKeys")!;

        CollectionAssert.Contains(combos, "ctrl+alt+1");
        CollectionAssert.Contains(combos, "ctrl+alt+0");
    }


    // ---------------------------------------------------------------- editing a selected image

    [TestMethod]
    public async Task BitRichTextEditorShouldEditTheSelectedImageInsteadOfInsertingANewOne()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState
        {
            ImageSelected = true,
            ImageSrc = "https://example.com/photo.png",
            ImageAlt = "A photo"
        }));

        await ButtonByLabel(component, "Edit image").ClickAsync(new());

        // The panel opens on the selected image, showing what it already carries - which is what
        // makes alternative text fixable after the image was inserted without any.
        Assert.AreEqual("https://example.com/photo.png", component.Find("input[aria-label='Image URL']").GetAttribute("value"));
        Assert.AreEqual("A photo", component.Find("input[aria-label='Alternative text']").GetAttribute("value"));

        await component.Find("input[aria-label='Alternative text']").InputAsync(new() { Value = "A better description" });
        await ButtonByText(component, ".bit-rte-bar button", "Update").ClickAsync(new());

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.updateImage");
        Assert.AreEqual("https://example.com/photo.png", invocation.Arguments[1]);
        Assert.AreEqual("A better description", invocation.Arguments[2]);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.insertImageUrl"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldStillInsertAnImageWithNothingSelected()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
        });

        await ButtonByLabel(component, "Insert image").ClickAsync(new());
        Assert.AreEqual("", component.Find("input[aria-label='Image URL']").GetAttribute("value"));

        await component.Find("input[aria-label='Image URL']").InputAsync(new() { Value = "https://example.com/new.png" });
        await ButtonByText(component, ".bit-rte-bar button", "Insert").ClickAsync(new());

        Assert.AreEqual("https://example.com/new.png",
            Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.insertImageUrl").Arguments[1]);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.updateImage"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldRejectAnInvalidUrlWhenEditingAnImage()
    {
        SetupJsInterop();

        BitRichTextEditorError? error = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Image);
            parameters.Add(p => p.OnError, EventCallback.Factory.Create<BitRichTextEditorError>(this, e => error = e));
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState
        {
            ImageSelected = true,
            ImageSrc = "https://example.com/photo.png",
            ImageAlt = ""
        }));

        await ButtonByLabel(component, "Edit image").ClickAsync(new());
        await component.Find("input[aria-label='Image URL']").InputAsync(new() { Value = "javascript:alert(1)" });
        await ButtonByText(component, ".bit-rte-bar button", "Update").ClickAsync(new());

        // Editing an image runs through the same URL validation as inserting one.
        Assert.IsNotNull(error);
        Assert.AreEqual("invalid-url", error!.Code);
        Assert.AreEqual(0, InvokeCount("BitBlazorUI.RichTextEditor.updateImage"));
    }


    // ---------------------------------------------------------------- color

    [TestMethod]
    [DataRow("Remove text color", "fore")]
    [DataRow("Remove highlight", "back")]
    public async Task BitRichTextEditorShouldClearTheColorOfTheSelection(string label, string kind)
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Color);
        });

        await ButtonByLabel(component, label).ClickAsync(new());

        // Taking a color back off is its own operation: "clear formatting" would remove the bold
        // and the links along with it.
        Assert.AreEqual(kind, Context.JSInterop.VerifyInvoke("BitBlazorUI.RichTextEditor.clearColor").Arguments[1]);
    }

    [TestMethod]
    public void BitRichTextEditorShouldDisableTheColorControlsWhileReadOnly()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Color);
            parameters.Add(p => p.ReadOnly, true);
        });

        Assert.IsTrue(ButtonByLabel(component, "Remove text color").HasAttribute("disabled"));
        Assert.IsTrue(ButtonByLabel(component, "Remove highlight").HasAttribute("disabled"));
        Assert.IsTrue(component.Find("input[aria-label='Text color']").HasAttribute("disabled"));
    }


    // ---------------------------------------------------------------- selection events

    [TestMethod]
    public async Task BitRichTextEditorShouldReportSelectionChangesToTheHost()
    {
        SetupJsInterop();

        BitRichTextEditorSelectionState? reported = null;
        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.OnSelectionChange,
                EventCallback.Factory.Create<BitRichTextEditorSelectionState>(this, s => reported = s));
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(
            new BitRichTextEditorSelectionState { Bold = true, Block = "h2", InLink = true, LinkHref = "https://example.com" }));

        // The host gets the same snapshot the toolbar highlights itself from, so it can drive its
        // own chrome from the caret without reaching into the browser.
        Assert.IsNotNull(reported);
        Assert.IsTrue(reported!.Bold);
        Assert.AreEqual("h2", reported.Block);
        Assert.IsTrue(reported.InLink);
        Assert.AreEqual("https://example.com", reported.LinkHref);
    }


    // ---------------------------------------------------------------- content facts

    [TestMethod]
    public async Task BitRichTextEditorShouldExposeTheContentFactsAsProperties()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>();

        // Before anything is typed the editor reads as empty rather than as unknown.
        Assert.IsTrue(component.Instance.IsEmpty);
        Assert.AreEqual(0, component.Instance.WordCount);
        Assert.AreEqual(0, component.Instance.CharacterCount);

        await component.InvokeAsync(() => component.Instance._OnContentChanged(
            "<p>Two words</p>", Json(new BitRichTextEditorContentFacts(true, false, 9, 2))));

        Assert.IsFalse(component.Instance.IsEmpty);
        Assert.AreEqual(2, component.Instance.WordCount);
        Assert.AreEqual(9, component.Instance.CharacterCount);

        // A programmatic set refreshes them without being treated as an edit.
        await component.InvokeAsync(() => component.Instance._OnFactsChanged(
            Json(new BitRichTextEditorContentFacts(false, true, 0, 0))));

        // An image is content even with no text, so the editor is not empty.
        Assert.IsFalse(component.Instance.IsEmpty);
    }


    // ---------------------------------------------------------------- surface

    [TestMethod]
    public void BitRichTextEditorShouldOfferAResizeHandleWhenAsked()
    {
        SetupJsInterop();

        Assert.IsFalse(RenderComponent<BitRichTextEditor>().Find(".bit-rte-edt").ClassList.Contains("bit-rte-edt-rsz"));

        var resizable = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.Resizable, true);
        });

        Assert.IsTrue(resizable.Find(".bit-rte-edt").ClassList.Contains("bit-rte-edt-rsz"));
    }

    [TestMethod]
    public async Task BitRichTextEditorShouldHideTheQuickToolbarWhileAPanelIsOpen()
    {
        SetupJsInterop();

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.ShowQuickToolbar, true);
            parameters.Add(p => p.Toolbar, BitRichTextEditorToolbar.Link);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState
        {
            HasSelection = true,
            SelectionTop = 120,
            SelectionLeft = 40,
            SelectionHeight = 20
        }));
        Assert.AreEqual(1, component.FindAll(".bit-rte-quick").Count);

        // The panel and the floating bar occupy the same corner of the editor, so the bar steps
        // aside rather than covering the fields the panel just opened.
        await ButtonByLabel(component, "Insert or edit link").ClickAsync(new());
        Assert.AreEqual(0, component.FindAll(".bit-rte-quick").Count);
    }


    // ---------------------------------------------------------------- typography

    [TestMethod]
    public void BitRichTextEditorShouldTellTheBridgeAboutSmartTypography()
    {
        SetupJsInterop();

        RenderComponent<BitRichTextEditor>();
        // The typographic input rules rewrite what was typed, so they stay off unless asked for.
        Assert.AreEqual(false, SetupOption(LastSetupOptions(), "SmartTypography"));

        var component = RenderComponent<BitRichTextEditor>(parameters =>
        {
            parameters.Add(p => p.SmartTypography, true);
        });
        Assert.AreEqual(true, SetupOption(LastSetupOptions(), "SmartTypography"));

        var pushed = InvokeCount("BitBlazorUI.RichTextEditor.updateOptions");
        component.Render(parameters => parameters.Add(p => p.SmartTypography, false));
        Assert.IsTrue(InvokeCount("BitBlazorUI.RichTextEditor.updateOptions") > pushed);
    }

    private sealed class TestLocalizer(Dictionary<string, string> labels) : IBitRichTextEditorLocalizer
    {
        public string? this[string key] => labels.TryGetValue(key, out var value) ? value : null;
    }
}
