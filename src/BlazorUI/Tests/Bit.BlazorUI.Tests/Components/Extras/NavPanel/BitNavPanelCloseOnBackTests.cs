using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.NavPanel;

/// <summary>
/// The .NET side of CloseOnBack on BitNavPanel: only the open drawer asks the browser for a history entry; how the panel
/// marks itself as a surface of the page, which is how the script finds it and tells what is over it; and what the press that goes back over it is
/// answered with. What the script does with it is covered in a browser (SurfaceBackE2ETests).
/// </summary>
[TestClass]
public class BitNavPanelCloseOnBackTests : BunitTestContext
{
    private const string Watch = "BitBlazorUI.Utils.watchBackButton";
    private const string Unwatch = "BitBlazorUI.Utils.unwatchBackButton";

    private readonly List<BitNavItem> _items = [new() { Text = "Home", Url = "/home" }, new() { Text = "Docs", Url = "/docs" }];

    private IReadOnlyList<JSRuntimeInvocation> Calls(string identifier) => Context.JSInterop.Invocations[identifier];

    private IRenderedComponent<BitNavPanel<BitNavItem>> Render(BitNavPanelBreakpoint breakpoint, bool isOpen, bool closeOnBack = true,
                                                               Action<ComponentParameterCollectionBuilder<BitNavPanel<BitNavItem>>>? more = null)
        => RenderComponent<BitNavPanel<BitNavItem>>(parameters =>
        {
            parameters.Add(p => p.Items, _items);
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.IsOpenChanged, (bool _) => { });
            parameters.Add(p => p.CloseOnBack, closeOnBack);
            parameters.Add(p => p.DrawerBreakpoint, breakpoint);
            more?.Invoke(parameters);
        });

    // What the element around the panel and its overlay says of the drawer: none is marked, or it is open, closed or idle.
    private static string Surface(IRenderedComponent<BitNavPanel<BitNavItem>> component)
    {
        var surface = component.Find(".bit-npn-srf");
        var mark = surface.GetAttribute("data-bit-surface");

        return mark is null ? "none" : surface.HasAttribute("inert") ? "closed" : mark is "" ? "open" : mark;
    }

    // What the script does as the user goes back: calls OnBack on the object it was handed, which answers whether the drawer
    // stayed (0), closed (1) or was closed already (2).
    private Task<int> GoBack(IRenderedComponent<BitNavPanel<BitNavItem>> component)
    {
        var reference = Calls(Watch)[^1].Arguments[1]!;
        var watch = reference.GetType().GetProperty("Value")!.GetValue(reference)!;
        return component.InvokeAsync(() => (Task<int>)watch.GetType().GetMethod("_OnBack")!.Invoke(watch, null)!);
    }

    [TestMethod]
    public void TheOpenDrawerShouldWatchTheBackButtonForAsLongAsItIsOpen()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: false);
        Assert.IsEmpty(Calls(Watch));
        Assert.AreEqual("closed", Surface(component));

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        // The script finds the drawer by an element inside the one marked as a surface.
        Assert.AreEqual("open", Surface(component));
        Assert.HasCount(1, component.FindAll($"[data-bit-surface] > .bit-npn [id='{Calls(Watch)[0].Arguments[2]}']"));

        // A render that changes nothing about it sends nothing.
        component.Render(parameters => parameters.Add(p => p.NoPad, true));
        Assert.HasCount(1, Calls(Watch));

        component.Render(parameters => parameters.Add(p => p.IsOpen, false));
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Unwatch)));
        Assert.AreEqual(Calls(Watch)[0].Arguments[0], Calls(Unwatch)[0].Arguments[0]);

        // Marked still, and inert: the script asks no other surface in its place until it hears that it is closed.
        Assert.AreEqual("closed", Surface(component));
    }

    // What covers the page is a surface whether it closes on Back or not, so a press meant for it closes none under it. The
    // overlay is in the same element, which is what the script gives both their layers through.
    [TestMethod]
    [DataRow(true, false, false, BitVisibility.Visible, "open")]
    [DataRow(true, true, false, BitVisibility.Visible, "open")]
    [DataRow(true, false, true, BitVisibility.Visible, "open")]
    [DataRow(false, false, false, BitVisibility.Visible, "open")]
    [DataRow(false, true, false, BitVisibility.Visible, "none")]
    [DataRow(false, false, true, BitVisibility.Visible, "idle")]
    [DataRow(true, false, false, BitVisibility.Hidden, "idle")]
    [DataRow(true, false, false, BitVisibility.Collapsed, "idle")]
    public void TheOpenDrawerShouldBeASurfaceWhereItCoversThePage(bool closeOnBack, bool noOverlay, bool disabled, BitVisibility visibility, string expected)
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true, closeOnBack, parameters =>
        {
            parameters.Add(p => p.NoOverlay, noOverlay);
            parameters.Add(p => p.Disabled, disabled);
            parameters.Add(p => p.Visibility, visibility);
        });

        Assert.AreEqual(expected, Surface(component));
        Assert.HasCount(noOverlay || disabled ? 0 : 1, component.FindAll(".bit-npn-srf > .bit-npn-ovl"));
        Assert.HasCount(closeOnBack && visibility is BitVisibility.Visible ? 1 : 0, Calls(Watch));
    }

    [TestMethod]
    [DataRow(BitNavPanelBreakpoint.Always, false)]
    [DataRow(BitNavPanelBreakpoint.Never, true)]
    public void ItShouldLeaveTheHistoryAloneAsAColumnOrWithoutTheParameter(BitNavPanelBreakpoint breakpoint, bool closeOnBack)
    {
        var component = Render(breakpoint, isOpen: true, closeOnBack);
        component.Render(parameters => parameters.Add(p => p.IsOpen, false));

        Assert.IsEmpty(Calls(Watch));
        Assert.IsEmpty(Calls(Unwatch));
        // The column is on the screen whether it is open or not, so it is never inert.
        Assert.AreEqual(breakpoint is BitNavPanelBreakpoint.Never ? "none" : "closed", Surface(component));
    }

    [TestMethod]
    public async Task AnOpenDrawerThatTurnsIntoAColumnShouldGiveItsEntryUp()
    {
        var component = Render(BitNavPanelBreakpoint.Md, isOpen: true);
        Assert.IsEmpty(Calls(Watch));

        var query = component.FindComponent<BitMediaQuery>();

        await component.InvokeAsync(() => query.Instance.OnChange.InvokeAsync(true));
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        await component.InvokeAsync(() => query.Instance.OnChange.InvokeAsync(false));
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Unwatch)));
        Assert.IsTrue(component.Instance.IsOpen);

        // It keeps its place among the surfaces, for a drawer it turns into again (a tablet turned over and back).
        Assert.AreEqual("idle", Surface(component));
        await component.InvokeAsync(() => query.Instance.OnChange.InvokeAsync(true));
        Assert.AreEqual("open", Surface(component));
    }

    [TestMethod]
    public async Task GoingBackShouldCloseTheDrawerAndWatchItAnewWhenOpenedAgain()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true);

        Assert.AreEqual(1, await GoBack(component));
        Assert.IsFalse(component.Instance.IsOpen);

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));
        component.WaitForAssertion(() => Assert.HasCount(2, Calls(Watch)));
    }

    // Unlike an Escape, whose first press only empties the search.
    [TestMethod]
    public async Task GoingBackShouldCloseTheDrawerWithASearchInPlace()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true, more: parameters => parameters.Add(p => p.SearchText, "Docs"));

        Assert.AreEqual(1, await GoBack(component));
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task ADisabledDrawerShouldKeepThePage()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true, more: parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual(0, await GoBack(component));
        Assert.IsTrue(component.Instance.IsOpen);
    }

    // The app closed it and went back in one handler: the press is not the drawer's to take.
    [TestMethod]
    public async Task ADrawerClosedAlreadyShouldSaySo()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true);

        // Ahead of the render that gives the entry up.
        await component.InvokeAsync(async () =>
        {
            await component.Instance.Close();
            Assert.IsEmpty(Calls(Unwatch));
            Assert.AreEqual(2, await GoBack(component));
        });
    }

    // The parameters are set ahead of the render that gives the entry up, and a press can come in between.
    [TestMethod]
    [DataRow(false, BitVisibility.Visible, true)]
    [DataRow(false, BitVisibility.Visible, false)]
    [DataRow(true, BitVisibility.Hidden, true)]
    [DataRow(true, BitVisibility.Hidden, false)]
    public async Task ADrawerThatNoLongerClosesOnBackShouldStayOpen(bool closeOnBack, BitVisibility visibility, bool watching)
    {
        // The watch still on its way, or watched already.
        if (watching) Context.JSInterop.SetupVoid(Watch, _ => true);

        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true);

        await component.InvokeAsync(async () =>
        {
            if (watching)
            {
                component.Render(parameters => parameters.Add(p => p.CloseOnBack, closeOnBack).Add(p => p.Visibility, visibility));
            }
            else
            {
#pragma warning disable BL0005
                component.Instance.CloseOnBack = closeOnBack;
                component.Instance.Visibility = visibility;
#pragma warning restore BL0005
            }

            Assert.IsEmpty(Calls(Unwatch));
            Assert.AreEqual(2, await GoBack(component));
        });

        Assert.IsTrue(component.Instance.IsOpen);
    }

    // The navigation of an item is told of after the click, and the entry of the drawer is no longer its page's by then.
    [TestMethod]
    public async Task AnItemThatNavigatesShouldNotTakeTheEntryAlong()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true);

        await component.InvokeAsync(async () =>
        {
            await component.FindComponent<BitNav<BitNavItem>>().Instance.OnItemClick.InvokeAsync(_items[1]);
            Services.GetRequiredService<NavigationManager>().NavigateTo("/docs");
        });

        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Unwatch)));
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.IsEmpty(Calls("BitBlazorUI.Utils.syncBackButton"));
    }

    [TestMethod]
    public async Task ADrawerClosedInTheMiddleOfADragShouldOpenWhereItBelongs()
    {
        var component = Render(BitNavPanelBreakpoint.Always, isOpen: true, more: parameters => parameters.Add(p => p.Dir, BitDir.Ltr));
        string Style() => component.Find(".bit-npn").GetAttribute("style") ?? string.Empty;

        await component.InvokeAsync(() => component.FindComponent<BitSwipeTrap>().Instance._OnMove(0, 0, -40, 0, 0, 0));
        StringAssert.Contains(Style(), "translateX");

        Assert.AreEqual(1, await GoBack(component));
        component.Render(parameters => parameters.Add(p => p.IsOpen, true));

        Assert.DoesNotContain("translateX", Style());
    }

    [TestMethod]
    public async Task ItShouldGiveItsEntryUpWhenItGoesAwayWhileOpen()
    {
        Render(BitNavPanelBreakpoint.Always, isOpen: true);
        Assert.HasCount(1, Calls(Watch));

        await Context.DisposeComponentsAsync();

        Assert.HasCount(1, Calls(Unwatch));
    }
}
