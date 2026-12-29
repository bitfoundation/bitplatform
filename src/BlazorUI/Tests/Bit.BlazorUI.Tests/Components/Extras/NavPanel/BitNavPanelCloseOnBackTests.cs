using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.NavPanel;

/// <summary>
/// The .NET side of CloseOnBack on BitNavPanel: only the open drawer asks the browser for a history entry, and marks itself
/// as a surface of the page for as long, which is how the script finds it; and what the press that goes back over it is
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

    private static bool IsSurface(IRenderedComponent<BitNavPanel<BitNavItem>> component) => component.Find(".bit-npn").HasAttribute("data-bit-surface");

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
        Assert.IsFalse(IsSurface(component));

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        // The script finds the drawer by an element inside a root marked as a surface.
        Assert.IsTrue(IsSurface(component));
        Assert.HasCount(1, component.FindAll($".bit-npn[data-bit-surface] [id='{Calls(Watch)[0].Arguments[2]}']"));

        // A render that changes nothing about it sends nothing.
        component.Render(parameters => parameters.Add(p => p.NoPad, true));
        Assert.HasCount(1, Calls(Watch));

        component.Render(parameters => parameters.Add(p => p.IsOpen, false));
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Unwatch)));
        Assert.AreEqual(Calls(Watch)[0].Arguments[0], Calls(Unwatch)[0].Arguments[0]);
        Assert.IsFalse(IsSurface(component));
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
        Assert.IsFalse(IsSurface(component));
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
        Assert.IsFalse(IsSurface(component));
        Assert.IsTrue(component.Instance.IsOpen);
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
        component.Render(parameters => parameters.Add(p => p.IsOpen, false));

        Assert.AreEqual(2, await GoBack(component));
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
