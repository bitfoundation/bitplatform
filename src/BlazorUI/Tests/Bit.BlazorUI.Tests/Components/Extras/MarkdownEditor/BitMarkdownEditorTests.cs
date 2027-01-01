using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Bit.BlazorUI.Tests.JsJson;

namespace Bit.BlazorUI.Tests.Components.Extras.MarkdownEditor;

[TestClass]
public class BitMarkdownEditorTests : BunitTestContext
{
    // Runs after the base class Setup that creates the bUnit context.
    [TestInitialize]
    public void SetupJsInterop()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.init");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.setConfig");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.setValue");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.run");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.insert");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.undo");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.redo");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.focus");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.blur");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.clearDraft");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.setSelection");
        Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.dispose");
        Context.JSInterop.Setup<string>("BitBlazorUI.MarkdownEditor.getValue");
        // The value-returning find/replace/selection calls are left to the loose mode (or to
        // a per-test Setup), so a test can plan its own result for them.
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitMarkdownEditorShouldRespectDisabled(bool isEnabled)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var root = component.Find(".bit-mde");

        if (isEnabled)
        {
            Assert.IsFalse(root.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        }
    }

    [TestMethod]
    public void BitMarkdownEditorShouldInitializeWithDefaultValue()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Id, "id");
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.init");
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldInvokeOnChange()
    {
        string? changed = null;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create(this, (string? value) =>
            {
                changed = value;
                return Task.CompletedTask;
            }));
        });

        await component.Instance._OnChange("new value");

        Assert.AreEqual("new value", changed);
        Assert.AreEqual("new value", component.Instance.Value);
    }

    [TestMethod]
    public async Task AnEditShouldChangeTheValueAsTheWholeTextWouldAndAMissedOneShouldAskForIt()
    {
        var changes = new List<string?>();
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
            parameters.Add(p => p.OnChange, EventCallback.Factory.Create(this, (string? value) => changes.Add(value))));
        var editor = component.Instance;
        int Asked() => Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.reportValue"].Count;

        await component.InvokeAsync(() => editor._OnChange("Hello world", 1));
        await component.InvokeAsync(() => editor._OnChangeEdit(2, 6, 5, "there", 11));
        await component.InvokeAsync(() => editor._OnChangeEdit(3, 11, 0, "!", 12));
        await component.InvokeAsync(() => editor._OnChangeEdit(4, 0, 6, "", 6));

        CollectionAssert.AreEqual(new[] { "Hello world", "Hello there", "Hello there!", "there!" }, changes);
        Assert.AreEqual("there!", editor.Value);

        // A blur with nothing typed since reports the same text, raised as the whole text would be.
        await component.InvokeAsync(() => editor._OnChangeEdit(5, 6, 0, "", 6));
        CollectionAssert.AreEqual(new[] { "there!" }, changes[4..]);
        Assert.AreEqual(0, Asked());

        // The sixth report was lost with the connection: the edit after it is of a text .NET never had.
        await component.InvokeAsync(() => editor._OnChangeEdit(7, 0, 1, "T", 6));
        Assert.AreEqual(5, changes.Count);
        Assert.AreEqual("there!", editor.Value);
        Assert.AreEqual(1, Asked());

        await component.InvokeAsync(() => editor._OnChange("There?", 8));
        await component.InvokeAsync(() => editor._OnChangeEdit(9, 5, 1, ".", 6));
        CollectionAssert.AreEqual(new[] { "There?", "There." }, changes[5..]);
        Assert.AreEqual(1, Asked());
    }

    [TestMethod]
    public async Task AnEditShouldBeOfTheTextTheEditorShowsWhateverTheAppMadeOfTheLastOne()
    {
        // The app upper-cases what it is told; the edits go on being of what the script reported.
        IRenderedComponent<BitMarkdownEditor> component = default!;
        component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Value, "");
            parameters.Add(p => p.ValueChanged, (string? value) => component.Render(ps => ps.Add(p => p.Value, value?.ToUpperInvariant())));
        });

        await component.InvokeAsync(() => component.Instance._OnChange("one two", 1));
        Assert.AreEqual("ONE TWO", component.Instance.Value);

        await component.InvokeAsync(() => component.Instance._OnChangeEdit(2, 7, 0, "s", 8));
        Assert.AreEqual("ONE TWOS", component.Instance.Value);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldSetValueAndCallJs()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Value, "initial");
        });

        // The initial value is seeded by init on first render, not by setValue.
        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.MarkdownEditor.setValue");

        Assert.AreEqual("initial", component.Instance.Value);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, "updated");
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.setValue", 1);

        Assert.AreEqual("updated", component.Instance.Value);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldRunCommand()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        await component.Instance.Run(BitMarkdownEditorCommand.Bold);

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.run");
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldUndoAndRedo()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        await component.Instance.Undo();
        await component.Instance.Redo();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.undo");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.redo");
    }

    [TestMethod]
    public void BitMarkdownEditorShouldApplyCommands()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        var result = Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("Bold", 0, 4, "test"));

        Assert.IsTrue(result.Handled);
        Assert.AreEqual("**test**", result.Text);
        Assert.AreEqual(2, result.SelectionStart);
        Assert.AreEqual(6, result.SelectionEnd);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotApplyCommandsWhenReadOnly()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        var result = Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("Bold", 0, 4, "test"));

        Assert.IsFalse(result.Handled);
        Assert.AreEqual("test", result.Text);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotApplyUnknownCommands()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        var result = Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("NotACommand", 0, 4, "test"));

        Assert.IsFalse(result.Handled);
        Assert.AreEqual("test", result.Text);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldUpdateHistoryState()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        Assert.IsFalse(component.Instance.CanUndo);
        Assert.IsFalse(component.Instance.CanRedo);

        component.Instance._OnHistoryChanged(true, false);

        Assert.IsTrue(component.Instance.CanUndo);
        Assert.IsFalse(component.Instance.CanRedo);

        component.Instance._OnHistoryChanged(true, true);

        Assert.IsTrue(component.Instance.CanUndo);
        Assert.IsTrue(component.Instance.CanRedo);
    }

    [TestMethod,
        DataRow(BitMarkdownEditorMode.Edit),
        DataRow(BitMarkdownEditorMode.Split),
        DataRow(BitMarkdownEditorMode.Preview)]
    public void BitMarkdownEditorShouldRespectMode(BitMarkdownEditorMode mode)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Mode, mode);
        });

        var body = component.Find(".bit-mde-bdy");

        Assert.IsTrue(body.ClassList.Contains($"bit-mde-{mode.ToString().ToLowerInvariant()}"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderDefaultToolbar()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        // Top-level toolbar buttons (dropdown triggers included, but not the buttons
        // rendered inside a dropdown menu). The upload button waits for an upload handler.
        var buttons = component.FindAll(".bit-mde-btn:not(.bit-mde-mi)");

        Assert.AreEqual(BitMarkdownEditorToolbar.Default.Count(i => i.Type is not (BitMarkdownEditorToolbarItemType.Separator or BitMarkdownEditorToolbarItemType.ImageUpload)), buttons.Count);
        Assert.AreEqual(0, component.FindAll("[data-cmd=upload]").Count);

        // The default toolbar includes a heading dropdown with menu items.
        var menuItems = component.FindAll(".bit-mde-mi");
        Assert.IsTrue(menuItems.Count >= 6);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderCustomToolbar()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, new BitMarkdownEditorToolbarItem[]
            {
                new() { Name = "bold", Title = "Bold", Command = BitMarkdownEditorCommand.Bold, Icon = BitMarkdownEditorToolbar.Icons.Bold },
                BitMarkdownEditorToolbarItem.Separator,
                new() { Name = "italic", Title = "Italic", Command = BitMarkdownEditorCommand.Italic, Icon = BitMarkdownEditorToolbar.Icons.Italic },
            });
        });

        Assert.AreEqual(2, component.FindAll(".bit-mde-btn").Count);
        Assert.AreEqual(1, component.FindAll(".bit-mde-sep").Count);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitMarkdownEditorShouldRespectShowToolbar(bool showToolbar)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ShowToolbar, showToolbar);
        });

        Assert.AreEqual(showToolbar ? 1 : 0, component.FindAll(".bit-mde-tlb").Count);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitMarkdownEditorShouldRespectShowStatusBar(bool showStatusBar)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ShowStatusBar, showStatusBar);
        });

        Assert.AreEqual(showStatusBar ? 1 : 0, component.FindAll(".bit-mde-sbr").Count);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitMarkdownEditorShouldRespectFullScreen(bool fullScreen)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.FullScreen, fullScreen);
        });

        var root = component.Find(".bit-mde");

        Assert.AreEqual(fullScreen, root.ClassList.Contains("bit-mde-fsc"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRespectHeight()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Height, "10rem");
        });

        var root = component.Find(".bit-mde");

        Assert.IsTrue(root.GetAttribute("style")!.Contains("--bit-MarkdownEditor-height:10rem"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldDisposeJsInterop()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        await component.Instance.DisposeAsync();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.dispose");
    }

    [TestMethod]
    public async Task BitMarkdownEditorDisposeShouldKeepItsDotNetReferenceUntilTheScriptIsDisposed()
    {
        // The script answers later, the way it does in a browser: until its listeners are off an edit still calls back
        // through the reference the editor was set up with.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.dispose", _ => true);

        var component = RenderComponent<BitMarkdownEditor>();

        var init = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.MarkdownEditor.init");
        var reference = (DotNetObjectReference<BitMarkdownEditor>)init.Arguments[3]!;
        var editor = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, dispose.Invocations);
        Assert.AreSame(editor, reference.Value);

        dispose.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldIgnoreWhatItsScriptSendsWhileItIsBeingDisposed()
    {
        // The listeners stay on until the script's dispose reaches them, so a shortcut pressed in the meantime still
        // calls back through the reference. Going full-screen then would take a scroll lock after the disposal has
        // let go of the editor's, and nothing would ever release it.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.MarkdownEditor.dispose", _ => true);
        var submitted = 0;
        var fullScreen = false;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Bind(p => p.FullScreen, fullScreen, v => fullScreen = v);
            parameters.Add(p => p.OnSubmit, EventCallback.Factory.Create<string?>(this, _ => submitted++));
        });

        var editor = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        await component.InvokeAsync(() => editor._OnShortcut("fullscreen"));
        await component.InvokeAsync(() => editor._OnSubmit("text"));

        dispose.SetVoidResult();
        await disposal;

        Assert.IsFalse(fullScreen);
        Assert.AreEqual(0, submitted);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.lockScroll"].Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderTextAreaAttributes()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Placeholder, "write here");
            parameters.Add(p => p.SpellCheck, false);
            parameters.Add(p => p.MaxLength, 100);
        });

        var textArea = component.Find(".bit-mde-txa");

        Assert.AreEqual("write here", textArea.GetAttribute("placeholder"));
        Assert.AreEqual("false", textArea.GetAttribute("spellcheck"));
        Assert.AreEqual("100", textArea.GetAttribute("maxlength"));
        Assert.IsFalse(textArea.HasAttribute("readonly"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitMarkdownEditorShouldRespectReadOnly(bool readOnly)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
        });

        Assert.AreEqual(readOnly, component.Find(".bit-mde-txa").HasAttribute("readonly"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldUseAriaLabelOnTheTextArea()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "the article body");
        });

        Assert.AreEqual("the article body", component.Find(".bit-mde-txa").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldFallBackToTheLocalizedEditorAriaLabel()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Strings, new BitMarkdownEditorStrings { EditorAriaLabel = "ویرایشگر" });
        });

        Assert.AreEqual("ویرایشگر", component.Find(".bit-mde-txa").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldMakeThePreviewPaneKeyboardReachable()
    {
        // The pane scrolls on its own, so it has to be focusable and named.
        var preview = RenderComponent<BitMarkdownEditor>().Find(".bit-mde-ppn");

        Assert.AreEqual("0", preview.GetAttribute("tabindex"));
        Assert.AreEqual("Markdown preview", preview.GetAttribute("aria-label"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitMarkdownEditorShouldRespectResizable(bool resizable)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Resizable, resizable);
        });

        Assert.AreEqual(resizable, component.Find(".bit-mde").ClassList.Contains("bit-mde-rsz"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRespectDir()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        Assert.AreEqual("rtl", component.Find(".bit-mde").GetAttribute("dir"));
    }

    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Ltr),
        DataRow(BitDir.Rtl)]
    public void BitMarkdownEditorShouldReadTheTextInItsOwnDirection(BitDir? dir)
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.DefaultValue, "Write nothing you can't see in the image.\n\n- مورد فارسی");
        });

        Assert.AreEqual("auto", component.Find(".bit-mde-txa").GetAttribute("dir"));
        Assert.AreEqual("auto", component.Find(".bit-mde-ppn p").GetAttribute("dir"));
        Assert.AreEqual("rtl", component.Find(".bit-mde-ppn ul").GetAttribute("dir"));
    }

    [TestMethod,
        DataRow(null),
        DataRow("# "),
        DataRow("1. **")]
    public void BitMarkdownEditorShouldKeepItsOwnDirectionForATextWithNoLetters(string? value)
    {
        // A browser takes such a textarea with dir="auto" for left to right, in a right-to-left page too.
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.DefaultValue, value);
        });

        Assert.IsFalse(component.Find(".bit-mde-txa").HasAttribute("dir"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldTakeTheDirectionOfTheTextOnceThereIsOne()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        // A text whose letters agree is given their direction, so its lines with no letters stay on their side.
        await component.InvokeAsync(() => component.Instance._OnChange("# سلام\n\n---"));

        component.WaitForAssertion(() => Assert.AreEqual("rtl", component.Find(".bit-mde-txa").GetAttribute("dir")));

        // One with letters of both directions is read line by line.
        await component.InvokeAsync(() => component.Instance._OnChange("# سلام\n\nHello"));

        component.WaitForAssertion(() => Assert.AreEqual("auto", component.Find(".bit-mde-txa").GetAttribute("dir")));
    }

    [TestMethod,
        DataRow(BitDir.Auto, "# سلام\n\nHello", "rtl"),
        DataRow(BitDir.Auto, "# Hello\n\nسلام", "ltr"),
        DataRow(BitDir.Auto, "# ", "auto"),
        DataRow(BitDir.Ltr, "# سلام", "ltr"),
        DataRow(null, "# سلام", null)]
    public void BitMarkdownEditorShouldTakeTheDirectionOfItsTextOnlyUnderAuto(BitDir? dir, string value, string? expected)
    {
        // The browser passes over the textarea and every block of the preview, so it has no text to read under auto.
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.DefaultValue, value);
        });

        Assert.AreEqual(expected, component.Find(".bit-mde").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldLeaveTheTextAreaTheDirThePageGivesIt()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "text");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["dir"] = "rtl" });
        });

        Assert.AreEqual("rtl", component.Find(".bit-mde-txa").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldApplyClassesAndStyles()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitMarkdownEditorClassStyles { Root = "root-class", Toolbar = "tlb-class", TextArea = "txa-class", Preview = "pvw-class", StatusBar = "sbr-class" });
            parameters.Add(p => p.Styles, new BitMarkdownEditorClassStyles { StatusBar = "color:tomato" });
        });

        Assert.IsTrue(component.Find(".bit-mde").ClassList.Contains("root-class"));
        Assert.IsTrue(component.Find(".bit-mde-tlb").ClassList.Contains("tlb-class"));
        Assert.IsTrue(component.Find(".bit-mde-txa").ClassList.Contains("txa-class"));
        Assert.IsTrue(component.Find(".bit-mde-ppn").ClassList.Contains("pvw-class"));
        Assert.IsTrue(component.Find(".bit-mde-sbr").ClassList.Contains("sbr-class"));
        Assert.IsTrue(component.Find(".bit-mde-sbr").GetAttribute("style")!.Contains("color:tomato"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCountWordsAndCharacters()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
        });

        // The emoji is a surrogate pair but a single grapheme cluster.
        await component.Instance._OnChange("hello brave world 👋");

        var statusBar = component.Find(".bit-mde-sbr").TextContent;

        Assert.Contains("4 words", statusBar);
        Assert.Contains("19 chars", statusBar);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldShowTheLimitInTheCounterWhenMaxLengthIsSet()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
            parameters.Add(p => p.MaxLength, 5);
        });

        await component.Instance._OnChange("abc");
        Assert.Contains("3 / 5 chars", component.Find(".bit-mde-sbr").TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-mde-lim").Count);

        await component.Instance._OnChange("abcde");
        Assert.AreEqual(1, component.FindAll(".bit-mde-lim").Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldShowTheReadingTime()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
            parameters.Add(p => p.ShowReadingTime, true);
            parameters.Add(p => p.WordsPerMinute, 2);
        });

        await component.Instance._OnChange("one two three four five");

        Assert.Contains("3 min read", component.Find(".bit-mde-sbr").TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldLocalizeTheStatusBarAndToolbar()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Strings, new BitMarkdownEditorStrings
            {
                ModeSplit = "دوستونه",
                WordsFormat = "{0} واژه",
                ToolbarBold = "توپر"
            });
        });

        Assert.Contains("دوستونه", component.Find(".bit-mde-sbr").TextContent);
        Assert.Contains("واژه", component.Find(".bit-mde-sbr").TextContent);
        Assert.AreEqual("توپر", component.Find("[data-cmd=bold]").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldReportShortcutsToAssistiveTech()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        // "Ctrl" is not an aria-keyshortcuts modifier name; "Control" is.
        Assert.AreEqual("Control+B", component.Find("[data-cmd=bold]").GetAttribute("aria-keyshortcuts"));
        Assert.IsFalse(component.Find("[data-cmd=quote]").HasAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderAnAccessibleDropdownMenu()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        var trigger = component.Find("button[data-cmd=heading]");
        Assert.AreEqual("menu", trigger.GetAttribute("aria-haspopup"));
        Assert.AreEqual("false", trigger.GetAttribute("aria-expanded"));

        var menu = component.Find(".bit-mde-ddm");
        Assert.AreEqual("menu", menu.GetAttribute("role"));

        // The heading entries exclude one another, so each reports a checked state rather
        // than being a plain command. All of them are focused by the script, never tabbed to.
        foreach (var name in new[] { "h1", "h2", "h3", "h4", "h5", "h6" })
        {
            var item = component.Find($"button[data-cmd={name}]");
            Assert.AreEqual("menuitemradio", item.GetAttribute("role"));
            Assert.AreEqual("false", item.GetAttribute("aria-checked"));
            Assert.AreEqual("-1", item.GetAttribute("tabindex"));
        }

        // An entry that inserts something instead of reporting a state is a plain command,
        // and says nothing about being checked.
        var insertRow = component.Find("button[data-cmd=trowbelow]");
        Assert.AreEqual("menuitem", insertRow.GetAttribute("role"));
        Assert.IsNull(insertRow.GetAttribute("aria-checked"));

        // The table menu groups its rows, columns and alignments behind separators.
        Assert.AreEqual(2, component.FindAll("[data-cmd=tabletools] + .bit-mde-ddm .bit-mde-msep").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldDisableEditingToolbarItemsWhenReadOnly()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        Assert.IsTrue(component.Find("[data-cmd=bold]").HasAttribute("disabled"));
        // Chrome-only items keep working: they change nothing about the text.
        Assert.IsFalse(component.Find("[data-cmd=preview]").HasAttribute("disabled"));
        Assert.IsFalse(component.Find("[data-cmd=help]").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldKeepAlwaysEnabledItemsClickableWhenReadOnly()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Toolbar, new BitMarkdownEditorToolbarItem[]
            {
                new() { Name = "export", Title = "Export", Type = BitMarkdownEditorToolbarItemType.Custom, AlwaysEnabled = true, OnClick = _ => Task.CompletedTask },
                new() { Name = "save", Title = "Save", Type = BitMarkdownEditorToolbarItemType.Custom, OnClick = _ => Task.CompletedTask },
            });
        });

        Assert.IsFalse(component.Find("[data-cmd=export]").HasAttribute("disabled"));
        Assert.IsTrue(component.Find("[data-cmd=save]").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldIgnoreAlwaysEnabledOnEditingToolbarItemsWhenReadOnly()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Toolbar, new BitMarkdownEditorToolbarItem[]
            {
                new() { Name = "bold", Title = "Bold", Type = BitMarkdownEditorToolbarItemType.Command, Command = BitMarkdownEditorCommand.Bold, AlwaysEnabled = true },
                new() { Name = "undo", Title = "Undo", Type = BitMarkdownEditorToolbarItemType.Undo, AlwaysEnabled = true },
                new() { Name = "redo", Title = "Redo", Type = BitMarkdownEditorToolbarItemType.Redo, AlwaysEnabled = true },
            });
        });

        // Run/Undo/Redo refuse to touch a read-only editor, so an enabled-looking button here
        // would be a button that does nothing.
        Assert.IsTrue(component.Find("[data-cmd=bold]").HasAttribute("disabled"));
        Assert.IsTrue(component.Find("[data-cmd=undo]").HasAttribute("disabled"));
        Assert.IsTrue(component.Find("[data-cmd=redo]").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldKeepAReadOnlyDropdownOpenableWhenAChildStaysEnabled()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Toolbar, new BitMarkdownEditorToolbarItem[]
            {
                new()
                {
                    Name = "tools",
                    Title = "Tools",
                    Type = BitMarkdownEditorToolbarItemType.Dropdown,
                    Children =
                    [
                        new() { Name = "export", Title = "Export", Type = BitMarkdownEditorToolbarItemType.Custom, AlwaysEnabled = true, OnClick = _ => Task.CompletedTask },
                    ]
                },
                new()
                {
                    Name = "headings",
                    Title = "Headings",
                    Type = BitMarkdownEditorToolbarItemType.Dropdown,
                    Children =
                    [
                        new() { Name = "h1", Title = "H1", Type = BitMarkdownEditorToolbarItemType.Command, Command = BitMarkdownEditorCommand.Heading1 },
                    ]
                },
            });
        });

        Assert.IsFalse(component.Find("[data-cmd=tools]").HasAttribute("disabled"));
        Assert.IsTrue(component.Find("[data-cmd=headings]").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldInvokeCustomToolbarItemCallback()
    {
        var clicked = false;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, new BitMarkdownEditorToolbarItem[]
            {
                new()
                {
                    Name = "custom",
                    Title = "Custom",
                    Type = BitMarkdownEditorToolbarItemType.Custom,
                    OnClick = _ => { clicked = true; return Task.CompletedTask; }
                }
            });
        });

        component.Find("[data-cmd=custom]").Click();

        Assert.IsTrue(clicked);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldHighlightTheActiveFormatAtTheCaret()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        Assert.IsFalse(component.Find("[data-cmd=bold]").ClassList.Contains("bit-mde-act"));

        // The script sends the caret's own line with the offsets rebased on it.
        component.Instance._OnSelectionChanged(4, 4, "**bold**");

        Assert.IsTrue(component.Find("[data-cmd=bold]").ClassList.Contains("bit-mde-act"));
        Assert.AreEqual("true", component.Find("[data-cmd=bold]").GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCycleModesFromTheToolbarAndTheShortcut()
    {
        var mode = BitMarkdownEditorMode.Edit;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Bind(p => p.Mode, mode, v => mode = v);
        });

        component.Find("[data-cmd=preview]").Click();
        Assert.AreEqual(BitMarkdownEditorMode.Split, component.Instance.Mode);
        Assert.AreEqual(BitMarkdownEditorMode.Split, mode);

        await component.Instance._OnShortcut("mode");
        Assert.AreEqual(BitMarkdownEditorMode.Preview, component.Instance.Mode);
        Assert.AreEqual(BitMarkdownEditorMode.Preview, mode);

        await component.Instance._OnShortcut("mode");
        Assert.AreEqual(BitMarkdownEditorMode.Edit, component.Instance.Mode);
        Assert.AreEqual(BitMarkdownEditorMode.Edit, mode);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldNotCycleAModeBoundOneWay()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Mode, BitMarkdownEditorMode.Edit);
        });

        await component.Instance._OnShortcut("mode");

        // A Mode written without a binding is the page's decision, and nothing is announced for a cycle that did not happen.
        Assert.AreEqual(BitMarkdownEditorMode.Edit, component.Instance.Mode);
        Assert.AreEqual(string.Empty, component.Find(".bit-mde-ann").TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldToggleFullScreenFromTheShortcut()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        await component.Instance._OnShortcut("fullscreen");

        Assert.IsTrue(component.Instance.FullScreen);
        Assert.IsTrue(component.Find(".bit-mde").ClassList.Contains("bit-mde-fsc"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldOpenTheFindPanelFromTheShortcut()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);

        await component.Instance._OnShortcut("find");

        Assert.AreEqual(1, component.FindAll(".bit-mde-fnd").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldToggleTheFindPanelFromTheToolbar()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=find]").Click();
        Assert.AreEqual(1, component.FindAll(".bit-mde-fnd").Count);
        Assert.AreEqual("true", component.Find("[data-cmd=find]").GetAttribute("aria-pressed"));

        component.Find("[data-cmd=find]").Click();
        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCloseTheFindPanelBeforeLeavingFullScreenOnEscape()
    {
        var fullScreen = true;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Bind(p => p.FullScreen, fullScreen, v => fullScreen = v);
        });

        await component.Instance._OnShortcut("find");

        await component.Instance._OnEscape();
        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);
        Assert.IsTrue(component.Instance.FullScreen);

        await component.Instance._OnEscape();
        Assert.IsFalse(component.Instance.FullScreen);
    }

    [TestMethod]
    public async Task BitMarkdownEditorEscapeFromAPaneShouldLeaveTheFocusInThatPane()
    {
        // The Escape comes from the textarea or the preview pane, and the focus stays in the one it came from: the
        // editor does not move it into the textarea, only hands a focus the closed panel took with it back to the
        // pane it was last in (restoreFocus, which leaves a focus that is still somewhere real alone).
        var component = RenderComponent<BitMarkdownEditor>();

        await component.InvokeAsync(() => component.Instance._OnShortcut("find"));
        Assert.AreEqual(1, component.FindAll(".bit-mde-fnd").Count);

        await component.InvokeAsync(() => component.Instance._OnEscape());

        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);
        component.WaitForAssertion(() => Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.restoreFocus"));
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.MarkdownEditor.focus"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorFindPanelShouldBeBoundToTheBrowsersText()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        await component.Instance._OnShortcut("find");

        // Both the find and the replace box.
        Assert.AreEqual(2, component.FindAll(".bit-mde-fni").Count);
        component.AssertBoundToTheBrowsersText(Renderer, "bit-mde-fni");
    }

    [TestMethod]
    public async Task BitMarkdownEditorFindPanelShouldClaimTheEscapeThatClosesIt()
    {
        // The find boxes, and the panes whose Escape the script hands to .NET, carry data-bit-esc (Utils.claimEscape)
        // while the panel is open, so a dialog around the editor stays open on the press that closes it - and only
        // then: with nothing to close, the key is the dialog's.
        var component = RenderComponent<BitMarkdownEditor>();

        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);

        await component.Instance._OnShortcut("find");

        Assert.AreEqual("claim", component.Find(".bit-mde-txa").GetAttribute("data-bit-esc"));
        Assert.AreEqual("claim", component.Find(".bit-mde-ppn").GetAttribute("data-bit-esc"));
        Assert.IsTrue(component.FindAll(".bit-mde-fni").All(i => i.GetAttribute("data-bit-esc") == "claim"));

        await component.FindAll(".bit-mde-fni")[1].KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);
        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorHelpDialogShouldClaimTheEscapeThatClosesIt()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=help]").Click();

        Assert.AreEqual("claim", component.Find(".bit-mde-hcr").GetAttribute("data-bit-esc"));
        Assert.AreEqual("claim", component.Find(".bit-mde-txa").GetAttribute("data-bit-esc"));

        component.Find(".bit-mde-hcr").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, component.FindAll(".bit-mde-hcr").Count);
        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldClaimTheEscapeThatLeavesFullScreen()
    {
        var fullScreen = true;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Bind(p => p.FullScreen, fullScreen, v => fullScreen = v);
        });

        Assert.AreEqual("claim", component.Find(".bit-mde-txa").GetAttribute("data-bit-esc"));
        Assert.AreEqual("claim", component.Find(".bit-mde-ppn").GetAttribute("data-bit-esc"));

        await component.Instance._OnEscape();

        Assert.IsFalse(component.Instance.FullScreen);
        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldNotClaimTheEscapeOfAOneWayFullScreen()
    {
        // A FullScreen bound one way cannot be left (the Escape changes nothing), so the key is left to a dialog
        // around the editor.
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.FullScreen, true);
        });

        Assert.AreEqual(0, component.FindAll("[data-bit-esc]").Count);

        await component.Instance._OnEscape();

        Assert.IsTrue(component.Instance.FullScreen);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReportTheMatchCountInTheFindPanel()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.find", _ => true).SetResult(Json<BitMarkdownEditorFindResult>(new(4, 2)));

        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        component.Find(".bit-mde-fni").Input("md");
        component.Find(".bit-mde-fni").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Contains("2 of 4", component.Find(".bit-mde-fns").TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldNotPullTheFocusOutOfTheFindInputWhileWalkingMatches()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.find", _ => true).SetResult(Json<BitMarkdownEditorFindResult>(new(2, 1)));

        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        component.Find(".bit-mde-fni").Input("md");
        component.Find(".bit-mde-fni").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        // focusEditor is the last argument: the panel selects the match without focusing the
        // textarea, so the next Enter still reaches the find input instead of the document.
        var fromPanel = Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.find"].First();
        Assert.AreEqual(false, fromPanel.Arguments[^1]);

        await component.Instance.FindNext("md");

        var fromApi = Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.find"].Last();
        Assert.AreEqual(true, fromApi.Arguments[^1]);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReportNoMatchesInTheFindPanel()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.find", _ => true).SetResult(Json<BitMarkdownEditorFindResult>(BitMarkdownEditorFindResult.None));

        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        component.Find(".bit-mde-fni").Input("nothing");
        component.Find(".bit-mde-fni").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Contains("No results", component.Find(".bit-mde-fns").TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldToggleMatchCaseInTheFindPanel()
    {
        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        var button = component.Find(".bit-mde-fnc");
        Assert.AreEqual("false", button.GetAttribute("aria-pressed"));

        button.Click();

        Assert.AreEqual("true", component.Find(".bit-mde-fnc").GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReplaceThroughTheFindPanel()
    {
        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        component.Find(".bit-mde-fni").Input("old");
        component.FindAll(".bit-mde-fni")[1].Input("new");

        var buttons = component.FindAll(".bit-mde-fnb");
        buttons[^2].Click(); // Replace
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.replaceOne");

        component.FindAll(".bit-mde-fnb")[^1].Click(); // All
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.replaceAll");
    }

    [TestMethod]
    public void BitMarkdownEditorShouldListEveryShortcutInTheHelpPanel()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=help]").Click();

        var dialog = component.Find(".bit-mde-hcr");
        Assert.AreEqual("dialog", dialog.GetAttribute("role"));
        Assert.AreEqual("true", dialog.GetAttribute("aria-modal"));
        // Built from one list in C#, so a shortcut can never be documented in only one place.
        Assert.IsTrue(component.FindAll(".bit-mde-hcr dl > div").Count >= 20);
        Assert.Contains("Alt + ↑ / ↓", dialog.TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCallTheJsApiOfEveryPublicMethod()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.AutoSaveId, "draft-key");
        });

        await component.Instance.Insert("text");
        await component.Instance.Replace("a", "b");
        await component.Instance.FindNext("a");
        await component.Instance.FindPrevious("a");
        await component.Instance.GetSelection();
        await component.Instance.SetSelection(1, 2);
        await component.Instance.ClearDraft();
        await component.Instance.Focus();
        await component.Instance.Blur();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.insert");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.replaceAll");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.find", 2);
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.getSelection");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.setSelection");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.clearDraft");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.focus");
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.blur");
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldNotMutateTheTextWhenReadOnly()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.AutoSaveId, "draft-key");
        });

        await component.Instance.Insert("text");
        await component.Instance.Run(BitMarkdownEditorCommand.Bold);
        await component.Instance.Undo();
        await component.Instance.Redo();
        var replaced = await component.Instance.Replace("a", "b");

        Assert.AreEqual(0, replaced);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.insert"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.run"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.undo"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.redo"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.replaceAll"].Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldNotClearADraftWithoutAnAutoSaveId()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        await component.Instance.ClearDraft();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.clearDraft"].Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldPushConfigChangesToTheScript()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        // The whole config only travels with init, so a later change must be pushed across.
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.setConfig"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.SyncScroll, false);
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.setConfig", 1);

        // An unrelated parameter leaves the config alone.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Placeholder, "hi");
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.setConfig", 1);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotAskForSelectionReportsWithoutCommandButtons()
    {
        // Reporting the caret's formatting is a round trip per caret move; it is only worth
        // it while something on screen can light up because of it.
        RenderComponent<BitMarkdownEditor>();
        Assert.IsTrue(LastInitConfigFlag("ReportSelection"));

        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ShowToolbar, false);
        });
        Assert.IsFalse(LastInitConfigFlag("ReportSelection"));

        // A toolbar of nothing but chrome buttons has nothing to highlight either.
        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar, new BitMarkdownEditorToolbarItem[]
            {
                new() { Name = "help", Title = "Help", Type = BitMarkdownEditorToolbarItemType.Help }
            });
        });
        Assert.IsFalse(LastInitConfigFlag("ReportSelection"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldSendEveryConfiguredOptionToTheScript()
    {
        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.AutoPair, false);
            parameters.Add(p => p.TabIndents, false);
            parameters.Add(p => p.MaxLength, 42);
        });

        Assert.IsTrue(LastInitConfigFlag("AutoFocus"));
        Assert.IsFalse(LastInitConfigFlag("AutoPair"));
        Assert.IsFalse(LastInitConfigFlag("TabIndents"));
        Assert.AreEqual(42, LastInitConfigValue("MaxLength"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldSendTheImageLimitsToTheScript()
    {
        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.MaxImageSize, 2048L);
            parameters.Add(p => p.AcceptedImageTypes, "image/png,image/jpeg");
            parameters.Add(p => p.Strings, new BitMarkdownEditorStrings { UploadingText = "بارگذاری" });
        });

        Assert.AreEqual(2048L, LastInitConfigValue("MaxImageSize"));
        Assert.AreEqual("image/png,image/jpeg", LastInitConfigValue("ImageAccept"));
        Assert.AreEqual("بارگذاری", LastInitConfigValue("UploadingText"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReportRejectedImages()
    {
        BitMarkdownEditorImageRejection? rejected = null;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnImageRejected, EventCallback.Factory.Create<BitMarkdownEditorImageRejection>(this, r => rejected = r));
        });

        await component.Instance._OnImageRejected("huge.png", "image/png", 9_999_999, "Size");

        Assert.IsNotNull(rejected);
        Assert.AreEqual("huge.png", rejected.Value.FileName);
        Assert.AreEqual(9_999_999, rejected.Value.Size);
        Assert.AreEqual(BitMarkdownEditorImageRejectionReason.Size, rejected.Value.Reason);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldFallBackToATypeRejectionForAnUnknownReason()
    {
        BitMarkdownEditorImageRejection? rejected = null;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnImageRejected, EventCallback.Factory.Create<BitMarkdownEditorImageRejection>(this, r => rejected = r));
        });

        await component.Instance._OnImageRejected("a.bmp", "image/bmp", 10, "something-else");

        Assert.IsNotNull(rejected);
        Assert.AreEqual(BitMarkdownEditorImageRejectionReason.Type, rejected.Value.Reason);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCountCjkCharactersAsWords()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
        });

        // Chinese carries no spaces, so splitting on whitespace would report one word.
        await component.Instance._OnChange("中文没有空格");
        Assert.Contains("6 words", component.Find(".bit-mde-sbr").TextContent);

        // Latin words still group, and the two scripts add up when they are mixed.
        await component.Instance._OnChange("hello 世界");
        Assert.Contains("3 words", component.Find(".bit-mde-sbr").TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCountSurrogatePairsOnce()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
        });

        await component.Instance._OnChange("👋 🌍");

        Assert.Contains("2 words", component.Find(".bit-mde-sbr").TextContent);
        Assert.Contains("3 chars", component.Find(".bit-mde-sbr").TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldOnlyReportAriaPressedForTogglingCommands()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        // Bold can be "on" at the caret; a table is inserted, never toggled.
        Assert.AreEqual("false", component.Find("[data-cmd=bold]").GetAttribute("aria-pressed"));
        Assert.AreEqual("false", component.Find("[data-cmd=quote]").GetAttribute("aria-pressed"));
        Assert.IsFalse(component.Find("[data-cmd=table]").HasAttribute("aria-pressed"));
        Assert.IsFalse(component.Find("[data-cmd=hr]").HasAttribute("aria-pressed"));
        Assert.IsFalse(component.Find("[data-cmd=link]").HasAttribute("aria-pressed"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReturnTheFocusWhenTheFindPanelIsClosed()
    {
        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        component.Find(".bit-mde-fnd .bit-mde-hcl").Click();

        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.focus");
    }

    [TestMethod]
    public void BitMarkdownEditorShouldInvokeFocusAndBlurCallbacks()
    {
        var focused = false;
        var blurred = false;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnFocus, EventCallback.Factory.Create(this, () => focused = true));
            parameters.Add(p => p.OnBlur, EventCallback.Factory.Create(this, () => blurred = true));
        });

        component.Find(".bit-mde-txa").Focus();
        component.Find(".bit-mde-txa").Blur();

        Assert.IsTrue(focused);
        Assert.IsTrue(blurred);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldNotReportAReadingTimeForAnEmptyDocument()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
            parameters.Add(p => p.ShowReadingTime, true);
        });

        Assert.Contains("0 min read", component.Find(".bit-mde-sbr").TextContent);

        await component.Instance._OnChange("one word");

        Assert.Contains("1 min read", component.Find(".bit-mde-sbr").TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldFallBackToTheDefaultIndentUnit()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.IndentUnit, string.Empty);
        });

        // An empty indent unit would otherwise report a change that changed nothing.
        var result = Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("Indent", 0, 0, "text"));

        Assert.IsTrue(result.Handled);
        Assert.AreEqual("  text", result.Text);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldHoldThePageStillWhileFullScreen()
    {
        var fullScreen = false;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Bind(p => p.FullScreen, fullScreen, v => fullScreen = v);
        });

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.lockScroll"].Count);

        component.Find("[data-cmd=fullscreen]").Click();
        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.lockScroll", 1);

        component.Find("[data-cmd=fullscreen]").Click();
        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.unlockScroll", 1);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReleaseThePageOnDisposal()
    {
        var fullScreen = true;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Bind(p => p.FullScreen, fullScreen, v => fullScreen = v);
        });

        // A full-screen editor takes the hold on its first render.
        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.lockScroll", 1);

        await component.Instance.DisposeAsync();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.unlockScroll", 1);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldDropAStaleMatchCountWhileTheTermIsRetyped()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.find", _ => true).SetResult(Json<BitMarkdownEditorFindResult>(new(3, 1)));

        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");

        component.Find(".bit-mde-fni").Input("md");
        component.Find(".bit-mde-fni").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.Contains("1 of 3", component.Find(".bit-mde-fns").TextContent);

        // The count described the old term, so it must not stay on screen for the new one.
        component.Find(".bit-mde-fni").Input("mdx");

        Assert.AreEqual(string.Empty, component.Find(".bit-mde-fns").TextContent.Trim());
    }

    [TestMethod]
    public void BitMarkdownEditorShouldReturnTheFocusWhenTheHelpDialogIsClosed()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=help]").Click();
        Assert.AreEqual(1, component.FindAll(".bit-mde-hcr").Count);

        component.Find(".bit-mde-hcr .bit-mde-hcl").Click();

        Assert.AreEqual(0, component.FindAll(".bit-mde-hcr").Count);
        Context.JSInterop.VerifyInvoke("BitBlazorUI.MarkdownEditor.focus");
    }

    [TestMethod]
    public void BitMarkdownEditorShouldPassTheTableSizeToTheCommands()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.TableColumns, 3);
            parameters.Add(p => p.TableRows, 2);
        });

        var result = Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("Table", 0, 0, string.Empty));

        Assert.IsTrue(result.Handled);
        Assert.AreEqual(4, result.Text.Split('\n', System.StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains("| Column 3 |", result.Text);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotRenderThePreviewInEditMode()
    {
        // Parsing markdown nobody can see would re-render the whole document per keystroke.
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Mode, BitMarkdownEditorMode.Edit);
            parameters.Add(p => p.DefaultValue, "# a heading");
        });

        Assert.AreEqual(0, component.FindAll(".bit-mde-ppn *").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Mode, BitMarkdownEditorMode.Split);
        });

        Assert.IsTrue(component.FindAll(".bit-mde-ppn *").Count > 0);
    }

    private bool LastInitConfigFlag(string property) => (bool)LastInitConfigValue(property)!;

    private object? LastInitConfigValue(string property)
    {
        var config = Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.init"].Last().Arguments[5];

        return config!.GetType().GetProperty(property)!.GetValue(config);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderALabelTiedToTheTextArea()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Label, "Release notes");
        });

        var label = component.Find(".bit-mde-lbl");
        var textArea = component.Find(".bit-mde-txa");

        Assert.AreEqual("Release notes", label.TextContent.Trim());
        Assert.AreEqual(textArea.GetAttribute("id"), label.GetAttribute("for"));
        // The visible label names the field; an aria-label on top of it would hide the label.
        Assert.IsNull(textArea.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderALabelTemplate()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-label");
                builder.AddContent(2, "Notes");
                builder.CloseElement();
            }));
        });

        Assert.IsNotNull(component.Find(".bit-mde-lbl .custom-label"));
        Assert.IsNull(component.Find(".bit-mde-txa").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldLetAnExplicitAriaLabelWinOverTheLabel()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Label, "Release notes");
            parameters.Add(p => p.AriaLabel, "the article body");
        });

        Assert.AreEqual("the article body", component.Find(".bit-mde-txa").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotRenderALabelByDefault()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        Assert.AreEqual(0, component.FindAll(".bit-mde-lbl").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRespectMinAndMaxHeight()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.MinHeight, "8rem");
            parameters.Add(p => p.MaxHeight, "30rem");
        });

        var style = component.Find(".bit-mde").GetAttribute("style");

        Assert.Contains("--bit-MarkdownEditor-min-height:8rem", style);
        Assert.Contains("--bit-MarkdownEditor-max-height:30rem", style);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldSendTheAutoClosePairsFlagToTheScript()
    {
        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.AutoClosePairs, true);
        });

        Assert.IsTrue(LastInitConfigFlag("AutoClose"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldOnlyCaptureTheSubmitShortcutWhileSomethingListens()
    {
        RenderComponent<BitMarkdownEditor>();
        Assert.IsFalse(LastInitConfigFlag("Submit"));

        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnSubmit, EventCallback.Factory.Create<string?>(this, _ => { }));
        });
        Assert.IsTrue(LastInitConfigFlag("Submit"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldInvokeOnSubmit()
    {
        string? submitted = null;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnSubmit, EventCallback.Factory.Create<string?>(this, v => submitted = v));
        });

        await component.InvokeAsync(() => component.Instance._OnSubmit("# ship it"));

        Assert.AreEqual("# ship it", submitted);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReportTheCaretPositionInTheStatusBar()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ShowCursorPosition, true);
        });

        // Nothing has moved yet: the caret starts at the very beginning of the document.
        Assert.AreEqual("Ln 1, Col 1", component.Find(".bit-mde-pos").TextContent);

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(2, 6, "hello", 4, 3, 4));

        var readouts = component.FindAll(".bit-mde-pos");
        Assert.AreEqual(2, readouts.Count);
        Assert.AreEqual("Ln 4, Col 3", readouts[0].TextContent);
        Assert.AreEqual("4 selected", readouts[1].TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotReportTheCaretPositionByDefault()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        Assert.AreEqual(0, component.FindAll(".bit-mde-pos").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldAskForSelectionReportsForTheCaretReadoutAlone()
    {
        RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.ShowToolbar, false);
            parameters.Add(p => p.ShowCursorPosition, true);
        });

        Assert.IsTrue(LastInitConfigFlag("ReportSelection"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCountTheLimitInTheUnitItEnforces()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.MaxLength, 4);
        });

        // Two emoji are two characters to a reader but four UTF-16 units to the maxlength
        // attribute doing the enforcing, so the counter reports what is actually capped.
        await component.InvokeAsync(() => component.Instance._OnChange("\U0001F600\U0001F680"));

        var counter = component.FindAll(".bit-mde-sbr span").Last();
        Assert.AreEqual("4 / 4 chars", counter.TextContent);
        Assert.IsTrue(counter.ClassList.Contains("bit-mde-lim"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReplaceFromTheReplaceFieldOnEnter()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.replaceOne", _ => true)
                         .SetResult(Json<BitMarkdownEditorFindResult>(new BitMarkdownEditorFindResult(2, 1)));

        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("button[data-cmd=\'find\']").Click();

        var inputs = component.FindAll(".bit-mde-fni");
        inputs[0].Input("cat");
        component.FindAll(".bit-mde-fni")[1].Input("dog");

        await component.FindAll(".bit-mde-fni")[1].KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.replaceOne"].Count);
        Assert.AreEqual("1 of 2", component.Find(".bit-mde-fns").TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReplaceEverythingFromTheReplaceFieldOnCtrlEnter()
    {
        Context.JSInterop.Setup<int>("BitBlazorUI.MarkdownEditor.replaceAll", _ => true).SetResult(3);
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.find", _ => true)
                         .SetResult(Json<BitMarkdownEditorFindResult>(BitMarkdownEditorFindResult.None));

        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("button[data-cmd=\'find\']").Click();
        component.FindAll(".bit-mde-fni")[0].Input("cat");
        component.FindAll(".bit-mde-fni")[1].Input("dog");

        await component.FindAll(".bit-mde-fni")[1].KeyDownAsync(new KeyboardEventArgs { Key = "Enter", CtrlKey = true });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.replaceAll"].Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldApplyCommandsInTheConfiguredMarkdownStyle()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.BoldStyle, BitMarkdownEditorEmphasisStyle.Underscore);
            parameters.Add(p => p.ItalicStyle, BitMarkdownEditorEmphasisStyle.Underscore);
            parameters.Add(p => p.BulletStyle, BitMarkdownEditorBulletStyle.Plus);
        });

        Assert.AreEqual("__hello__", Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("Bold", 0, 5, "hello")).Text);
        Assert.AreEqual("_hello_", Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("Italic", 0, 5, "hello")).Text);
        Assert.AreEqual("+ hello", Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("UnorderedList", 0, 5, "hello")).Text);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldHighlightTheActiveFormatInTheConfiguredStyle()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.BoldStyle, BitMarkdownEditorEmphasisStyle.Underscore);
        });

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(6, 6, "a __strong__ word"));

        Assert.IsTrue(component.Find("button[data-cmd=\'bold\']").ClassList.Contains("bit-mde-act"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldReportARestoredDraft()
    {
        string? restored = null;

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.AutoSaveId, "a-draft");
            parameters.Add(p => p.OnDraftRestored, EventCallback.Factory.Create<string?>(this, v => restored = v));
        });

        await component.InvokeAsync(() => component.Instance._OnDraftRestored("# back again"));

        Assert.AreEqual("# back again", restored);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldSeedTheFindPanelWithTheSelection()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.getSelection", _ => true)
                         .SetResult(Json<BitMarkdownEditorSelection>(new BitMarkdownEditorSelection(4, 9, "world")));

        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("button[data-cmd=\'find\']").Click();

        Assert.AreEqual("world", component.FindAll(".bit-mde-fni")[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotSeedTheFindPanelFromAMultiLineSelection()
    {
        Context.JSInterop.Setup<JsonElement>("BitBlazorUI.MarkdownEditor.getSelection", _ => true)
                         .SetResult(Json<BitMarkdownEditorSelection>(new BitMarkdownEditorSelection(0, 7, "one\ntwo")));

        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("button[data-cmd=\'find\']").Click();

        Assert.AreEqual(string.Empty, component.FindAll(".bit-mde-fni")[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldPointTheToolbarAtTheTextArea()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        var id = component.Find(".bit-mde-txa").GetAttribute("id");

        Assert.AreEqual(id, component.Find(".bit-mde-tlb").GetAttribute("aria-controls"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldDescribeTheTextAreaByTheCounterWhileLimited()
    {
        var unlimited = RenderComponent<BitMarkdownEditor>();
        Assert.IsNull(unlimited.Find(".bit-mde-txa").GetAttribute("aria-describedby"));

        var limited = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.MaxLength, 100);
        });

        var describedBy = limited.Find(".bit-mde-txa").GetAttribute("aria-describedby");
        Assert.IsFalse(string.IsNullOrEmpty(describedBy));
        // An attribute selector, since a generated id may start with a digit and would not
        // be a legal CSS identifier after a "#".
        Assert.AreEqual("0 / 100 chars", limited.Find($"[id='{describedBy}']").TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldRenderASeparatorInsideADropdownMenu()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Toolbar,
            [
                new BitMarkdownEditorToolbarItem
                {
                    Name = "more",
                    Title = "More",
                    Type = BitMarkdownEditorToolbarItemType.Dropdown,
                    Children =
                    [
                        new() { Name = "hr", Title = "Rule", Command = BitMarkdownEditorCommand.HorizontalRule, Text = "Rule" },
                        BitMarkdownEditorToolbarItem.Separator,
                        new() { Name = "table", Title = "Table", Command = BitMarkdownEditorCommand.Table, Text = "Table" },
                    ]
                }
            ]);
        });

        Assert.AreEqual(1, component.FindAll(".bit-mde-ddm .bit-mde-msep").Count);
        Assert.AreEqual("separator", component.Find(".bit-mde-msep").GetAttribute("role"));
        // The separator is not one of the items the keyboard walks through.
        Assert.AreEqual(2, component.FindAll(".bit-mde-ddm .bit-mde-mi").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldOnlyDocumentTheSubmitShortcutWhileItIsCaptured()
    {
        var plain = RenderComponent<BitMarkdownEditor>();
        plain.Find("[data-cmd=help]").Click();
        Assert.DoesNotContain("Ctrl/Cmd + Enter", plain.Find(".bit-mde-hcr").TextContent);

        var submitting = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnSubmit, EventCallback.Factory.Create<string?>(this, _ => { }));
        });
        submitting.Find("[data-cmd=help]").Click();
        Assert.Contains("Ctrl/Cmd + Enter", submitting.Find(".bit-mde-hcr").TextContent);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldLightUpADropdownHoldingTheActiveCommand()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        var trigger = component.Find(".bit-mde-dd > .bit-mde-btn");
        Assert.IsFalse(trigger.ClassList.Contains("bit-mde-act"));

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(4, 4, "## a title"));

        Assert.IsTrue(component.Find(".bit-mde-dd > .bit-mde-btn").ClassList.Contains("bit-mde-act"));
        Assert.AreEqual("true", component.Find("button[data-cmd=\'h2\']").GetAttribute("aria-checked"));
        Assert.AreEqual("false", component.Find("button[data-cmd=\'h1\']").GetAttribute("aria-checked"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldRenderTheBuiltInPreview()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
            parameters.Add(p => p.DefaultValue, "# a title");
        });

        await component.InvokeAsync(() => component.Instance._OnChange("# a title"));

        Assert.IsNotNull(component.Find(".bit-mde-ppn h1"));
        Assert.AreEqual("a title", component.Find(".bit-mde-ppn h1").TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldShowTheEmptyPreviewTextWhileThereIsNothingToRender()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Strings, new BitMarkdownEditorStrings { PreviewEmptyText = "rien" });
        });

        Assert.AreEqual("rien", component.Find(".bit-mde-emp").TextContent);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldReplaceThePreviewWithTheTemplate()
    {
        RenderFragment<string> template = value => builder =>
        {
            builder.OpenElement(0, "pre");
            builder.AddAttribute(1, "class", "raw-preview");
            builder.AddContent(2, value);
            builder.CloseElement();
        };

        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "# a title");
            parameters.Add(p => p.PreviewTemplate, template);
        });

        Assert.AreEqual("# a title", component.Find(".bit-mde-ppn .raw-preview").TextContent);
        // The built-in viewer is out of the way entirely, headings and all.
        Assert.AreEqual(0, component.FindAll(".bit-mde-ppn h1").Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCloseTheHelpDialogOnEscape()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=help]").Click();
        Assert.AreEqual(1, component.FindAll(".bit-mde-hcr").Count);

        await component.Find(".bit-mde-hcr").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, component.FindAll(".bit-mde-hcr").Count);
        // The dialog held the focus, so it is handed back to the editor.
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.MarkdownEditor.focus"].Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCloseTheHelpDialogFromAnEscapeInTheTextArea()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=help]").Click();

        await component.InvokeAsync(() => component.Instance._OnEscape());

        Assert.AreEqual(0, component.FindAll(".bit-mde-hcr").Count);
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldCloseTheFindPanelOnEscapeFromItsInput()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("button[data-cmd=\'find\']").Click();
        Assert.AreEqual(1, component.FindAll(".bit-mde-fnd").Count);

        await component.FindAll(".bit-mde-fni")[0].KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNotDescribeTheTextAreaWithoutAStatusBar()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.MaxLength, 100);
            parameters.Add(p => p.ShowStatusBar, false);
        });

        // The counter it would point at is not on the page.
        Assert.IsNull(component.Find(".bit-mde-txa").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitMarkdownEditorShouldDisableEveryToolbarButtonWhileDisabled()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        // A disabled editor that drew no toolbar would leave the loop below nothing to check.
        var buttons = component.FindAll(".bit-mde-btn");
        Assert.IsNotEmpty(buttons);

        foreach (var button in buttons)
        {
            Assert.IsTrue(button.HasAttribute("disabled"), button.GetAttribute("data-cmd"));
        }
    }

    [TestMethod]
    public void BitMarkdownEditorShouldOfferTheTableToolsInTheDefaultToolbar()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        foreach (var name in new[]
        {
            "trowabove", "trowbelow", "trowdelete",
            "tcolbefore", "tcolafter", "tcoldelete",
            "talignleft", "taligncenter", "talignright"
        })
        {
            Assert.AreEqual(1, component.FindAll($"[data-cmd={name}]").Count, name);
        }
    }

    [TestMethod]
    public void BitMarkdownEditorShouldApplyTheTableCommandsFromTheToolbar()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        var table = "| a | b |\n| - | - |\n| c | d |";
        var result = Read<BitMarkdownEditorEditResult>(component.Instance._ApplyCommand("TableInsertRowBelow", table.IndexOf("c"), table.IndexOf("c"), table));

        Assert.IsTrue(result.Handled);
        // Every column is padded out to the three characters the delimiter row needs.
        Assert.AreEqual("| a   | b   |\n| --- | --- |\n| c   | d   |\n|     |     |", result.Text);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldLocalizeTheTableMenu()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Strings, new BitMarkdownEditorStrings
            {
                ToolbarTableTools = "Outils de tableau",
                ToolbarTableDeleteRow = "Supprimer la ligne"
            });
        });

        Assert.AreEqual("Outils de tableau", component.Find("[data-cmd=tabletools]").GetAttribute("aria-label"));
        Assert.AreEqual("Supprimer la ligne", component.Find("[data-cmd=trowdelete]").GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task BitMarkdownEditorShouldIgnoreAChangeThatLandsAfterDisposal()
    {
        var component = RenderComponent<BitMarkdownEditor>();
        var instance = component.Instance;

        await instance.DisposeAsync();

        // A debounced change already in flight when the circuit tore the component down.
        await instance._OnChange("late");
    }

    [TestMethod]
    public void BitMarkdownEditorShouldTrapTheFocusOfItsHelpDialogInTheScript()
    {
        var component = RenderComponent<BitMarkdownEditor>();

        component.Find("[data-cmd=help]").Click();

        // Tab is kept inside the dialog by the library's one focus trap, which wraps the focus as the key goes down,
        // rather than by focus guards bounced back through .NET, which let quick Tabs land outside it first.
        var dialog = component.Find("[role=dialog]");
        var id = dialog.GetAttribute("id");
        Assert.IsFalse(string.IsNullOrEmpty(id));
        Assert.AreEqual(0, component.FindAll(".bit-mde-guard").Count);
        var setup = Context.JSInterop.Invocations["BitBlazorUI.Utils.setupFocusTrap"];
        Assert.AreEqual(1, setup.Count);
        Assert.AreEqual(id, setup[0].Arguments[0]);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.disposeFocusTrap"].Count);

        component.Find(".bit-mde-hcl").Click();

        Assert.AreEqual(0, component.FindAll("[role=dialog]").Count);
        var dispose = Context.JSInterop.Invocations["BitBlazorUI.Utils.disposeFocusTrap"];
        Assert.AreEqual(1, dispose.Count);
        Assert.AreEqual(id, dispose[0].Arguments[0]);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.setupFocusTrap"].Count);
    }

    [TestMethod]
    public void BitMarkdownEditorShouldNameTheReplaceAllButtonInFull()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.Strings, new BitMarkdownEditorStrings
            {
                ReplaceAllButton = "Tout",
                ReplaceAllAriaLabel = "Tout remplacer"
            });
        });

        component.Find("button[data-cmd=\'find\']").Click();

        var button = component.FindAll(".bit-mde-fnb").Single(b => b.TextContent == "Tout");

        // The visible label is a word; the accessible name says what it does.
        Assert.AreEqual("Tout remplacer", button.GetAttribute("aria-label"));
        Assert.AreEqual("Tout remplacer", button.GetAttribute("title"));
    }
}
