using System.Collections.Generic;
using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// Pins when the root element of a component renders an id: the Id the page gives it; else the UniqueId, where AutoId
/// (the parameter, a params object or the app-wide default) asks for it or the component needs it to work; else none -
/// and then no id is made at all.
/// </summary>
[TestClass]
public class BitComponentBaseAutoIdTests : BunitTestContext
{
    private static readonly FieldInfo UniqueIdField = typeof(BitComponentBase).GetField("_uniqueId", BindingFlags.NonPublic | BindingFlags.Instance)!;

    [TestMethod]
    public void AComponentThatNeedsNoIdShouldRenderNoneAndMakeNone()
    {
        var component = RenderComponent<BitElement>();

        Assert.IsFalse(component.Find(".bit-elm").HasAttribute("id"));
        Assert.IsNull(UniqueIdField.GetValue(component.Instance), "A root that renders no id makes none.");
    }

    [TestMethod]
    public void AutoIdShouldRenderTheUniqueIdAndFollowTheParameter()
    {
        var component = RenderComponent<BitElement>(parameters => parameters.Add(p => p.AutoId, true));

        var uniqueId = component.Instance.UniqueId;

        Assert.AreEqual(uniqueId, component.Find(".bit-elm").GetAttribute("id"));

        component.Render(parameters => parameters.Add(p => p.AutoId, false));

        Assert.IsFalse(component.Find(".bit-elm").HasAttribute("id"));

        component.Render(parameters => parameters.Add(p => p.AutoId, true));

        // The unique id is made once, so it is the same one every time the root renders it.
        Assert.AreEqual(uniqueId, component.Find(".bit-elm").GetAttribute("id"));
    }

    [TestMethod]
    public void AnIdShouldBeRenderedWhateverAutoIdSays()
    {
        var component = RenderComponent<BitElement>(parameters =>
        {
            parameters.Add(p => p.Id, "named");
            parameters.Add(p => p.AutoId, false);
        });

        Assert.AreEqual("named", component.Find(".bit-elm").GetAttribute("id"));
    }

    [TestMethod]
    public void AComponentThatNeedsItsIdShouldRenderItEvenWithAutoIdOff()
    {
        // A draggable button is found by its id by the script that drags it.
        var draggable = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Draggable, true);
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.AutoId, false);
        });

        Assert.AreEqual(draggable.Instance.UniqueId, draggable.Find(".bit-btn").GetAttribute("id"));

        var plain = RenderComponent<BitButton>();

        Assert.IsFalse(plain.Find(".bit-btn").HasAttribute("id"));
    }

    [TestMethod]
    public void AParamsObjectShouldCascadeAutoId()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { new BitElementParams { AutoId = true } });
            parameters.AddChildContent<BitElement>();
        });

        Assert.AreEqual(component.FindComponent<BitElement>().Instance.UniqueId, component.Find(".bit-elm").GetAttribute("id"));
    }

    [TestMethod, DoNotParallelize]
    public void TheDefaultShouldApplyToEveryComponentThatLeavesAutoIdUnset()
    {
        try
        {
            BitComponentBase.DefaultAutoId = true;

            var unset = RenderComponent<BitElement>();
            var off = RenderComponent<BitElement>(parameters => parameters.Add(p => p.AutoId, false));

            Assert.AreEqual(unset.Instance.UniqueId, unset.Find(".bit-elm").GetAttribute("id"));
            Assert.IsFalse(off.Find(".bit-elm").HasAttribute("id"), "A component's own AutoId wins over the default.");
        }
        finally
        {
            BitComponentBase.DefaultAutoId = false;
        }
    }

    [TestMethod, DoNotParallelize]
    public void TheServicesOptionShouldSetTheDefault()
    {
        try
        {
            new ServiceCollection().AddBitBlazorUIServices(options => options.AutoId = true);

            Assert.IsTrue(BitComponentBase.DefaultAutoId);

            // Left unset, the option keeps whatever the default is already set to.
            new ServiceCollection().AddBitBlazorUIServices(options => { });

            Assert.IsTrue(BitComponentBase.DefaultAutoId);

            new ServiceCollection().AddBitBlazorUIServices(options => options.AutoId = false);

            Assert.IsFalse(BitComponentBase.DefaultAutoId);
        }
        finally
        {
            BitComponentBase.DefaultAutoId = false;
        }
    }
}
