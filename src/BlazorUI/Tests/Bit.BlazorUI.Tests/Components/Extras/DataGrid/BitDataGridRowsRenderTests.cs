using System;
using System.Globalization;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

/// <summary>
/// The rows of a grid render only when what they draw changed (BitDataGrid.UpdateRowsRenderVersion). These pin that a hook of
/// a column, a text changed in place and a customized culture reach the rows with the very render that brings them.
/// </summary>
[TestClass]
public class BitDataGridRowsRenderTests : BunitTestContext
{
    [TestMethod]
    public void ACellClassSelectorTurnedOnSwappedAndTurnedOffIsDrawnByTheSameRender()
    {
        var component = RenderComponent<BitDataGridRowsRenderTest>();
        Func<BitDataGridRowsRenderTest.Row, string?> first = _ => "first";
        Func<BitDataGridRowsRenderTest.Row, string?> second = _ => "second";

        component.Render(p => p.Add(x => x.Selector, first));
        Assert.AreEqual(2, component.FindAll(".first").Count);

        component.Render(p => p.Add(x => x.Selector, second));
        Assert.AreEqual(0, component.FindAll(".first").Count);
        Assert.AreEqual(2, component.FindAll(".second").Count);

        component.Render(p => p.Add(x => x.Selector, null));
        Assert.AreEqual(0, component.FindAll(".second").Count);
    }

    [TestMethod]
    public void ATemplateTurnedOnAndOffIsDrawnByTheSameRender()
    {
        var component = RenderComponent<BitDataGridRowsRenderTest>();
        RenderFragment<BitDataGridRowsRenderTest.Row> template = row => builder => builder.AddMarkupContent(0, $"<b class=\"fancy\">{row.Name}</b>");

        component.Render(p => p.Add(x => x.Template, template));
        Assert.AreEqual(2, component.FindAll(".fancy").Count);

        component.Render(p => p.Add(x => x.Template, (RenderFragment<BitDataGridRowsRenderTest.Row>?)null));
        Assert.AreEqual(0, component.FindAll(".fancy").Count);
    }

    [TestMethod]
    public void ATextChangedInPlaceReachesTheRows()
    {
        var strings = new BitDataGridStrings();
        var component = RenderComponent<BitDataGridRowsRenderTest>(p => p.Add(x => x.Strings, strings));

        strings.EditText = "Bearbeiten";
        component.Render(p => p.Add(x => x.Strings, strings));

        Assert.AreEqual(2, component.FindAll("button").Count(b => b.TextContent.Trim() == "Bearbeiten"));
        Assert.AreEqual(0, component.FindAll("button").Count(b => b.TextContent.Trim() == "Edit"));
    }

    [TestMethod]
    public void ACustomizedCopyOfTheCultureWritesTheCells()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            var component = RenderComponent<BitDataGridRowsRenderTest>();
            StringAssert.Contains(component.Markup, "12/25/2026");

            var custom = (CultureInfo)CultureInfo.CurrentCulture.Clone();
            custom.DateTimeFormat.ShortDatePattern = "yyyy-MM-dd";
            CultureInfo.CurrentCulture = custom;
            component.Render();

            StringAssert.Contains(component.Markup, "2026-12-25");
            Assert.IsFalse(component.Markup.Contains("12/25/2026", StringComparison.Ordinal));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
