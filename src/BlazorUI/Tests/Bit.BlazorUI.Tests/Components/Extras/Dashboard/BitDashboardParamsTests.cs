using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Dashboard;

/// <summary>
/// The BitParams cascade of the dashboard: its widgets, whether it is edited and its callbacks stay on each dashboard, while
/// the kinds of widgets and how they are drawn are shared; and what a cascade meant for tile layouts does to its own.
/// </summary>
[TestClass]
public class BitDashboardParamsTests : BitParamsTestsBase<BitDashboard, BitDashboardParams>
{
    protected override string[] NotCascaded =>
    [
        nameof(BitDashboard.CatalogOpen),
        nameof(BitDashboard.CatalogOpenChanged),
        nameof(BitDashboard.Editing),
        nameof(BitDashboard.EditingChanged),
        nameof(BitDashboard.OnWidgetAdd),
        nameof(BitDashboard.OnWidgetMove),
        nameof(BitDashboard.OnWidgetRemove),
        nameof(BitDashboard.OnWidgetResize),
        nameof(BitDashboard.Widgets),
        nameof(BitDashboard.WidgetsChanged),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitDashboard.Widgets)] = new List<BitDashboardWidget> { new() { Id = "w1", Kind = "revenue" }, new() { Id = "w2", Kind = "orders" } },
    };

    private static readonly BitDashboardWidgetKind[] Kinds =
    [
        new() { Key = "revenue", Title = "Revenue", Template = _ => builder => builder.AddContent(0, "12") },
        new() { Key = "orders", Title = "Orders", Template = _ => builder => builder.AddContent(0, "7") },
    ];

    [TestMethod]
    public void TheCascadedKindsShouldDrawTheWidgets()
    {
        var component = RenderCascaded(new BitDashboardParams
        {
            EditToggle = true,
            HeadingLevel = 4,
            Kinds = Kinds,
            Strings = new() { Edit = "Customize it" },
            Classes = new() { Widget = "cascaded" },
        });

        CollectionAssert.AreEqual(new[] { "Revenue", "Orders" }, component.FindAll("h4").Select(h => h.TextContent.Trim()).ToArray());
        Assert.AreEqual(2, component.FindAll(".bit-dsb-wdg.cascaded").Count);
        Assert.AreEqual("Customize it", component.Find(".bit-dsb-edt").TextContent.Trim());
    }

    [TestMethod]
    public void TheParamsOfTileLayoutsShouldStyleTheDashboardsLayoutAndNotRunIt()
    {
        var component = RenderCascaded(new BitTileLayoutParams
        {
            Columns = 9,
            Dense = true,
            EmptyText = "No tiles",
            Reorderable = true,
            Resizable = true,
            Strings = new() { Tiles = "Tiles!" },
            Classes = new() { Tile = "cascaded" },
        }, new() { [nameof(BitDashboard.Kinds)] = Kinds, [nameof(BitDashboard.Columns)] = 3 });

        var layout = component.FindComponent<BitTileLayout<BitDashboardWidget>>().Instance;
        Assert.AreEqual(3, layout.Columns);
        Assert.IsFalse(layout.Dense);
        Assert.IsFalse(layout.Reorderable);
        Assert.IsFalse(layout.Resizable);
        Assert.IsNull(layout.EmptyText);
        Assert.AreNotEqual("Tiles!", layout.Strings?.Tiles);

        // Beside the dashboard's own class.
        Assert.AreEqual(2, component.FindAll(".bit-dsb-wdg.cascaded").Count);
    }
}
