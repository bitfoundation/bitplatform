using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// A handler of a component's own event that awaits an app's callback is rendered when it completes, as every event is
/// (R5.12 of docs/plans/Performance/02-render-scoping.md): the StateHasChanged some of them called at their end rendered
/// it once more right before that. The app's callbacks here yield, as one that does anything asynchronous does; one
/// that completes at once never showed the extra render.
/// </summary>
[TestClass]
public class BitTrailingRenderTests : BunitTestContext
{
    [TestMethod]
    public async Task TheColorPickersInputsModeSwitchShouldNotRenderAgainAfterItsCallback()
    {
        var component = RenderComponent<BitColorPicker>(parameters =>
        {
            parameters.Add(p => p.ShowInputs, true);
            parameters.Add(p => p.ShowInputsModeSwitch, true);
            parameters.Add(p => p.InputsModeChanged, async (BitColorInputsMode _) => await Task.Yield());
        });
        var renders = component.RenderCount;

        await component.Find(".bit-clp-fsw button").ClickAsync(new MouseEventArgs());

        // The click's render and its completion's; with the trailing StateHasChanged, three.
        Assert.AreEqual(renders + 2, component.RenderCount);
    }

    [TestMethod]
    public async Task ThePivotsArrowKeyShouldNotRenderAgainAfterItsCallback()
    {
        var component = RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.SelectOnFocus, true);
            parameters.Add(p => p.OnChange, async (BitPivotItem _) => await Task.Yield());
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "A").Add(i => i.Key, "a"));
            parameters.AddChildContent<BitPivotItem>(p => p.Add(i => i.HeaderText, "B").Add(i => i.Key, "b"));
        });
        var renders = component.RenderCount;

        await component.Find("[role=tablist]").KeyDownAsync(Key.Right);

        Assert.AreEqual("true", component.FindAll("[role=tab]")[1].GetAttribute("aria-selected"));
        // The key's renders, the focus moving and the selection's; with the trailing StateHasChanged, seven.
        Assert.AreEqual(renders + 5, component.RenderCount);
    }

    [TestMethod]
    public async Task TheButtonGroupsArrowKeyShouldNotRenderAgainAfterItsCallback()
    {
        BitButtonGroupItem[] items = [new() { Text = "A", Key = "a" }, new() { Text = "B", Key = "b" }];
        var component = RenderComponent<BitButtonGroup<BitButtonGroupItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Single);
            parameters.Add(p => p.OnToggleChange, async (BitButtonGroupItem _) => await Task.Yield());
        });
        var renders = component.RenderCount;

        await component.Find(".bit-btg").KeyDownAsync(Key.Right);

        // The key's renders, the focus moving and the toggle's; with the trailing StateHasChanged, twelve.
        Assert.AreEqual(renders + 9, component.RenderCount);
    }
}
