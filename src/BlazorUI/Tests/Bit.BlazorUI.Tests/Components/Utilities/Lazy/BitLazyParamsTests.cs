using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Utilities.Lazy;

/// <summary>
/// The BitParams cascade of the lazy: what a BitLazyParams carries (how the lazy sections of an app are put off), that
/// the lazy takes it, and that what is set on the lazy itself wins over it.
/// </summary>
[TestClass]
public class BitLazyParamsTests : BunitTestContext
{
    private const string Register = "BitBlazorUI.Observers.registerIntersection";

    // What one lazy is: its content and what its rendering does.
    private static readonly string[] _notCascaded =
    [
        nameof(BitLazy.CascadingParameters),
        nameof(BitLazy.ChildContent),
        nameof(BitLazy.OnVisible),
    ];

    private IRenderedComponent<BitParams> RenderWithParams(BitLazyParams lazyParams, Action<RenderTreeBuilder>? attributes = null)
    {
        Context.JSInterop.Setup<bool>(Register, _ => true).SetResult(true);

        return RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { lazyParams });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitLazy>(0);
                attributes?.Invoke(builder);
                builder.CloseComponent();
            });
        });
    }

    [TestMethod]
    public void BitLazyParamsShouldHaveCorrectParamName()
    {
        Assert.AreEqual("BitParams.BitLazy", BitLazyParams.ParamName);
        Assert.AreEqual(BitLazyParams.ParamName, new BitLazyParams().Name);
        Assert.IsInstanceOfType<IBitComponentParams>(new BitLazyParams());
    }

    [TestMethod]
    public void BitLazyParamsShouldCarryEveryParameterButWhatMakesOneLazyItsOwn()
    {
        var baseParameters = typeof(BitComponentBase).GetProperties().Select(p => p.Name).ToHashSet();

        var parameters = typeof(BitLazy).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                        .Where(p => p.GetCustomAttribute<ParameterAttribute>() is not null)
                                        .Select(p => p.Name)
                                        .Where(n => baseParameters.Contains(n) is false && _notCascaded.Contains(n) is false)
                                        .ToArray();

        Assert.IsTrue(parameters.Length > 0);

        foreach (var name in parameters)
        {
            Assert.IsNotNull(typeof(BitLazyParams).GetProperty(name), $"BitLazyParams has no {name}.");
        }

        foreach (var name in _notCascaded)
        {
            Assert.IsNull(typeof(BitLazyParams).GetProperty(name), $"BitLazyParams carries {name}.");
        }
    }

    [TestMethod]
    public void BitLazyShouldTakeTheCascadedValues()
    {
        var component = RenderWithParams(new BitLazyParams
        {
            Class = "cascaded-root",
            RootMargin = "400px",
            PlaceholderTemplate = b => b.AddMarkupContent(0, "<span class=\"cascaded-plh\"></span>"),
            Classes = new() { Placeholder = "cascaded-plh-class" },
            Styles = new() { Placeholder = "min-height: 5rem" },
        });

        var root = component.Find(".bit-lzy");
        Assert.IsTrue(root.ClassList.Contains("cascaded-root"));

        var placeholder = component.Find(".bit-lzy-plh");
        Assert.IsTrue(placeholder.ClassList.Contains("cascaded-plh-class"));
        Assert.AreEqual("min-height: 5rem", placeholder.GetAttribute("style"));
        Assert.HasCount(1, component.FindAll(".cascaded-plh"));

        Assert.AreEqual("400px", Context.JSInterop.VerifyInvoke(Register).Arguments[3]);
    }

    [TestMethod]
    public void BitLazyShouldTakeTheCascadedPrerender()
    {
        var component = RenderWithParams(new BitLazyParams { Prerender = true });

        Assert.IsTrue(component.FindComponent<BitLazy>().Instance.Prerender);
    }

    [TestMethod]
    public void BitLazyShouldKeepItsOwnValuesOverTheCascadedOnes()
    {
        RenderWithParams(new BitLazyParams { RootMargin = "400px" }, builder =>
        {
            builder.AddComponentParameter(1, nameof(BitLazy.RootMargin), "0px");
        });

        Assert.AreEqual("0px", Context.JSInterop.VerifyInvoke(Register).Arguments[3]);
    }
}
