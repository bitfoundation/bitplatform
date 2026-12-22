using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// Pins fact A of <c>docs/plans/Performance/02-render-scoping.md</c>, which every "bind a handler only when it is needed"
/// row of the plan relies on: a Razor event attribute bound as <c>cond ? Handler : null</c> is still written - it
/// compiles to <c>EventCallback.Factory.Create(this, null)</c>, whose receiver is the component - so the browser still
/// sends the event and the component still renders for it; bound as <c>cond ? EventCallback.Factory.Create(this, H) :
/// default</c> nothing is written, and nothing reaches .NET.
/// </summary>
[TestClass]
public class EventCallbackBindingTests : BunitTestContext
{
    [TestMethod]
    [TestCategory("RenderCount")]
    public void ANullHandlerIsStillBoundAndRendersTheComponentWhileADefaultEventCallbackIsNotBound()
    {
        var component = RenderComponent<EventCallbackBindingTest>(p => p.Add(c => c.Bound, false));

        var nullHandler = component.Find("#null-handler");
        var defaultCallback = component.Find("#default-callback");

        // The null one is in the markup as an event handler, the default one is not.
        Assert.IsTrue(nullHandler.HasAttribute("blazor:onclick"), nullHandler.OuterHtml);
        Assert.IsFalse(defaultCallback.HasAttribute("blazor:onclick"), defaultCallback.OuterHtml);

        // A click on the null one reaches the component, runs no handler, and renders it all the same.
        var renders = component.RenderCount;
        nullHandler.Click();
        Assert.AreEqual(0, component.Instance.Clicks);
        Assert.AreEqual(renders + 1, component.RenderCount);

        // A click on the default one has nowhere to go: bUnit refuses it, the way a browser sends nothing.
        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.Find("#default-callback").Click());
        Assert.AreEqual(renders + 1, component.RenderCount);
    }

    [TestMethod]
    [TestCategory("RenderCount")]
    public void BothFormsBindTheHandlerWhenTheConditionHolds()
    {
        var component = RenderComponent<EventCallbackBindingTest>(p => p.Add(c => c.Bound, true));

        component.Find("#null-handler").Click();
        component.Find("#default-callback").Click();

        Assert.AreEqual(2, component.Instance.Clicks);
    }
}
