using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CommandPalette;

/// <summary>
/// <see cref="BitCommandPaletteHighlightedText"/>: a text with the characters at the given positions wrapped in marks, one
/// mark per run of matched characters, widened to whole grapheme clusters, and the text left as it is without any.
/// </summary>
[TestClass]
public class BitCommandPaletteHighlightedTextTests : BunitTestContext
{
    [TestMethod]
    public void Without_positions_the_text_is_rendered_as_it_is()
    {
        var withNone = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "Open settings"));
        var withEmpty = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "Open settings").Add(x => x.Positions, []));

        Assert.AreEqual("Open settings", withNone.Markup);
        Assert.AreEqual("Open settings", withEmpty.Markup);
    }

    [TestMethod]
    public void Without_a_text_nothing_is_rendered()
    {
        var withNull = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, (string?)null).Add(x => x.Positions, [0, 1]));
        var withEmpty = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "").Add(x => x.Positions, [0, 1]));

        Assert.AreEqual(string.Empty, withNull.Markup);
        Assert.AreEqual(string.Empty, withEmpty.Markup);
    }

    [TestMethod]
    public void Adjacent_positions_are_marked_as_one_run()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "settings").Add(x => x.Positions, [0, 1, 2]));

        var mark = cut.Find("mark");
        Assert.HasCount(1, cut.FindAll("mark"));
        Assert.AreEqual("set", mark.TextContent);
        Assert.AreEqual("settings", cut.Nodes.Select(n => n.TextContent).Aggregate(string.Concat));
    }

    [TestMethod]
    public void Each_run_of_positions_gets_a_mark_of_its_own()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "open file").Add(x => x.Positions, [0, 5, 6, 8]));

        AssertSequence.AreEqual(["o", "fi", "e"], cut.FindAll("mark").Select(m => m.TextContent));
        Assert.AreEqual("<mark class=\"bit-cpl-mark\" data-bit-cpl=\"mark\">o</mark>pen <mark class=\"bit-cpl-mark\" data-bit-cpl=\"mark\">fi</mark>l<mark class=\"bit-cpl-mark\" data-bit-cpl=\"mark\">e</mark>", cut.Markup);
    }

    [TestMethod]
    public void A_mark_carries_the_class_and_the_data_attribute_of_the_palette()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "abc").Add(x => x.Positions, [1]));

        var mark = cut.Find("mark");
        Assert.AreEqual("bit-cpl-mark", mark.GetAttribute("class"));
        Assert.AreEqual("mark", mark.GetAttribute("data-bit-cpl"));
    }

    [TestMethod]
    public void The_order_and_the_repetition_of_the_positions_change_nothing()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "abcdef").Add(x => x.Positions, [4, 1, 3, 1, 4]));

        AssertSequence.AreEqual(["b", "de"], cut.FindAll("mark").Select(m => m.TextContent));
    }

    [TestMethod]
    public void Positions_outside_of_the_text_mark_nothing()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "abc").Add(x => x.Positions, [-1, 3, 42]));

        Assert.IsEmpty(cut.FindAll("mark"));
        Assert.AreEqual("abc", cut.Markup);
    }

    [TestMethod]
    public void The_whole_text_can_be_marked()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "abc").Add(x => x.Positions, [0, 1, 2]));

        Assert.AreEqual("<mark class=\"bit-cpl-mark\" data-bit-cpl=\"mark\">abc</mark>", cut.Markup);
    }

    [TestMethod]
    public void The_text_is_encoded_marked_or_not()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "<b>&</b>").Add(x => x.Positions, [0, 1, 2]));

        Assert.IsEmpty(cut.FindAll("b"));
        Assert.AreEqual("<b>", cut.Find("mark").TextContent);
        Assert.AreEqual("<b>&</b>", cut.Nodes.Select(n => n.TextContent).Aggregate(string.Concat));
    }

    [TestMethod]
    public void New_positions_move_the_marks()
    {
        var cut = Context.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "abc").Add(x => x.Positions, [0]));

        cut.Render(p => p.Add(x => x.Positions, [2]));

        AssertSequence.AreEqual(["c"], cut.FindAll("mark").Select(m => m.TextContent));
    }

    [TestMethod]
    public void A_match_on_part_of_a_grapheme_marks_all_of_it()
    {
        // A decomposed é: the combining acute goes with its e.
        AssertSequence.AreEqual([false, false, false, true, true], BitCommandPaletteHighlightedText.HitMask("café", [3]));
        // Both halves of a surrogate pair.
        AssertSequence.AreEqual([true, true, false], BitCommandPaletteHighlightedText.HitMask("🚀x", [1]));
        // Plain text is left as it was, and out-of-range positions are ignored.
        AssertSequence.AreEqual([true, false, true], BitCommandPaletteHighlightedText.HitMask("abc", [0, 2, 9, -1]));
    }

    [TestMethod]
    public void No_mark_splits_a_grapheme()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<BitCommandPaletteHighlightedText>(p => p.Add(x => x.Text, "café bar").Add(x => x.Positions, [3]));

        Assert.AreEqual("é", cut.Find("mark").TextContent);
    }
}
