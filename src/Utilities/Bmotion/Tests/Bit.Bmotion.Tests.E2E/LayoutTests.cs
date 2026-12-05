namespace Bit.Bmotion.Tests.E2E;

/// <summary>Layout (FLIP) animations and LayoutId shared-element transitions.</summary>
[TestClass]
public sealed class LayoutTests : BmotionPageTest
{
    protected override string Route => "layout";

    /// <summary>
    /// Every element measures its layout only once initialised: a re-render before that has nothing to animate
    /// from. Each announces itself from OnAnimationStart, raised at the end of its initialisation.
    /// </summary>
    [TestInitialize]
    public async Task WaitUntilArmedAsync()
    {
        foreach (var name in new[] { "move", "grow", "both", "dep", "underline0", "ga0" })
            await ExpectEventAsync($"armed:{name}");
    }

    [TestMethod]
    public async Task Layout_AnimatesAMoveCausedByAReRender_FromTheOldSpotToTheNew()
    {
        var before = await ProbeAsync("#move-box");

        await ClickAsync("move");
        var samples = await SampleAsync("#move-box", 300);
        await ExpectEventAsync("move:start");
        await ExpectEventAsync("move:complete");

        var after = await WaitForRestAsync("#move-box");
        Assert.AreEqual(400 - 60, after.Left - before.Left, 1, "The element didn't end up at its new layout position.");
        Assert.AreEqual(0, after.X, 0.5, "The FLIP transform was left on the element.");
        // Visually it travelled: the rendered left edge passed through the space between the two spots.
        Assert.IsTrue(samples.Any(s => s.Left > before.Left + 20 && s.Left < after.Left - 20),
            $"No intermediate position: {string.Join(", ", samples.Select(s => s.Left.ToString("0")))}");
    }

    [TestMethod]
    public async Task LayoutSize_AnimatesTheBoxGrowing()
    {
        await ClickAsync("grow");
        var samples = await SampleAsync("#grow-box", 300);
        await ExpectEventAsync("grow:complete");

        var after = await WaitForRestAsync("#grow-box");
        Assert.AreEqual(200, after.Width, 0.5);
        Assert.AreEqual(1, after.ScaleX, 0.001);
        Assert.IsTrue(samples.Any(s => s.Width is > 70 and < 190), "The size change didn't animate.");
    }

    [TestMethod]
    public async Task LayoutSize_KeepsAChildItsOwnSize_WhileTheBoxScales()
    {
        await ClickAsync("grow");
        // The box's rendered width and its child's, a frame at a time through the FLIP.
        var frames = await Page.EvaluateAsync<double[][]>("""
            async () => {
                const box = document.getElementById('grow-box'), child = document.getElementById('grow-child');
                const out = [], end = performance.now() + 450;
                while (performance.now() < end) {
                    await new Promise(requestAnimationFrame);
                    out.push([box.getBoundingClientRect().width, child.getBoundingClientRect().width]);
                }
                return out;
            }
            """);
        await ExpectEventAsync("grow:complete");

        // Exact at every step, not only at the two ends: a correction interpolated straight from 1/scale to 1
        // would leave the child 40% too wide halfway through this grow.
        var scaling = frames.Where(f => f[0] is > 65 and < 195).ToArray();
        Assert.IsTrue(scaling.Length > 3, "The box didn't scale through the FLIP.");
        foreach (var f in scaling)
            Assert.AreEqual(20, f[1], 0.6, $"The child is {f[1]:0.#}px wide while the box is {f[0]:0.#}px: it was stretched.");
    }

    [TestMethod]
    public async Task AfterALayoutAnimation_TheElementStillShowsItsOwnTransform()
    {
        await ClickAsync("move");
        await ExpectEventAsync("both:layout-complete");
        await WaitForRestAsync("#both-box");

        await ExpectEventAsync("both:complete"); // its mount animation
        await ClickAsync("shift");
        await ExpectEventAsync("both:complete", 2);
        await WaitForStateAsync("#both-box", "s => Math.abs(s.x + 50) < 0.5");
    }

    [TestMethod]
    public async Task ALayoutAnimation_StartsFromTheElementsOwnTransform()
    {
        await ExpectEventAsync("both:complete"); // its mount animation
        await ClickAsync("shift");
        await ExpectEventAsync("both:complete", 2);
        var shifted = await ProbeAsync("#both-box");

        // It travels from where it was - its own x included - rather than jumping 50px when the FLIP starts (or, on
        // Blazor Server, flashing at its new place for the round trip before the FLIP): no frame moves much further
        // than the steady travel does. That is about 20px a frame at 60 fps; a browser drawing fewer frames (headless
        // Firefox here) travels further per frame, so the bound follows the typical step, the travel of a step shared
        // out over the frames the document timeline says it spans. A page too busy to run the sampler in a frame sees
        // several frames' travel at its next sample, where a jump hides as well as steady travel does: such a step
        // past the bound tells neither, and the element is moved again, back and forth, until a move is sampled
        // finely enough to tell (#15619).
        var unsampled = "";
        for (var move = 1; move <= 5; move++)
        {
            await ClickAsync("move");
            var samples = await SampleOnTheTimelineAsync("#both-box", 500);
            var steps = samples.Zip(samples.Skip(1), (a, b) => (Px: Math.Abs(b.Left - a.Left), Ms: b.Time - a.Time)).ToArray();
            Assert.IsTrue(steps.Length > 0, "No frames sampled.");
            var frameMs = steps.Select(s => s.Ms).Order().ElementAt(steps.Length / 2);
            var frames = steps.Select(s => Math.Max(1, Math.Round(s.Ms / frameMs))).ToArray();
            var moving = steps.Select((s, i) => s.Px / frames[i]).Where(p => p > 1).Order().ToArray();
            var typical = moving.Length > 0 ? moving[moving.Length / 2] : 0;
            var bound = Math.Max(45, typical * 1.8);
            var trace = string.Join(", ", steps.Select(s => $"{s.Px:0}/{s.Ms:0}"));
            Assert.IsTrue(steps.Select((s, i) => s.Px / frames[i]).All(p => p < bound), $"The layout animation jumped (px over ms): {trace}");

            await ExpectEventAsync("both:layout-complete", move);
            var rest = await WaitForRestAsync("#both-box");
            Assert.AreEqual(-50, rest.X, 0.5);

            if (steps.Where((s, i) => frames[i] > 1).All(s => s.Px < bound))
            {
                return;
            }
            unsampled += $"{Environment.NewLine}{trace}";
        }
        Assert.Fail($"No move was sampled finely enough to tell a jump from steady travel (px over ms):{unsampled}");
    }

    [TestMethod]
    public async Task ALayoutChangeWhileTheElementIsStillAnimating_EndsWhereThatAnimationEnds()
    {
        await ExpectEventAsync("both:complete"); // its mount animation
        await ClickAsync("shift");
        await Page.WaitForTimeoutAsync(100);
        await ClickAsync("move");

        await ExpectEventAsync("both:layout-complete");
        var rest = await WaitForRestAsync("#both-box");
        Assert.AreEqual(-50, rest.X, 0.5, $"The layout animation lost the x animation it interrupted: {rest}");
    }

    [TestMethod]
    public async Task LayoutDependency_UnrelatedReRendersDontMeasure()
    {
        await ClickAsync("rerender");
        await ClickAsync("rerender");
        await Page.WaitForTimeoutAsync(300);
        await ExpectEventAsync("dep:start", 0);

        await ClickAsync("move");
        await ExpectEventAsync("dep:start");
    }

    [TestMethod]
    public async Task LayoutId_TheSharedElementTravelsFromTheOldTabToTheNew()
    {
        var from = await ProbeAsync("#underline");

        await Page.Locator("#tab2").ClickAsync();
        var samples = await SampleAsync("#underline", 300);
        await ExpectEventAsync("underline:complete");

        var to = await WaitForRestAsync("#underline");
        Assert.IsTrue(to.Left > from.Left + 100, "The underline didn't move to the new tab.");
        Assert.IsTrue(samples.Any(s => s.Left > from.Left + 20 && s.Left < to.Left - 20),
            $"The underline jumped instead of travelling: {string.Join(", ", samples.Select(s => s.Left.ToString("0")))}");
    }

    [TestMethod]
    public async Task LayoutId_HandedOverWhileTheOldHolderIsLeaving_TheTwoCrossfade()
    {
        await ExpectEventAsync("armed:xfade1");

        // Every frame of the hand-over: how opaque each card's crossfade has it (its filter: opacity()), and where
        // the leaving card's centre is.
        await Page.Locator("#xfade-swap").ClickAsync();
        var frames = await Page.EvaluateAsync<double[][]>("""
            async () => {
                const fade = el => {
                    const m = el && /opacity\(([\d.]+)\)/.exec(getComputedStyle(el).filter);
                    return m ? parseFloat(m[1]) : (el ? 1 : -1);
                };
                const frames = [];
                for (let i = 0; i < 40; i++) {
                    await new Promise(r => requestAnimationFrame(r));
                    const lead = document.getElementById('xfade-2'), follow = document.getElementById('xfade-1');
                    const r = follow?.getBoundingClientRect();
                    frames.push([fade(lead), fade(follow), r ? r.left + r.width / 2 : -1]);
                }
                return frames;
            }
            """);

        string Trace(int column) => string.Join(" ", frames.Select(f => f[column].ToString("0.##")));
        var stage = await BoxAsync("#xfade-stage");
        // Part-way: card 2 is part faded in and card 1 part faded out - both on screen at once - and card 1 is on
        // its way from its own centre (15) to card 2's (230).
        Assert.IsTrue(frames.Any(f => f[0] is > 0.15 and < 0.85 && f[1] is > 0.15 and < 0.85),
            $"no frame showed both cards part-way: in {Trace(0)} / out {Trace(1)}");
        Assert.IsTrue(frames.Any(f => f[2] - stage.X is > 60 and < 190), $"card 1 didn't travel towards card 2: {Trace(2)}");
        for (int i = 1; i < frames.Length; i++)
            if (frames[i][0] >= 0 && frames[i - 1][0] >= 0)
                Assert.IsTrue(frames[i][0] >= frames[i - 1][0] - 0.02, $"card 2 faded back out: {Trace(0)}");

        // Then only card 2, where it belongs, fully shown.
        await Assertions.Expect(Page.Locator("#xfade-1")).ToHaveCountAsync(0);
        await Page.WaitForFunctionAsync("() => getComputedStyle(document.getElementById('xfade-2')).filter === 'none'");
        var rest = await WaitForRestAsync("#xfade-2");
        Assert.AreEqual(stage.X + 200, rest.Left, 1);
        Assert.AreEqual(60, rest.Width, 1);
    }

    [TestMethod]
    public async Task LayoutGroups_KeepTheSameLayoutIdApart()
    {
        await Page.Locator("#ga-tab1").ClickAsync();
        await ExpectEventAsync("group-a:start");

        // Group b's marker shares the id "marker" but lives in another group: it never moves.
        await Page.WaitForTimeoutAsync(300);
        await ExpectEventAsync("group-b:start", 0);
    }
}
