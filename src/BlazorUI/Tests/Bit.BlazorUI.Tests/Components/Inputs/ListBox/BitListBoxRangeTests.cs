using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.ListBox;

/// <summary>
/// Selecting several items of a multi select BitListBox at once: a range with Shift and the arrow keys, Space, Home, End
/// or a click, and everything with Ctrl+A.
/// </summary>
[TestClass]
public class BitListBoxRangeTests : BunitTestContext
{
    private IEnumerable<string?>? _values;
    private readonly List<string> _calls = [];

    // One to six, with the fourth disabled.
    private static List<BitListBoxItem<string>> Numbers() =>
        [.. Enumerable.Range(1, 6).Select(i => new BitListBoxItem<string> { Text = $"Item {i}", Value = $"{i}", IsDisabled = i == 4 })];

    private IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> RenderNumbers(bool multiSelect = true, bool readOnly = false, params string[] values)
    {
        _values = values;

        return RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Numbers());
            parameters.Add(p => p.MultiSelect, multiSelect);
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Bind(p => p.Values, _values, v =>
            {
                _values = v;
                _calls.Add($"={string.Join(',', v ?? [])}");
            });
            parameters.Add(p => p.OnSelectItem, (BitListBoxItem<string> i) => _calls.Add($"+{i.Value}"));
            parameters.Add(p => p.OnDeselectItem, (BitListBoxItem<string> i) => _calls.Add($"-{i.Value}"));
        });
    }

    private static void Press(IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> com, params Key[] keys)
    {
        foreach (var key in keys) com.Find("ul").KeyDown(key);
    }

    private static void Click(IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> com, int number, bool shift = false) =>
        com.FindAll("li")[number - 1].Click(new MouseEventArgs { ShiftKey = shift });

    private static int TabStop(IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> com) =>
        com.FindAll("li").Select((li, index) => (li, index)).Single(i => i.li.GetAttribute("tabindex") == "0").index + 1;

    private void AssertValues(params string[] expected) => CollectionAssert.AreEqual(expected, _values!.ToArray(), string.Join(' ', _calls));

    [TestMethod]
    public void ShiftWithAnArrowShouldSelectWhatTheKeyboardPassesAndGiveItBack()
    {
        var com = RenderNumbers();

        // The range starts at the item the keyboard was on, which is selected with the one it moves to.
        Press(com, Key.Down + Key.Shift);
        AssertValues("1", "2");

        // The disabled Item 4 is passed by.
        Press(com, Key.Down + Key.Shift, Key.Down + Key.Shift);
        AssertValues("1", "2", "3", "5");
        Assert.AreEqual(5, TabStop(com));

        // Turning back makes the range shorter.
        Press(com, Key.Up + Key.Shift, Key.Up + Key.Shift);
        AssertValues("1", "2");
        Assert.AreEqual(2, TabStop(com));
    }

    [TestMethod]
    public void ShiftWithAnArrowShouldRunThroughTheItemItStartedFrom()
    {
        var com = RenderNumbers();

        Press(com, Key.Down, Key.Down, Key.Down + Key.Shift);
        AssertValues("3", "5");

        Press(com, Key.Up + Key.Shift, Key.Up + Key.Shift);
        AssertValues("2", "3");
    }

    [TestMethod]
    public void ShiftWithAnArrowShouldSelectTheOnlyItemThereIsAtTheEndOfTheList()
    {
        var com = RenderNumbers();

        Press(com, Key.End, Key.Down + Key.Shift);

        AssertValues("6");
        Assert.AreEqual(6, TabStop(com));
    }

    [TestMethod]
    public void ARangeShouldKeepWhatWasSelectedBeforeIt()
    {
        var com = RenderNumbers(values: "6");

        Press(com, Key.Home, Key.Down + Key.Shift, Key.Down + Key.Shift, Key.Up + Key.Shift);

        AssertValues("6", "1", "2");
    }

    [TestMethod]
    public void MovingWithoutShiftShouldStartANewRange()
    {
        var com = RenderNumbers();

        Press(com, Key.Down + Key.Shift, Key.Down, Key.Down, Key.Down + Key.Shift);

        AssertValues("1", "2", "5", "6");

        // Making it shorter gives back only what the second range took.
        Press(com, Key.Up + Key.Shift);
        AssertValues("1", "2", "5");
    }

    [TestMethod]
    public void ShiftWithAClickShouldSelectFromTheItemChosenLast()
    {
        var com = RenderNumbers();

        Click(com, 2);
        Click(com, 5, shift: true);
        AssertValues("2", "3", "5");

        // The anchor stays, so another Shift+click takes another range from it.
        Click(com, 1, shift: true);
        AssertValues("2", "1");
        Assert.AreEqual(1, TabStop(com));
    }

    [TestMethod]
    public void ShiftWithAClickShouldSelectTheItemAloneWhenNoneWasChosenBefore()
    {
        var com = RenderNumbers();

        Click(com, 3, shift: true);
        AssertValues("3");

        Click(com, 5, shift: true);
        AssertValues("3", "5");
    }

    [TestMethod]
    public void ShiftWithSpaceShouldSelectFromTheItemChosenLast()
    {
        var com = RenderNumbers();

        Press(com, Key.Down, Key.Space, Key.Down, Key.Down, Key.Space + Key.Shift);

        AssertValues("2", "3", "5");
    }

    [TestMethod]
    public void ControlShiftWithHomeOrEndShouldSelectAllTheWay()
    {
        var com = RenderNumbers();

        Press(com, Key.Down, Key.Down, Key.End + Key.Control + Key.Shift);
        AssertValues("3", "5", "6");
        Assert.AreEqual(6, TabStop(com));

        Press(com, Key.Home + Key.Command + Key.Shift);
        AssertValues("1", "2", "3");
        Assert.AreEqual(1, TabStop(com));
    }

    [TestMethod]
    public void ControlAShouldSelectEveryItemThatCanBeAndTakeThemOutAgain()
    {
        // A disabled item and a value no item has are not the user's to choose, and stay as they are.
        var com = RenderNumbers(values: ["4", "2", "elsewhere"]);

        Press(com, Key.Get("a") + Key.Control);
        AssertValues("4", "2", "elsewhere", "1", "3", "5", "6");

        Press(com, Key.Get("A") + Key.Command);
        AssertValues("4", "elsewhere");
    }

    [TestMethod]
    public void ARangeShouldAssignTheValuesOnceAndNameEveryItemItChanged()
    {
        var com = RenderNumbers();

        Click(com, 1);
        _calls.Clear();

        Click(com, 5, shift: true);
        CollectionAssert.AreEqual(new[] { "=1,2,3,5", "+2", "+3", "+5" }, _calls);
        _calls.Clear();

        Click(com, 2, shift: true);
        CollectionAssert.AreEqual(new[] { "=1,2", "-3", "-5" }, _calls);
        _calls.Clear();

        // The same range again changes nothing, and says nothing.
        Click(com, 2, shift: true);
        Assert.AreEqual(0, _calls.Count);
    }

    [TestMethod]
    public void ARangeShouldStartFromTheValuesThePageHasSetSince()
    {
        var com = RenderNumbers();

        Click(com, 1);
        Click(com, 3, shift: true);
        AssertValues("1", "2", "3");

        // The page takes everything out, so a range from the same anchor brings nothing else back.
        com.Render(parameters => parameters.Add(p => p.Values, _values = ["6"]));
        Click(com, 2, shift: true);

        AssertValues("6", "1", "2");
    }

    [TestMethod]
    public void AShorterRangeShouldKeepAnItemDisabledSince()
    {
        var com = RenderNumbers();

        Click(com, 1);
        Click(com, 3, shift: true);
        AssertValues("1", "2", "3");

        // The range had taken Item 3, which the user can no longer take out.
        var items = Numbers();
        items[2].IsDisabled = true;
        com.Render(parameters => parameters.Add(p => p.Items, items));
        _calls.Clear();

        Click(com, 1, shift: true);
        AssertValues("1", "3");
        CollectionAssert.AreEqual(new[] { "=1,3", "-2" }, _calls);

        // Enabled again, it is given back like any other item of the range.
        com.Render(parameters => parameters.Add(p => p.Items, Numbers()));
        Click(com, 1, shift: true);
        AssertValues("1");
    }

    [TestMethod]
    public void AShorterRangeShouldKeepTheValueOfAnItemGoneSince()
    {
        var com = RenderNumbers();

        Click(com, 1);
        Click(com, 3, shift: true);

        com.Render(parameters => parameters.Add(p => p.Items, Numbers().Where(i => i.Value != "3").ToList()));
        Click(com, 1, shift: true);

        AssertValues("1", "3");
    }

    [TestMethod]
    public void SelectingSeveralItemsShouldNameThemWhateverThePageMakesOfThemMeanwhile()
    {
        var items = Numbers();
        List<string?> selected = [];

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            // The page gives an item another value as it takes the values, before it is told of the items.
            parameters.Bind(p => p.Values, _values = [], v =>
            {
                _values = v;
                items[1].Value = "changed";
            });
            parameters.Add(p => p.OnSelectItem, (BitListBoxItem<string> i) => selected.Add(i.Text));
        });

        Press(com, Key.Get("a") + Key.Control);

        AssertValues("1", "2", "3", "5", "6");
        CollectionAssert.AreEqual(new[] { "Item 1", "Item 2", "Item 3", "Item 5", "Item 6" }, selected);
    }

    [TestMethod]
    public void ARangeShouldStartFromItsItemWhereverItHasMoved()
    {
        var com = RenderNumbers();

        Click(com, 2);

        // Turned around, so the anchor (2) is the fifth item, and the third one is 4, which is disabled.
        com.Render(parameters => parameters.Add(p => p.Items, Enumerable.Reverse(Numbers()).ToList()));
        Click(com, 2, shift: true);

        AssertValues("2", "5", "3");
    }

    [TestMethod]
    public void ReadOnlyBitListBoxShouldMoveOverARangeWithoutSelectingIt()
    {
        var com = RenderNumbers(readOnly: true, values: "1");

        Press(com, Key.Down + Key.Shift, Key.Get("a") + Key.Control);
        Click(com, 5, shift: true);

        AssertValues("1");
        Assert.AreEqual(0, _calls.Count);
        Assert.AreEqual(5, TabStop(com));
    }

    [TestMethod]
    public void SingleSelectBitListBoxShouldTakeNoRange()
    {
        string? value = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Numbers());
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        Click(com, 1);
        Click(com, 3, shift: true);
        Assert.AreEqual("3", value);

        Press(com, Key.Get("a") + Key.Control);
        Assert.AreEqual("3", value);

        // Shift takes nothing from an arrow key where there is nothing to extend.
        Press(com, Key.Up + Key.Shift);
        Assert.AreEqual("2", value);
        Assert.AreEqual(1, com.FindAll("[aria-selected=true]").Count);
    }

    [TestMethod]
    public void TheKeysOfThePageShouldBeLeftAlone()
    {
        var com = RenderNumbers();

        Press(com, Key.Space + Key.Alt + Key.Shift, Key.Get("a") + Key.Control + Key.Alt, Key.Get("a") + Key.Control + Key.Shift);

        AssertValues();
        Assert.AreEqual(1, TabStop(com));
    }
}
