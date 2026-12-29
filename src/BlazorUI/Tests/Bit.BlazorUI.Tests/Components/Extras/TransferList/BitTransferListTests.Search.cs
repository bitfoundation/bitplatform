using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TransferList;

/// <summary>
/// Searching the lists (BL-58 §6): what a search leaves in view, what it does to the marks, which moves take what it hides,
/// and what is said and drawn of it.
/// </summary>
public partial class BitTransferListTests
{
    private const string PreventKeys = "BitBlazorUI.Utils.registerPreventKeys";

    // The change event commits the text at once, where the input event waits for the typing to pause.
    private static void Search(IRenderedComponent<IComponent> com, int panel, string text) =>
        com.FindAll(".bit-tsl-sch input")[panel].Change(text);

    private static string Count(IRenderedComponent<IComponent> com, int panel) => com.FindAll(".bit-tsl-cnt")[panel].TextContent;

    [TestMethod]
    public void WithoutShowSearchBoxThereShouldBeNone()
    {
        Assert.AreEqual(0, Render().FindAll(".bit-tsl-sch").Count);
    }

    [TestMethod]
    public void EachSearchBoxShouldFilterItsOwnListByTheTextAndTheDescriptionIgnoringCase()
    {
        var items = Fruits();
        items[2].Description = "A stone fruit, like an APPLE it is not";
        var com = Render(["date", "elderberry"], p => p.Add(x => x.ShowSearchBox, true), items);
        var inputs = com.FindAll(".bit-tsl-sch input");

        Assert.AreEqual("Search in Available", inputs[0].GetAttribute("aria-label"));
        Assert.AreEqual("Search in Chosen", inputs[1].GetAttribute("aria-label"));
        Assert.AreEqual("Search in Chosen", inputs[1].GetAttribute("placeholder"));

        Search(com, 0, "  aPPle ");
        Assert.AreEqual(2, Texts(com, 0).Length);
        StringAssert.StartsWith(Texts(com, 0)[0], "Apple");
        StringAssert.StartsWith(Texts(com, 0)[1], "Cherry");
        CollectionAssert.AreEqual(new[] { "Date", "Elderberry" }, Texts(com, 1));

        Search(com, 1, "eld");
        CollectionAssert.AreEqual(new[] { "Elderberry" }, Texts(com, 1));

        // Nothing but spaces is no search.
        Search(com, 1, "  ");
        CollectionAssert.AreEqual(new[] { "Date", "Elderberry" }, Texts(com, 1));
    }

    [TestMethod]
    public void TheMarksShouldSurviveASearchAndMoveTogetherShownOrNot()
    {
        ICollection<string>? changed = null;
        var com = Render(more: p =>
        {
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.OnChange, v => changed = v);
        });

        Search(com, 0, "date");
        Option(com, 0, "Date").Click();
        Search(com, 0, "apple");
        Assert.AreEqual("1 of 5 selected, 1 not shown", Count(com, 0));

        Option(com, 0, "Apple").Click();
        Assert.AreEqual("2 of 5 selected, 1 not shown", Count(com, 0));

        Button(com, "Move to Chosen").Click();
        CollectionAssert.AreEqual(new[] { "apple", "date" }, changed!.ToArray());
        Assert.AreEqual("3 items", Count(com, 0));

        Search(com, 0, "");
        AssertLists(com, ["Banana", "Cherry", "Elderberry"], ["Apple", "Date"]);
    }

    [TestMethod]
    public void EnterOnAMarkedItemShouldTakeTheMarkedOnesOutOfSightAlong()
    {
        var com = Render(more: p => p.Add(x => x.ShowSearchBox, true));

        Option(com, 0, "Banana").Click();
        Search(com, 0, "cherry");
        Option(com, 0, "Cherry").Click();
        List(com, 0).KeyDown(Key.Enter);

        CollectionAssert.AreEqual(new[] { "Banana", "Cherry" }, Texts(com, 1));
    }

    [TestMethod]
    public void SelectAllAndMoveAllShouldTakeOnlyWhatIsShown()
    {
        var com = Render(more: p => p.Add(x => x.ShowSearchBox, true));
        AngleSharp.Dom.IElement Check() => com.FindAll(".bit-tsl-all input")[0];

        Option(com, 0, "Apple").Click();

        // Elderberry alone, which is not marked: the check box speaks of what is shown.
        Search(com, 0, "berry");
        Assert.IsFalse(Check().HasAttribute("checked"));
        Assert.AreNotEqual("mixed", Check().GetAttribute("aria-checked"));

        Check().Click();
        Assert.IsTrue(Check().HasAttribute("checked"));
        Assert.AreEqual("2 of 5 selected, 1 not shown", Count(com, 0));

        // Taking them out again leaves the hidden mark.
        Check().Click();
        Assert.AreEqual("1 of 5 selected, 1 not shown", Count(com, 0));

        Button(com, "Move all to Chosen").Click();
        CollectionAssert.AreEqual(new[] { "Elderberry" }, Texts(com, 1));
        Assert.AreEqual("1 of 4 selected, 1 not shown", Count(com, 0));

        // Nothing is shown any more, and the marked one can still be moved.
        Assert.AreEqual("true", Button(com, "Move all to Chosen").GetAttribute("aria-disabled"));
        Assert.IsTrue(Check().HasAttribute("disabled"));
        Assert.IsNull(Button(com, "Move to Chosen").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void ASearchWithoutAMatchShouldBeToldApartFromAnEmptyList()
    {
        var com = Render(more: p =>
        {
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.EmptyText, "Nothing yet");
            p.Add(x => x.Classes, new BitTransferListClassStyles { NoResults = "c-none" });
        });

        Search(com, 0, "zzz");
        Search(com, 1, "zzz");

        Assert.AreEqual(BitStrings.Current.NoResultsFound, com.Find(".c-none.bit-tsl-nor").TextContent.Trim());
        Assert.AreEqual(1, com.FindAll(".bit-tsl-nor").Count);
        Assert.AreEqual("Nothing yet", List(com, 1).TextContent.Trim());

        com.Render(p => p.Add(x => x.NoResultsText, "No such fruit"));
        Assert.AreEqual("No such fruit", com.Find(".bit-tsl-nor").TextContent.Trim());

        com.Render(p => p.Add(x => x.NoResultsTemplate, "<b>None</b>"));
        Assert.AreEqual("None", com.Find(".bit-tsl-nor b").TextContent);
    }

    [TestMethod]
    public void TheResultsOfASearchShouldBeSaid()
    {
        var com = Render(more: p => p.Add(x => x.ShowSearchBox, true));

        Search(com, 0, "e");
        Assert.AreEqual("4 results available", Said(com));
        Search(com, 0, "cherry");
        Assert.AreEqual("1 result available", Said(com));
        Search(com, 0, "zzz");
        Assert.AreEqual(BitStrings.Current.NoResultsFound, Said(com));
        Search(com, 0, "");
        Assert.AreEqual("", Said(com));
        Search(com, 1, "a");
        Assert.AreEqual(BitStrings.Current.NoItemsFound, Said(com));
    }

    [TestMethod]
    public void WhatASearchSaysShouldOutliveThePageRenderingAgain()
    {
        ICollection<string> value = ["date"];
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, _ => { });
            parameters.Add(p => p.ShowSearchBox, true);
        });

        // A move the page does not take, and then a search.
        Option(com, 0, "Apple").DoubleClick();
        Search(com, 0, "cherry");
        com.Render(p => p.Add(x => x.Value, value));

        Assert.AreEqual("1 result available", Said(com));
    }

    [TestMethod]
    public void ASearchFunctionShouldFindTheItemsWhichKeepTheirOrder()
    {
        var given = new List<string>();
        var com = Render(["date"], p =>
        {
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.SearchFunction, (items, text) =>
            {
                given.Add($"{items.Count} {text}");

                // Sorting what it was given leaves the list as it is.
                ((List<BitListBoxItem<string>>)items).Reverse();

                return items.Where(i => i.Text!.Length == int.Parse(text)).ToList();
            });
        });

        Search(com, 0, "6");
        CollectionAssert.AreEqual(new[] { "Banana", "Cherry" }, Texts(com, 0));
        CollectionAssert.AreEqual(new[] { "Date" }, Texts(com, 1));
        Assert.AreEqual("4 6", given[0]);

        com.Render(p => p.Add(x => x.SearchFunction, (_, _) => null!));
        Assert.AreEqual(0, Texts(com, 0).Length);
    }

    [TestMethod]
    public void OnSearchShouldTellWhatIsSearchedForAndWhere()
    {
        var log = new List<string>();
        var com = Render(more: p =>
        {
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.OnSearch, args => log.Add($"{args.Side} '{args.Text}'"));
        });

        Search(com, 0, " apple ");
        Search(com, 0, "apple");
        Search(com, 1, "date");
        Search(com, 0, "");

        CollectionAssert.AreEqual(new[] { "Source 'apple'", "Target 'date'", "Source ''" }, log);
    }

    [TestMethod]
    public void ThePageThatSearchesByItselfShouldHaveItsOwnResultsSaid()
    {
        IRenderedComponent<BitTransferList<BitListBoxItem<string>, string>> com = null!;
        com = Render(more: p =>
        {
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.SearchFunction, (items, _) => items);
            p.Add(x => x.OnSearch, async _ =>
            {
                await Task.Yield();
                com.Render(q => q.Add(x => x.Items, Fruits().Take(2).ToList()));
            });
        });

        Search(com, 0, "server");

        com.WaitForAssertion(() => Assert.AreEqual("2 results available", Said(com)));
        CollectionAssert.AreEqual(new[] { "Apple", "Banana" }, Texts(com, 0));
    }

    [TestMethod]
    public void EnterInASearchBoxShouldBeKeptFromSubmittingAForm()
    {
        var com = Render();
        Assert.AreEqual(0, Prevented());

        com.Render(p => p.Add(x => x.ShowSearchBox, true));
        Assert.AreEqual(2, Prevented());

        // Once for an input, however often it is drawn, and again for the ones that take the place of others.
        com.Render(p => p.Add(x => x.Label, "Fruit"));
        Assert.AreEqual(2, Prevented());
        com.Render(p => p.Add(x => x.ShowSearchBox, false));
        com.Render(p => p.Add(x => x.ShowSearchBox, true));
        Assert.AreEqual(4, Prevented());

        int Prevented() => Context.JSInterop.Invocations[PreventKeys].Count(i => ((string[])i.Arguments[1]!).SequenceEqual(["Enter"]));
    }

    [TestMethod]
    public void AReadOnlyListShouldBeSearchedAndADisabledOneShouldNot()
    {
        var com = Render(more: p =>
        {
            p.Add(x => x.ShowSearchBox, true);
            p.Add(x => x.ReadOnly, true);
        });

        Search(com, 0, "cherry");
        CollectionAssert.AreEqual(new[] { "Cherry" }, Texts(com, 0));

        com.Render(p => p.Add(x => x.Disabled, true));
        Assert.IsTrue(com.FindAll(".bit-tsl-sch input").All(i => i.HasAttribute("disabled")));
    }

    [TestMethod]
    public void LeavingOutTheSearchBoxesShouldEndTheSearch()
    {
        var com = Render(more: p => p.Add(x => x.ShowSearchBox, true));

        Search(com, 0, "cherry");
        com.Render(p => p.Add(x => x.ShowSearchBox, false));

        Assert.AreEqual(5, Texts(com, 0).Length);
    }
}
