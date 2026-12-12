using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Pins what a parameter pass of a component leaves behind for the next one: nothing. The passes of a component fill one
/// dictionary of its own in turn and mark the parameters the markup set by their index, so a parameter or an attribute of
/// one pass must not be read as set, or splatted, by a pass that left it out.
/// </summary>
[TestClass]
public class BitParameterPassTests : BunitTestContext
{
    [TestMethod]
    public void WhatTheMarkupSet_ShouldBeAnsweredForTheCurrentPassAlone()
    {
        var component = RenderComponent<BitText>(parameters =>
        {
            parameters.Add(p => p.Typography, BitTypography.H1);
            parameters.Add(p => p.Class, "first");
        });

        var text = component.Instance;

        // One of the class's own, generated parameters, and one of BitComponentBase's
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Typography)));
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Class)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Dir)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Italic)));

        component.Render(parameters => parameters.Add(p => p.Dir, BitDir.Rtl));

        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Typography)));
        Assert.IsTrue(text.HasNotBeenSet(nameof(BitText.Class)));
        Assert.IsFalse(text.HasNotBeenSet(nameof(BitText.Dir)));
        Assert.IsTrue(text.HasNotBeenSet("NotAParameter"));
    }

    [TestMethod]
    public void AnAttributeOfOnePass_ShouldNotBeSplattedByThePassesAfterIt()
    {
        var host = RenderComponent<SplattingHost>(parameters => parameters.Add(p => p.AttributeName, "data-first"));

        var root = host.Find(".bit-txt");
        Assert.AreEqual("on", root.GetAttribute("data-first"));

        host.Render(parameters => parameters.Add(p => p.AttributeName, "data-second"));

        root = host.Find(".bit-txt");
        Assert.IsFalse(root.HasAttribute("data-first"));
        Assert.AreEqual("on", root.GetAttribute("data-second"));

        host.Render(parameters => parameters.Add(p => p.AttributeName, null));

        root = host.Find(".bit-txt");
        Assert.IsFalse(root.HasAttribute("data-first"));
        Assert.IsFalse(root.HasAttribute("data-second"));
    }

    // Writes the attribute it is given on a BitText through the render tree, as markup would: BitText takes the
    // attributes it has no parameter for as splatted ones, which bUnit cannot hand it directly.
    private sealed class SplattingHost : ComponentBase
    {
        [Parameter] public string? AttributeName { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitText>(0);
            if (AttributeName is not null) builder.AddAttribute(1, AttributeName, "on");
            builder.CloseComponent();
        }
    }
}
