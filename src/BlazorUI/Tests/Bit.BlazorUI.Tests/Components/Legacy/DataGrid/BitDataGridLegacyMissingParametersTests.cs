using System.Linq;
using Bit.BlazorUI.Tests;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Legacy.Tests.DataGrid;

/// <summary>
/// The legacy grid's parts left without the parameter they need, which no longer fails the app's build (no
/// [EditorRequired]) and so must not fail at run time either: they render nothing, or empty cells, rather than throw.
/// </summary>
[TestClass]
public class BitDataGridLegacyMissingParametersTests : BunitTestContext
{
    [TestMethod]
    public void APaginatorWithoutAValueShouldRenderNothing()
    {
        var component = RenderComponent<BitDataGridLegacyPaginator>();

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    [TestMethod]
    public void APropertyColumnWithoutAPropertyShouldNotTakeTheGridDown()
    {
        // A column with no property has nothing to show or sort by: the grid goes on rendering its rows rather than the
        // column throwing out of its parameters pass or out of a cell.
        var component = RenderComponent<BitDataGridLegacy<int>>(parameters =>
        {
            parameters.Add(p => p.Items, Enumerable.Range(1, 3).AsQueryable());
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitDataGridLegacyPropertyColumn<int, int>>(0);
                builder.AddAttribute(1, nameof(BitDataGridLegacyPropertyColumn<int, int>.Title), "Value");
                builder.CloseComponent();
            }));
        });

        component.WaitForAssertion(() => Assert.HasCount(3, component.FindAll("tbody tr[aria-rowindex]")));
        Assert.IsFalse(component.FindAll("tbody td").Any(cell => cell.TextContent.Trim().Length > 0));
    }
}
