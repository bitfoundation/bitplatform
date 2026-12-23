using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.ConversationList;

[TestClass]
public class BitAiConversationListTests : BitAiTestBase
{
    private static IReadOnlyList<BitAiConversationSummary> Conversations()
    {
        var now = DateTimeOffset.Now;

        return
        [
            new BitAiConversationSummary("old", "Old trip", now.AddDays(-3), "a while ago"),
            new BitAiConversationSummary("new", "New trip", now, "just now"),
            new BitAiConversationSummary("untitled", null, now.AddSeconds(-1)),
        ];
    }

    [TestMethod]
    public void BitAiConversationListShouldBeANavigationNamedFromTheStringTable()
    {
        var component = RenderComponent<BitAiConversationList>();

        var root = component.Find("nav.bit-aicvl");

        Assert.AreEqual("Conversations", root.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitAiConversationListShouldGroupTheConversationsByRecencyNewestFirst()
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Conversations()));

        var headers = component.FindAll(".bit-aicvl-grp").Select(h => h.TextContent).ToArray();
        CollectionAssert.AreEqual(new[] { "Today", "Previous 7 days" }, headers);

        var lists = component.FindAll(".bit-aicvl-lst");
        Assert.HasCount(2, lists);
        Assert.AreEqual(component.FindAll(".bit-aicvl-grp")[0].Id, lists[0].GetAttribute("aria-labelledby"));

        var titles = component.FindAll(".bit-aicvl-ttl").Select(t => t.TextContent).ToArray();
        CollectionAssert.AreEqual(new[] { "New trip", "Untitled", "Old trip" }, titles);
    }

    [TestMethod]
    public void TheOpenConversationIsMarkedAsCurrent()
    {
        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, Conversations())
            .Add(c => c.SelectedId, "old"));

        var current = component.FindAll("button[aria-current='true']");

        Assert.HasCount(1, current);
        Assert.IsTrue(current[0].ClassList.Contains("bit-aicvl-sel"));
        Assert.AreEqual("Old trip", current[0].TextContent.Trim());
        Assert.AreEqual("a while ago", current[0].GetAttribute("title"));
    }

    [TestMethod]
    public void ChoosingAConversationRaisesOnSelect()
    {
        BitAiConversationSummary? chosen = null;

        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, Conversations())
            .Add(c => c.OnSelect, s => chosen = s));

        component.FindAll(".bit-aicvl-ibt")[2].Click();

        Assert.AreEqual("old", chosen?.ConversationId);
    }

    [TestMethod]
    public void TheDeleteButtonsAreShownOnlyWithAHandlerAndNameTheirConversation()
    {
        var without = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Conversations()));

        Assert.IsEmpty(without.FindAll("button[title='Delete']"));

        BitAiConversationSummary? deleted = null;
        var with = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, Conversations())
            .Add(c => c.OnDelete, s => deleted = s));

        var buttons = with.FindAll("button[title='Delete']");
        Assert.HasCount(3, buttons);
        Assert.AreEqual("Delete New trip", buttons[0].GetAttribute("aria-label"));
        Assert.AreEqual("Delete Untitled", buttons[1].GetAttribute("aria-label"));

        buttons[0].Click();

        Assert.AreEqual("new", deleted?.ConversationId);
    }

    // An app that takes a deleted conversation out of the list in its handler, the way a list over a store does.
    private sealed class DeletingHost : ComponentBase
    {
        private List<BitAiConversationSummary> _conversations = [];

        [Parameter] public IReadOnlyList<BitAiConversationSummary> Initial { get; set; } = [];

        protected override void OnInitialized() => _conversations = [.. Initial];

        public Task Replace(IReadOnlyList<BitAiConversationSummary> conversations) => InvokeAsync(() =>
        {
            _conversations = [.. conversations];

            StateHasChanged();
        });

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitAiConversationList>(0);
            builder.AddComponentParameter(1, nameof(BitAiConversationList.Conversations), _conversations);
            builder.AddComponentParameter(2, nameof(BitAiConversationList.OnDelete), EventCallback.Factory.Create<BitAiConversationSummary>(this, Delete));
            builder.CloseComponent();
        }

        private void Delete(BitAiConversationSummary summary) =>
            _conversations = _conversations.Where(c => c.ConversationId != summary.ConversationId).ToList();
    }

    // The element the focus was last sent to, and the one that opens the conversation of a title - which the markup names
    // only in the render that makes it.
    private string FocusedId() => ((ElementReference)Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Last().Arguments[0]!).Id;

    private static string ItemButtonId(IRenderedComponent<IComponent> component, string title) =>
        component.FindAll(".bit-aicvl-ibt").Single(b => b.TextContent.Trim() == title).GetAttribute("blazor:elementReference")!;

    [TestMethod]
    public void DeletingAConversationHandsTheFocusToTheOneInItsPlaceAndAnEmptiedListToTheNewButton()
    {
        var component = RenderComponent<DeletingHost>(p => p.Add(c => c.Initial, Conversations()));
        var untitled = ItemButtonId(component, "Untitled");

        // "New trip" is first: "Untitled", next in the list, takes its place and the focus.
        component.FindAll("button[title='Delete']")[0].Click();
        Assert.AreEqual("Untitled", component.FindAll(".bit-aicvl-ibt")[0].TextContent.Trim());
        Assert.AreEqual(untitled, FocusedId());

        // The last one goes: the focus goes to the one now last.
        component.FindAll("button[title='Delete']")[1].Click();
        Assert.AreEqual(untitled, FocusedId());

        // None is left: the focus goes to the new-conversation button.
        component.FindAll("button[title='Delete']")[0].Click();
        Assert.IsEmpty(component.FindAll(".bit-aicvl-ibt"));
        Assert.AreEqual(component.FindComponent<BitActionButton>().Instance.RootElement.Id, FocusedId());
    }

    // A conversation written to again moves to the group of today, where its button is another element than the one it had;
    // the ones that stay in their group keep theirs through every list handed after.
    [TestMethod]
    public async Task TheFocusGoesToTheButtonOnThePageAfterTheConversationsWereRegrouped()
    {
        var conversations = Conversations();
        var component = RenderComponent<DeletingHost>(p => p.Add(c => c.Initial, conversations));
        var newTrip = ItemButtonId(component, "New trip");
        var oldTrip = ItemButtonId(component, "Old trip");

        await component.Instance.Replace([conversations[1], conversations[2], conversations[0] with { UpdatedAt = DateTimeOffset.Now.AddSeconds(-2) }]);
        Assert.HasCount(1, component.FindAll(".bit-aicvl-grp"));
        var oldTripToday = ItemButtonId(component, "Old trip");
        Assert.AreNotEqual("", oldTripToday);
        Assert.AreNotEqual(oldTrip, oldTripToday);

        // "Untitled" is in the middle: "Old trip" takes its place.
        component.FindAll("button[title='Delete']")[1].Click();
        Assert.AreEqual(oldTripToday, FocusedId());

        // "Old trip" goes, and the focus to the one now last, drawn by the first list and kept since.
        component.FindAll("button[title='Delete']")[1].Click();
        Assert.AreEqual(newTrip, FocusedId());
    }

    [TestMethod]
    public void AConversationTheAppKeepsKeepsTheFocusWhereItIs()
    {
        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, Conversations())
            .Add(c => c.OnDelete, _ => { }));

        component.FindAll("button[title='Delete']")[0].Click();
        component.Render(p => p.Add(c => c.SelectedId, "old"));

        Assert.IsEmpty(Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    // A page around the list renders it again with the same conversations whenever it renders - on every frame of a reply
    // that streams beside it - and the list draws nothing for such a pass; another conversation opened is drawn.
    [TestMethod]
    public void APassWithNothingNewIsNotDrawn()
    {
        var conversations = Conversations();
        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, conversations)
            .Add(c => c.OnDelete, _ => { }));
        var renders = component.RenderCount;

        component.Render(p => p.Add(c => c.Conversations, conversations).Add(c => c.OnDelete, _ => { }));
        Assert.AreEqual(renders, component.RenderCount);

        component.Render(p => p.Add(c => c.Conversations, conversations).Add(c => c.OnDelete, _ => { }).Add(c => c.SelectedId, "old"));
        Assert.AreEqual(renders + 1, component.RenderCount);
        Assert.AreEqual("Old trip", component.Find("[aria-current='true']").TextContent.Trim());
    }

    // The conversations are sorted and grouped once per list, not on every render: opening another one reads none of them
    // again. A list of the app's own added to in place is the same list with another count, and is grouped again.
    [TestMethod]
    public void TheConversationsAreGroupedOncePerList()
    {
        var conversations = new ReadCountingList(Conversations().ToList());
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, conversations));
        var reads = conversations.Reads;

        component.Render(p => p.Add(c => c.Conversations, conversations).Add(c => c.SelectedId, "new"));
        Assert.AreEqual(reads, conversations.Reads);

        conversations.Items.Add(new BitAiConversationSummary("newest", "Newest trip", DateTimeOffset.Now.AddSeconds(1)));
        component.Render(p => p.Add(c => c.Conversations, conversations).Add(c => c.SelectedId, "new"));

        Assert.AreEqual("Newest trip", component.FindAll(".bit-aicvl-ibt")[0].TextContent.Trim());
    }

    // A conversation replaced in place, the count kept, is the same list to a pass; RefreshAsync is what re-reads it.
    [TestMethod]
    public async Task AConversationReplacedInPlaceIsShownAfterRefreshAsync()
    {
        var conversations = Conversations().ToList();
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, conversations));
        string[] Titles() => [.. component.FindAll(".bit-aicvl-ttl").Select(t => t.TextContent)];

        conversations[0] = conversations[0] with { Title = "Renamed trip", UpdatedAt = DateTimeOffset.Now.AddSeconds(1) };
        component.Render(p => p.Add(c => c.Conversations, conversations));
        CollectionAssert.AreEqual(new[] { "New trip", "Untitled", "Old trip" }, Titles());

        await component.Instance.RefreshAsync();

        CollectionAssert.AreEqual(new[] { "Renamed trip", "New trip", "Untitled" }, Titles());
        Assert.HasCount(1, component.FindAll(".bit-aicvl-grp"));
    }

    // What the groups are built from besides the list - the zone the days are counted in, the string table - builds them
    // again when it changes. The last half minute of a January in UTC is in February a minute east of it, where it is the
    // same day as in UTC but for the last minute of a day: the zone alone is what moves the conversation.
    [TestMethod]
    public void AnotherZoneOrStringTableGroupsTheConversationsAgain()
    {
        var conversations = new List<BitAiConversationSummary> { new("c", "Late", new DateTimeOffset(2020, 1, 31, 23, 59, 30, TimeSpan.Zero)) };
        var east = TimeZoneInfo.CreateCustomTimeZone("bit-test+0001", TimeSpan.FromMinutes(1), "UTC+00:01", "UTC+00:01");
        string Month(int month) => new DateTime(2020, month, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture);
        string Group(IRenderedComponent<BitAiConversationList> list) => list.Find(".bit-aicvl-grp").TextContent;

        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, conversations).Add(c => c.TimeZone, TimeZoneInfo.Utc));
        Assert.AreEqual(Month(1), Group(component));

        component.Render(p => p.Add(c => c.Conversations, conversations).Add(c => c.TimeZone, east));
        Assert.AreEqual(Month(2), Group(component));

        var options = BitAiUiOptions.Default with { TimeZone = east };
        var host = RenderComponent<CascadingValue<BitAiUiOptions>>(p => p
            .Add(c => c.Value, options)
            .AddChildContent<BitAiConversationList>(l => l.Add(c => c.Conversations, conversations)));
        Assert.AreEqual(Month(2), host.Find(".bit-aicvl-grp").TextContent);

        host.Render(p => p
            .Add(c => c.Value, options with { Strings = new MonthNumberStrings() })
            .AddChildContent<BitAiConversationList>(l => l.Add(c => c.Conversations, conversations)));
        Assert.AreEqual("2020-02", host.Find(".bit-aicvl-grp").TextContent);
    }

    // Seven conversations, c0 the newest and c6 the oldest, all of today.
    private static IReadOnlyList<BitAiConversationSummary> Seven()
    {
        var now = DateTimeOffset.Now;
        return Enumerable.Range(0, 7).Select(i => new BitAiConversationSummary($"c{i}", $"Trip {i}", now.AddSeconds(-i))).ToList();
    }

    private static string[] Drawn(IRenderedComponent<BitAiConversationList> list) =>
        list.FindAll(".bit-aicvl-ttl").Select(t => t.TextContent.Trim()).ToArray();

    [TestMethod]
    public void AListCutToAPageSizeDrawsAPageAtATime()
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Seven()).Add(c => c.PageSize, 3));

        CollectionAssert.AreEqual(new[] { "Trip 0", "Trip 1", "Trip 2" }, Drawn(component));
        var more = component.Find(".bit-aicvl-mor");
        Assert.AreEqual("Show more conversations", more.TextContent.Trim());

        more.Click();
        Assert.HasCount(6, Drawn(component));

        // The focus goes to the first conversation of the page drawn: the button may go with the last one.
        Assert.AreEqual(ItemButtonId(component, "Trip 3"), FocusedId());

        component.Find(".bit-aicvl-mor").Click();
        Assert.HasCount(7, Drawn(component));
        Assert.IsEmpty(component.FindAll(".bit-aicvl-mor"));
        Assert.AreEqual(ItemButtonId(component, "Trip 6"), FocusedId());
    }

    // A group none of whose conversations is drawn yet is left out whole, its heading with it.
    [TestMethod]
    public void TheGroupsPastTheCutAreLeftOut()
    {
        var now = DateTimeOffset.Now;
        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, new List<BitAiConversationSummary>
            {
                new("a", "Today 1", now),
                new("b", "Today 2", now.AddSeconds(-1)),
                new("c", "Earlier", now.AddDays(-3)),
            })
            .Add(c => c.PageSize, 2));

        Assert.HasCount(1, component.FindAll(".bit-aicvl-grp"));
        Assert.HasCount(1, component.FindAll(".bit-aicvl-lst"));

        component.Find(".bit-aicvl-mor").Click();

        Assert.HasCount(2, component.FindAll(".bit-aicvl-grp"));
    }

    // The open conversation is drawn wherever it is, with the pages up to it, so it is never marked out of sight.
    [TestMethod]
    public void TheOpenConversationIsDrawnWithThePagesUpToIt()
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Seven()).Add(c => c.PageSize, 3).Add(c => c.SelectedId, "c4"));

        Assert.HasCount(6, Drawn(component));
        Assert.AreEqual("Trip 4", component.Find("[aria-current='true']").TextContent.Trim());

        // Moved back to the first page, the list keeps what the user had in front of them only as far as asked for.
        component.Render(p => p.Add(c => c.Conversations, Seven()).Add(c => c.PageSize, 3).Add(c => c.SelectedId, "c0"));
        Assert.HasCount(3, Drawn(component));
    }

    [TestMethod,
        DataRow(null),
        DataRow(0),
        DataRow(7)]
    public void WithoutAPageSizeSmallerThanTheListEveryConversationIsDrawn(int? pageSize)
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Seven()).Add(c => c.PageSize, pageSize));

        Assert.HasCount(7, Drawn(component));
        Assert.IsEmpty(component.FindAll(".bit-aicvl-mor"));
    }

    [TestMethod]
    public void ADisabledListDrawsNoMoreOfItself()
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Seven()).Add(c => c.PageSize, 3).Add(c => c.Disabled, true));

        var more = component.Find(".bit-aicvl-mor");
        Assert.AreEqual("true", more.GetAttribute("aria-disabled"));

        component.Instance.GetType().GetMethod("HandleOnShowMore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(component.Instance, null);
        component.Render(p => p.Add(c => c.Conversations, Seven()).Add(c => c.PageSize, 3).Add(c => c.Disabled, true));

        Assert.HasCount(3, Drawn(component));
    }

    private sealed class MonthNumberStrings : BitAiStrings
    {
        public override string MonthGroup(DateTime date) => date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
    }

    private sealed class ReadCountingList(List<BitAiConversationSummary> items) : IReadOnlyList<BitAiConversationSummary>
    {
        public List<BitAiConversationSummary> Items => items;

        public int Reads { get; private set; }

        public BitAiConversationSummary this[int index] { get { Reads++; return items[index]; } }

        public int Count => items.Count;

        public IEnumerator<BitAiConversationSummary> GetEnumerator()
        {
            Reads++;
            return items.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [TestMethod]
    public void TheDaysAreCountedInTheTimeZoneGiven()
    {
        // As far ahead of UTC as any zone is, so its days start at a time no test machine's local zone starts them.
        var zone = TimeZoneInfo.CreateCustomTimeZone("bit-test+14", TimeSpan.FromHours(14), "UTC+14", "UTC+14");
        var startOfToday = new DateTimeOffset(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date, TimeSpan.FromHours(14));

        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.TimeZone, zone)
            .Add(c => c.Conversations, new List<BitAiConversationSummary>
            {
                new("today", "Just after midnight", startOfToday),
                new("yesterday", "Just before midnight", startOfToday.AddMinutes(-1)),
            }));

        CollectionAssert.AreEqual(new[] { "Today", "Yesterday" }, component.FindAll(".bit-aicvl-grp").Select(h => h.TextContent).ToArray());
    }

    // A list with no zone of its own counts its days in the zone the options in force show the times of the messages in.
    [TestMethod]
    public void TheDaysAreCountedInTheTimeZoneOfTheOptionsWhenTheListHasNone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("bit-test+14", TimeSpan.FromHours(14), "UTC+14", "UTC+14");
        var startOfToday = new DateTimeOffset(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date, TimeSpan.FromHours(14));

        var component = RenderComponent<BitAiConversationList>(p => p
            .AddCascadingValue(BitAiUiOptions.Default with { TimeZone = zone })
            .Add(c => c.Conversations, new List<BitAiConversationSummary>
            {
                new("today", "Just after midnight", startOfToday),
                new("yesterday", "Just before midnight", startOfToday.AddMinutes(-1)),
            }));

        CollectionAssert.AreEqual(new[] { "Today", "Yesterday" }, component.FindAll(".bit-aicvl-grp").Select(h => h.TextContent).ToArray());
    }

    [TestMethod]
    public void EachGroupSaysItIsAListWhateverItsMarkersLookLike()
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Conversations, Conversations()));

        Assert.IsTrue(component.FindAll("ul.bit-aicvl-lst").All(l => l.GetAttribute("role") == "list"));
    }

    [TestMethod]
    public void TheNewConversationButtonIsShownUnlessAskedNotTo()
    {
        var created = 0;

        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.OnNew, () => created++));

        var button = component.Find(".bit-aicvl > button.bit-acb");
        Assert.AreEqual("New conversation", button.TextContent.Trim());

        button.Click();
        Assert.AreEqual(1, created);

        component.Render(p => p.Add(c => c.ShowNewButton, false));

        Assert.IsEmpty(component.FindAll(".bit-acb"));
    }

    [TestMethod]
    public void ADisabledListLetsNothingBeChosen()
    {
        var chosen = 0;

        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, Conversations())
            .Add(c => c.Disabled, true)
            .Add(c => c.OnSelect, _ => chosen++)
            .Add(c => c.OnDelete, _ => chosen++)
            .Add(c => c.OnNew, () => chosen++));

        Assert.IsTrue(component.Find(".bit-aicvl").ClassList.Contains("bit-dis"));

        var item = component.Find(".bit-aicvl-ibt");
        Assert.IsTrue(item.HasAttribute("disabled"));
        Assert.AreEqual("true", item.GetAttribute("aria-disabled"));

        component.Find("button[title='Delete']").Click();
        component.Find(".bit-acb").Click();

        Assert.AreEqual(0, chosen);
    }

    [TestMethod]
    public void BitAiConversationListShouldRespectClassesAndStyles()
    {
        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Conversations, Conversations())
            .Add(c => c.SelectedId, "new")
            .Add(c => c.Classes, new() { Root = "custom-root", GroupHeader = "custom-group", List = "custom-list", Item = "custom-item", ItemButton = "custom-button", SelectedItemButton = "custom-selected", ItemTitle = "custom-title" })
            .Add(c => c.Styles, new() { Root = "color: red;", GroupHeader = "color: green;", ItemButton = "color: blue;", SelectedItemButton = "font-weight: bold;" }));

        Assert.IsTrue(component.Find(".bit-aicvl").ClassList.Contains("custom-root"));
        StringAssert.Contains(component.Find(".bit-aicvl").GetAttribute("style"), "color: red;");
        Assert.IsTrue(component.Find(".bit-aicvl-grp").ClassList.Contains("custom-group"));
        Assert.AreEqual("color: green;", component.Find(".bit-aicvl-grp").GetAttribute("style"));
        Assert.IsTrue(component.Find(".bit-aicvl-lst").ClassList.Contains("custom-list"));
        Assert.IsTrue(component.Find(".bit-aicvl-itm").ClassList.Contains("custom-item"));
        Assert.IsTrue(component.Find(".bit-aicvl-ttl").ClassList.Contains("custom-title"));

        var selected = component.Find(".bit-aicvl-sel");
        Assert.IsTrue(selected.ClassList.Contains("custom-button"));
        Assert.IsTrue(selected.ClassList.Contains("custom-selected"));
        StringAssert.Contains(selected.GetAttribute("style"), "color: blue;");
        StringAssert.Contains(selected.GetAttribute("style"), "font-weight: bold;");

        var other = component.FindAll(".bit-aicvl-ibt").First(b => b.ClassList.Contains("bit-aicvl-sel") is false);
        Assert.IsFalse(other.ClassList.Contains("custom-selected"));
        Assert.AreEqual("color: blue;", other.GetAttribute("style"));
    }

    [TestMethod]
    public void BitAiConversationListShouldRespectClassAndStyle()
    {
        var component = RenderComponent<BitAiConversationList>(p => p
            .Add(c => c.Class, "custom-class")
            .Add(c => c.Style, "color: tomato;"));

        var root = component.Find(".bit-aicvl");

        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "color: tomato;");
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, "")]
    [DataRow(BitVisibility.Hidden, "visibility:hidden")]
    [DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitAiConversationListShouldRespectVisibility(BitVisibility visibility, string expectedStyle)
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Visibility, visibility));

        var style = component.Find(".bit-aicvl").GetAttribute("style");

        if (expectedStyle.Length == 0)
        {
            Assert.IsTrue(style is null || style.Contains("visibility:hidden") is false);
        }
        else
        {
            StringAssert.Contains(style, expectedStyle);
        }
    }

    [TestMethod]
    [DataRow(BitDir.Rtl, "bit-rtl")]
    [DataRow(BitDir.Ltr, null)]
    public void BitAiConversationListShouldRespectDir(BitDir dir, string? expectedClass)
    {
        var component = RenderComponent<BitAiConversationList>(p => p.Add(c => c.Dir, dir));

        var root = component.Find(".bit-aicvl");

        Assert.AreEqual(dir.ToString().ToLower(), root.GetAttribute("dir"));
        Assert.AreEqual(expectedClass is not null, root.ClassList.Contains("bit-rtl"));
    }
}
