using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// The calls into the browser a component leaves out where nothing they would find has changed (J1.5, J3.3, J3.5, J3.6 of
/// docs/plans/Performance/03-js-interop-and-scripts.md): on Blazor Server each of them is a round trip.
/// </summary>
[TestClass]
public class BitInteropSavingsTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIServices();
    }

    private int Calls(string identifier) => Context.JSInterop.Invocations[identifier].Count;

    // ------------------------------------------------------------------ J3.3 Pivot

    private IRenderedComponent<BitPivot> RenderPivot(BitPivotOverflowBehavior behavior, string text = "A", RenderFragment? header = null)
    {
        return RenderComponent<BitPivot>(parameters =>
        {
            parameters.Add(p => p.OverflowBehavior, behavior);
            parameters.Add(p => p.ChildContent, Tabs(text, header));
        });
    }

    private static RenderFragment Tabs(string text, RenderFragment? header = null, int count = 2) => builder =>
    {
        for (var i = 0; i < count; i++)
        {
            builder.OpenComponent<BitPivotItem>(0);
            builder.SetKey(i);
            builder.AddAttribute(1, nameof(BitPivotItem.HeaderText), i == 0 ? text : $"Tab {i}");
            if (header is not null) builder.AddAttribute(2, nameof(BitPivotItem.Header), header);
            builder.CloseComponent();
        }
    };

    [TestMethod]
    [DataRow(BitPivotOverflowBehavior.Menu)]
    [DataRow(BitPivotOverflowBehavior.Slide)]
    public void APivotShouldMeasureItsHeaderOnlyOnceItChanged(BitPivotOverflowBehavior behavior)
    {
        const string refresh = "BitBlazorUI.Pivot.refresh";

        var component = RenderPivot(behavior);
        component.Render(p => p.Add(c => c.AriaLabel, "first"));

        var measured = Calls(refresh);

        component.Render(p => p.Add(c => c.AriaLabel, "second"));
        component.FindAll("[role=tab]")[1].Click();
        component.FindAll("[role=tab]")[0].Click();
        component.Render(p => p.Add(c => c.AriaLabel, "third"));
        var idle = Calls(refresh);

        component.Render(p => p.Add(c => c.ChildContent, Tabs("A much longer tab")));
        component.Render(p => p.Add(c => c.AriaLabel, "fourth"));
        Assert.AreEqual(idle + 1, Calls(refresh), "a tab renamed");

        component.Render(p => p.Add(c => c.ChildContent, Tabs("A much longer tab", count: 3)));
        component.Render(p => p.Add(c => c.AriaLabel, "fifth"));
        Assert.IsGreaterThan(idle + 1, Calls(refresh), "a tab added");

        var added = Calls(refresh);
        component.Render(p => p.Add(c => c.Styles, new BitPivotClassStyles { HeaderText = "padding:9px" }));
        Assert.AreEqual(added + 1, Calls(refresh), "a style of the header");

        // The class of a selected tab is part of what it is laid out from, so a selection may measure - a render may not.
        Assert.IsLessThanOrEqualTo(measured + 2, idle);
    }

    [TestMethod]
    public void APivotShouldMeasureAHeaderOfThePagesOwnOnEveryRender()
    {
        var component = RenderPivot(BitPivotOverflowBehavior.Menu, header: b => b.AddContent(0, "own"));

        var before = Calls("BitBlazorUI.Pivot.refresh");
        component.Render(p => p.Add(c => c.AriaLabel, "second"));

        Assert.AreEqual(before + 1, Calls("BitBlazorUI.Pivot.refresh"));
    }

    [TestMethod]
    public void APivotShouldRegisterItsKeysAgainOnlyForOtherOnes()
    {
        const string register = "BitBlazorUI.Pivot.setupKeys";

        var component = RenderPivot(BitPivotOverflowBehavior.None);
        Assert.AreEqual(1, Calls(register));

        component.Render(p => p.Add(c => c.Size, BitSize.Large));
        Assert.AreEqual(1, Calls(register));

        component.Render(p => p.Add(c => c.Navigable, component.Instance.Navigable is false));
        Assert.AreEqual(2, Calls(register));

        component.Render(p => p.Add(c => c.Navigable, true).Add(c => c.Placement, BitPlacement.Start));
        Assert.Contains("ArrowUp", (string[])Context.JSInterop.Invocations[register].Last().Arguments[1]!);

        component.Render(p => p.Add(c => c.Id, "other"));
        Assert.StartsWith("other", (string)Context.JSInterop.Invocations[register].Last().Arguments[0]!);
    }

    [TestMethod]
    public void APivotThatNeverFoldsShouldMeasureNothing()
    {
        var component = RenderPivot(BitPivotOverflowBehavior.None);

        component.Render(p => p.Add(c => c.ChildContent, Tabs("B")));

        Assert.AreEqual(0, Calls("BitBlazorUI.Pivot.refresh"));
    }

    // ------------------------------------------------------------------ J3.6 Carousel

    [TestMethod]
    public async Task ACarouselShouldLayItsSlidesOutAgainOnlyForAnotherWidth()
    {
        var component = RenderComponent<BitCarousel>(parameters => parameters.Add(p => p.ChildContent, Slides));
        var carousel = component.Instance;

        await Resize(900, 300);

        using var log = RenderLog.Start(Renderer, component);

        // The height follows the slide shown, and the same size is what the observer reports first.
        await Resize(900, 300);
        await Resize(900, 420);
        Assert.AreEqual(0, log.Root);

        await Resize(700, 420);
        Assert.AreNotEqual(0, log.Root);

        Task Resize(double width, double height) => component.InvokeAsync(() => carousel._OnResize(new ContentRect { Width = width, Height = height }));
    }

    [TestMethod]
    public async Task AVerticalCarouselShouldFollowItsHeight()
    {
        var component = RenderComponent<BitCarousel>(parameters =>
        {
            parameters.Add(p => p.Vertical, true);
            parameters.Add(p => p.ChildContent, Slides);
        });

        await component.InvokeAsync(() => component.Instance._OnResize(new ContentRect { Width = 900, Height = 300 }));

        using var log = RenderLog.Start(Renderer, component);
        await component.InvokeAsync(() => component.Instance._OnResize(new ContentRect { Width = 900, Height = 420 }));

        Assert.AreNotEqual(0, log.Root);
    }

    private static readonly RenderFragment Slides = builder =>
    {
        for (var i = 0; i < 3; i++)
        {
            builder.OpenComponent<BitCarouselItem>(0);
            builder.AddAttribute(1, nameof(BitCarouselItem.ChildContent), (RenderFragment)(b => b.AddContent(0, "slide")));
            builder.CloseComponent();
        }
    };

    // ------------------------------------------------------------------ J1.5 NumberField

    [TestMethod]
    public void ANumberFieldShouldRegisterItsKeysAndItsWheelWithOneCall()
    {
        const string register = "BitBlazorUI.Utils.registerSpinInput";

        var component = RenderComponent<BitNumberField<int>>(p => p.Add(c => c.Min, "0"));
        component.Render(p => p.Add(c => c.AriaLabel, "again"));

        var call = Context.JSInterop.Invocations[register].Single();
        CollectionAssert.AreEqual(new[] { "ArrowUp", "ArrowDown", "PageUp", "PageDown", "Home" }, (string[])call.Arguments[1]!);
        Assert.AreEqual(true, call.Arguments[2]);

        component.Render(p => p.Add(c => c.NoMouseWheel, true));
        Assert.AreEqual(2, Calls(register));
        Assert.AreEqual(false, Context.JSInterop.Invocations[register].Last().Arguments[2]);

        component.Render(p => p.Add(c => c.ReadOnly, true));
        Assert.AreEqual(3, Calls(register));
        Assert.IsEmpty((string[])Context.JSInterop.Invocations[register].Last().Arguments[1]!);
    }

    // ------------------------------------------------------------------ J3.5 TextField

    [TestMethod]
    public void ATextTypedIntoAnAutoHeightTextFieldShouldNotBeMeasuredAgain()
    {
        const string adjust = "BitBlazorUI.TextField.adjustHeight";

        var component = RenderComponent<BitTextField>(p => p.Add(c => c.Multiline, true).Add(c => c.AutoHeight, true).Add(c => c.Immediate, true));
        var before = Calls(adjust);

        component.Find("textarea").Input("typed");
        Assert.AreEqual("typed", component.Instance.Value);
        Assert.AreEqual(before, Calls(adjust));

        // The same text put back by the page after another one is not what the element was fitted to.
        component.Render(p => p.Add(c => c.Value, "from the page"));
        Assert.AreEqual(before + 1, Calls(adjust));

        component.Render(p => p.Add(c => c.Value, "typed"));
        Assert.AreEqual(before + 2, Calls(adjust));
    }
}
