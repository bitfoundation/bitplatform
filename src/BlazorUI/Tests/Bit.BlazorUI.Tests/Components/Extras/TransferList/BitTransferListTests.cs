using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TransferList;

/// <summary>
/// BitTransferList (BL-58 §3 to §5): what the two lists hold for a value, what each way of moving items makes of it, what
/// never moves, what the page can refuse, and the markup a screen reader and a form read. Searching the lists and ordering
/// the chosen items are in files of their own.
/// </summary>
[TestClass]
public partial class BitTransferListTests : BunitTestContext
{
    private const string FollowFocus = "BitBlazorUI.Utils.followFocus";

    private static List<BitListBoxItem<string>> Fruits() =>
    [
        new() { Text = "Apple", Value = "apple" },
        new() { Text = "Banana", Value = "banana" },
        new() { Text = "Cherry", Value = "cherry" },
        new() { Text = "Date", Value = "date" },
        new() { Text = "Elderberry", Value = "elderberry" }
    ];

    private IRenderedComponent<BitTransferList<BitListBoxItem<string>, string>> Render(
        ICollection<string>? value = null,
        Action<ComponentParameterCollectionBuilder<BitTransferList<BitListBoxItem<string>, string>>>? more = null,
        List<BitListBoxItem<string>>? items = null)
        => RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items ?? Fruits());
            parameters.Add(p => p.DefaultValue, value);
            more?.Invoke(parameters);
        });

    private static AngleSharp.Dom.IElement List(IRenderedComponent<IComponent> com, int panel) => com.FindAll("[role=listbox]")[panel];

    private static string[] Texts(IRenderedComponent<IComponent> com, int panel) =>
        List(com, panel).QuerySelectorAll("[role=option]").Select(o => o.TextContent.Trim()).ToArray();

    private static string[] Marked(IRenderedComponent<IComponent> com, int panel) =>
        List(com, panel).QuerySelectorAll("[role=option][aria-selected=true]").Select(o => o.TextContent.Trim()).ToArray();

    private static AngleSharp.Dom.IElement Option(IRenderedComponent<IComponent> com, int panel, string text) =>
        List(com, panel).QuerySelectorAll("[role=option]").Single(o => o.TextContent.Trim() == text);

    private static AngleSharp.Dom.IElement Button(IRenderedComponent<IComponent> com, string name) =>
        com.FindAll(".bit-tsl-btn").Single(b => b.GetAttribute("aria-label") == name);

    private static string Said(IRenderedComponent<IComponent> com) => com.Find(".bit-tsl-liv").TextContent.TrimEnd('\u00A0');

    private static void AssertLists(IRenderedComponent<IComponent> com, string[] source, string[] target)
    {
        CollectionAssert.AreEqual(source, Texts(com, 0));
        CollectionAssert.AreEqual(target, Texts(com, 1));
    }



    [TestMethod]
    public void TheListsShouldHoldTheItemsLeftInTheirOwnOrderAndTheChosenOnesInTheOrderOfTheValue()
    {
        var com = Render(["date", "apple"]);

        AssertLists(com, ["Banana", "Cherry", "Elderberry"], ["Date", "Apple"]);
    }

    [TestMethod]
    public void WithoutItemsOrAValueBothListsShouldBeEmpty()
    {
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>();

        AssertLists(com, [], []);
        Assert.AreEqual(2, com.FindAll(".bit-lbx-emp").Count);
        Assert.IsTrue(com.FindAll(".bit-tsl-btn").All(b => b.GetAttribute("aria-disabled") == "true"));
    }

    [TestMethod]
    public void MovingTheMarkedItemsShouldAddThemAtTheEndInTheOrderOfTheItems()
    {
        ICollection<string>? changed = null;
        ICollection<string> given = ["date"];
        var com = Render(given, p => p.Add(x => x.OnChange, v => changed = v));

        // Marked the other way round than they stand in the list.
        Option(com, 0, "Cherry").Click();
        Option(com, 0, "Apple").Click();
        Button(com, "Move to Chosen").Click();

        AssertLists(com, ["Banana", "Elderberry"], ["Date", "Apple", "Cherry"]);
        CollectionAssert.AreEqual(new[] { "date", "apple", "cherry" }, changed!.ToArray());

        // A new collection: the one of the page is as it was.
        CollectionAssert.AreEqual(new[] { "date" }, given.ToArray());
    }

    [TestMethod]
    public void MovingItemsBackShouldPutThemInTheirPlaceAndEmptyTheValueToNull()
    {
        var changes = new List<ICollection<string>?>();
        var com = Render(["date", "banana"], p => p.Add(x => x.OnChange, changes.Add));

        Option(com, 1, "Banana").Click();
        Button(com, "Move to Available").Click();
        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);

        Option(com, 1, "Date").Click();
        Button(com, "Move to Available").Click();
        AssertLists(com, ["Apple", "Banana", "Cherry", "Date", "Elderberry"], []);

        CollectionAssert.AreEqual(new[] { "date" }, changes[0]!.ToArray());
        Assert.IsNull(changes[1]);
    }

    [TestMethod]
    public void MoveAllShouldLeaveTheDisabledItemsWhereTheyAre()
    {
        var items = Fruits();
        items[1].IsDisabled = true;
        items[3].IsDisabled = true;
        var com = Render(["date", "apple"], items: items);

        Button(com, "Move all to Chosen").Click();
        AssertLists(com, ["Banana"], ["Date", "Apple", "Cherry", "Elderberry"]);
        Assert.AreEqual("true", Button(com, "Move all to Chosen").GetAttribute("aria-disabled"));

        Button(com, "Move all to Available").Click();
        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual("true", Button(com, "Move all to Available").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void AMoveButtonShouldBeUnavailableAndStillFocusableWithNothingMarked()
    {
        var com = Render();
        var move = Button(com, "Move to Chosen");

        Assert.AreEqual("true", move.GetAttribute("aria-disabled"));
        Assert.IsFalse(move.HasAttribute("disabled"));

        Option(com, 0, "Apple").Click();
        Assert.IsNull(Button(com, "Move to Chosen").GetAttribute("aria-disabled"));

        Button(com, "Move to Chosen").Click();
        Assert.AreEqual("true", Button(com, "Move to Chosen").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void EnterShouldMoveTheItemTheKeyboardIsOnAndTheMarkedOnesWithAMarkedOne()
    {
        var com = Render();

        Option(com, 0, "Banana").Click();
        Option(com, 0, "Date").Click();

        // Apple is not marked, so it goes alone and the others stay marked.
        List(com, 0).KeyDown(Key.Home);
        List(com, 0).KeyDown(Key.Enter);
        AssertLists(com, ["Banana", "Cherry", "Date", "Elderberry"], ["Apple"]);
        CollectionAssert.AreEqual(new[] { "Banana", "Date" }, Marked(com, 0));

        // The keyboard went to the nearest item left, which is marked and takes the other along.
        List(com, 0).KeyDown(Key.Enter);
        AssertLists(com, ["Cherry", "Elderberry"], ["Apple", "Banana", "Date"]);
        Assert.AreEqual(0, Marked(com, 0).Length);
        Assert.AreEqual(0, Marked(com, 1).Length);
        Assert.IsTrue(Context.JSInterop.Invocations[FollowFocus].Count > 0);
    }

    [TestMethod]
    public void ADoubleClickShouldMoveTheItemWithoutLeavingAMark()
    {
        var com = Render(["date"]);

        // The two clicks a browser sends with it.
        Option(com, 0, "Banana").Click();
        Option(com, 0, "Banana").Click();
        Option(com, 0, "Banana").DoubleClick();
        AssertLists(com, ["Apple", "Cherry", "Elderberry"], ["Date", "Banana"]);
        Assert.AreEqual(0, Marked(com, 1).Length);

        Option(com, 1, "Date").DoubleClick();
        AssertLists(com, ["Apple", "Cherry", "Date", "Elderberry"], ["Banana"]);
    }

    [TestMethod]
    public void DeleteInTheListOfWhatIsLeftShouldDoNothing()
    {
        var com = Render(["apple", "banana", "cherry"]);

        List(com, 0).KeyDown(Key.Delete);
        AssertLists(com, ["Date", "Elderberry"], ["Apple", "Banana", "Cherry"]);
    }

    [TestMethod]
    public void DeleteInTheChosenListShouldMoveTheItemTheKeyboardIsOn()
    {
        var com = Render(["apple", "banana", "cherry"]);

        Press(Key.Down);
        List(com, 1).KeyDown(new KeyboardEventArgs { Key = "Delete", ShiftKey = true });
        AssertLists(com, ["Date", "Elderberry"], ["Apple", "Banana", "Cherry"]);

        Press(Key.Delete);
        AssertLists(com, ["Banana", "Date", "Elderberry"], ["Apple", "Cherry"]);

        // The next one is on the keyboard now.
        Press(Key.Delete);
        AssertLists(com, ["Banana", "Cherry", "Date", "Elderberry"], ["Apple"]);

        void Press(Key key) => List(com, 1).KeyDown(key);
    }

    [TestMethod]
    public void SelectAllShouldMarkEveryItemThatCanMoveAndThenNone()
    {
        var items = Fruits();
        items[1].IsDisabled = true;
        var com = Render(items: items);
        AngleSharp.Dom.IElement Check() => com.FindAll(".bit-tsl-all input")[0];

        Assert.AreEqual("Select all in Available", Check().GetAttribute("aria-label"));
        Check().Click();
        CollectionAssert.AreEqual(new[] { "Apple", "Cherry", "Date", "Elderberry" }, Marked(com, 0));
        Assert.IsTrue(Check().HasAttribute("checked"));

        Option(com, 0, "Date").Click();
        Assert.AreEqual("mixed", Check().GetAttribute("aria-checked"));

        // With some of them marked, it marks the rest.
        Check().Click();
        Assert.AreEqual(4, Marked(com, 0).Length);
        Check().Click();
        Assert.AreEqual(0, Marked(com, 0).Length);

        // The chosen list has nothing to select.
        Assert.IsTrue(com.FindAll(".bit-tsl-all input")[1].HasAttribute("disabled"));
    }

    [TestMethod]
    public void TheCountShouldSayHowManyAreMarkedAndDescribeItsList()
    {
        var com = Render(["date"]);
        var counts = com.FindAll(".bit-tsl-cnt");

        Assert.AreEqual("4 items", counts[0].TextContent);
        Assert.AreEqual("1 item", counts[1].TextContent);
        Assert.AreEqual(counts[0].Id, List(com, 0).GetAttribute("aria-describedby"));
        Assert.AreEqual(counts[1].Id, List(com, 1).GetAttribute("aria-describedby"));

        Option(com, 0, "Apple").Click();
        Assert.AreEqual("1 of 4 selected", com.FindAll(".bit-tsl-cnt")[0].TextContent);
    }

    [TestMethod]
    public void AMoveShouldBeSaid()
    {
        var com = Render(["date"]);
        Assert.AreEqual("", Said(com));

        Option(com, 0, "Apple").DoubleClick();
        Assert.AreEqual("Apple moved to Chosen. 2 chosen.", Said(com));

        Button(com, "Move all to Chosen").Click();
        Assert.AreEqual("3 items moved to Chosen. 5 chosen.", Said(com));

        Button(com, "Move all to Available").Click();
        Assert.AreEqual("5 items moved to Available. 0 chosen.", Said(com));
    }

    [TestMethod]
    public void AChosenValueWithNoItemShouldBeKeptThroughEveryMoveAndReportedOnce()
    {
        var log = TestMisuseLog.AddTo(Context.Services);
        var changes = new List<ICollection<string>?>();
        var com = Render(["gone", "date"], p => p.Add(x => x.OnChange, changes.Add));

        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual("1 item", com.FindAll(".bit-tsl-cnt")[1].TextContent);

        Option(com, 0, "Apple").DoubleClick();
        Button(com, "Move all to Available").Click();

        CollectionAssert.AreEqual(new[] { "gone", "date", "apple" }, changes[0]!.ToArray());
        CollectionAssert.AreEqual(new[] { "gone" }, changes[1]!.ToArray());
        Assert.AreEqual(1, log.Warnings.Count);
        StringAssert.Contains(log.Warnings[0], "BitTransferList");
    }

    [TestMethod]
    public void ItemsStillToComeShouldNotBeReported()
    {
        var log = TestMisuseLog.AddTo(Context.Services);
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(p => p.Add(x => x.DefaultValue, ["date"]));

        com.Render(p => p.Add(x => x.Items, Fruits()));

        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual(0, log.Warnings.Count);
    }

    [TestMethod]
    public void AValueTwiceShouldBeDrawnOnceAndTwoItemsOfOneValueReported()
    {
        var log = TestMisuseLog.AddTo(Context.Services);
        var items = Fruits();
        items.Add(new() { Text = "Apple again", Value = "apple" });
        items.Add(null!);

        var com = Render(["date", "date"], items: items);

        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual(1, log.Warnings.Count);

        Option(com, 1, "Date").DoubleClick();
        AssertLists(com, ["Apple", "Banana", "Cherry", "Date", "Elderberry"], []);
    }

    [TestMethod]
    public void ANullValueShouldBeAValueLikeAnyOther()
    {
        ICollection<int?>? changed = null;
        var com = RenderComponent<BitTransferList<BitListBoxItem<int?>, int?>>(parameters =>
        {
            parameters.Add(p => p.Items, [new() { Text = "None" }, new() { Text = "One", Value = 1 }]);
            parameters.Add(p => p.OnChange, v => changed = v);
        });

        Option(com, 0, "None").DoubleClick();

        AssertLists(com, ["One"], ["None"]);
        CollectionAssert.AreEqual(new int?[] { null }, changed!.ToArray());
    }

    [TestMethod]
    public void AMoveTheHandlerCancelsShouldChangeNothing()
    {
        BitTransferListBeforeMoveArgs<BitListBoxItem<string>>? asked = null;
        var moves = 0;
        var changes = 0;
        var com = Render(["date"], p =>
        {
            p.Add(x => x.OnBeforeMove, args => { asked = args; args.Cancel = true; });
            p.Add(x => x.OnMove, _ => moves++);
            p.Add(x => x.OnChange, _ => changes++);
        });

        Option(com, 0, "Cherry").Click();
        Option(com, 0, "Apple").Click();
        Button(com, "Move to Chosen").Click();

        Assert.AreEqual(BitTransferListSide.Target, asked!.To);
        CollectionAssert.AreEqual(new[] { "Apple", "Cherry" }, asked.Items.Select(i => i.Text).ToArray());
        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual(0, moves + changes);
        Assert.AreEqual("", Said(com));
        Assert.AreEqual(2, Marked(com, 0).Length);
    }

    [TestMethod]
    public async Task NoOtherMoveShouldStartWhileTheHandlerIsAsked()
    {
        var answer = new TaskCompletionSource();
        var asked = 0;
        var com = Render(more: p => p.Add(x => x.OnBeforeMove, async _ => { asked++; await answer.Task; }));

        var first = Option(com, 0, "Apple").DoubleClickAsync(new());
        Option(com, 0, "Banana").DoubleClick();
        AssertLists(com, ["Apple", "Banana", "Cherry", "Date", "Elderberry"], []);

        // The item goes away while the page makes up its mind: there is nothing left to move.
        com.Render(p => p.Add(x => x.Items, Fruits().Skip(1).ToList()));
        answer.SetResult();
        await first;

        Assert.AreEqual(1, asked);
        AssertLists(com, ["Banana", "Cherry", "Date", "Elderberry"], []);
        Option(com, 0, "Banana").DoubleClick();
        AssertLists(com, ["Cherry", "Date", "Elderberry"], ["Banana"]);
    }

    [TestMethod]
    public void OnMoveShouldTellWhatMovedOnceTheValueHasChanged()
    {
        var log = new List<string>();
        var com = Render(["date"], p =>
        {
            p.Add(x => x.OnBeforeMove, args => log.Add($"before {args.To}"));
            p.Add(x => x.OnChange, v => log.Add($"value {string.Join(",", v ?? [])}"));
            p.Add(x => x.OnMove, args => log.Add($"moved {string.Join(",", args.Items.Select(i => i.Value))} {args.To}"));
        });

        Option(com, 1, "Date").DoubleClick();

        CollectionAssert.AreEqual(new[] { "before Source", "value ", "moved date Source" }, log);
    }

    [TestMethod]
    public void AMoveThePageDoesNotTakeShouldBeUndoneAndNotSaid()
    {
        ICollection<string> value = ["date"];
        IRenderedComponent<BitTransferList<BitListBoxItem<string>, string>> com = null!;
        com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        Option(com, 0, "Apple").DoubleClick();
        com.Render(p => p.Add(x => x.Value, value));

        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual("", Said(com));
    }

    [TestMethod]
    public void AValueBoundOneWayShouldStayAsItIs()
    {
        var asked = 0;
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, ["date"]);
            parameters.Add(p => p.OnBeforeMove, _ => asked++);
        });

        Option(com, 0, "Apple").DoubleClick();

        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual(0, asked);
    }

    [TestMethod]
    public async Task AValueBoundOneWayWhileTheHandlerIsAskedShouldStayAsItIs()
    {
        ICollection<string> value = ["date"];
        var answer = new TaskCompletionSource();
        var moves = 0;
        var changes = 0;
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, _ => changes++);
            parameters.Add(p => p.OnBeforeMove, async _ => await answer.Task);
            parameters.Add(p => p.OnMove, _ => moves++);
        });

        var move = Option(com, 0, "Apple").DoubleClickAsync(new());
        com.Render(p =>
        {
            p.Add(x => x.Value, value);
            p.Add(x => x.ValueChanged, default(EventCallback<ICollection<string>>));
        });
        answer.SetResult();
        await move;

        Assert.AreEqual(0, moves + changes);
        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual("", Said(com));
    }

    [TestMethod]
    public void AnItemThePageMovesOrDisablesShouldLoseItsMark()
    {
        var items = Fruits();
        var com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Value, null);
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        foreach (var fruit in new[] { "Apple", "Banana", "Cherry" }) Option(com, 0, fruit).Click();
        items[1].IsDisabled = true;
        com.Render(p => p.Add(x => x.Value, ["apple"]));

        CollectionAssert.AreEqual(new[] { "Cherry" }, Marked(com, 0));
        Assert.AreEqual(0, Marked(com, 1).Length);
        Assert.AreEqual("1 of 4 selected", com.FindAll(".bit-tsl-cnt")[0].TextContent);
    }

    [TestMethod]
    public void ReadOnlyShouldLeaveTwoListsToReadAndNothingToMarkOrMove()
    {
        var com = Render(["date"], p => p.Add(x => x.ReadOnly, true));

        Assert.AreEqual(0, com.FindAll(".bit-tsl-btn, .bit-tsl-all, .bit-lbx-chk").Count);
        Assert.IsTrue(com.FindAll("[role=listbox]").All(l => l.GetAttribute("aria-readonly") == "true"));

        Option(com, 0, "Apple").Click();
        List(com, 0).KeyDown(Key.Enter);
        List(com, 1).KeyDown(Key.Delete);
        AssertLists(com, ["Apple", "Banana", "Cherry", "Elderberry"], ["Date"]);
        Assert.AreEqual(0, Marked(com, 0).Length);

        // The keyboard still goes from item to item.
        List(com, 0).KeyDown(Key.Down);
        Assert.AreEqual("0", Option(com, 0, "Banana").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void DisabledShouldTakeEveryPartOutOfUse()
    {
        var com = Render(["date"], p =>
        {
            p.Add(x => x.Disabled, true);
            p.Add(x => x.Name, "fruits");
        });

        Assert.IsTrue(com.Find(".bit-tsl").ClassList.Contains("bit-dis"));
        Assert.AreEqual("true", com.Find(".bit-tsl").GetAttribute("aria-disabled"));
        Assert.IsTrue(com.FindAll(".bit-tsl-btn, .bit-tsl-all input").All(b => b.HasAttribute("disabled")));
        Assert.IsTrue(com.FindAll("[role=listbox]").All(l => l.GetAttribute("aria-disabled") == "true"));
        Assert.AreEqual(0, com.FindAll("input[type=hidden]").Count);
    }

    [TestMethod]
    public void NoSelectAllAndShowMoveAllShouldLeaveOutTheirControls()
    {
        var com = Render(more: p =>
        {
            p.Add(x => x.NoSelectAll, true);
            p.Add(x => x.ShowMoveAll, false);
        });

        Assert.AreEqual(0, com.FindAll(".bit-tsl-all").Count);
        CollectionAssert.AreEqual(new[] { "Move to Chosen", "Move to Available" }, com.FindAll(".bit-tsl-btn").Select(b => b.GetAttribute("aria-label")).ToArray());
    }

    [TestMethod]
    public void TheNamesShouldComeFromTheLabelAndTheTitles()
    {
        var com = Render(["date"], p =>
        {
            p.Add(x => x.Label, "Fruit");
            p.Add(x => x.SourceTitle, "Market");
            p.Add(x => x.TargetTitle, "Basket");
        });

        var root = com.Find(".bit-tsl");
        Assert.AreEqual("group", root.GetAttribute("role"));
        Assert.AreEqual(com.Find(".bit-tsl-lbl").Id, root.GetAttribute("aria-labelledby"));
        Assert.AreEqual("Market", List(com, 0).GetAttribute("aria-label"));
        Assert.AreEqual("Basket", List(com, 1).GetAttribute("aria-label"));
        Assert.AreEqual("Enter", Button(com, "Move to Basket").GetAttribute("aria-keyshortcuts"));
        Assert.AreEqual("Delete", Button(com, "Move to Market").GetAttribute("aria-keyshortcuts"));
        Assert.IsNull(Button(com, "Move all to Basket").GetAttribute("aria-keyshortcuts"));
    }

    [TestMethod]
    public void TheStringsShouldReplaceEveryWordAndABadFormatFallBackToEnglish()
    {
        var com = Render(["date"], p => p.Add(x => x.Strings, new BitTransferListStrings
        {
            SourceTitle = "Links",
            TargetTitle = "Rechts",
            ItemsFormat = "{0} Stück",
            MoveFormat = "Nach {0}",
            MoveAllFormat = "Alle {0",
            ItemMovedFormat = null!
        }));

        Assert.AreEqual("Links", com.FindAll(".bit-tsl-ttl")[0].TextContent);
        Assert.AreEqual("4 Stück", com.FindAll(".bit-tsl-cnt")[0].TextContent);
        Assert.IsNotNull(Button(com, "Nach Rechts"));
        Assert.IsNotNull(Button(com, "Move all to Rechts"));

        Option(com, 0, "Apple").DoubleClick();
        Assert.AreEqual("Apple moved to Rechts. 2 chosen.", Said(com));
    }

    [TestMethod]
    public void TheFootersTemplatesAndEmptyStateShouldBeDrawnWhereTheyBelong()
    {
        var com = Render(more: p =>
        {
            p.Add(x => x.SourceFooterTemplate, "<b>left</b>");
            p.Add(x => x.TargetFooterTemplate, "<b>right</b>");
            p.Add(x => x.EmptyText, "Nothing yet");
            p.Add(x => x.ItemTemplate, item => $"<i>{item.Value}</i>");
        });

        CollectionAssert.AreEqual(new[] { "left", "right" }, com.FindAll(".bit-tsl-ftr").Select(f => f.TextContent).ToArray());
        Assert.AreEqual("Nothing yet", com.Find(".bit-lbx-emp").TextContent.Trim());
        Assert.AreEqual("apple", com.Find("[role=option] i:not(.bit-icon)").TextContent);
    }

    [TestMethod]
    public void HeightShouldBeWrittenOnlyWhenItIsSet()
    {
        Assert.IsFalse(Render().Find(".bit-tsl").HasAttribute("style"));
        StringAssert.Contains(Render(more: p => p.Add(x => x.Height, "10rem")).Find(".bit-tsl").GetAttribute("style"), "--bit-tsl-hgt:10rem");
    }

    [TestMethod]
    public void NameShouldPostAFieldPerChosenValue()
    {
        var com = Render(["date", "gone", "apple"], p => p.Add(x => x.Name, "fruits"));
        var fields = com.FindAll("input[type=hidden]");

        Assert.IsTrue(fields.All(f => f.GetAttribute("name") == "fruits"));
        CollectionAssert.AreEqual(new[] { "date", "gone", "apple" }, fields.Select(f => f.GetAttribute("value")).ToArray());
    }

    [TestMethod]
    public void AnErrorMessageShouldMarkAndDescribeTheChosenListAlone()
    {
        var com = Render(more: p =>
        {
            p.Add(x => x.ErrorMessage, "Too few");
            p.Add(x => x.Required, true);
            p.Add(x => x.InputHtmlAttributes, new Dictionary<string, object> { ["data-test"] = "chosen", ["aria-describedby"] = "hint" });
        });
        var error = com.Find(".bit-tsl-err");

        Assert.AreEqual("Too few", error.TextContent);
        Assert.IsTrue(com.Find(".bit-tsl").ClassList.Contains("bit-inv"));
        Assert.IsNull(List(com, 0).GetAttribute("aria-invalid"));
        Assert.AreEqual("true", List(com, 1).GetAttribute("aria-invalid"));
        Assert.AreEqual("true", List(com, 1).GetAttribute("aria-required"));
        Assert.AreEqual("chosen", List(com, 1).GetAttribute("data-test"));

        var describedBy = List(com, 1).GetAttribute("aria-describedby")!.Split(' ');
        CollectionAssert.IsSubsetOf(new[] { error.Id, "hint", com.FindAll(".bit-tsl-cnt")[1].Id }, describedBy);
    }

    [TestMethod]
    public async Task TheEditContextShouldValidateTheValueAndNeverTheMarks()
    {
        var model = new FormModel();
        var context = new EditContext(model);
        context.EnableDataAnnotationsValidation(Context.Services);
        var changed = 0;
        context.OnFieldChanged += (_, _) => changed++;

        IRenderedComponent<BitTransferList<BitListBoxItem<string>, string>> com = null!;
        com = RenderComponent<BitTransferList<BitListBoxItem<string>, string>>(parameters =>
        {
            parameters.AddCascadingValue(context);
            parameters.Add(p => p.Items, Fruits());
            parameters.Add(p => p.Value, model.Fruits);
            parameters.Add(p => p.ValueChanged, v => model.Fruits = v);
            parameters.Add(p => p.ValueExpression, () => model.Fruits);
            parameters.Add(p => p.ShowValidationMessage, true);
        });

        // Its buttons submit nothing in a form.
        Assert.IsTrue(com.FindAll(".bit-tsl-btn").All(b => b.GetAttribute("type") == "button"));

        await com.InvokeAsync(() => context.Validate());
        Assert.AreEqual("Choose a fruit", com.Find(".bit-tsl-err").TextContent);

        Option(com, 0, "Apple").Click();
        com.FindAll(".bit-tsl-all input")[0].Click();
        Assert.AreEqual(0, changed);

        Button(com, "Move to Chosen").Click();
        Assert.AreEqual(1, changed);
        Assert.AreEqual(5, model.Fruits!.Count);
        Assert.AreEqual(0, com.FindAll(".bit-tsl-err").Count);
    }

    [TestMethod]
    public void ItemsOfACustomClassShouldBeReadThroughTheNameSelectors()
    {
        ICollection<int>? changed = null;
        var com = RenderComponent<BitTransferList<Person, int>>(parameters =>
        {
            parameters.Add(p => p.Items, [new(1, "Ada", false), new(2, "Alan", true), new(3, "Grace", false)]);
            parameters.Add(p => p.NameSelectors, new BitListBoxNameSelectors<Person, int>
            {
                Text = { Name = nameof(Person.Name) },
                Value = { Selector = p => p.Id },
                IsDisabled = { Name = nameof(Person.Away) }
            });
            parameters.Add(p => p.OnChange, v => changed = v);
        });

        Button(com, "Move all to Chosen").Click();

        AssertLists(com, ["Alan"], ["Ada", "Grace"]);
        CollectionAssert.AreEqual(new[] { 1, 3 }, changed!.ToArray());
    }

    [TestMethod]
    public void TheClassesAndStylesShouldReachTheirParts()
    {
        var com = Render(more: p => p.Add(x => x.Classes, new BitTransferListClassStyles
        {
            Root = "c-root",
            Body = "c-body",
            Panel = "c-panel",
            Header = "c-header",
            Title = "c-title",
            Count = "c-count",
            Actions = "c-actions",
            ListBox = new() { Item = "c-item" },
            MoveButton = new() { Root = "c-move" },
            SelectAll = new() { Root = "c-all" },
            SearchBox = new() { Root = "c-search" },
            OrderActions = "c-order",
            OrderButton = new() { Root = "c-order-button" }
        }).Add(x => x.ShowSearchBox, true).Add(x => x.Reorderable, true));

        foreach (var (part, count) in new[] { ("root.bit-tsl", 1), ("body.bit-tsl-bdy", 1), ("panel.bit-tsl-pnl", 2), ("header.bit-tsl-hdr", 2), ("title.bit-tsl-ttl", 2), ("count.bit-tsl-cnt", 2), ("actions.bit-tsl-act", 1), ("item", 5), ("move.bit-tsl-btn", 4), ("all.bit-tsl-all", 2), ("search.bit-tsl-sch", 2), ("order.bit-tsl-ord", 1), ("order-button.bit-tsl-obn", 4) })
        {
            Assert.AreEqual(count, com.FindAll($".c-{part}").Count, part);
        }
    }

    public class FormModel
    {
        [Required(ErrorMessage = "Choose a fruit")]
        public ICollection<string>? Fruits { get; set; }
    }

    public record Person(int Id, string Name, bool Away);
}
