using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Components.Extras.Sortable;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Dashboard;

/// <summary>
/// BitDashboard (BL-54): the app's widgets drawn by the templates of their kinds on a BitTileLayout, still until the
/// dashboard is edited; a widget's header (its title as a heading, the app's actions); a move - driven as the browser
/// layer reports one, through the layout's sortable - reordering the app's list around the widgets not shown, and a
/// resize within the kind's limits, each raised before WidgetsChanged; hiding and removing a widget; the catalog showing a
/// hidden one again and adding one of a kind; the layout taken, restored, written and read as JSON; the columns following
/// the band of the dashboard's width; widgets of an unknown kind; and the markup.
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

    // The parts of a widget are drawn behind the dashboard's own gates, which hold them back from a render of the layout -
    // every step of a drag - so the layout puts no gate of its own, a component more per widget, around them.
    [TestMethod]
    public async Task TheLayout_PutsNoGateAroundTheWidgets_WhichItsOwnRendersStillLeaveAsTheyAre()
    {
        var drawn = 0;
        var dashboard = Render<BitDashboard>(p =>
        {
            p.Add(c => c.Widgets, Widgets());
            p.Add(c => c.Kinds, Widgets().Select(w => w.Kind).Distinct().Select(kind => new BitDashboardWidgetKind
            {
                Key = kind,
                Template = _ => builder => { drawn++; builder.OpenComponent<BitIcon>(0); builder.CloseComponent(); }
            }).ToList());
        });
        Assert.IsGreaterThan(0, drawn);
        Assert.IsFalse(dashboard.FindComponents<IComponent>().Any(c => c.Instance.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(_BitItemGate<>)));

        drawn = 0;
        var layout = Layout(dashboard);
        var renders = layout.RenderCount;
        layout.Render();
        Assert.IsGreaterThan(renders, layout.RenderCount);
        Assert.AreEqual(0, drawn);

        dashboard.Render();
        Assert.IsGreaterThan(0, drawn);
    }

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
    public async Task AWidgetsParts_AreDrawnAgain_OnlyWhenWhatTheyShowMayHaveChanged()
    {
        var drawn = new List<string>();
        BitDashboardWidgetKind[] kinds = [.. Kinds.Select(k => new BitDashboardWidgetKind
        {
            Key = k.Key,
            Title = k.Title,
            Limits = k.Limits,
            Template = w => b => { drawn.Add(w.Id); b.AddContent(0, $"{k.Key} of {w.Id}"); },
        })];
        var widgets = Widgets();
        var dashboard = Render<BitDashboard>(p =>
        {
            p.Add(c => c.Widgets, widgets);
            p.Add(c => c.Kinds, kinds);
            p.Add(c => c.Editing, true);
        });
        List<int> ButtonRenders() => [.. dashboard.FindComponents<BitButton>()
                                                  .Where(b => b.Instance.Class?.Contains("bit-dsb-hdb") is true || b.Instance.Class?.Contains("bit-dsb-rmb") is true)
                                                  .Select(b => b.RenderCount)];
        Assert.AreSequenceEqual(["w1", "w2", "w3", "w4", "w5"], drawn);
        var before = ButtonRenders();
        Assert.HasCount(10, before);

        // A pass of the page's parameters: every widget's content again (a template may read anything of the page), and
        // none of the dashboard's buttons, which read nothing of it.
        drawn.Clear();
        dashboard.Render(p => p.Add(c => c.Editing, true));
        Assert.AreSequenceEqual(["w1", "w2", "w3", "w4", "w5"], drawn);
        Assert.AreSequenceEqual(before, ButtonRenders());

        // A resize, which renders the dashboard and its layout on their own: the resized widget's parts alone.
        drawn.Clear();
        var layout = Layout(dashboard);
        await layout.InvokeAsync(() => layout.Instance._ResizeTile(3, 2, 1, "keyboard"));
        Assert.AreSequenceEqual(["w4"], drawn);
        var after = ButtonRenders();
        Assert.AreSequenceEqual(before.Select((count, i) => i is 6 or 7 ? count + 1 : count).ToList(), after);

        // Other words: the buttons are drawn with them.
        dashboard.Render(p => p.Add(c => c.Strings, new BitDashboardStrings { Hide = "Put away {0}" }));
        Assert.IsTrue(ButtonRenders().Zip(after).All(pair => pair.First > pair.Second));
        Assert.AreEqual("Put away Tasks", dashboard.FindAll(".bit-dsb-hdb")[3].GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task AWidgetsContent_IsDrawnAgain_WhenTheEditToggleOfAnUnboundDashboardSwitchesEditing()
    {
        // A template drawing the widget apart while the dashboard is customized, read off the dashboard itself: with no
        // binding of Editing, nothing of the page's is passed again when the toggle switches it.
        IRenderedComponent<BitDashboard>? dashboard = null;
        BitDashboardWidgetKind[] kinds = [.. Kinds.Select(k => new BitDashboardWidgetKind
        {
            Key = k.Key,
            Title = k.Title,
            Limits = k.Limits,
            Template = w => b => b.AddContent(0, dashboard?.Instance.Editing is true ? $"editing {w.Id}" : $"still {w.Id}"),
        })];
        dashboard = Render<BitDashboard>(p =>
        {
            p.Add(c => c.Widgets, Widgets());
            p.Add(c => c.Kinds, kinds);
            p.Add(c => c.EditToggle, true);
        });
        Assert.AreEqual("still w1", dashboard.FindAll(".bit-dsb-cnt")[0].TextContent.Trim());

        await dashboard.Find(".bit-dsb-edt").ClickAsync(new());
        Assert.IsTrue(dashboard.Instance.Editing);
        Assert.AreEqual("editing w1", dashboard.FindAll(".bit-dsb-cnt")[0].TextContent.Trim());

        await dashboard.Find(".bit-dsb-edt").ClickAsync(new());
        Assert.AreEqual("still w1", dashboard.FindAll(".bit-dsb-cnt")[0].TextContent.Trim());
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
    public async Task TheLayout_IsTaken_AndRestoredSilently()
    {
        var log = TestMisuseLog.AddTo(Services);
        var widgets = Widgets();
        var changed = 0;
        var dashboard = RenderDashboard(widgets, p => p.Add(c => c.WidgetsChanged, _ => changed++));

        var saved = dashboard.Instance.GetLayout();
        Assert.AreEqual(BitDashboardLayout.CurrentVersion, saved.Version);
        Assert.AreSequenceEqual(["w1", "w2", "w3", "w4", "w5"], saved.Widgets.Select(w => w.Id).ToList());
        // Copies: changing them changes nothing on the dashboard.
        Assert.AreNotSame(widgets[0], saved.Widgets[0]);
        saved.Widgets[0].Title = "Income";
        Assert.IsNull(widgets[0].Title);

        // Restored: its order, sizes, titles and hidden ones; the widgets the dashboard has are kept and changed.
        var w1 = widgets[0];
        var layout = new BitDashboardLayout
        {
            Widgets =
            [
                new() { Id = "w3", Kind = "visitors", Hidden = true },
                new() { Id = "w1", Kind = "revenue", Title = "Income", Columns = 6, Rows = 0 },
                new() { Id = "w1", Kind = "orders" },
                new() { Id = "", Kind = "orders" },
                new() { Id = "w9", Kind = "weather" },
                new() { Id = "w6", Kind = "tasks", Rows = 2 },
            ]
        };
        Assert.IsTrue(await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(layout)));

        Assert.AreSequenceEqual(["w3", "w1", "w6"], widgets.Select(w => w.Id).ToList());
        Assert.AreSame(w1, widgets[1]);
        Assert.AreEqual("Income", w1.Title);
        // Wider than this dashboard's four columns, and kept so: the grid fits it as it renders, and the next layout taken
        // still has its width.
        Assert.AreEqual(6, w1.Columns);
        Assert.AreEqual(6, dashboard.Instance.GetLayout().Widgets.Single(w => w.Id == "w1").Columns);
        Assert.IsNull(w1.Rows);
        Assert.IsTrue(widgets[0].Hidden);
        // Within the kind's limits: Tasks spans at most one row.
        Assert.AreEqual(1, widgets[2].Rows);
        Assert.AreSequenceEqual(["Income", "Tasks"], Titles(dashboard));
        Assert.AreEqual(0, changed);

        // The unknown template keeps a widget of a kind the registry does not have.
        dashboard.Render(p => p.Add(c => c.UnknownTemplate, w => $"<i>{w.Kind} is gone</i>"));
        await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(layout));
        Assert.AreSequenceEqual(["w3", "w1", "w9", "w6"], widgets.Select(w => w.Id).ToList());

        // A newer version, a missing layout, and a list the dashboard cannot change, are refused - without a throw, with
        // the widgets left as they are, a false answer, and a warning in the log saying why.
        Assert.IsEmpty(log.Warnings);
        Assert.IsFalse(await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(new() { Version = 2 })));
        Assert.Contains("version 2", log.Warnings.Single());
        Assert.IsFalse(await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(null)));
        Assert.HasCount(2, log.Warnings);
        Assert.Contains("no layout", log.Warnings[1]);
        Assert.AreSequenceEqual(["w3", "w1", "w9", "w6"], widgets.Select(w => w.Id).ToList());
        var fixedWidgets = Widgets().ToArray();
        var fixedOne = RenderDashboard(fixedWidgets);
        Assert.IsFalse(await fixedOne.InvokeAsync(() => fixedOne.Instance.ApplyLayoutAsync(layout)));
        Assert.HasCount(3, log.Warnings);
        Assert.Contains("read-only", log.Warnings[2]);
        Assert.AreSequenceEqual(Widgets().Select(w => w.Id).ToList(), fixedWidgets.Select(w => w.Id).ToList());
    }

    [TestMethod]
    public async Task TheLayout_IsWrittenAndRead_AsJson()
    {
        var log = TestMisuseLog.AddTo(Services);
        var widgets = Widgets();
        widgets[1].Hidden = true;
        widgets[2].Columns = 2;
        widgets[2].Rows = 3;
        var dashboard = RenderDashboard(widgets);

        var json = dashboard.Instance.ExportLayout();
        Assert.AreEqual("""{"v":1,"widgets":[{"id":"w1","kind":"revenue"},{"id":"w2","kind":"orders","hidden":true},{"id":"w3","kind":"visitors","columns":2,"rows":3},{"id":"w4","kind":"tasks"},{"id":"w5","kind":"orders","title":"Returns"}]}""", json);

        // Read back; a member it does not know is skipped, and a layout without a version is one of this release's.
        var read = BitDashboardLayout.FromJson("""{"widgets":[{"id":"w5","kind":"orders","title":"Returns","pinned":true},{"id":"w2","kind":"orders"}],"theme":"dark"}""");
        Assert.AreEqual(1, read.Version);
        Assert.AreSequenceEqual(["w5", "w2"], read.Widgets.Select(w => w.Id).ToList());
        Assert.AreEqual("Returns", read.Widgets[0].Title);

        Assert.IsTrue(await dashboard.InvokeAsync(() => dashboard.Instance.ImportLayoutAsync(json.Replace("\"hidden\":true", "\"hidden\":false", StringComparison.Ordinal))));
        Assert.IsFalse(widgets[1].Hidden);
        Assert.AreSequenceEqual(["Revenue", "Orders", "Visitors", "Tasks", "Returns"], Titles(dashboard));

        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => BitDashboardLayout.FromJson("{ not json"));
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => BitDashboardLayout.FromJson("null"));
        Assert.ThrowsExactly<NotSupportedException>(() => BitDashboardLayout.FromJson("""{"v":2,"widgets":[]}"""));

        // An empty list is a layout of no widgets; no list at all is refused, and the dashboard keeps its widgets.
        Assert.IsEmpty(BitDashboardLayout.FromJson("""{"v":1,"widgets":[]}""").Widgets);
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => BitDashboardLayout.FromJson("{}"));
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => BitDashboardLayout.FromJson("""{"v":1}"""));
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => BitDashboardLayout.FromJson("""{"widgets":null}"""));
        // What it cannot read is refused with a false answer and a warning each, and never a throw.
        Assert.IsEmpty(log.Warnings);
        Assert.IsFalse(await dashboard.InvokeAsync(() => dashboard.Instance.ImportLayoutAsync("""{"theme":"dark"}""")));
        Assert.IsFalse(await dashboard.InvokeAsync(() => dashboard.Instance.ImportLayoutAsync("{ not json")));
        Assert.IsFalse(await dashboard.InvokeAsync(() => dashboard.Instance.ImportLayoutAsync("""{"v":2,"widgets":[]}""")));
        Assert.HasCount(3, log.Warnings);
        Assert.IsTrue(log.Warnings.All(w => w.Contains(nameof(BitDashboard.ImportLayoutAsync), StringComparison.Ordinal)), string.Join(Environment.NewLine, log.Warnings));
        Assert.AreSequenceEqual(["w1", "w2", "w3", "w4", "w5"], widgets.Select(w => w.Id).ToList());
        Assert.AreSequenceEqual(["Revenue", "Orders", "Visitors", "Tasks", "Returns"], Titles(dashboard));
    }

    [TestMethod]
    public async Task AnImportedLayout_KeepsItsSizesWithinTheKindsLimits_AndIsFitToTheGridAsItRenders()
    {
        var widgets = Widgets();
        var dashboard = RenderDashboard(widgets, p => p.Add(c => c.Editing, true));

        // A layout edited by hand: sizes past the kind's limits, the dashboard's columns and any sane height.
        await dashboard.InvokeAsync(() => dashboard.Instance.ImportLayoutAsync("""
            {"widgets":[{"id":"w1","kind":"revenue","columns":2147483647,"rows":2147483647},
                        {"id":"w4","kind":"tasks","columns":3,"rows":5},
                        {"id":"w2","kind":"orders","columns":-3,"rows":0}]}
            """));

        // The columns are the widget's own, kept for a wider grid; the tile layout fits them to this one's four.
        Assert.AreEqual(int.MaxValue, widgets[0].Columns);
        Assert.AreEqual(BitTileLayoutSpanLimits.MaxRowSpan, widgets[0].Rows);
        Assert.AreEqual(2, widgets[1].Columns);
        Assert.AreEqual(1, widgets[1].Rows);
        Assert.IsNull(widgets[2].Columns);
        Assert.IsNull(widgets[2].Rows);
        Assert.AreEqual("grid-column:span 4;grid-row:span 1000", dashboard.FindAll(".bit-tly-til")[0].GetAttribute("style"));

        // The tallest tile is still placed (a move announces where each one lands) without a grid of every row it asked for.
        var places = Layout(dashboard).Instance.Place();
        Assert.AreSequenceEqual([(1, 1), (1001, 1), (1001, 3)], places.ToList());
    }

    [TestMethod]
    public async Task ARestoredLayoutWithNoWidgetShown_LeavesNoTile()
    {
        var widgets = Widgets();
        var dashboard = RenderDashboard(widgets);
        Assert.HasCount(5, dashboard.FindAll(".bit-tly-til"));

        // Every widget hidden: they stay in the list, and none is drawn.
        await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(new()
        {
            Widgets = [new() { Id = "w1", Kind = "revenue", Hidden = true }, new() { Id = "w2", Kind = "orders", Hidden = true }],
        }));
        Assert.AreSequenceEqual(["w1", "w2"], widgets.Select(w => w.Id).ToList());
        Assert.IsEmpty(dashboard.FindAll(".bit-tly-til"));
        Assert.IsEmpty(Titles(dashboard));

        // Shown again, then no widget at all.
        await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(new() { Widgets = [new() { Id = "w1", Kind = "revenue" }] }));
        Assert.AreSequenceEqual(["Revenue"], Titles(dashboard));
        await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(new() { Widgets = [] }));
        Assert.IsEmpty(widgets);
        Assert.IsEmpty(dashboard.FindAll(".bit-tly-til"));
        Assert.IsEmpty(Titles(dashboard));
    }

    [TestMethod]
    public async Task ARemovalStillBeingDecided_IsDropped_WhenALayoutIsRestoredMeanwhile()
    {
        var widgets = Widgets();
        var decision = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var changed = 0;
        var dashboard = RenderDashboard(widgets, p =>
        {
            p.Add(c => c.Editing, true);
            // The app lets Visitors go, but answers only once it has looked.
            p.Add(c => c.OnWidgetRemove, async e => await decision.Task);
            p.Add(c => c.WidgetsChanged, _ => changed++);
        });

        // Visitors is asked about, and turns into Traffic, a Tasks widget, under the same id and reference before the answer.
        var w3 = widgets[2];
        var click = dashboard.Find("[aria-label='Remove Visitors']").ClickAsync(new());
        await dashboard.InvokeAsync(() => dashboard.Instance.ApplyLayoutAsync(new()
        {
            Widgets = [new() { Id = "w1", Kind = "revenue" }, new() { Id = "w3", Kind = "tasks", Title = "Traffic" }],
        }));
        Assert.AreSame(w3, widgets[1]);
        decision.SetResult();
        await click;

        // The answer was about a widget no longer there: the restored one stays, and nothing is reported.
        Assert.AreSequenceEqual(["w1", "w3"], widgets.Select(w => w.Id).ToList());
        Assert.AreSequenceEqual(["Revenue", "Traffic"], Titles(dashboard));
        Assert.AreEqual(0, changed);

        // A removal asked after the restore goes ahead.
        dashboard.Find("[aria-label='Remove Traffic']").Click();
        Assert.AreSequenceEqual(["w1"], widgets.Select(w => w.Id).ToList());
        Assert.AreEqual(1, changed);
    }

    [TestMethod]
    public async Task TheColumns_FollowTheBandOfTheDashboardsWidth()
    {
        var widgets = Widgets();
        widgets[0].Columns = 3;
        var dashboard = RenderDashboard(widgets, p => p.Add(c => c.Editing, true));
        var layout = Layout(dashboard);

        // Every column until the script reports the band of the width.
        Assert.AreEqual(4, layout.Instance.Columns);

        // Below 600px one column, below 900px two: a widget wider than the grid spans all of it.
        await dashboard.InvokeAsync(() => dashboard.Instance._OnColumnBand(0));
        Assert.AreEqual(1, layout.Instance.Columns);
        Assert.AreEqual("grid-column:span 1;grid-row:span 1", dashboard.FindAll(".bit-tly-til")[0].GetAttribute("style"));
        await dashboard.InvokeAsync(() => dashboard.Instance._OnColumnBand(1));
        Assert.AreEqual(2, layout.Instance.Columns);

        // A resize at the grid's width keeps the widget's own wider width; a narrower one is chosen.
        Assert.AreEqual("2,2", await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 2, 2, "keyboard")));
        Assert.AreEqual(3, widgets[0].Columns);
        Assert.AreEqual(2, widgets[0].Rows);
        Assert.AreEqual("1,2", await layout.InvokeAsync(() => layout.Instance._ResizeTile(0, 1, 2, "keyboard")));
        Assert.AreEqual(1, widgets[0].Columns);

        await dashboard.InvokeAsync(() => dashboard.Instance._OnColumnBand(2));
        Assert.AreEqual(4, layout.Instance.Columns);

        // Breakpoints of the app's own; never more columns than Columns. Until the script reports against their widths,
        // the band it reported against the old ones is not read against them: every column.
        await dashboard.InvokeAsync(() => dashboard.Instance._OnColumnBand(0));
        Assert.AreEqual(1, layout.Instance.Columns);
        dashboard.Render(p => p.Add(c => c.ColumnBreakpoints, [new() { Width = 500, Columns = 3 }, new() { Width = 800, Columns = 6 }]));
        Assert.AreEqual(4, layout.Instance.Columns);
        await dashboard.InvokeAsync(() => dashboard.Instance._OnColumnBand(0));
        Assert.AreEqual(3, layout.Instance.Columns);
        await dashboard.InvokeAsync(() => dashboard.Instance._OnColumnBand(1));
        Assert.AreEqual(4, layout.Instance.Columns);

        // None: always Columns.
        dashboard.Render(p => p.Add(c => c.ColumnBreakpoints, []));
        Assert.AreEqual(4, layout.Instance.Columns);
    }

    [TestMethod]
    public async Task AResizeOfTheRowsAlone_LeavesAWidthTheWidgetNeverChoseUnset()
    {
        var widgets = Widgets();
        var dashboard = RenderDashboard(widgets, p => p.Add(c => c.Editing, true));
        var layout = Layout(dashboard);

        // Orders follows its kind's width: a taller tile at that width keeps following it.
        Assert.AreEqual("1,2", await layout.InvokeAsync(() => layout.Instance._ResizeTile(1, 1, 2, "keyboard")));
        Assert.IsNull(widgets[1].Columns);
        Assert.AreEqual(2, widgets[1].Rows);

        // A width of its own is kept.
        Assert.AreEqual("2,2", await layout.InvokeAsync(() => layout.Instance._ResizeTile(1, 2, 2, "keyboard")));
        Assert.AreEqual(2, widgets[1].Columns);
    }

    [TestMethod]
    public async Task AWidthWatchStoppedWhileItsSetupIsOut_IsDisposed_AndOnlyTheCurrentOneIsKept()
    {
        var js = new WidthWatchJSRuntime();
        Services.AddSingleton<IJSRuntime>(js);
        var dashboard = RenderDashboard(Widgets());
        await WaitUntilAsync(() => js.Setups.Count == 1);

        // The breakpoints go and come back while the first setup is out: a second setup starts.
        dashboard.Render(p => p.Add(c => c.ColumnBreakpoints, []));
        dashboard.Render(p => p.Add(c => c.ColumnBreakpoints, [new() { Width = 700, Columns = 2 }]));
        await WaitUntilAsync(() => js.Setups.Count == 2);

        // The first comes back after the second: its script is stopped, and the second's is the one kept.
        var first = new RecordingReference();
        var second = new RecordingReference();
        js.Setups[1].SetResult(second);
        js.Setups[0].SetResult(first);
        await WaitUntilAsync(() => first.Calls.Contains("DisposeAsync"));
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], first.Calls);
        Assert.IsEmpty(second.Calls);

        // The kept one takes new widths, and is the one stopped with the dashboard.
        dashboard.Render(p => p.Add(c => c.ColumnBreakpoints, [new() { Width = 800, Columns = 2 }]));
        await WaitUntilAsync(() => second.Calls.Contains("update"));
        await DisposeComponentsAsync();
        Assert.AreSequenceEqual(["update", "dispose", "DisposeAsync"], second.Calls);
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], first.Calls);
        Assert.HasCount(2, js.Setups);
    }

    [TestMethod]
    public async Task AWidthWatchWhoseSetupTheConnectionDropped_IsSetUpAgainByTheNextRender()
    {
        var js = new WidthWatchJSRuntime();
        Services.AddSingleton<IJSRuntime>(js);
        var dashboard = RenderDashboard(Widgets());
        await WaitUntilAsync(() => js.Setups.Count == 1);

        js.Setups[0].SetException(new JSDisconnectedException("disconnected"));

        // The same breakpoints, once the connection is back: asked again by a render.
        await WaitUntilAsync(() =>
        {
            dashboard.Render();
            return js.Setups.Count == 2;
        });
        var watch = new RecordingReference();
        js.Setups[1].SetResult(watch);

        // Stopped with the dashboard, whether it was kept before the dashboard went or came back after.
        await DisposeComponentsAsync();
        await WaitUntilAsync(() => watch.Calls.Contains("DisposeAsync"));
        Assert.AreSequenceEqual(["dispose", "DisposeAsync"], watch.Calls);
        Assert.HasCount(2, js.Setups);
    }

    [TestMethod]
    public async Task AWidthWatchWhoseScriptFails_LeavesEveryColumn_AndIsNotAskedAgain()
    {
        var js = new WidthWatchJSRuntime();
        Services.AddSingleton<IJSRuntime>(js);
        var dashboard = RenderDashboard(Widgets());
        await WaitUntilAsync(() => js.Setups.Count == 1);

        // The script is not there: the dashboard renders on with every column.
        js.Setups[0].SetException(new JSException("BitBlazorUI.BitDashboard is undefined"));
        dashboard.Render();
        dashboard.Render();
        Assert.AreEqual(4, Layout(dashboard).Instance.Columns);
        Assert.HasCount(1, js.Setups);

        await DisposeComponentsAsync();
    }

    [TestMethod]
    public async Task AWidthWatchWhoseSetupTimedOut_IsSetUpAgainByTheNextRender()
    {
        var js = new WidthWatchJSRuntime();
        Services.AddSingleton<IJSRuntime>(js);
        var dashboard = RenderDashboard(Widgets());
        await WaitUntilAsync(() => js.Setups.Count == 1);

        // The browser may have started the watch all the same, which the script replaces as it is asked again.
        js.Setups[0].SetException(new TaskCanceledException());

        await WaitUntilAsync(() =>
        {
            dashboard.Render();
            return js.Setups.Count == 2;
        });
        var watch = new RecordingReference();
        js.Setups[1].SetResult(watch);

        // The one set up again is the one that takes new widths, and is stopped with the dashboard.
        dashboard.Render(p => p.Add(c => c.ColumnBreakpoints, [new() { Width = 800, Columns = 2 }]));
        await WaitUntilAsync(() => watch.Calls.Contains("update"));
        await DisposeComponentsAsync();
        Assert.AreSequenceEqual(["update", "dispose", "DisposeAsync"], watch.Calls);
        Assert.HasCount(2, js.Setups);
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

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 200 && condition() is false; i++)
        {
            await Task.Delay(10);
        }

        Assert.IsTrue(condition());
    }

    /// <summary>
    /// A JS runtime whose setups of the width watch (<c>BitDashboard.observe</c>) answer only when the test says so, one
    /// answer per setup; every other call answers with a default value.
    /// </summary>
    private sealed class WidthWatchJSRuntime : IJSRuntime
    {
        private const string Observe = "BitBlazorUI.BitDashboard.observe";

        private readonly List<TaskCompletionSource<IJSObjectReference>> _setups = [];

        public IReadOnlyList<TaskCompletionSource<IJSObjectReference>> Setups
        {
            get
            {
                lock (_setups) return [.. _setups];
            }
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier != Observe) return ValueTask.FromResult(default(TValue)!);

            var setup = new TaskCompletionSource<IJSObjectReference>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_setups) _setups.Add(setup);
            return Answer<TValue>(setup.Task);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);

        private static async ValueTask<TValue> Answer<TValue>(Task<IJSObjectReference> answer) => (TValue)(object)await answer;
    }

    /// <summary>A browser-side object that records what .NET asks of it, and answers each call with a default value.</summary>
    private sealed class RecordingReference : IJSObjectReference
    {
        private readonly List<string> _calls = [];

        public IReadOnlyList<string> Calls
        {
            get
            {
                lock (_calls) return [.. _calls];
            }
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            lock (_calls) _calls.Add(identifier);
            return ValueTask.FromResult(default(TValue)!);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);

        public ValueTask DisposeAsync()
        {
            lock (_calls) _calls.Add("DisposeAsync");
            return ValueTask.CompletedTask;
        }
    }
}