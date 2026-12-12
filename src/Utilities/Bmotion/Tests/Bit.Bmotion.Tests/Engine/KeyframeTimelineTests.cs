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
