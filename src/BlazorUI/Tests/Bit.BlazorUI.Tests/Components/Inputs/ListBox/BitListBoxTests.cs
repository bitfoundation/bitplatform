using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.ListBox;

[TestClass]
public class BitListBoxTests : BunitTestContext
{
    private const string FocusElement = "Blazor._internal.domWrapper.focus";
    private const string FocusOption = "BitBlazorUI.Utils.focusOption";
    private const string TrackFocus = "BitBlazorUI.Utils.trackFocus";
    private const string FollowFocus = "BitBlazorUI.Utils.followFocus";

    private static List<BitListBoxItem<string>> Fruits() =>
    [
        new() { Text = "Apple", Value = "apple", Key = "apple" },
        new() { Text = "Avocado", Value = "avocado" },
        new() { Text = "Banana", Value = "banana", IsDisabled = true },
        new() { Text = "Blueberry", Value = "blueberry" },
        new() { Text = "Cherry", Value = "cherry" }
    ];

    private static string[] Selected(IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> com) =>
        com.FindAll("li[role=option][aria-selected=true]").Select(o => o.TextContent.Trim()).ToArray();

    private static string?[] TabIndexes(IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> com) =>
        com.FindAll("li[role=option]").Select(o => o.GetAttribute("tabindex")).ToArray();

    private static void Press(IRenderedComponent<BitListBox<BitListBoxItem<string>, string>> com, Key key) =>
        com.Find("ul[role=listbox]").KeyDown(key);

    private string LastFocused(string identifier = FocusOption) => ((ElementReference)Context.JSInterop.Invocations[identifier].Last().Arguments[0]!).Id;

    [TestMethod]
    public void BitListBoxShouldKeepAnIdPassedForTheListbox()
    {
        // Nothing of the component reads an id of the listbox, so it writes none over the one the page gives it.
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["id"] = "fruits" });
        });

        Assert.AreEqual("fruits", com.Find("ul[role=listbox]").Id);
    }

    [TestMethod]
    public void BitListBoxShouldRenderAListboxOfOptionsWithOneTabStop()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Label, "Fruit");
        });

        var list = com.Find("ul");
        var label = com.Find(".bit-lbx-lbl");

        Assert.AreEqual("listbox", list.GetAttribute("role"));
        Assert.AreEqual(label.Id, list.GetAttribute("aria-labelledby"));
        Assert.IsNull(list.GetAttribute("aria-multiselectable"));
        Assert.AreEqual(5, com.FindAll("li[role=option]").Count);
        Assert.IsTrue(com.FindAll("li[role=option]").All(o => o.GetAttribute("aria-selected") == "false"));

        // The list is reached by one Tab: the first item that can be selected, with nothing selected yet.
        CollectionAssert.AreEqual(new[] { "0", "-1", "-1", "-1", "-1" }, TabIndexes(com));
        Assert.AreEqual("true", com.FindAll("li")[2].GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitListBoxShouldBeNamedByItsAriaLabelWithoutALabel()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.AriaLabel, "Fruits");
        });

        Assert.AreEqual("Fruits", com.Find("ul").GetAttribute("aria-label"));
        Assert.IsNull(com.Find("ul").GetAttribute("aria-labelledby"));
        Assert.AreEqual(0, com.FindAll(".bit-lbx-lbl").Count);
    }

    [TestMethod]
    public void BitListBoxShouldSelectAClickedItem()
    {
        string? bound = null;
        var selected = new List<string?>();
        var changes = new List<string?>();

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Bind(p => p.Value, bound, v => bound = v);
            parameters.Add(p => p.OnSelectItem, (BitListBoxItem<string> i) => selected.Add(i.Text));
            parameters.Add(p => p.OnChange, (string? v) => changes.Add(v));
        });

        com.FindAll("li")[3].Click();

        Assert.AreEqual("blueberry", bound);
        CollectionAssert.AreEqual(new[] { "Blueberry" }, Selected(com));
        CollectionAssert.AreEqual(new[] { "Blueberry" }, selected);
        CollectionAssert.AreEqual(new[] { "blueberry" }, changes);

        // The selected item is the tab stop now.
        CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "0", "-1" }, TabIndexes(com));

        // Clicking it again changes nothing, and a disabled item cannot be clicked into the selection.
        com.FindAll("li")[3].Click();
        com.FindAll("li")[2].Click();

        Assert.AreEqual("blueberry", bound);
        Assert.AreEqual(1, selected.Count);
    }

    [TestMethod]
    public void BitListBoxShouldMoveAndSelectWithTheArrowKeysPassingDisabledItemsBy()
    {
        string? bound = "avocado";

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        // The selection follows the keyboard in single select mode, over the disabled Banana.
        Press(com, Key.Down);

        Assert.AreEqual("blueberry", bound);
        CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "0", "-1" }, TabIndexes(com));
        Assert.IsTrue(Context.JSInterop.Invocations[FocusOption].Count > 0, "the focus is moved to the item.");

        Press(com, Key.End);
        Assert.AreEqual("cherry", bound);

        // The end of the list is where it stops: no wrapping.
        Press(com, Key.Down);
        Assert.AreEqual("cherry", bound);

        Press(com, Key.Home);
        Assert.AreEqual("apple", bound);

        Press(com, Key.Up);
        Assert.AreEqual("apple", bound);
    }

    [TestMethod]
    [DataRow("c", "cherry")]
    [DataRow("B", "blueberry")] // case aside, and past the disabled Banana
    public void BitListBoxShouldMoveToAnItemByTypingTheStartOfItsText(string key, string expected)
    {
        string? bound = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        Press(com, Key.Get(key));

        Assert.AreEqual(expected, bound);
    }

    [TestMethod]
    public void BitListBoxShouldMoveOnToTheNextItemWhenTheSameLetterIsTypedAgain()
    {
        string? bound = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        // The keyboard starts on Apple, so "a" moves on to the next one, then around to the start and on again.
        Press(com, Key.Get("a"));
        Assert.AreEqual("avocado", bound);
        Press(com, Key.Get("a"));
        Assert.AreEqual("apple", bound);
        Press(com, Key.Get("a"));
        Assert.AreEqual("avocado", bound);
    }

    [TestMethod]
    public void BitListBoxShouldMatchWhatIsTypedTogether()
    {
        string? bound = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        Press(com, Key.Get("a"));
        Press(com, Key.Get("v"));

        Assert.AreEqual("avocado", bound);
    }

    [TestMethod]
    public void BitListBoxShouldFindAnAccentedTextByItsPlainLettersWhereTheCultureFoldsThem()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

        try
        {
            string? bound = null;

            var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
            {
                parameters.Add(p => p.Items,
                [
                    new() { Text = "Apple", Value = "apple" },
                    new() { Text = "Éclair", Value = "eclair" },
                    new() { Text = "Fig", Value = "fig" }
                ]);
                parameters.Bind(p => p.Value, bound, v => bound = v);
            });

            // The accent is a mark on the letter in English, so the plain letter finds the item.
            Press(com, Key.Get("e"));

            Assert.AreEqual("eclair", bound);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void MultiSelectBitListBoxShouldAddAndTakeOutItemsOfTheSelection()
    {
        IEnumerable<string?>? bound = null;
        var selected = new List<string?>();
        var deselected = new List<string?>();

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
            parameters.Bind(p => p.Values, bound, v => bound = v);
            parameters.Add(p => p.OnSelectItem, (BitListBoxItem<string> i) => selected.Add(i.Text));
            parameters.Add(p => p.OnDeselectItem, (BitListBoxItem<string> i) => deselected.Add(i.Text));
        });

        Assert.AreEqual("true", com.Find("ul").GetAttribute("aria-multiselectable"));
        Assert.AreEqual(5, com.FindAll(".bit-lbx-chk").Count);

        com.FindAll("li")[0].Click();
        com.FindAll("li")[4].Click();

        CollectionAssert.AreEqual(new[] { "apple", "cherry" }, bound!.ToArray());
        CollectionAssert.AreEqual(new[] { "Apple", "Cherry" }, Selected(com));
        Assert.AreEqual(2, com.FindAll(".bit-lbx-sel .bit-lbx-chk .bit-icon--CheckMark").Count);

        com.FindAll("li")[0].Click();

        CollectionAssert.AreEqual(new[] { "cherry" }, bound!.ToArray());
        CollectionAssert.AreEqual(new[] { "Apple", "Cherry" }, selected);
        CollectionAssert.AreEqual(new[] { "Apple" }, deselected);
    }

    [TestMethod]
    public void MultiSelectBitListBoxShouldMoveWithTheArrowsAndChooseWithSpace()
    {
        IEnumerable<string?>? bound = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
            parameters.Bind(p => p.Values, bound, v => bound = v);
        });

        // Moving only moves.
        Press(com, Key.Down);
        Assert.IsNull(bound);
        CollectionAssert.AreEqual(new[] { "-1", "0", "-1", "-1", "-1" }, TabIndexes(com));

        Press(com, Key.Space);
        Press(com, Key.Down);
        Press(com, Key.Enter);

        CollectionAssert.AreEqual(new[] { "avocado", "blueberry" }, bound!.ToArray());

        // Space with Ctrl is the browser's, not the list box's.
        Press(com, Key.Space + Key.Control);
        CollectionAssert.AreEqual(new[] { "avocado", "blueberry" }, bound!.ToArray());

        Press(com, Key.Space);
        CollectionAssert.AreEqual(new[] { "avocado" }, bound!.ToArray());
    }

    [TestMethod]
    public void BitListBoxShouldStartWithItsDefaultValues()
    {
        var single = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.DefaultValue, "cherry");
        });

        CollectionAssert.AreEqual(new[] { "Cherry" }, Selected(single));
        CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "-1", "0" }, TabIndexes(single));

        // Uncontrolled, the user's choice stands.
        single.FindAll("li")[0].Click();
        CollectionAssert.AreEqual(new[] { "Apple" }, Selected(single));

        var multi = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.DefaultValues, new[] { "apple", "blueberry" });
        });

        CollectionAssert.AreEqual(new[] { "Apple", "Blueberry" }, Selected(multi));

        multi.FindAll("li")[0].Click();
        CollectionAssert.AreEqual(new[] { "Blueberry" }, Selected(multi));
    }

    [TestMethod]
    public void BitListBoxShouldNotTakeTheDefaultOfTheValueTypeForASelection()
    {
        var items = new List<BitListBoxItem<int>>
        {
            new() { Text = "Zero", Value = 0 },
            new() { Text = "One", Value = 1 }
        };

        var com = RenderComponent<BitListBox<BitListBoxItem<int>, int>>(parameters => parameters.Add(p => p.Items, items));

        // Value is 0 while nothing is chosen, which is not a choice of Zero.
        Assert.AreEqual(0, com.FindAll("[aria-selected=true]").Count);

        com.FindAll("li")[0].Click();

        Assert.AreEqual("true", com.FindAll("li")[0].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitListBoxBoundOneWayShouldKeepItsSelection()
    {
        var single = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, "apple");
        });

        single.FindAll("li")[4].Click();
        CollectionAssert.AreEqual(new[] { "Apple" }, Selected(single));

        var multi = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Values, new[] { "apple" });
        });

        multi.FindAll("li")[4].Click();
        CollectionAssert.AreEqual(new[] { "Apple" }, Selected(multi));
    }

    [TestMethod]
    public void ReadOnlyBitListBoxShouldLetTheKeyboardMoveButNotChoose()
    {
        string? bound = "apple";

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        Assert.AreEqual("true", com.Find("ul").GetAttribute("aria-readonly"));

        Press(com, Key.Down);
        com.FindAll("li")[4].Click();

        Assert.AreEqual("apple", bound);
        CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "-1", "0" }, TabIndexes(com));
    }

    [TestMethod]
    public void DisabledBitListBoxShouldTakeNoFocusAndNoChoice()
    {
        string? bound = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        Assert.IsTrue(com.Find(".bit-lbx").ClassList.Contains("bit-dis"));
        Assert.AreEqual("true", com.Find("ul").GetAttribute("aria-disabled"));
        Assert.IsTrue(TabIndexes(com).All(t => t == "-1"));
        Assert.IsTrue(com.FindAll("li").All(o => o.GetAttribute("aria-disabled") == "true"));

        com.FindAll("li")[0].Click();
        Press(com, Key.Down);

        Assert.IsNull(bound);
    }

    [TestMethod]
    public void BitListBoxShouldSayWhatIsWrongWithTheSelection()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.ErrorMessage, "Pick one");
        });

        var list = com.Find("ul");
        var error = com.Find(".bit-lbx-err");

        Assert.AreEqual("true", list.GetAttribute("aria-required"));
        Assert.AreEqual("true", list.GetAttribute("aria-invalid"));
        Assert.AreEqual(error.Id, list.GetAttribute("aria-describedby"));
        Assert.AreEqual("Pick one", error.TextContent);
        Assert.IsTrue(com.Find(".bit-lbx").ClassList.Contains("bit-inv"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, null);
            parameters.Add(p => p.Invalid, true);
        });

        Assert.AreEqual("true", com.Find("ul").GetAttribute("aria-invalid"));
        Assert.AreEqual(0, com.FindAll(".bit-lbx-err").Count);
        Assert.IsNull(com.Find("ul").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitListBoxShouldBeValidatedWithItsEditForm()
    {
        var com = RenderComponent<BitListBoxFormTest>();

        com.Find("form").Submit();

        Assert.AreEqual(0, com.Instance.ValidSubmits);
        Assert.AreEqual("Pick a fruit", com.Find("#single .bit-lbx-err").TextContent);
        Assert.AreEqual("Pick two fruits", com.Find("#multi .bit-lbx-err").TextContent);
        Assert.AreEqual("true", com.Find("#single ul").GetAttribute("aria-invalid"));

        // A choice validates its field again: the single one at once, the multi one once it holds two.
        com.FindAll("#single li")[1].Click();
        Assert.AreEqual("banana", com.Instance.Model.Fruit);
        Assert.AreEqual(0, com.FindAll("#single .bit-lbx-err").Count);

        com.FindAll("#multi li")[0].Click();
        Assert.AreEqual("Pick two fruits", com.Find("#multi .bit-lbx-err").TextContent);
        com.FindAll("#multi li")[2].Click();
        Assert.AreEqual(0, com.FindAll("#multi .bit-lbx-err").Count);
        CollectionAssert.AreEqual(new[] { "apple", "cherry" }, com.Instance.Model.Fruits!.ToArray());

        com.Find("form").Submit();
        Assert.AreEqual(1, com.Instance.ValidSubmits);
    }

    [TestMethod]
    public void BitListBoxShouldRenderTheIconDescriptionTitleAndAriaLabelOfAnItem()
    {
        var items = Fruits();
        items[0].IconName = "Heart";
        items[0].Description = "Red or green";
        items[0].Title = "An apple a day";
        items[1].AriaLabel = "Avocado, ripe";

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters => parameters.Add(p => p.Items, items));

        var first = com.FindAll("li")[0];

        Assert.IsTrue(first.QuerySelector(".bit-lbx-ico")!.ClassList.Contains("bit-icon--Heart"));
        Assert.AreEqual("true", first.QuerySelector(".bit-lbx-ico")!.GetAttribute("aria-hidden"));
        Assert.AreEqual("Red or green", first.QuerySelector(".bit-lbx-dsc")!.TextContent);
        Assert.AreEqual("An apple a day", first.GetAttribute("title"));
        Assert.AreEqual("Avocado, ripe", com.FindAll("li")[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitListBoxShouldApplyTheClassesAndStylesOfEveryPart()
    {
        var items = Fruits();
        items[0].Class = "own-class";
        items[0].Style = "margin:1px";
        items[0].IconName = "Heart";
        items[0].Description = "Red";

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.DefaultValues, new[] { "apple" });
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.ErrorMessage, "Wrong");
            parameters.Add(p => p.MaxHeight, "10rem");
            parameters.Add(p => p.Classes, new()
            {
                Root = "c-root", Label = "c-lbl", List = "c-lst", Item = "c-itm", SelectedItem = "c-sel", Check = "c-chk",
                Icon = "c-ico", Text = "c-txt", Description = "c-dsc", ErrorMessage = "c-err", Empty = "c-emp"
            });
            parameters.Add(p => p.Styles, new()
            {
                Root = "color:red", Label = "padding:1px", List = "padding:2px", Item = "padding:3px", SelectedItem = "padding:4px",
                Check = "padding:5px", Icon = "padding:6px", Text = "padding:7px", Description = "padding:8px", ErrorMessage = "padding:9px", Empty = "padding:10px"
            });
        });

        void AssertPart(string selector, string cssClass, string? style)
        {
            var part = com.Find(selector);
            Assert.IsTrue(part.ClassList.Contains(cssClass), $"{selector} has no {cssClass}.");
            if (style is not null) StringAssert.Contains(part.GetAttribute("style"), style, selector);
        }

        AssertPart(".bit-lbx", "c-root", "color:red");
        AssertPart(".bit-lbx-lbl", "c-lbl", "padding:1px");
        AssertPart(".bit-lbx-lst", "c-lst", "max-height:10rem;padding:2px");
        AssertPart(".bit-lbx-chk", "c-chk", "padding:5px");
        AssertPart(".bit-lbx-ico", "c-ico", "padding:6px");
        AssertPart(".bit-lbx-txt", "c-txt", "padding:7px");
        AssertPart(".bit-lbx-dsc", "c-dsc", "padding:8px");
        AssertPart(".bit-lbx-err", "c-err", "padding:9px");

        var first = com.FindAll("li")[0];
        var second = com.FindAll("li")[1];

        Assert.IsTrue(first.ClassList.Contains("c-itm") && first.ClassList.Contains("c-sel") && first.ClassList.Contains("own-class"));
        Assert.AreEqual("padding:3px;padding:4px;margin:1px", first.GetAttribute("style"));
        Assert.IsTrue(second.ClassList.Contains("c-itm") && second.ClassList.Contains("c-sel") is false);
        Assert.AreEqual("padding:3px", second.GetAttribute("style"));

        com.Render(parameters => parameters.Add(p => p.Items, []));

        AssertPart(".bit-lbx-emp", "c-emp", "padding:10px");
    }

    [TestMethod]
    public void BitListBoxShouldFocusItsTabStop()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.DefaultValue, "blueberry");
        });

        var before = Context.JSInterop.Invocations[FocusElement].Count;

        com.InvokeAsync(() => com.Instance.FocusAsync());

        Assert.AreEqual(before + 1, Context.JSInterop.Invocations[FocusElement].Count);
    }

    [TestMethod]
    public void BitListBoxShouldFollowItsItems()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters => parameters.Add(p => p.Items, Fruits()));

        com.Render(parameters => parameters.Add(p => p.Items, Fruits().Take(2).ToList()));

        CollectionAssert.AreEqual(new[] { "Apple", "Avocado" }, com.FindAll(".bit-lbx-txt").Select(t => t.TextContent).ToArray());
    }

    [TestMethod]
    public void BitListBoxShouldStillFocusItsItemsOnceItsItemsAreReplaced()
    {
        string? bound = null;

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        Press(com, Key.Down);
        var avocado = LastFocused();
        Press(com, Key.Up);

        // New item objects under the same keys: Blazor keeps the elements, and with them the references it created them
        // with, which are the ones the list box has to focus.
        com.Render(parameters => parameters.Add(p => p.Items, Fruits()));

        Press(com, Key.Down);

        Assert.IsFalse(string.IsNullOrEmpty(avocado));
        Assert.AreEqual(avocado, LastFocused(), "the focus is given the reference the element was created with.");
    }

    [TestMethod]
    public void BitListBoxShouldKeepThePageFromScrollingOnItsKeys()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters => parameters.Add(p => p.Items, Fruits()));

        string[] Registered() => (string[])Context.JSInterop.Invocations["BitBlazorUI.Utils.registerPreventKeys"].Last().Arguments[1]!;

        CollectionAssert.AreEquivalent(new[] { "ArrowUp", "ArrowDown", "Home", "End", " " }, Registered());

        // The keys that select a range or everything are the list box's only while there can be several items selected.
        com.Render(parameters => parameters.Add(p => p.MultiSelect, true));

        CollectionAssert.AreEquivalent(new[]
        {
            "ArrowUp", "ArrowDown", "Home", "End", " ",
            "Shift+ArrowUp", "Shift+ArrowDown", "Shift+ ", "Mod+Shift+Home", "Mod+Shift+End", "Mod+a"
        }, Registered());

        com.Render(parameters => parameters.Add(p => p.MultiSelect, false));

        Assert.AreEqual(5, Registered().Length);
        Assert.AreEqual(3, Context.JSInterop.Invocations["BitBlazorUI.Utils.registerPreventKeys"].Count);
    }

    [TestMethod]
    public void EmptyBitListBoxShouldSayThatItIsAndTakeTheFocusItself()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>();

        var list = com.Find("ul");
        var empty = com.Find(".bit-lbx-emp");

        Assert.AreEqual(BitStrings.Current.NoItemsFound, empty.TextContent.Trim());
        Assert.AreEqual("true", empty.GetAttribute("aria-hidden"), "a listbox holds nothing but options, so the text only describes it.");
        Assert.AreEqual(empty.Id, list.GetAttribute("aria-describedby"));
        Assert.AreEqual("0", list.GetAttribute("tabindex"));

        // Nothing to move to, choose or act on.
        Press(com, Key.Down);
        Press(com, Key.Space);
        Press(com, Key.Enter);

        com.InvokeAsync(() => com.Instance.FocusAsync());
        Assert.IsFalse(string.IsNullOrEmpty(LastFocused(FocusElement)));

        com.Render(parameters => parameters.Add(p => p.EmptyText, "Nothing here"));
        Assert.AreEqual("Nothing here", com.Find(".bit-lbx-emp").TextContent.Trim());

        com.Render(parameters => parameters.Add(p => p.EmptyTemplate, "<b>None</b>"));
        Assert.AreEqual("None", com.Find(".bit-lbx-emp > b").TextContent);

        com.Render(parameters => parameters.Add(p => p.ErrorMessage, "Pick one"));
        Assert.AreEqual($"{com.Find(".bit-lbx-emp").Id} {com.Find(".bit-lbx-err").Id}", com.Find("ul").GetAttribute("aria-describedby"));

        // What the page describes the list with is read too.
        com.Render(parameters => parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-describedby"] = "hint" }));
        Assert.AreEqual($"{com.Find(".bit-lbx-emp").Id} {com.Find(".bit-lbx-err").Id} hint", com.Find("ul").GetAttribute("aria-describedby"));

        com.Render(parameters => parameters.Add(p => p.Items, Fruits()));
        Assert.AreEqual(0, com.FindAll(".bit-lbx-emp").Count);
        Assert.IsNull(com.Find("ul").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitListBoxWithNoItemToBeOnShouldBeATabStopUnlessItIsDisabled()
    {
        var items = Fruits();
        items.ForEach(i => i.IsDisabled = true);

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters => parameters.Add(p => p.Items, items));

        // The items are still there to be read, so the keyboard reaches the list although none can be chosen.
        Assert.AreEqual("0", com.Find("ul").GetAttribute("tabindex"));
        Assert.AreEqual(0, com.FindAll(".bit-lbx-emp").Count);

        com.Render(parameters => parameters.Add(p => p.Disabled, true));
        Assert.IsNull(com.Find("ul").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitListBoxShouldDrawItsItemsWithTheirTemplate()
    {
        IEnumerable<string?>? bound = null;
        var items = Fruits();
        items[0].IconName = "Heart";
        items[0].Description = "Red";

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Bind(p => p.Values, bound, v => bound = v);
            parameters.Add(p => p.ItemTemplate, item => $"<em>{item.Text}!</em>");
        });

        Assert.AreEqual("Apple!", com.Find("li .bit-lbx-tpl > em").TextContent);
        Assert.AreEqual(0, com.FindAll(".bit-lbx-txt, .bit-lbx-ico, .bit-lbx-dsc").Count);
        Assert.AreEqual(5, com.FindAll(".bit-lbx-chk").Count);

        // Typing still finds an item by its text, whatever the template draws.
        Press(com, Key.Get("c"));
        Press(com, Key.Space);

        CollectionAssert.AreEqual(new[] { "cherry" }, bound!.ToArray());
    }

    [TestMethod]
    public void BitListBoxShouldActOnAnItemByADoubleClickOrEnter()
    {
        IEnumerable<string?>? bound = null;
        var activated = new List<string?>();

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
            parameters.Bind(p => p.Values, bound, v => bound = v);
            parameters.Add(p => p.OnActivateItem, (BitListBoxItem<string> i) => activated.Add(i.Text));
        });

        Assert.IsTrue(com.Find(".bit-lbx").ClassList.Contains("bit-lbx-act"));

        com.FindAll("li")[4].DoubleClick();
        CollectionAssert.AreEqual(new[] { "Cherry" }, activated);
        CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "-1", "0" }, TabIndexes(com));

        // Enter acts on the item and leaves the selection alone, which Space still changes.
        Press(com, Key.Enter);
        CollectionAssert.AreEqual(new[] { "Cherry", "Cherry" }, activated);
        Assert.IsNull(bound);

        Press(com, Key.Space);
        CollectionAssert.AreEqual(new[] { "cherry" }, bound!.ToArray());

        // Not a disabled item, nor any in a disabled list box; one of a read-only list box is still acted on.
        com.FindAll("li")[2].DoubleClick();
        Assert.AreEqual(2, activated.Count);

        com.Render(parameters => parameters.Add(p => p.ReadOnly, true));
        Press(com, Key.Enter);
        Assert.AreEqual(3, activated.Count);

        com.Render(parameters => parameters.Add(p => p.Disabled, true));
        com.FindAll("li")[0].DoubleClick();
        Press(com, Key.Enter);
        Assert.AreEqual(3, activated.Count);
    }

    [TestMethod]
    public void BitListBoxShouldListenToNoDoubleClickWithoutAnActionForIt()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters => parameters.Add(p => p.Items, Fruits()));

        Assert.IsFalse(com.Find(".bit-lbx").ClassList.Contains("bit-lbx-act"));
        Assert.IsFalse(com.Markup.Contains("ondblclick"));
    }

    [TestMethod]
    public void BitListBoxShouldKeepTheKeyboardOnItsItemWhereverItMoves()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
        });

        Press(com, Key.Down); // on Avocado

        // New objects in another order: Avocado, told by its value, is the last one now.
        com.Render(parameters => parameters.Add(p => p.Items, Fruits().OrderBy(f => f.Value == "avocado").ToList()));

        CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "-1", "0" }, TabIndexes(com));
        Assert.AreEqual(1, Context.JSInterop.Invocations[FollowFocus].Count);
    }

    [TestMethod]
    public void BitListBoxShouldNotTakeTheKeyOfAnItemForTheValueOfAnother()
    {
        BitListBoxItem<string> valued = new() { Text = "Valued", Value = "same" };
        BitListBoxItem<string> keyed = new() { Text = "Keyed", Value = "other", Key = "same" };

        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, [valued, keyed]);
            parameters.Add(p => p.MultiSelect, true);
        });

        com.FindAll("li")[0].Click();
        com.Render(parameters => parameters.Add(p => p.Items, [keyed, valued]));

        CollectionAssert.AreEqual(new[] { "-1", "0" }, TabIndexes(com));
    }

    [TestMethod]
    [DataRow("avocado", "blueberry")] // the next one, past the disabled Banana
    [DataRow("cherry", "blueberry")] // the one before, at the end of the list
    public void BitListBoxShouldMoveTheKeyboardToTheNearestItemLeft(string removed, string expected)
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
        });

        com.FindAll("li")[Fruits().FindIndex(f => f.Value == removed)].Click();

        var left = Fruits().Where(f => f.Value != removed).ToList();
        com.Render(parameters => parameters.Add(p => p.Items, left));

        Assert.AreEqual(left.FindIndex(f => f.Value == expected), System.Array.IndexOf(TabIndexes(com), "0"));
        Assert.AreEqual(1, Context.JSInterop.Invocations[FollowFocus].Count);
    }

    [TestMethod]
    public void BitListBoxShouldMoveTheFocusToItselfWhenItsLastItemGoes()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
        });

        com.FindAll("li")[0].Click();
        com.Render(parameters => parameters.Add(p => p.Items, []));

        // The list is both the container the focus was in and what takes it.
        var arguments = Context.JSInterop.Invocations[FollowFocus].Single().Arguments;
        Assert.AreEqual(((ElementReference)arguments[0]!).Id, ((ElementReference)arguments[1]!).Id);
        Assert.AreEqual("0", com.Find("ul").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitListBoxShouldLeaveTheFocusAloneWhileNobodyHasUsedIt()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters => parameters.Add(p => p.Items, Fruits()));

        // A Tab that only passes by is no use of it either.
        Press(com, Key.Tab);

        com.Render(parameters => parameters.Add(p => p.Items, Fruits().Skip(1).ToList()));

        Assert.AreEqual(1, Context.JSInterop.Invocations[TrackFocus].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations[FollowFocus].Count);
        CollectionAssert.AreEqual(new[] { "0", "-1", "-1", "-1" }, TabIndexes(com));
    }

    [TestMethod,
        DataRow("ArrowDown"),
        DataRow("ArrowUp"),
        DataRow("Home"),
        DataRow("End"),
        DataRow(" "),
        DataRow("b")]
    public void BitListBoxShouldLeaveTheKeysPressedWithAltToThePage(string key)
    {
        var changes = 0;
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.DefaultValue, "avocado");
            parameters.Add(p => p.OnChange, _ => changes++);
        });
        var before = TabIndexes(com);

        com.Find("ul").KeyDown(new KeyboardEventArgs { Key = key, AltKey = true });

        CollectionAssert.AreEqual(before, TabIndexes(com));
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public void BitListBoxShouldFollowItsItemWhenAKeyOfThePageTakesItAway()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.DefaultValue, "avocado");
        });

        // A key the list box does nothing with still says which item the keyboard is on.
        Press(com, Key.Delete);
        com.Render(parameters => parameters.Add(p => p.Items, Fruits().Where(f => f.Value != "avocado").ToList()));

        CollectionAssert.AreEqual(new[] { "-1", "-1", "0", "-1" }, TabIndexes(com));
        Assert.AreEqual(1, Context.JSInterop.Invocations[TrackFocus].Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations[FollowFocus].Count);
    }

    private static string?[] PostedValues<TItem, TValue>(IRenderedComponent<BitListBox<TItem, TValue>> com) where TItem : class =>
        com.FindAll("input[type=hidden][name=fruit]").Select(f => f.GetAttribute("value")).ToArray();

    [TestMethod]
    public void NameShouldPostTheSelectedValue()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Name, "fruit");
            parameters.Add(p => p.Items, Fruits());
        });

        // Nothing is selected yet, so there is nothing to post.
        Assert.AreEqual(0, PostedValues(com).Length);

        com.FindAll("li[role=option]")[1].Click();

        CollectionAssert.AreEqual(new[] { "avocado" }, PostedValues(com));

        com.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual(0, PostedValues(com).Length, "A disabled field posts nothing.");
    }

    [TestMethod]
    public void NameShouldPostAFieldPerSelectedValueOfAMultiSelectList()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Name, "fruit");
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.MultiSelect, true);
            // A value none of the items has is still one of the values.
            parameters.Add(p => p.DefaultValues, new[] { "cherry", "gone" });
        });

        com.FindAll("li[role=option]")[0].Click();

        CollectionAssert.AreEqual(new[] { "cherry", "gone", "apple" }, PostedValues(com));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void NameShouldPostAnEmptyFieldForASelectedItemWhoseValueIsNull(bool multiSelect)
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Name, "fruit");
            parameters.Add(p => p.Items, [new() { Text = "None", Value = null }, new() { Text = "Apple", Value = "apple" }]);
            parameters.Add(p => p.MultiSelect, multiSelect);
        });

        Assert.AreEqual(0, PostedValues(com).Length);

        com.FindAll("li[role=option]")[0].Click();

        CollectionAssert.AreEqual(new[] { "" }, PostedValues(com));
    }

    [TestMethod]
    public void NameShouldPostNothingForABoundNullNoItemHas()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Name, "fruit");
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, null);
        });

        Assert.AreEqual(0, PostedValues(com).Length);
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("fa-IR")]
    public void NameShouldPostTheSameValueInEveryCulture(string culture)
    {
        var current = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);

        try
        {
            var com = RenderComponent<BitListBox<BitListBoxItem<double>, double>>(parameters =>
            {
                parameters.Add(p => p.Name, "fruit");
                parameters.Add(p => p.Items, [new() { Text = "Minus one and a half", Value = -1.5 }]);
                parameters.Add(p => p.DefaultValue, -1.5);
            });

            CollectionAssert.AreEqual(new[] { "-1.5" }, PostedValues(com));
        }
        finally
        {
            CultureInfo.CurrentCulture = current;
        }
    }

    [TestMethod]
    public void AListBoxWithNoNameShouldPostNothing()
    {
        var com = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.DefaultValue, "apple");
        });

        Assert.AreEqual(0, com.FindAll("input").Count);
    }
}
