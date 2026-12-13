using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Components.Extras.Sortable;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Dashboard;

/// <summary>
/// BitDashboard (BL-54): the app's widgets drawn by the templates of their kinds on a BitTileLayout, still until the
/// dashboard is edited; a widget's header (its title as a heading, the app's actions); a move - driven as the browser
/// layer reports one, through the layout's sortable - reordering the app's list around the widgets not shown, and a
/// resize within the kind's limits, each raised before WidgetsChanged; hiding and removing a widget; the catalog showing a
/// hidden one again and adding one of a kind; widgets of an unknown kind; and the markup.
/// </summary>
[TestClass]
public class BitDashboardTests : BitSortableTestContext
{
    private static readonly BitDashboardWidgetKind[] Kinds =
    [
        new() { Key = "revenue", Title = "Revenue", Columns = 2, Template = w => b => b.AddContent(0, $"revenue of {w.Id}") },
        new() { Key = "orders", Title = "Orders", Template = w => b => b.AddContent(0, $"orders of {w.Id}") },
        new() { Key = "visitors", Title = "Visitors", Rows = 2, Template = w => b => b.AddContent(0, $"visitors of {w.Id}") },
        new() { Key = "tasks", Title = "Tasks", Limits = new() { MaxColumns = 2, MaxRows = 1 }, Template = w => b => b.AddContent(0, $"tasks of {w.Id}") },
    ];

    // Revenue, Orders, Visitors, Tasks, and a second Orders called Returns.
    private static List<BitDashboardWidget> Widgets() =>
    [
        new() { Id = "w1", Kind = "revenue" },
        new() { Id = "w2", Kind = "orders" },
        new() { Id = "w3", Kind = "visitors" },
        new() { Id = "w4", Kind = "tasks" },
        new() { Id = "w5", Kind = "orders", Title = "Returns" },
    ];

    private IRenderedComponent<BitDashboard> RenderDashboard(IList<BitDashboardWidget> widgets, Action<ComponentParameterCollectionBuilder<BitDashboard>>? extra = null)
        => Render<BitDashboard>(p =>
        {
            p.Add(c => c.Id, "dsb");
            p.Add(c => c.Widgets, widgets);
            p.Add(c => c.Kinds, Kinds);
            extra?.Invoke(p);
        });

    private static IRenderedComponent<BitTileLayout<BitDashboardWidget>> Layout(IRenderedComponent<BitDashboard> dashboard)
        => dashboard.FindComponent<BitTileLayout<BitDashboardWidget>>();

    private static IRenderedComponent<BitSortable<BitDashboardWidget>> List(IRenderedComponent<BitDashboard> dashboard)
        => dashboard.FindComponent<BitSortable<BitDashboardWidget>>();

    private static List<string> Titles(IRenderedComponent<BitDashboard> dashboard)
        => dashboard.FindAll(".bit-dsb-ttl").Select(t => t.TextContent).ToList();

    [TestMethod]
    public void TheWidgets_AreDrawnByTheirKinds_AndStillUntilEdited()
    {
        var dashboard = RenderDashboard(Widgets());

        Assert.IsTrue(dashboard.Find(".bit-dsb").ClassList.Contains("bit-dsb"));
        Assert.AreEqual("Widgets", List(dashboard).Instance.AriaLabel);
        // The titles are headings: the kind's title, or the widget's own.
        Assert.AreSequenceEqual(["Revenue", "Orders", "Visitors", "Tasks", "Returns"], Titles(dashboard));
        Assert.IsTrue(dashboard.FindAll(".bit-dsb-ttl").All(t => t.TagName == "H3"));
        Assert.AreSequenceEqual(["revenue of w1", "orders of w2", "visitors of w3", "tasks of w4", "orders of w5"],
            dashboard.FindAll(".bit-tly-cnt").Select(c => c.TextContent.Trim()).ToList());
        // The spans: the kind's, unless the widget has its own.
        var tiles = dashboard.FindAll(".bit-tly-til");
        Assert.AreEqual("grid-column:span 2;grid-row:span 1", tiles[0].GetAttribute("style"));
        Assert.AreEqual("grid-column:span 1;grid-row:span 2", tiles[2].GetAttribute("style"));
        Assert.IsTrue(tiles.All(t => t.ClassList.Contains("bit-dsb-wdg")));

        // Still: nothing moves, nothing resizes.
        Assert.IsFalse(Layout(dashboard).Instance.Reorderable);
        Assert.IsFalse(Layout(dashboard).Instance.Resizable);
        Assert.IsTrue(List(dashboard).Instance.Disabled);
        Assert.IsEmpty(dashboard.FindAll(".bit-tly-rsz"));
        Assert.IsEmpty(dashboard.FindAll(".bit-dsb-tbr"));
        Assert.IsEmpty(dashboard.FindAll(".bit-dsb-hdb, .bit-dsb-rmb"));
    }

    [TestMethod]
    public async Task TheEditToggle_SwitchesEditing_AndEditingMovesAndResizes()
    {
        var switched = new List<bool>();
        var dashboard = RenderDashboard(Widgets(), p =>
        {
            p.Add(c => c.EditToggle, true);
            p.Add(c => c.EditingChanged, e => switched.Add(e));
        });

        var toggle = dashboard.Find(".bit-dsb-tbr .bit-dsb-edt");
        Assert.AreEqual("Customize", toggle.TextContent.Trim());
        await toggle.ClickAsync(new());

        Assert.AreSequenceEqual([true], switched);
        Assert.IsTrue(dashboard.Instance.Editing);
        Assert.IsTrue(dashboard.Find(".bit-dsb").ClassList.Contains("bit-dsb-edg"));
        Assert.AreEqual("Done", dashboard.Find(".bit-dsb-edt").TextContent.Trim());
        Assert.IsTrue(Layout(dashboard).Instance.Reorderable);
        Assert.IsTrue(Layout(dashboard).Instance.Resizable);
        Assert.HasCount(5, dashboard.FindAll(".bit-tly-rsz"));

        // A disabled dashboard is not edited, and its toggle is disabled.
        dashboard.Render(p => p.Add(c => c.Disabled, true));
        Assert.IsFalse(Layout(dashboard).Instance.Reorderable);
        var disabled = dashboard.Find(".bit-dsb-edt");
        Assert.IsTrue(disabled.HasAttribute("disabled") || disabled.GetAttribute("aria-disabled") == "true", disabled.OuterHtml);
    }

    [TestMethod]
    public async Task AMove_ReordersTheWidgets_AroundTheOnesNotShown()
    {
        // A widget of a kind the registry does not have, and no UnknownTemplate: not shown, kept in its place.
        List<BitDashboardWidget> widgets = [new() { Id = "w1", Kind = "revenue" }, new() { Id = "gone", Kind = "weather" }, new() { Id = "w2", Kind = "orders" }, new() { Id = "w3", Kind = "visitors" }];
        var raised = new List<string>();
        var dashboard = RenderDashboard(widgets, p =>
        {
            p.Add(c => c.Editing, true);
            p.Add(c => c.OnWidgetMove, e => raised.Add($"move {e.Item.Id} {e.OldIndex}>{e.NewIndex}"));
            p.Add(c => c.WidgetsChanged, _ => raised.Add("changed"));
        });
        Assert.AreSequenceEqual(["Revenue", "Orders", "Visitors"], Titles(dashboard));

        // Revenue, to the end.
        await StartByKeyAsync(List(dashboard), List(dashboard).FindAll("[data-bit-srt-item]")[0].GetAttribute("data-bit-srt-key")!);
        await DragOverAsync(List(dashboard), 3);
        await DropAsync(List(dashboard));

        Assert.AreSequenceEqual(["gone", "w2", "w3", "w1"], widgets.Select(w => w.Id).ToList());
        Assert.AreSequenceEqual(["move w1 0>2", "changed"], raised);
        Assert.AreSequenceEqual(["Orders", "Visitors", "Revenue"], Titles(dashboard));

        // A drop Widgets cannot take (the widget left the list in place, unrendered): the layout goes back to Widgets.
        widgets.RemoveAt(widgets.FindIndex(w => w.Id == "w2"));
        raised.Clear();
        await StartByKeyAsync(List(dashboard), List(dashboard).FindAll("[data-bit-srt-item]")[0].GetAttribute("data-bit-srt-key")!);
        await DragOverAsync(List(dashboard), 2);
        await DropAsync(List(dashboard));

        Assert.AreSequenceEqual(["gone", "w3", "w1"], widgets.Select(w => w.Id).ToList());
        Assert.IsEmpty(raised);
        Assert.AreSequenceEqual(["Visitors", "Revenue"], Titles(dashboard));

        // A read-only list is shown and never edited.
        var fixedOne = RenderDashboard(Widgets().ToArray(), p => p.Add(c => c.Editing, true));
        Assert.IsFalse(Layout(fixedOne).Instance.Reorderable);
    }

    [TestMethod]
    public async Task AResize_IsHeldToTheKindsLimits_AndChangesTheWidget()
    {
        var widgets = Widgets();
        var raised = new List<string>();
        var dashboard = RenderDashboard(widgets, p =>
        {
            p.Add(c => c.Editing, true);
            p.Add(c => c.OnWidgetResize, e => raised.Add($"resize {e.Item.Id} {e.NewColumnSpan}x{e.NewRowSpan}"));
            p.Add(c => c.WidgetsChanged, _ => raised.Add("changed"));
        });

        // Tasks is two columns and a row at most.
        var layout = Layout(dashboard);
        Assert.AreEqual("2,1", await layout.InvokeAsync(() => layout.Instance._ResizeTile(3, 4, 3, "mouse")));
        Assert.AreEqual(2, widgets[3].Columns);
        Assert.AreEqual(1, widgets[3].Rows);
        Assert.AreSequenceEqual(["resize w4 2x1", "changed"], raised);
        Assert.AreEqual("grid-column:span 2;grid-row:span 1", dashboard.FindAll(".bit-tly-til")[3].GetAttribute("style"));
    }

    [TestMethod]
    public void HidingAndRemoving_ChangeTheWidgets_AndAreSaid()
    {
        var widgets = Widgets();
        var raised = new List<string>();
        var dashboard = RenderDashboard(widgets, p =>
        {
            p.Add(c => c.Editing, true);
            p.Add(c => c.OnWidgetRemove, e =>
            {
                raised.Add($"remove {e.Widget.Id}");
                e.Cancel = e.Widget.Id == "w4";
            });
            p.Add(c => c.WidgetsChanged, _ => raised.Add("changed"));
        });

        // Every header has its hide and remove buttons, named by the widget's title.
        Assert.AreSequenceEqual(["Hide Revenue", "Hide Orders", "Hide Visitors", "Hide Tasks", "Hide Returns"],
            dashboard.FindAll(".bit-dsb-act > .bit-dsb-hdb").Select(b => b.GetAttribute("aria-label")).ToList());
        Assert.AreSequenceEqual(["Remove Revenue", "Remove Orders", "Remove Visitors", "Remove Tasks", "Remove Returns"],
            dashboard.FindAll(".bit-dsb-act > .bit-dsb-rmb").Select(b => b.GetAttribute("aria-label")).ToList());

        // Hiding keeps the widget, its size and its place.
        dashboard.Find("[aria-label='Hide Orders']").Click();
        Assert.IsTrue(widgets[1].Hidden);
        Assert.HasCount(5, widgets);
        Assert.AreSequenceEqual(["Revenue", "Visitors", "Tasks", "Returns"], Titles(dashboard));
        Assert.AreEqual("Orders hidden.", dashboard.Find(".bit-dsb > .bit-dsb-liv").TextContent.Trim());

        // Removing takes it out; OnWidgetRemove may keep it.
        dashboard.Find("[aria-label='Remove Visitors']").Click();
        dashboard.Find("[aria-label='Remove Tasks']").Click();
        Assert.AreSequenceEqual(["w1", "w2", "w4", "w5"], widgets.Select(w => w.Id).ToList());
        Assert.AreSequenceEqual(["Revenue", "Tasks", "Returns"], Titles(dashboard));
        Assert.AreSequenceEqual(["changed", "remove w3", "changed", "remove w4"], raised);
        Assert.AreEqual("Visitors removed.", dashboard.Find(".bit-dsb > .bit-dsb-liv").TextContent.Trim());
    }

    [TestMethod]
    public void TheCatalog_ShowsTheHiddenWidgets_AndAddsWidgetsOfTheKinds()
    {
        var widgets = Widgets();
        widgets[1].Hidden = true;
        var raised = new List<string>();
        var dashboard = RenderDashboard(widgets, p =>
        {
            p.Add(c => c.EditToggle, true);
            p.Add(c => c.Editing, true);
            p.Add(c => c.NewWidgetId, k => k.Key == "orders" ? "w2" : $"new-{k.Key}");
            p.Add(c => c.CatalogOpenChanged, o => raised.Add($"open {o}"));
            p.Add(c => c.EditingChanged, e => raised.Add($"editing {e}"));
            p.Add(c => c.OnWidgetAdd, e =>
            {
                raised.Add($"add {e.Kind.Key}");
                if (e.Kind.Key == "visitors") e.Cancel = true;
                else e.Widget.Title = $"My {e.Kind.Title}";
            });
            p.Add(c => c.WidgetsChanged, _ => raised.Add("changed"));
        });
        Assert.AreSequenceEqual(["Revenue", "Visitors", "Tasks", "Returns"], Titles(dashboard));

        dashboard.Find(".bit-dsb-tbr .bit-dsb-ctb").Click();
        Assert.IsTrue(dashboard.Instance.CatalogOpen);
        Assert.IsTrue(dashboard.FindComponent<BitPanel>().Instance.IsOpen);
        // The hidden widget, then the kinds.
        Assert.AreSequenceEqual(["Orders", "Revenue", "Orders", "Visitors", "Tasks"], dashboard.FindAll(".bit-dsb-cit .bit-dsb-cnm").Select(n => n.TextContent).ToList());

        // Shown again, where it was.
        dashboard.Find("[aria-label='Show Orders']").Click();
        Assert.IsFalse(widgets[1].Hidden);
        Assert.AreSequenceEqual(["Revenue", "Orders", "Visitors", "Tasks", "Returns"], Titles(dashboard));
        Assert.AreEqual("Orders shown.", dashboard.Find(".bit-dsb-ctl > .bit-dsb-liv").TextContent.Trim());
        Assert.HasCount(4, dashboard.FindAll(".bit-dsb-cit"));

        // Added at the end, with the id NewWidgetId gives (a new Guid for one a widget has already) and what OnWidgetAdd set.
        dashboard.Find("[aria-label='Add Tasks']").Click();
        dashboard.Find("[aria-label='Add Orders']").Click();
        dashboard.Find("[aria-label='Add Visitors']").Click();
        Assert.HasCount(7, widgets);
        Assert.AreEqual("new-tasks", widgets[5].Id);
        Assert.AreEqual("My Tasks", widgets[5].Title);
        Assert.AreNotEqual("w2", widgets[6].Id);
        Assert.IsTrue(Guid.TryParse(widgets[6].Id, out _));
        Assert.AreSequenceEqual(["Revenue", "Orders", "Visitors", "Tasks", "Returns", "My Tasks", "My Orders"], Titles(dashboard));
        Assert.AreEqual("My Orders added.", dashboard.Find(".bit-dsb-ctl > .bit-dsb-liv").TextContent.Trim());

        // Done closes the catalog.
        dashboard.Find(".bit-dsb-edt").Click();
        Assert.IsFalse(dashboard.Instance.CatalogOpen);
        Assert.IsFalse(dashboard.FindComponent<BitPanel>().Instance.IsOpen);
        Assert.IsEmpty(dashboard.FindAll(".bit-dsb-ctb"));
        Assert.AreSequenceEqual(["open True", "changed", "add tasks", "changed", "add orders", "changed", "add visitors", "editing False", "open False"], raised);
    }
    [TestMethod]
    public void TheUnknownTemplate_DrawsAWidgetOfAKindTheRegistryDoesNotHave()
    {
        List<BitDashboardWidget> widgets = [new() { Id = "w1", Kind = "revenue" }, new() { Id = "gone", Kind = "weather", Title = "Weather" }];
        var dashboard = RenderDashboard(widgets, p => p.Add(c => c.UnknownTemplate, w => $"<i class=\"unknown\">{w.Kind} is gone</i>"));

        Assert.AreSequenceEqual(["Revenue", "Weather"], Titles(dashboard));
        Assert.AreEqual("weather is gone", dashboard.Find(".unknown").TextContent);
    }

    [TestMethod]
    public void TheHeader_TheActions_TheWords_AndTheClassesAndStyles_ReachTheirParts()
    {
        var layoutWords = new BitTileLayoutStrings { Resize = "Größe von {0} ändern" };
        var dashboard = RenderDashboard(Widgets(), p =>
        {
            p.Add(c => c.EditToggle, true);
            p.Add(c => c.HeadingLevel, 2);
            p.Add(c => c.WidgetActionsTemplate, w => $"<button class=\"refresh\">Refresh {w.Id}</button>");
            p.Add(c => c.Strings, new BitDashboardStrings { Widgets = "Kacheln", Edit = "Anpassen", TileLayout = layoutWords });
            p.Add(c => c.Classes, new BitDashboardClassStyles { Root = "r", Toolbar = "tb", Widget = "w", Title = "t", Actions = "a", Content = "c" });
            p.Add(c => c.Styles, new BitDashboardClassStyles { Widget = "color: red;" });
        });

        Assert.IsTrue(dashboard.FindAll(".bit-dsb-ttl").All(t => t.TagName == "H2" && t.ClassList.Contains("t")));
        Assert.AreSequenceEqual(["Refresh w1", "Refresh w2", "Refresh w3", "Refresh w4", "Refresh w5"], dashboard.FindAll(".bit-dsb-act.a > .refresh").Select(b => b.TextContent).ToList());
        Assert.AreEqual("Kacheln", List(dashboard).Instance.AriaLabel);
        Assert.AreSame(layoutWords, Layout(dashboard).Instance.Strings);
        Assert.IsEmpty(dashboard.FindAll(".bit-tly-rsz"));
        Assert.AreEqual("Anpassen", dashboard.Find(".bit-dsb-edt").TextContent.Trim());
        Assert.IsTrue(dashboard.Find(".bit-dsb").ClassList.Contains("r"));
        Assert.AreEqual(1, dashboard.FindAll(".bit-dsb-tbr.tb").Count);
        var tiles = dashboard.FindAll(".bit-tly-til.w");
        Assert.HasCount(5, tiles);
        Assert.IsTrue(tiles.All(t => t.GetAttribute("style")!.Contains("color: red;", StringComparison.Ordinal)));
        Assert.HasCount(5, dashboard.FindAll(".bit-tly-cnt.c"));

        // The page's own header.
        dashboard.Render(p => p.Add(c => c.HeaderTemplate, w => $"<b class=\"head\">{w.Id}!</b>"));
        Assert.IsEmpty(dashboard.FindAll(".bit-dsb-ttl"));
        Assert.HasCount(5, dashboard.FindAll(".bit-dsb-hdr > .head"));

        // The layout's words: the resize handles, once the dashboard is edited.
        dashboard.Render(p => p.Add(c => c.Editing, true));
        Assert.AreSequenceEqual(["Größe von Revenue ändern", "Größe von Orders ändern", "Größe von Visitors ändern", "Größe von Tasks ändern", "Größe von Returns ändern"],
            dashboard.FindAll(".bit-tly-rsz").Select(h => h.GetAttribute("aria-label")).ToList());

        var empty = RenderDashboard([], p => p.Add(c => c.EmptyText, "No widgets yet"));
        Assert.AreEqual("No widgets yet", empty.Find(".bit-tly-emp").TextContent.Trim());
    }
}