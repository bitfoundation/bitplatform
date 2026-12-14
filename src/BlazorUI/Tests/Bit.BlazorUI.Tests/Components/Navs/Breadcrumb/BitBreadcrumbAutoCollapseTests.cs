using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static Bit.BlazorUI.Tests.JsJson;

namespace Bit.BlazorUI.Tests.Components.Navs.Breadcrumb;

[TestClass]
public class BitBreadcrumbAutoCollapseTests : BunitTestContext
{
    // Four items and the three dividers between them, as the measuring script reports them.
    private static readonly double[] Widths = [100, 20, 100, 20, 100, 20, 100];

    [TestMethod]
    public void BitBreadcrumbShouldCollapseTheItemsThatDoNotFitWhenAutoCollapseIsEnabled()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
        });

        // The trail keeps shrinking while it overflows, down to the single item it may not drop.
        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));
        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);
        Assert.AreEqual(3, component.FindAll(".bit-brc-cal .bit-brc-ofi").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldKeepTheWholeTrailWhenItFits()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 800, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(4, GetRenderedItemCount(component)));
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
    }

    [TestMethod]
    public async Task BitBreadcrumbShouldBringTheCollapsedItemsBackWhenTheRoomReturns()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));

        // The component got wider: the items come back one by one, each one only when the room it
        // took while it was in the trail is free again.
        handler.SetResult(Json(new BitOverflowMetrics { Available = 800, Content = 200, Widths = Widths }));

        await component.InvokeAsync(() => component.Instance._OnResize(new ContentRect()));

        component.WaitForAssertion(() => Assert.AreEqual(4, GetRenderedItemCount(component)));
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
    }

    [TestMethod]
    public async Task BitBreadcrumbShouldNotBringTheCollapsedItemsBackWithoutEnoughRoom()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));

        // A slack of 50px is less than the 120px the last collapsed item took, so nothing comes back.
        handler.SetResult(Json(new BitOverflowMetrics { Available = 250, Content = 200, Widths = Widths }));

        await component.InvokeAsync(() => component.Instance._OnResize(new ContentRect()));

        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));
    }

    [TestMethod]
    public void BitBreadcrumbShouldKeepMaxDisplayedItemsAsTheCapOfTheAutomaticCollapsing()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 800, Content = 200, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
            parameters.Add(p => p.AutoCollapse, true);
        });

        // Everything fits, but MaxDisplayedItems still caps the trail at two items.
        component.WaitForAssertion(() => Assert.AreEqual(2, GetRenderedItemCount(component)));
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotMeasureAnythingWithoutAutoCollapse()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
        });

        Assert.AreEqual(4, GetRenderedItemCount(component));
        Assert.AreEqual(0, handler.Invocations.Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldNotCollapseAnythingAutomaticallyWhileItWraps()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
            parameters.Add(p => p.Wrap, true);
        });

        // A trail that may flow onto another line has no items that do not fit, so nothing is measured
        // and nothing leaves it, whatever the room of a single line would have been.
        Assert.AreEqual(4, GetRenderedItemCount(component));
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
        Assert.AreEqual(0, handler.Invocations.Count);

        // Turning the wrapping off hands the trail back to the measurements.
        component.Render(parameters => parameters.Add(p => p.Wrap, false));

        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));

        // And turning it back on gives the whole trail back.
        component.Render(parameters => parameters.Add(p => p.Wrap, true));

        component.WaitForAssertion(() => Assert.AreEqual(4, GetRenderedItemCount(component)));
    }

    [TestMethod]
    public void BitBreadcrumbShouldStillHonorMaxDisplayedItemsWhileItWraps()
    {
        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
            parameters.Add(p => p.Wrap, true);
            parameters.Add(p => p.MaxDisplayedItems, (uint)2);
        });

        // Only the automatic collapsing stands down; a cap the consumer set is still a cap.
        Assert.AreEqual(2, GetRenderedItemCount(component));
        Assert.AreEqual(1, component.FindAll(".bit-brc-obt").Count);
    }

    [TestMethod]
    public void BitBreadcrumbShouldStopCollapsingOnceTheMeasuredTrailIsExpanded()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
            parameters.Add(p => p.ExpandOverflow, true);
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));

        component.Find(".bit-brc-obt").Click();

        // The measurements would put back what the button was pressed to reveal, so they stand down
        // while the trail is expanded even though it no longer fits the room it has.
        component.WaitForAssertion(() => Assert.AreEqual(4, GetRenderedItemCount(component)));
        Assert.AreEqual(0, component.FindAll(".bit-brc-obt").Count);
    }

    [TestMethod]
    public async Task BitBreadcrumbShouldTruncateTheLastItemOnceNothingIsLeftToCollapse()
    {
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 800, Content = 460, Widths = Widths }));

        List<BitBreadcrumbItem> items =
        [
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { Text = "Folder 2", Href = "/folder-2" },
            new() { Text = "Folder 3", Href = "/folder-3" },
            new() { Text = "A very long name of the current folder", Href = "/folder-4", IsSelected = true }
        ];

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.AutoCollapse, true);
        });

        // While there is something left to collapse nothing truncates: the collapsing measures natural widths.
        component.WaitForAssertion(() => Assert.AreEqual(4, GetRenderedItemCount(component)));
        Assert.IsFalse(component.Find(".bit-brc").ClassList.Contains("bit-brc-trc"));
        Assert.IsNull(component.FindAll(".bit-brc-itm")[^1].GetAttribute("title"));

        handler.SetResult(Json(new BitOverflowMetrics { Available = 150, Content = 460, Widths = Widths }));

        await component.InvokeAsync(() => component.Instance._OnResize(new ContentRect()));

        // Down to the one item it may not drop, the last step gives up width instead and its text becomes the
        // tooltip, while the rows of the overflow menu, which are not cut off, carry none.
        component.WaitForAssertion(() => Assert.AreEqual(1, GetRenderedItemCount(component)));
        Assert.IsTrue(component.Find(".bit-brc").ClassList.Contains("bit-brc-trc"));
        Assert.AreEqual("A very long name of the current folder", component.Find(".bit-brc-icn .bit-brc-itm").GetAttribute("title"));
        Assert.IsTrue(component.FindAll(".bit-brc-cal .bit-brc-ofi").All(i => i.HasAttribute("title") is false));

        // A trail that wraps has no single line to keep, so nothing in it truncates.
        component.Render(parameters => parameters.Add(p => p.Wrap, true));

        component.WaitForAssertion(() => Assert.AreEqual(4, GetRenderedItemCount(component)));
        Assert.IsFalse(component.Find(".bit-brc").ClassList.Contains("bit-brc-trc"));
    }

    [TestMethod]
    public void BitBreadcrumbShouldHandItsResizeObserverAReferenceOfItsOwnEachTimeAutoCollapseComesBack()
    {
        // The script's unregisterResize disposes the reference it is handed, so the observer must never be handed the
        // one the overflow callout answers through: turning AutoCollapse off and on again would leave every later
        // callback of the breadcrumb going to a released reference.
        var handler = Context.JSInterop.Setup<JsonElement>("BitBlazorUI.Utils.getOverflowMetrics", _ => true);
        handler.SetResult(Json(new BitOverflowMetrics { Available = 800, Content = 460, Widths = Widths }));

        var component = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
        {
            parameters.Add(p => p.Items, GetBreadcrumbItems());
            parameters.Add(p => p.AutoCollapse, true);
        });

        component.WaitForAssertion(() => Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.Observers.registerResize"]));
        var firstObserverRef = Context.JSInterop.Invocations["BitBlazorUI.Observers.registerResize"][0].Arguments[2];

        component.Render(parameters => parameters.Add(p => p.AutoCollapse, false));

        component.WaitForAssertion(() => Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.Observers.unregisterResize"]));
        Assert.AreSame(firstObserverRef, Context.JSInterop.Invocations["BitBlazorUI.Observers.unregisterResize"][0].Arguments[2]);

        component.Render(parameters => parameters.Add(p => p.AutoCollapse, true));

        component.WaitForAssertion(() => Assert.HasCount(2, Context.JSInterop.Invocations["BitBlazorUI.Observers.registerResize"]));
        var secondObserverRef = (DotNetObjectReference<BitBreadcrumb<BitBreadcrumbItem>>)Context.JSInterop.Invocations["BitBlazorUI.Observers.registerResize"][1].Arguments[2]!;

        Assert.AreNotSame(firstObserverRef, secondObserverRef);
        // The first one is released along with its observer, the second one is live.
        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = ((DotNetObjectReference<BitBreadcrumb<BitBreadcrumbItem>>)firstObserverRef!).Value);
        Assert.AreSame(component.Instance, secondObserverRef.Value);
    }

    private static int GetRenderedItemCount(IRenderedComponent<BitBreadcrumb<BitBreadcrumbItem>> component)
    {
        return component.FindAll(".bit-brc-icn .bit-brc-itm, .bit-brc-icn .bit-brc-nii").Count;
    }

    private static List<BitBreadcrumbItem> GetBreadcrumbItems()
    {
        return
        [
            new() { Text = "Folder 1", Href = "/folder-1" },
            new() { Text = "Folder 2", Href = "/folder-2" },
            new() { Text = "Folder 3", Href = "/folder-3" },
            new() { Text = "Folder 4", Href = "/folder-4", IsSelected = true }
        ];
    }
}
