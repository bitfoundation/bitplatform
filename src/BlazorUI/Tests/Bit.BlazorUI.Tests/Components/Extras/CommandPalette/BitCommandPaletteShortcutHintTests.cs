using System.Linq;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CommandPalette;

/// <summary>
/// <see cref="BitCommandPaletteShortcutHint"/> on its own: its key caps per platform, the words a screen reader hears in
/// their place, its class and style hooks, and the word between the chords of a sequence wherever it comes from. Its
/// direction and the spacing of its caps are pinned in <see cref="BitCommandPaletteAccessibilityTests"/>.
/// </summary>
[TestClass]
public class BitCommandPaletteShortcutHintTests : BunitTestContext
{
    [TestMethod]
    public void A_hint_without_a_shortcut_renders_nothing()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p.Add(x => x.Shortcut, (BitCommandPaletteKeyboardShortcut?)null));

        Assert.AreEqual(string.Empty, cut.Markup.Trim());
    }

    [TestMethod]
    public void A_hint_takes_its_shortcut_as_a_string()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p.Add(x => x.Shortcut, "Ctrl+Alt+Delete"));

        AssertSequence.AreEqual(["Ctrl", "Alt", "Del"], cut.FindAll("kbd.bit-cpl-kbd").Select(k => k.TextContent));
        Assert.AreEqual("Ctrl+Alt+Del", cut.Find(".bit-cpl-vhd").TextContent);
    }

    [TestMethod]
    public void A_hint_shows_the_macOS_symbols_when_asked_to()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p
            .Add(x => x.Shortcut, "Mod+Shift+P")
            .Add(x => x.MacKeys, true));

        AssertSequence.AreEqual(["⌘", "⇧", "P"], cut.FindAll("kbd").Select(k => k.TextContent));
        Assert.AreEqual("⌘⇧P", cut.Find(".bit-cpl-vhd").TextContent);
    }

    [TestMethod]
    public void A_hint_shows_the_names_of_the_keys_elsewhere()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p
            .Add(x => x.Shortcut, "Mod+Shift+P")
            .Add(x => x.MacKeys, false));

        AssertSequence.AreEqual(["Ctrl", "Shift", "P"], cut.FindAll("kbd").Select(k => k.TextContent));
        Assert.AreEqual("Ctrl+Shift+P", cut.Find(".bit-cpl-vhd").TextContent);
    }

    [TestMethod]
    public void A_single_chord_has_no_word_between_chords()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p.Add(x => x.Shortcut, "Ctrl+K"));

        Assert.IsEmpty(cut.FindAll(".bit-cpl-shortcut-then"));
    }

    [TestMethod]
    public void A_sequence_puts_a_word_between_each_two_chords()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p
            .Add(x => x.Shortcut, "G Shift+I K")
            .Add(x => x.Strings, new BitCommandPaletteStrings { ShortcutThen = "dann" }));

        var thens = cut.FindAll(".bit-cpl-shortcut-then");
        Assert.HasCount(2, thens);
        Assert.IsTrue(thens.All(t => t.TextContent == "dann"));
        Assert.HasCount(4, cut.FindAll("kbd"));
        Assert.AreEqual("G dann Shift+I dann K", cut.Find(".bit-cpl-vhd").TextContent);
    }

    [TestMethod]
    public void Without_strings_or_options_a_sequence_says_then()
    {
        // No AddBitBlazorUIExtrasServices: there are no options to take the word from.
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p.Add(x => x.Shortcut, "G I"));

        Assert.AreEqual("then", cut.Find(".bit-cpl-shortcut-then").TextContent);
        Assert.AreEqual("G then I", cut.Find(".bit-cpl-vhd").TextContent);
    }

    [TestMethod]
    public void The_strings_of_a_hint_win_over_the_options()
    {
        Services.AddBitBlazorUIExtrasServices();
        Services.GetRequiredService<BitCommandPaletteOptions>().Strings = new BitCommandPaletteStrings { ShortcutThen = "puis" };

        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p
            .Add(x => x.Shortcut, "G I")
            .Add(x => x.Strings, new BitCommandPaletteStrings { ShortcutThen = "dann" }));

        Assert.AreEqual("G dann I", cut.Find(".bit-cpl-vhd").TextContent);
    }

    [TestMethod]
    public void A_hint_takes_its_class_and_style()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p
            .Add(x => x.Shortcut, "Ctrl+K")
            .Add(x => x.Class, "mine")
            .Add(x => x.Style, "opacity:.5"));

        var hint = cut.Find("[data-bit-cpl=shortcut]");
        Assert.Contains("bit-cpl-shortcut", hint.ClassList);
        Assert.Contains("mine", hint.ClassList);
        Assert.AreEqual("opacity:.5", hint.GetAttribute("style"));
    }

    [TestMethod]
    public void A_hint_without_a_class_or_a_style_carries_its_own_class_alone()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p.Add(x => x.Shortcut, "Ctrl+K"));

        var hint = cut.Find("[data-bit-cpl=shortcut]");
        AssertSequence.AreEqual(["bit-cpl-shortcut"], hint.ClassList);
        Assert.IsFalse(hint.HasAttribute("style"));
    }

    [TestMethod]
    public void A_hint_follows_a_new_shortcut()
    {
        var cut = Context.Render<BitCommandPaletteShortcutHint>(p => p.Add(x => x.Shortcut, "Ctrl+K"));

        cut.Render(p => p.Add(x => x.Shortcut, "Alt+F4"));

        AssertSequence.AreEqual(["Alt", "F4"], cut.FindAll("kbd").Select(k => k.TextContent));
    }
}
