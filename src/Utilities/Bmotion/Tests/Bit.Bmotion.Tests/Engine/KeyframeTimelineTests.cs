using System.Collections.Concurrent;
using Bit.Bmotion.Tests.TestInfra;

namespace Bit.Bmotion.Tests.Engine;

/// <summary>
/// A linear tween over keyframes written out in full plays in the browser as those keyframes - each at its time as its
/// offset - rather than recorded frame by frame: recording an endless loop cost a phone running WebAssembly tens of
/// milliseconds an element. A tween with any other curve is still recorded (see <see cref="KeyframeOffloadTests"/>).
/// </summary>
[TestClass]
public class KeyframeTimelineTests
{
    private static (BmotionAnimationEngine Engine, FakeBmotionInterop Interop, ConcurrentQueue<BmotionAnimationEvent> Events) NewEngine()
    {
        var interop = new FakeBmotionInterop { IsInProcess = true, SupportsLinearEasing = true };
        var engine = new BmotionAnimationEngine(interop);
        var events = new ConcurrentQueue<BmotionAnimationEvent>();
        engine.AnimationEvent += events.Enqueue;
        return (engine, interop, events);
    }

    private static object?[] PlayArgs(FakeBmotionInterop interop) => interop.Calls.Last(c => c.Method == "playWaapiAnimation").Args;

    [TestMethod]
    public async Task ALinearKeyframeLoop_PlaysAsItsKeyframes_AtTheirTimes()
    {
        var (engine, interop, events) = NewEngine();
        await using var _ = engine;
        engine.RegisterElement("light");

        double[] times = [0, 0.2, 0.4, 0.6, 1];
        await engine.AnimateToAsync("light",
            new Dictionary<string, object?> { ["opacity"] = new double[] { 0, 0, 1, 0, 0 } },
            Bm.Tween(7.8, BmotionEase.Linear, repeat: BmotionRepeat.Forever, times: times).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserTimeline, events.Single().Strategy);

        var args = PlayArgs(interop);
        var keyframes = (Dictionary<string, object>[])args[2]!;
        Assert.HasCount(5, keyframes);
        CollectionAssert.AreEqual(times, WebAnimationKeyframes.Offsets(keyframes));
        Assert.AreEqual(1, WebAnimationKeyframes.At(keyframes, 0.4, k => WebAnimationKeyframes.Number(k, "opacity")), 1e-9);
        Assert.AreEqual(0.5, WebAnimationKeyframes.At(keyframes, 0.3, k => WebAnimationKeyframes.Number(k, "opacity")), 1e-9);
        Assert.AreEqual(0, WebAnimationKeyframes.At(keyframes, 0.8, k => WebAnimationKeyframes.Number(k, "opacity")), 1e-9);

        var timing = (Dictionary<string, object?>)args[3]!;
        Assert.AreEqual(7800d, timing["duration"]);
        Assert.AreEqual(-1, timing["iterations"]);
        Assert.AreEqual("linear", timing["easing"]);
    }

    [TestMethod]
    public async Task ALinearKeyframeTween_PlaysItsRepeatsAndDelay()
    {
        var (engine, interop, events) = NewEngine();
        await using var _ = engine;
        engine.RegisterElement("el");

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["y"] = new double[] { 0, -20, 0 } },
            Bm.Tween(0.5, BmotionEase.Linear, repeat: 2).WithDelay(0.25).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserTimeline, events.Single().Strategy);

        var args = PlayArgs(interop);
        var keyframes = (Dictionary<string, object>[])args[2]!;
        Assert.AreEqual(-20, WebAnimationKeyframes.At(keyframes, 0.5, WebAnimationKeyframes.TranslateY), 1e-9);

        var timing = (Dictionary<string, object?>)args[3]!;
        Assert.AreEqual(3, timing["iterations"]);
        Assert.AreEqual(250d, timing["delay"]);
    }

    [TestMethod]
    public async Task TimesThatDontRunFromZeroToOne_AreRecorded()
    {
        // The browser would fill the missing 0 offset from the element's own opacity, where the frame loop holds 1.
        var (engine, _, events) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["opacity"] = new double[] { 1, 0 } },
            Bm.Tween(0.5, BmotionEase.Linear, times: [0.5, 1]).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserRecorded, events.Single().Strategy);
    }

    [TestMethod]
    public async Task APathLengthOutsideZeroToOne_IsRecorded()
    {
        // The browser would interpolate the clamped 0, 1, 0, where the frame loop clamps what 0, 2, 0 interpolates to.
        var (engine, _, events) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["pathLength"] = new double[] { 0, 2, 0 } },
            Bm.Tween(0.5, BmotionEase.Linear).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserRecorded, events.Single().Strategy);
    }

    [TestMethod]
    public async Task APathLengthWithinZeroToOne_PlaysAsKeyframes()
    {
        var (engine, _, events) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["pathLength"] = new double[] { 0, 1, 0 } },
            Bm.Tween(0.5, BmotionEase.Linear).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserTimeline, events.Single().Strategy);
    }

    [TestMethod]
    public async Task TransformKeyframesTheBrowserWouldInterpolateAsMatrices_AreRecorded()
    {
        // rotate(180deg) then translate(100px,0px) rotate(360deg): the browser would turn back to 0 instead of on to 360.
        var (engine, _, events) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?>
            {
                ["x"] = new double[] { 0, 0, 100 },
                ["rotate"] = new double[] { 0, 180, 360 },
            },
            Bm.Tween(0.5, BmotionEase.Linear).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserRecorded, events.Single().Strategy);
    }

    [TestMethod]
    public async Task AKeyframeBetweenFrameTicks_IsHandedOverAsShown()
    {
        var (engine, interop, _) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");
        interop.WaapiPlayhead = (_, _) => (40, true);

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["opacity"] = new double[] { 0, 1, 0 } },
            Bm.Tween(0.1, BmotionEase.Linear, times: [0, 0.4, 1]).ToConfig());

        var state = engine.GetState("el")!;
        state.RealizeWaapiPlans(null);

        Assert.AreEqual(1, (double)state.CurrentValue("opacity")!, 1e-9);
    }

    [TestMethod]
    public async Task AVeryLongKeyframeTween_KeepsOnlyItsKeyframes()
    {
        var (engine, interop, events) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");
        interop.WaapiPlayhead = (_, _) => (1e12 / 4, true);

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["y"] = new double[] { 0, -20, 0 } },
            Bm.Tween(1e9, BmotionEase.Linear).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserTimeline, events.Single().Strategy);
        var state = engine.GetState("el")!;
        state.RealizeWaapiPlans(null);
        Assert.AreEqual(-10, state.Transforms["y"], 1e-6);
    }

    [TestMethod]
    public void KeyframeLerp_ReadsKeyframesAtTheirTimes()
    {
        double[] frames = [0, 1, 0];
        double[] times = [0, 0.4, 1];
        Assert.AreEqual(0.5, BmotionElementAnimationState.WaapiPlan.KeyframeLerp(frames, times, 0.2), 1e-9);
        Assert.AreEqual(1, BmotionElementAnimationState.WaapiPlan.KeyframeLerp(frames, times, 0.4), 1e-9);
        Assert.AreEqual(0.5, BmotionElementAnimationState.WaapiPlan.KeyframeLerp(frames, times, 0.7), 1e-9);
        Assert.AreEqual(0, BmotionElementAnimationState.WaapiPlan.KeyframeLerp(frames, times, 1), 1e-9);
        // Two keyframes at one offset: the later shows from it on.
        Assert.AreEqual(5, BmotionElementAnimationState.WaapiPlan.KeyframeLerp([0, 2, 5, 5], [0, 0.5, 0.5, 1], 0.5), 1e-9);
    }

    [TestMethod]
    public async Task AnEasedKeyframeTween_IsStillRecorded()
    {
        var (engine, _, events) = NewEngine();
        await using var __ = engine;
        engine.RegisterElement("el");

        await engine.AnimateToAsync("el",
            new Dictionary<string, object?> { ["opacity"] = new double[] { 0, 1, 0 } },
            Bm.Tween(0.5).ToConfig());

        Assert.AreEqual(BmotionPlaybackStrategy.BrowserRecorded, events.Single().Strategy);
    }
}
