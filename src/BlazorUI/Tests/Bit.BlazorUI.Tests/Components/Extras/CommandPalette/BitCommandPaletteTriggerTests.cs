using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CommandPalette;

/// <summary>
/// The <see cref="BitCommandPaletteTrigger"/> as a component of the library: the native button it renders, its parts and
/// their class and style hooks, what a press opens, its disabled state and the platform whose keys it shows. The name it
/// is announced by is pinned in <see cref="BitCommandPaletteBrowserCallTests"/>.
/// </summary>
[TestClass]
public class BitCommandPaletteTriggerTests : BunitTestContext
{
    private IBitCommandPaletteService _service = default!;
    private BunitJSModuleInterop _jsHandle = default!;

    [TestInitialize]
    public void Initialize()
    {
        Services.AddBitBlazorUIExtrasServices();
        Services.AddBitCommandPaletteInMemoryHistoryStore();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        _jsHandle = Context.JSInterop.SetupModule(BitCommandPaletteTestJs.Setup, _ => true);
        _jsHandle.Setup<bool>("isMac").SetResult(false);
        _service = Services.GetRequiredService<IBitCommandPaletteService>();
    }

    [TestMethod]
    public void The_trigger_is_a_native_button_carrying_its_root_class()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p
            .Add(x => x.Id, "open-palette")
            .Add(x => x.Class, "mine")
            .Add(x => x.Style, "margin:2px")
            .Add(x => x.HtmlAttributes, new Dictionary<string, object> { ["data-test"] = "trigger" }));

        var button = trigger.Find("button");
        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual("open-palette", button.Id);
        Assert.AreEqual("trigger", button.GetAttribute("data-bit-cpl"));
        Assert.AreEqual("trigger", button.GetAttribute("data-test"));
        Assert.Contains("bit-cpt", button.ClassList);
        Assert.Contains("mine", button.ClassList);
        StringAssert.Contains(button.GetAttribute("style"), "margin:2px");
        Assert.IsFalse(button.HasAttribute("disabled"));
        Assert.IsNull(button.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void The_trigger_shows_an_icon_its_label_and_the_shortcut_of_the_palette()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>();

        var icon = trigger.Find("svg.bit-cpt-ico");
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
        Assert.AreEqual("false", icon.GetAttribute("focusable"));
        Assert.AreEqual("Search", trigger.Find(".bit-cpt-lbl").TextContent);
        Assert.Contains("bit-cpt-sct", trigger.Find("[data-bit-cpl=shortcut]").ClassList);
        AssertSequence.AreEqual(["Ctrl", "K"], trigger.FindAll(".bit-cpl-kbd").Select(k => k.TextContent));
    }

    [TestMethod]
    public void The_trigger_shows_its_own_label()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.Label, "Find anything"));

        Assert.AreEqual("Find anything", trigger.Find(".bit-cpt-lbl").TextContent);
    }

    [TestMethod]
    public void An_empty_label_leaves_the_icon_alone()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.Label, "").Add(x => x.ShowShortcut, false));

        Assert.AreEqual(1, trigger.FindAll("svg.bit-cpt-ico").Count);
        Assert.AreEqual(string.Empty, trigger.Find(".bit-cpt-lbl").TextContent);
    }

    [TestMethod]
    public void A_trigger_that_hides_its_shortcut_still_says_which_keys_open_the_palette()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.ShowShortcut, false));

        Assert.IsEmpty(trigger.FindAll("[data-bit-cpl=shortcut]"));
        Assert.AreEqual("Control+K", trigger.Find("button").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void The_trigger_takes_its_shortcut_from_the_palette()
    {
        Context.Render<BitCommandPalette>(p => p.Add(x => x.ToggleShortcut, "Ctrl+Shift+P"));
        var trigger = Context.Render<BitCommandPaletteTrigger>();

        AssertSequence.AreEqual(["Ctrl", "Shift", "P"], trigger.FindAll(".bit-cpl-kbd").Select(k => k.TextContent));
        Assert.AreEqual("Control+Shift+P", trigger.Find("button").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void A_trigger_with_its_own_content_shows_that_content_alone()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.AddChildContent("<span class=\"own\">Go</span>"));

        var button = trigger.Find("button");
        Assert.IsNotNull(button.QuerySelector(".own"));
        Assert.IsNull(button.QuerySelector(".bit-cpt-ico"));
        Assert.IsNull(button.QuerySelector(".bit-cpt-lbl"));
        Assert.IsNull(button.QuerySelector("[data-bit-cpl=shortcut]"));
        // The palette's shortcut is still announced, though no hint shows it.
        Assert.AreEqual("Control+K", button.GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void The_parts_of_the_trigger_take_their_classes_and_styles()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p
            .Add(x => x.Classes, new BitCommandPaletteTriggerClassStyles { Root = "root-class", Icon = "icon-class", Label = "label-class" })
            .Add(x => x.Styles, new BitCommandPaletteTriggerClassStyles { Root = "color:red", Icon = "width:20px", Label = "font-weight:600" }));

        var button = trigger.Find("button");
        Assert.Contains("root-class", button.ClassList);
        StringAssert.Contains(button.GetAttribute("style"), "color:red");

        var icon = trigger.Find(".bit-cpt-ico");
        Assert.Contains("icon-class", icon.ClassList);
        Assert.AreEqual("width:20px", icon.GetAttribute("style"));

        var label = trigger.Find(".bit-cpt-lbl");
        Assert.Contains("label-class", label.ClassList);
        Assert.AreEqual("font-weight:600", label.GetAttribute("style"));
    }

    [TestMethod]
    public void The_trigger_follows_its_dir()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.Dir, BitDir.Rtl));

        var button = trigger.Find("button");
        Assert.AreEqual("rtl", button.GetAttribute("dir"));
        Assert.Contains("bit-rtl", button.ClassList);
    }

    [TestMethod]
    public async Task Pressing_the_trigger_opens_the_palette()
    {
        _service.Register(BitCommandPaletteCmd.New("Alpha"));
        var palette = Context.Render<BitCommandPalette>();
        var trigger = Context.Render<BitCommandPaletteTrigger>();

        Assert.IsFalse(_service.IsOpen);
        await trigger.InvokeAsync(() => trigger.Find("button").Click());

        palette.WaitForAssertion(() => Assert.AreEqual("true", palette.Find("dialog").GetAttribute("data-open")));
        Assert.IsTrue(_service.IsOpen);
    }

    [TestMethod]
    public async Task The_trigger_opens_the_palette_on_the_page_of_a_command()
    {
        _service.Register(
            BitCommandPaletteCmd.Page("Theme", BitCommandPaletteCmd.New("Dark"), BitCommandPaletteCmd.New("Light")).Id("theme"),
            BitCommandPaletteCmd.New("Elsewhere"));
        var palette = Context.Render<BitCommandPalette>();
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.PageCommandId, "theme"));

        await trigger.InvokeAsync(() => trigger.Find("button").Click());

        palette.WaitForAssertion(() =>
        {
            Assert.AreEqual("true", palette.Find("dialog").GetAttribute("data-open"));
            AssertSequence.AreEqual(["Dark", "Light"], palette.FindAll("[data-bit-cpl=item] .bit-cpl-item-label").Select(t => t.TextContent.Trim()));
        });
    }

    [TestMethod]
    public async Task The_trigger_opens_the_palette_with_its_query()
    {
        _service.Register(BitCommandPaletteCmd.New("Alpha"), BitCommandPaletteCmd.New("Beta"));
        var palette = Context.Render<BitCommandPalette>();
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.Query, "bet"));

        await trigger.InvokeAsync(() => trigger.Find("button").Click());

        palette.WaitForAssertion(() =>
        {
            Assert.AreEqual("bet", palette.Instance.Query);
            AssertSequence.AreEqual(["Beta"], palette.FindAll("[data-bit-cpl=item] .bit-cpl-item-label").Select(t => t.TextContent.Trim()));
        });
    }

    [TestMethod]
    public async Task A_disabled_trigger_says_so_and_opens_nothing()
    {
        _service.Register(BitCommandPaletteCmd.New("Alpha"));
        var palette = Context.Render<BitCommandPalette>();
        var trigger = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.Disabled, true));

        var button = trigger.Find("button");
        Assert.IsTrue(button.HasAttribute("disabled"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
        Assert.Contains("bit-dis", button.ClassList);

        // A click still delivered to it - by a script, say - opens nothing either.
        await trigger.InvokeAsync(() => button.Click());

        Assert.IsFalse(_service.IsOpen);
        Assert.AreEqual("false", palette.Find("dialog").GetAttribute("data-open"));
    }

    [TestMethod]
    public void The_trigger_shows_the_keys_of_the_platform_the_palette_detected()
    {
        _jsHandle.Setup<bool>("isMac").SetResult(true);
        Context.Render<BitCommandPalette>();
        var trigger = Context.Render<BitCommandPaletteTrigger>();
        var forced = Context.Render<BitCommandPaletteTrigger>(p => p.Add(x => x.MacKeys, false));

        trigger.WaitForAssertion(() =>
        {
            AssertSequence.AreEqual(["⌘", "K"], trigger.FindAll(".bit-cpl-kbd").Select(k => k.TextContent));
            Assert.AreEqual("Meta+K", trigger.Find("button").GetAttribute("aria-keyshortcuts"));
        });

        // A trigger told which keys to show keeps them whatever the platform.
        AssertSequence.AreEqual(["Ctrl", "K"], forced.FindAll(".bit-cpl-kbd").Select(k => k.TextContent));
        Assert.AreEqual("Control+K", forced.Find("button").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public async Task A_removed_trigger_no_longer_follows_the_palette()
    {
        var trigger = Context.Render<BitCommandPaletteTrigger>();
        var renders = trigger.RenderCount;

        await trigger.Instance.DisposeAsync();
        Context.Render<BitCommandPalette>(p => p.Add(x => x.ToggleShortcut, "Mod+P"));

        Assert.AreEqual(renders, trigger.RenderCount);
    }
}
