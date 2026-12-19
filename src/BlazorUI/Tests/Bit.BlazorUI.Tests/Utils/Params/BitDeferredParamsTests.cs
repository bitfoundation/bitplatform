using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Params;

[TestClass]
public class BitDeferredParamsTests : BunitTestContext
{
    [TestMethod]
    public void TheFactoryShouldNotRunWhileNoComponentAsksForItsParams()
    {
        var calls = 0;
        var deferred = new BitDeferredParams<BitButtonParams>(() => { calls++; return new() { Size = BitSize.Small }; });
        var named = new BitDeferredParams(BitButtonParams.ParamName, () => { calls++; return new BitButtonParams { Size = BitSize.Small }; });

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [deferred, named, new BitTagParams { Size = BitSize.Small }]);
            builder.AddChildContent<BitTag>(tag => tag.Add(t => t.Text, "Draft"));
        });

        Assert.IsTrue(component.Find(".bit-tag").ClassList.Contains("bit-tag-sm"));
        Assert.AreEqual(BitButtonParams.ParamName, deferred.Name);
        Assert.AreEqual(BitButtonParams.ParamName, named.Name);
        Assert.AreEqual(0, calls);
    }

    [TestMethod]
    public void TheFactoryShouldRunOnceForEveryComponentThatAsks()
    {
        var calls = 0;
        var deferred = new BitDeferredParams<BitButtonParams>(() => { calls++; return new() { Size = BitSize.Small }; });

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [deferred]);
            builder.AddChildContent(TwoButtons);
        });

        var buttons = component.FindComponents<BitButton>();
        var cascaded = buttons[0].Instance.CascadingParameters;

        Assert.AreEqual(1, calls);
        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-sm")));
        Assert.AreSame(cascaded, buttons[1].Instance.CascadingParameters);

        // The very same object in a new list is no change: nothing is made or merged again.
        component.Render(builder => builder.Add(p => p.Parameters, [deferred]));

        Assert.AreEqual(1, calls);
        Assert.AreSame(cascaded, buttons[0].Instance.CascadingParameters);
    }

    [TestMethod]
    public void ANewDeferredObjectShouldReachTheComponents()
    {
        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new BitDeferredParams<BitButtonParams>(() => new() { Size = BitSize.Small })]);
            builder.AddChildContent(TwoButtons);
        });

        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-sm")));

        component.Render(builder => builder.Add(p => p.Parameters, [new BitDeferredParams<BitButtonParams>(() => new() { Size = BitSize.Large })]));

        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-lg")));

        // A parameter the object it made stops supplying goes back to the component's own.
        component.Render(builder => builder.Add(p => p.Parameters, [new BitDeferredParams<BitButtonParams>(() => new())]));

        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-lg") is false));
    }

    [TestMethod]
    public void ANestedDeferredObjectShouldOnlyReplaceWhatItSets()
    {
        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new BitButtonParams { Variant = BitVariant.Outline, Size = BitSize.Small }]);
            builder.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Parameters, [new BitDeferredParams(BitButtonParams.ParamName, () => new BitButtonParams { Size = BitSize.Large })]);
                inner.AddChildContent(TwoButtons);
            });
        });

        var button = component.Find("button");

        Assert.IsTrue(button.ClassList.Contains("bit-btn-otl"));
        Assert.IsTrue(button.ClassList.Contains("bit-btn-lg"));
    }

    [TestMethod]
    public void DeferredAndPlainObjectsOfOneTypeShouldMergeInTheOrderTheyAreListed()
    {
        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new BitDeferredParams<BitButtonParams>(() => new() { Color = BitColor.Error, Size = BitSize.Small }),
                                            new BitButtonParams { Size = BitSize.Large }]);
            builder.AddChildContent(TwoButtons);
        });

        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-err"));
        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-lg"));

        component.Render(builder => builder.Add(p => p.Parameters, [new BitButtonParams { Color = BitColor.Error, Size = BitSize.Small },
                                                                   new BitDeferredParams(BitButtonParams.ParamName, () => new BitButtonParams { Size = BitSize.Large })]));

        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-err"));
        Assert.IsTrue(component.Find("button").ClassList.Contains("bit-btn-lg"));
    }

    [TestMethod]
    public void TheNamedFormShouldBeMadeOnceAComponentAsks()
    {
        var calls = 0;
        var deferred = new BitDeferredParams(BitButtonParams.ParamName, () => { calls++; return new BitButtonParams { Variant = BitVariant.Text }; });

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [deferred]);
            builder.AddChildContent(TwoButtons);
        });

        Assert.AreEqual(1, calls);
        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-txt")));

        var cascaded = component.FindComponent<BitButton>().Instance.CascadingParameters;

        component.Render(builder => builder.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Small }, deferred]));
        component.Render(builder => builder.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Small }, deferred]));

        var merged = component.FindComponent<BitButton>().Instance.CascadingParameters;

        Assert.AreNotSame(cascaded, merged);
        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-txt") && b.ClassList.Contains("bit-btn-sm")));

        component.Render(builder => builder.Add(p => p.Parameters, [new BitButtonParams { Size = BitSize.Small }, deferred]));

        Assert.AreEqual(1, calls);
        Assert.AreSame(merged, component.FindComponent<BitButton>().Instance.CascadingParameters);
    }

    [TestMethod]
    public void AnObjectMadeUnderAnotherNameShouldBeReported()
    {
        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new BitDeferredParams(BitButtonParams.ParamName, () => new BitTagParams())]);
            builder.AddChildContent("<p>content</p>");
        });

        var scope = ScopeOf(component);

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => scope.Get<BitButtonParams>(BitButtonParams.ParamName));

        Assert.Contains(BitButtonParams.ParamName, exception.Message);
        Assert.Contains(BitTagParams.ParamName, exception.Message);
        Assert.Contains("BitTagParams.ParamName", exception.Message);
    }

    [TestMethod]
    public void AFactoryMakingNothingShouldBeReported()
    {
        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new BitDeferredParams(BitButtonParams.ParamName, () => null!)]);
            builder.AddChildContent("<p>content</p>");
        });

        Assert.ThrowsExactly<InvalidOperationException>(() => ScopeOf(component).Get<BitButtonParams>(BitButtonParams.ParamName));
    }

    [TestMethod]
    public void TheNamedFormShouldTakeANameAndAFactory()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new BitDeferredParams("", () => new BitButtonParams()));
        Assert.ThrowsExactly<ArgumentException>(() => new BitDeferredParams(" ", () => new BitButtonParams()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new BitDeferredParams(null!, () => new BitButtonParams()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new BitDeferredParams(BitButtonParams.ParamName, null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new BitDeferredParams<BitButtonParams>(null!));
    }

    [TestMethod]
    public void ATypeWithNoParamNameShouldBeMadeToReadItsName()
    {
        var calls = 0;
        var deferred = new BitDeferredParams<FakeMergeParams>(() => { calls++; return new() { Number = 1 }; });

        Assert.AreEqual("M", deferred.Name);
        Assert.AreEqual(1, calls);

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [deferred]);
            builder.AddChildContent<MergeConsumer>();
        });

        component.MarkupMatches("1|||");
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void AComponentOfTheAppsOwnShouldTakeADeferredObject()
    {
        var calls = 0;

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new BitDeferredParams("M", () => { calls++; return new FakeMergeParams { Number = 1, Text = "made" }; })]);
            builder.AddChildContent<MergeConsumer>();
        });

        component.MarkupMatches("1|made||");
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void TheFactoryShouldRunOnceWhenTwoScopesAskAtOnce()
    {
        var calls = 0;
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var deferred = new BitDeferredParams<BitButtonParams>(() =>
        {
            Interlocked.Increment(ref calls);
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            return new() { Size = BitSize.Small };
        });

        var first = ScopeOf(RenderComponent<BitParams>(builder => builder.Add(p => p.Parameters, [deferred])));
        var second = ScopeOf(RenderComponent<BitParams>(builder => builder.Add(p => p.Parameters, [deferred])));

        var firstAsk = Task.Run(() => first.Get<BitButtonParams>(BitButtonParams.ParamName));

        // The second ask starts only once the factory is running for the first, so the two contend for it.
        Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(10)), "The factory did not start.");

        using var secondStarted = new ManualResetEventSlim();
        var secondAsk = Task.Run(() =>
        {
            secondStarted.Set();
            return second.Get<BitButtonParams>(BitButtonParams.ParamName);
        });

        // Waited for while the factory is still held, so the second ask is surely on its way to Get before it is released.
        Assert.IsTrue(secondStarted.Wait(TimeSpan.FromSeconds(10)), "The second ask did not start.");
        Assert.IsFalse(secondAsk.Wait(TimeSpan.FromMilliseconds(100)), "The second ask did not wait for the factory the first one runs.");

        release.Set();

        Assert.IsTrue(Task.WaitAll([firstAsk, secondAsk], TimeSpan.FromSeconds(10)), "The asks did not finish.");
        Assert.AreEqual(1, calls);
        Assert.AreEqual(BitSize.Small, firstAsk.Result!.Size);
        Assert.AreEqual(BitSize.Small, secondAsk.Result!.Size);
    }

    [TestMethod]
    public void AFactoryHandingBackItsOwnObjectShouldBeReported()
    {
        BitDeferredParams deferred = null!;
        deferred = new BitDeferredParams(BitButtonParams.ParamName, () => deferred);

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => ScopeOf(RenderComponent<BitParams>(builder => builder.Add(p => p.Parameters, [deferred]))).Get<BitButtonParams>(BitButtonParams.ParamName));

        StringAssert.Contains(exception.Message, "leads back");
    }

    [TestMethod]
    public void FactoriesHandingBackEachOtherShouldBeReported()
    {
        BitDeferredParams first = null!;
        var second = new BitDeferredParams(BitButtonParams.ParamName, () => first);
        first = new BitDeferredParams(BitButtonParams.ParamName, () => second);

        var scope = ScopeOf(RenderComponent<BitParams>(builder => builder.Add(p => p.Parameters, [first])));

        Assert.ThrowsExactly<InvalidOperationException>(() => scope.Get<BitButtonParams>(BitButtonParams.ParamName));

        // Reported again, rather than left half made, when the next component asks.
        Assert.ThrowsExactly<InvalidOperationException>(() => scope.Get<BitButtonParams>(BitButtonParams.ParamName));
    }

    [TestMethod]
    public void AFactoryHandingBackAnotherDeferredObjectShouldMakeWhatThatOneMakes()
    {
        var inner = new BitDeferredParams<BitButtonParams>(() => new() { Size = BitSize.Large });
        var outer = new BitDeferredParams(BitButtonParams.ParamName, () => inner);

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [outer]);
            builder.AddChildContent(TwoButtons);
        });

        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-lg")));
    }

    [TestMethod]
    public void AnObjectMadeUnderAnotherNameThanAnInnerDeferredObjectsShouldBeReported()
    {
        var inner = new BitDeferredParams(BitTagParams.ParamName, () => new BitButtonParams());
        var outer = new BitDeferredParams(BitButtonParams.ParamName, () => inner);

        var scope = ScopeOf(RenderComponent<BitParams>(builder => builder.Add(p => p.Parameters, [outer])));

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => scope.Get<BitButtonParams>(BitButtonParams.ParamName));

        Assert.Contains($"named '{BitTagParams.ParamName}'", exception.Message);
    }

    [TestMethod]
    public void TheFactoryOfAnObjectAnIsolatedBitParamsHidesShouldNotRun()
    {
        var calls = 0;
        var deferred = new BitDeferredParams<BitButtonParams>(() => { calls++; return new() { Size = BitSize.Small }; });

        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [deferred]);
            builder.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Isolated, true);
                inner.AddChildContent(TwoButtons);
            });
        });

        Assert.AreEqual(0, calls);
        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-sm") is false));
        Assert.IsNull(component.FindComponent<BitButton>().Instance.CascadingParameters);
    }

    [TestMethod]
    public void AFactoryReadingTheNameOfItsOwnObjectShouldBeReported()
    {
        // A type without a ParamName is made to answer its name, which here is what its factory reads.
        BitDeferredParams<NamelessParams> deferred = null!;
        deferred = new BitDeferredParams<NamelessParams>(() => new NamelessParams { Label = deferred.Name });

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => _ = deferred.Name);

        StringAssert.Contains(exception.Message, "reads the very");
    }

    [TestMethod]
    public void ADeferredObjectShouldBeComparedByItsReferenceWhateverItsEqualsSays()
    {
        var component = RenderComponent<BitParams>(builder =>
        {
            builder.Add(p => p.Parameters, [new AlwaysEqualDeferredParams(() => new BitButtonParams { Size = BitSize.Small })]);
            builder.AddChildContent(TwoButtons);
        });

        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-sm")));

        component.Render(builder => builder.Add(p => p.Parameters, [new AlwaysEqualDeferredParams(() => new BitButtonParams { Size = BitSize.Large })]));

        Assert.IsTrue(component.FindAll("button").All(b => b.ClassList.Contains("bit-btn-lg")));
    }



    private static BitParamsScope ScopeOf(IRenderedComponent<BitParams> component)
    {
        return (BitParamsScope)component.FindComponent<BitCascadingValueProvider>().Instance.Values!.Single(v => v.Name is null && v.ValueType == typeof(BitParamsScope)).Value!;
    }

    private static void TwoButtons(RenderTreeBuilder builder)
    {
        builder.OpenComponent<BitButton>(0);
        builder.AddComponentParameter(1, nameof(BitButton.ChildContent), (RenderFragment)(b => b.AddContent(0, "Save")));
        builder.CloseComponent();

        builder.OpenComponent<BitButton>(2);
        builder.AddComponentParameter(3, nameof(BitButton.ChildContent), (RenderFragment)(b => b.AddContent(0, "Share")));
        builder.CloseComponent();
    }



    public sealed class NamelessParams : IBitComponentParams
    {
        public string? Label { get; set; }

        public string Name => "Nameless";
    }

    /// <summary>
    /// A deferred params object an app derived, whose Equals takes every other one for itself.
    /// </summary>
    private sealed class AlwaysEqualDeferredParams(Func<IBitComponentParams> factory) : BitDeferredParams(BitButtonParams.ParamName, factory)
    {
        public override bool Equals(object? obj) => obj is AlwaysEqualDeferredParams;

        public override int GetHashCode() => 0;
    }
}
