using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// Drives BitTextRotator at /e2e/text-rotator in a real browser: the first item shown at rest and each one after it
/// coming in as the one before goes out, one every Interval and round again, the room of the widest item that keeps the
/// text around it still, the entrance and exit keyframes and the --bit-TextRotator-* variables that time and move them,
/// reduced motion (the first item alone, the rotation held on it) and ForceAnimation on the rotator or around it, switched
/// at runtime, Paused, Disabled, one item and none, the Element and its fallbacks, the stable text assistive technologies
/// read instead, the focus ring, right-to-left, the BitParams cascade, Styles/Classes and splatted attributes,
/// prerendering, new items at runtime and unmounting.
/// </summary>
[TestClass]
[E2ERetry]
public class BitTextRotatorE2ETests : E2ETestBase
{
    private const string Route = "/e2e/text-rotator";

    private ILocator Root(string id) => Page.Locator($"#{id}");

    private ILocator Items(string id) => Page.Locator($"#{id} > .bit-trt-itm");

    private ILocator Item(string id, int index) => Items(id).Nth(index);

    private ILocator ScreenReaderText(string id) => Page.Locator($"#{id} > .bit-trt-srt");

    /// <summary>Waits until the item at <paramref name="index"/> is the one shown.</summary>
    private Task ExpectCurrentAsync(string id, int index, int? timeout = null)
        => Expect(Item(id, index)).ToHaveClassAsync(HasClass("bit-trt-cur"), new() { Timeout = timeout ?? DefaultTimeout });

    /// <summary>The index of the item shown now.</summary>
    private Task<int> CurrentAsync(string id)
        => Root(id).EvaluateAsync<int>("e => [...e.querySelectorAll(':scope > .bit-trt-itm')].findIndex(i => i.classList.contains('bit-trt-cur'))");

    /// <summary>
    /// Starts recording, in the page, every change of the item shown: its index, whether it came in (bit-trt-ent) and when.
    /// </summary>
    private Task RecordTurnsAsync(string id) => Root(id).EvaluateAsync(
        """
        e => {
          const turns = window.__e2eTurns ??= {};
          const list = turns[e.id] = [];
          let last = -2;
          const read = () => {
            const items = [...e.querySelectorAll(':scope > .bit-trt-itm')];
            const index = items.findIndex(i => i.classList.contains('bit-trt-cur'));
            if (index === last) return;
            last = index;
            list.push({ index, entering: index >= 0 && items[index].classList.contains('bit-trt-ent'), at: performance.now() });
          };
          read();
          new MutationObserver(read).observe(e, { subtree: true, attributes: true, attributeFilter: ['class'] });
        }
        """);

    private async Task<Turn[]> TurnsAsync(string id)
    {
        var json = await Page.EvaluateAsync<JsonElement>("id => window.__e2eTurns[id]", id);

        return json.EnumerateArray()
                   .Select(t => new Turn(t.GetProperty("index").GetInt32(), t.GetProperty("entering").GetBoolean(), t.GetProperty("at").GetDouble()))
                   .ToArray();
    }

    private sealed record Turn(int Index, bool Entering, double At);

    /// <summary>
    /// The CSS animation of the given name on the item at <paramref name="index"/>, held at <paramref name="at"/> ms, with the
    /// item's computed opacity and translate there: [name, duration, easing, opacity, translate].
    /// </summary>
    private Task<string[]?> HoldAnimationAsync(string id, int index, string name, double at) => Item(id, index).EvaluateAsync<string[]?>(
        """
        (e, [name, at]) => {
          const a = e.getAnimations().find(x => x.animationName === name);
          if (!a) return null;
          a.pause();
          a.currentTime = at;
          const t = a.effect.getComputedTiming();
          const s = getComputedStyle(e);
          return [a.animationName, String(t.duration), a.effect.getTiming().easing, s.opacity, s.translate];
        }
        """, new object[] { name, at });

    // ---------- basic ----------

    [TestMethod]
    public async Task Basic_TheFirstItemIsShownAtRest_AndEachNextOneComesInAsTheOneBeforeGoesOut()
    {
        // Paused, so no turn can come before the first item is read at rest.
        await OpenAsync($"{Route}?paused=true");

        var root = Root("trt-basic");
        await Expect(root).ToHaveClassAsync(HasClass("bit-trt"));
        Assert.AreEqual("SPAN", await root.EvaluateAsync<string>("e => e.tagName"));
        await Expect(Items("trt-basic")).ToHaveTextAsync(["web", "mobile", "desktop"]);

        // The first item is at rest: shown, and not played in - both at once, in one read of its classes.
        await Expect(Item("trt-basic", 0)).ToHaveClassAsync(new Regex(@"^(?!.*(^|\s)bit-trt-ent(\s|$)).*(^|\s)bit-trt-cur(\s|$)"));
        await Expect(Item("trt-basic", 0)).ToHaveCSSAsync("opacity", "1");
        await Expect(Item("trt-basic", 0)).ToHaveCSSAsync("visibility", "visible");
        foreach (var i in new[] { 1, 2 })
        {
            await Expect(Item("trt-basic", i)).ToHaveCSSAsync("visibility", "hidden");
            await Expect(Item("trt-basic", i)).ToHaveCSSAsync("opacity", "0");
        }

        await Page.Locator("#trt-basic-resume").ClickAsync();

        // The next one comes in while the first goes out, and it goes round.
        await ExpectCurrentAsync("trt-basic", 1);
        await Expect(Item("trt-basic", 1)).ToHaveClassAsync(HasClass("bit-trt-ent"));
        await Expect(Item("trt-basic", 0)).ToHaveClassAsync(HasClass("bit-trt-prv"));
        await Expect(Item("trt-basic", 0)).Not.ToHaveClassAsync(HasClass("bit-trt-cur"));
        await Expect(Item("trt-basic", 2)).ToHaveClassAsync(new Regex(@"^\s*bit-trt-itm\s*$"));

        await ExpectCurrentAsync("trt-basic", 2);
        await Expect(Item("trt-basic", 1)).ToHaveClassAsync(HasClass("bit-trt-prv"));
        await ExpectCurrentAsync("trt-basic", 0);
        await Expect(Item("trt-basic", 0)).ToHaveClassAsync(HasClass("bit-trt-ent"));
        await Expect(Item("trt-basic", 2)).ToHaveClassAsync(HasClass("bit-trt-prv"));

        // Once its exit has played, the item that went out is hidden again, and the one that came in is at full opacity.
        await Expect(Item("trt-basic", 2)).ToHaveCSSAsync("visibility", "hidden");
        await Expect(Item("trt-basic", 0)).ToHaveCSSAsync("opacity", "1");
    }

    [TestMethod]
    public async Task Layout_TheRotatorIsAsWideAsItsWidestItem_AndTheTextAroundItNeverMoves()
    {
        await OpenAsync(Route);

        var widths = await Root("trt-basic").EvaluateAsync<double[]>(
            """
            e => [e.getBoundingClientRect().width, ...[...e.querySelectorAll(':scope > .bit-trt-itm')].map(i => {
              const r = document.createRange();
              r.selectNodeContents(i);
              return r.getBoundingClientRect().width;
            })]
            """);
        TestContext.WriteLine("root, items: " + string.Join(", ", widths.Select(w => w.ToString("0.##", CultureInfo.InvariantCulture))));
        Assert.AreEqual(widths.Skip(1).Max(), widths[0], 1, "the rotator is not as wide as its widest item");
        Assert.IsTrue(widths[1] < widths[3] - 5, "the items are not of different widths, so the test proves nothing");
        await Expect(Root("trt-basic")).ToHaveCSSAsync("display", "inline-grid");

        // The words after it stay where they are whichever item is shown, and on the line of the sentence.
        var after = Page.Locator("#trt-after");
        var positions = new List<(double X, double Y)>();
        foreach (var index in new[] { 0, 1, 2 })
        {
            await ExpectCurrentAsync("trt-basic", index);
            var box = await after.BoundingBoxAsync();
            positions.Add((box!.X, box.Y));
        }

        foreach (var (x, y) in positions)
        {
            Assert.AreEqual(positions[0].X, x, 0.5, "the text after the rotator moved as the item changed");
            Assert.AreEqual(positions[0].Y, y, 0.5, "the text after the rotator changed line as the item changed");
        }

        // The rotator lines up with the text around it: its baseline is the first item's.
        var rotator = await Root("trt-basic").BoundingBoxAsync();
        var sentence = await Page.Locator("#trt-sentence").BoundingBoxAsync();
        Assert.IsTrue(rotator!.Y >= sentence!.Y - 1 && rotator.Y + rotator.Height <= sentence.Y + sentence.Height + 1, "the rotator does not sit in its line");
    }

    [TestMethod]
    public async Task Interval_TurnsToTheNextItemOnceEveryInterval_AndRoundAgain()
    {
        await OpenAsync(Route);

        await RecordTurnsAsync("trt-timing");
        await Page.WaitForTimeoutAsync(3_400);
        var turns = await TurnsAsync("trt-timing");
        TestContext.WriteLine(string.Join(" | ", turns.Select(t => $"{t.Index}{(t.Entering ? "+" : "")} @{t.At:0}")));

        Assert.IsTrue(turns.Length >= 5, $"only {turns.Length - 1} turns in 3.4 s at a 600 ms interval");

        // In order, one item at a time, round again after the last, each coming in.
        for (var i = 1; i < turns.Length; i++)
        {
            Assert.AreEqual((turns[i - 1].Index + 1) % 4, turns[i].Index, $"turn {i} skipped an item");
            Assert.IsTrue(turns[i].Entering, $"the item of turn {i} did not come in");
        }

        Assert.IsTrue(turns.Any(t => t.Index == 0 && t.Entering), "the rotation did not go round to the first item again");

        var gaps = turns.Skip(2).Select((t, i) => t.At - turns[i + 1].At).OrderBy(g => g).ToArray();
        var median = gaps[gaps.Length / 2];
        Assert.IsTrue(median is >= 450 and <= 900, $"the median time between turns is {median:0} ms at a 600 ms interval");
    }

    // ---------- motion ----------

    [TestMethod]
    public async Task Motion_TheEntranceAndTheExit_PlayTheirKeyframes_OverTheThemesLongDurationAndEasing()
    {
        await OpenAsync(Route);
        await ExpectCurrentAsync("trt-motion-default", 1);

        var entering = Item("trt-motion-default", 1);
        var leaving = Item("trt-motion-default", 0);
        await Expect(entering).ToHaveCSSAsync("animation-name", "bit-trt-ent");
        await Expect(entering).ToHaveCSSAsync("animation-duration", "0.3s");
        await Expect(entering).ToHaveCSSAsync("animation-timing-function", "cubic-bezier(0.33, 0, 0.67, 1)");
        await Expect(entering).ToHaveCSSAsync("animation-fill-mode", "both");
        await Expect(leaving).ToHaveCSSAsync("animation-name", "bit-trt-ext");
        await Expect(leaving).ToHaveCSSAsync("animation-duration", "0.3s");

        // The item that is neither coming in nor going out does not move, and the first one shown never did.
        await Expect(Item("trt-motion-default", 2)).ToHaveCSSAsync("animation-name", "none");

        // The entrance starts transparent, half an em below its place, and ends where the item rests.
        var halfEm = await entering.EvaluateAsync<double>("e => parseFloat(getComputedStyle(e).fontSize) / 2");
        var start = await HoldAnimationAsync("trt-motion-default", 1, "bit-trt-ent", 0);
        Assert.IsNotNull(start, "the entrance is not an animation of the item");
        Assert.AreEqual("0", start[3]);
        Assert.AreEqual(FormattableString.Invariant($"0px {halfEm}px"), start[4]);
        var end = await HoldAnimationAsync("trt-motion-default", 1, "bit-trt-ent", 299.9);
        Assert.AreEqual(1, double.Parse(end![3], CultureInfo.InvariantCulture), 0.01);
    }

    [TestMethod]
    public async Task Motion_TheCssVariables_SetTheDurationTheEasingAndTheDistance()
    {
        await OpenAsync(Route);
        await ExpectCurrentAsync("trt-motion", 1);

        await Expect(Item("trt-motion", 1)).ToHaveCSSAsync("animation-duration", "1.2s");
        await Expect(Item("trt-motion", 1)).ToHaveCSSAsync("animation-timing-function", "linear");

        // The entrance comes up from 1em (the 20px of its paragraph) below, and the exit leaves to 1em above.
        var start = await HoldAnimationAsync("trt-motion", 1, "bit-trt-ent", 0);
        Assert.IsNotNull(start);
        Assert.AreEqual("1200", start[1]);
        Assert.AreEqual("0px 20px", start[4]);
        var halfway = await HoldAnimationAsync("trt-motion", 1, "bit-trt-ent", 600);
        Assert.AreEqual(0.5, double.Parse(halfway![3], CultureInfo.InvariantCulture), 0.02, "a linear entrance is not half way at half its duration");

        var exit = await HoldAnimationAsync("trt-motion", 0, "bit-trt-ext", 1199.9);
        Assert.IsNotNull(exit, "the exit is not an animation of the item that went out");
        var exitY = double.Parse(exit[4].Split(' ')[1].Replace("px", ""), CultureInfo.InvariantCulture);
        Assert.AreEqual(-20, exitY, 0.1);

        // A negative distance turns the move around: in from above.
        await ExpectCurrentAsync("trt-negative", 1);
        var negative = await HoldAnimationAsync("trt-negative", 1, "bit-trt-ent", 0);
        Assert.AreEqual("0px -10px", negative![4]);
    }

    [TestMethod]
    public async Task ReducedMotion_ShowsTheFirstItemAlone_AndHoldsTheRotationOnIt()
    {
        await OpenAsync(Route);

        // Rotating first, so the reduction has a rotation to take back.
        await ExpectCurrentAsync("trt-reduced", 1);
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });

        // At once, from the stylesheet: the first item alone, whichever one is current.
        await Expect(Item("trt-reduced", 0)).ToHaveCSSAsync("visibility", "visible");
        await Expect(Item("trt-reduced", 0)).ToHaveCSSAsync("opacity", "1");
        await Expect(Item("trt-reduced", 1)).ToHaveCSSAsync("visibility", "hidden");
        await Expect(Item("trt-reduced", 2)).ToHaveCSSAsync("visibility", "hidden");
        await Expect(Item("trt-reduced", 1)).ToHaveCSSAsync("animation-name", "none");

        // Within an interval the rotation is back on it, at rest, so its classes are on the item that is seen - and stay.
        await ExpectCurrentAsync("trt-reduced", 0, 3_000);
        await Expect(Item("trt-reduced", 0)).Not.ToHaveClassAsync(HasClass("bit-trt-ent"));
        await RecordTurnsAsync("trt-reduced");
        await Page.WaitForTimeoutAsync(1_600);
        Assert.AreEqual(1, (await TurnsAsync("trt-reduced")).Length, "the rotation moved on under reduced motion");
        await Expect(Item("trt-reduced", 0)).ToHaveCSSAsync("visibility", "visible");

        // Without the preference it rotates again.
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.NoPreference });
        await ExpectCurrentAsync("trt-reduced", 1, 3_000);
        await Expect(Item("trt-reduced", 1)).ToHaveCSSAsync("visibility", "visible");
        await Expect(Item("trt-reduced", 1)).ToHaveCSSAsync("animation-name", "bit-trt-ent");
    }

    [TestMethod]
    public async Task ReducedMotion_ForceAnimationOnTheRotatorOrAroundIt_KeepsItRotating_AndASwitchAroundItIsFollowed()
    {
        await OpenAsync(Route);
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });

        // On the rotator: every item comes in, at the theme's full pace.
        await Expect(Root("trt-forced")).ToHaveClassAsync(HasClass("bit-fam"));
        await ExpectCurrentAsync("trt-forced", 1, 3_000);
        await Expect(Item("trt-forced", 1)).ToHaveCSSAsync("visibility", "visible");
        await Expect(Item("trt-forced", 1)).ToHaveCSSAsync("animation-name", "bit-trt-ent");
        await Expect(Item("trt-forced", 1)).ToHaveCSSAsync("animation-duration", "0.3s");
        await Expect(Item("trt-forced", 0)).ToHaveCSSAsync("visibility", "hidden");
        await ExpectCurrentAsync("trt-forced", 2, 3_000);

        // Around it, switched on at runtime: the rotator, held on its first item until then, follows within an interval.
        await Expect(Root("trt-forced-ancestor")).Not.ToHaveClassAsync(HasClass("bit-fam"));
        await ExpectCurrentAsync("trt-forced-ancestor", 0);
        await Page.WaitForTimeoutAsync(700);
        await ExpectCurrentAsync("trt-forced-ancestor", 0);

        await Page.Locator("#trt-around-toggle").ClickAsync();
        await Expect(Page.Locator("#trt-around-state")).ToHaveTextAsync("Forced");
        await ExpectCurrentAsync("trt-forced-ancestor", 1, 3_000);
        await Expect(Item("trt-forced-ancestor", 1)).ToHaveCSSAsync("visibility", "visible");
        await Expect(Item("trt-forced-ancestor", 1)).ToHaveCSSAsync("animation-duration", "0.3s");

        // And switched off, it is back on the first item, at rest.
        await Page.Locator("#trt-around-toggle").ClickAsync();
        await Expect(Page.Locator("#trt-around-state")).ToHaveTextAsync("Not forced");
        await ExpectCurrentAsync("trt-forced-ancestor", 0, 3_000);
        await Expect(Item("trt-forced-ancestor", 0)).Not.ToHaveClassAsync(HasClass("bit-trt-ent"));
        await Expect(Item("trt-forced-ancestor", 0)).ToHaveCSSAsync("visibility", "visible");
    }

    // ---------- states ----------

    [TestMethod]
    public async Task Paused_HoldsTheItemShown_AndTheRotationCarriesOnAfterAWholeInterval()
    {
        await OpenAsync(Route);
        await ExpectCurrentAsync("trt-paused", 1);

        await Page.Locator("#trt-pause").CheckAsync();
        await Expect(Page.Locator("#trt-paused-state")).ToHaveTextAsync("Paused");
        var held = await CurrentAsync("trt-paused");
        await RecordTurnsAsync("trt-paused");
        await Page.WaitForTimeoutAsync(1_500);
        Assert.AreEqual(1, (await TurnsAsync("trt-paused")).Length, "a paused rotator moved on");
        Assert.AreEqual(held, await CurrentAsync("trt-paused"));

        // Resumed, it carries on from that item - after a whole interval, not the rest of the one it was paused in.
        await Page.Locator("#trt-paused-state").EvaluateAsync(
            "e => new MutationObserver(() => { if (e.textContent === 'Playing') window.__e2ePlaying ??= performance.now(); }).observe(e, { childList: true, characterData: true, subtree: true })");
        await Page.Locator("#trt-pause").UncheckAsync();
        await ExpectCurrentAsync("trt-paused", (held + 1) % 3, 3_000);
        var turns = await TurnsAsync("trt-paused");
        var resumedAfter = turns[1].At - await Page.EvaluateAsync<double>("() => window.__e2ePlaying");
        TestContext.WriteLine($"the first turn came {resumedAfter:0} ms after the resume");
        Assert.IsTrue(resumedAfter >= 380, $"the first turn after the resume came {resumedAfter:0} ms after it, less than the 500 ms interval");
        Assert.AreEqual((held + 1) % 3, turns[1].Index);
    }

    [TestMethod]
    public async Task Disabled_TheRotatorIsDimmed_SaysSo_AndHoldsItsItem()
    {
        await OpenAsync(Route);

        var root = Root("trt-dis");
        await Expect(root).ToHaveClassAsync(HasClass("bit-dis"));
        await Expect(root).ToHaveAttributeAsync("aria-disabled", "true");
        var opacity = double.Parse(await ComputedStyleAsync("#trt-dis", "opacity"), CultureInfo.InvariantCulture);
        Assert.IsTrue(opacity is > 0 and < 1, $"a disabled rotator is not dimmed (opacity {opacity})");
        await Expect(Root("trt-dis-var")).ToHaveCSSAsync("opacity", "0.25");
        await Expect(Root("trt-basic")).Not.ToHaveAttributeAsync("aria-disabled", new Regex(".*"));

        await RecordTurnsAsync("trt-dis");
        await Page.WaitForTimeoutAsync(1_300);
        Assert.AreEqual(1, (await TurnsAsync("trt-dis")).Length, "a disabled rotator moved on");
        await ExpectCurrentAsync("trt-dis", 0);
    }

    [TestMethod]
    public async Task Items_OneItemIsShownAtRestForGood_NoneRendersAnEmptyRoot_AndBlankOnesAreNotRead()
    {
        await OpenAsync(Route);

        await Expect(Items("trt-single")).ToHaveCountAsync(1);
        await RecordTurnsAsync("trt-single");
        await Page.WaitForTimeoutAsync(1_000);
        Assert.AreEqual(1, (await TurnsAsync("trt-single")).Length, "a single item was turned");
        await Expect(Item("trt-single", 0)).ToHaveClassAsync(HasClass("bit-trt-cur"));
        await Expect(Item("trt-single", 0)).Not.ToHaveClassAsync(HasClass("bit-trt-ent"));
        await Expect(ScreenReaderText("trt-single")).ToHaveTextAsync("only");

        await Expect(Items("trt-none")).ToHaveCountAsync(0);
        await Expect(ScreenReaderText("trt-none")).ToHaveCountAsync(0);
        Assert.AreEqual(0, (await Root("trt-none").BoundingBoxAsync())!.Width, 0.5, "a rotator with no items takes room");

        await Expect(Items("trt-blanks")).ToHaveCountAsync(3);
        await Expect(ScreenReaderText("trt-blanks")).ToHaveTextAsync("kept");
    }

    [TestMethod]
    public async Task Element_ATagIsRendered_ABlockTagIsLaidOutAsOne_AndANameThatIsNotATagFallsBackToASpan()
    {
        await OpenAsync(Route);

        Assert.AreEqual("H2", await Root("trt-h2").EvaluateAsync<string>("e => e.tagName"));
        await Expect(Root("trt-h2")).ToHaveClassAsync(HasClass("bit-trt-blk"));
        await Expect(Root("trt-h2")).ToHaveCSSAsync("display", "grid");
        Assert.AreNotEqual("0px", await ComputedStyleAsync("#trt-h2", "margin-top"), "a heading lost the spacing of its tag");
        await Expect(Root("trt-h2")).ToHaveRoleAsync(AriaRole.Heading);

        Assert.AreEqual("DIV", await Root("trt-div").EvaluateAsync<string>("e => e.tagName"));
        await Expect(Root("trt-div")).ToHaveCSSAsync("display", "grid");

        foreach (var id in new[] { "trt-invalid", "trt-blank" })
        {
            Assert.AreEqual("SPAN", await Root(id).EvaluateAsync<string>("e => e.tagName"), id);
            await Expect(Root(id)).Not.ToHaveClassAsync(HasClass("bit-trt-blk"));
            await Expect(Root(id)).ToHaveCSSAsync("display", "inline-grid");
            await Expect(Items(id)).ToHaveCountAsync(3);
        }

        // A void element holds no content at all.
        Assert.AreEqual("IMG", await Root("trt-void").EvaluateAsync<string>("e => e.tagName"));
        Assert.AreEqual(0, await Root("trt-void").EvaluateAsync<int>("e => e.childNodes.length"));
    }

    // ---------- accessibility ----------

    [TestMethod]
    public async Task Accessibility_TheItemsSeenAreHidden_AndEveryItemIsReadAsOneStableText()
    {
        await OpenAsync(Route);

        for (var i = 0; i < 3; i++)
        {
            await Expect(Item("trt-basic", i)).ToHaveAttributeAsync("aria-hidden", "true");
        }

        var text = ScreenReaderText("trt-basic");
        await Expect(text).ToHaveTextAsync("web, mobile, desktop");
        await Expect(text).Not.ToHaveAttributeAsync("aria-hidden", new Regex(".*"));
        await Expect(text).ToHaveCSSAsync("position", "absolute");
        await Expect(text).ToHaveCSSAsync("user-select", "none");
        var box = await text.BoundingBoxAsync();
        Assert.IsTrue(box is null || (box.Width <= 1 && box.Height <= 1), "the text for assistive technologies is visible");

        // What a screen reader is given for the sentence: every word, once, whichever item is on screen.
        var snapshot = await Page.Locator("#trt-sentence").AriaSnapshotAsync();
        TestContext.WriteLine(snapshot);
        StringAssert.Contains(snapshot, "web, mobile, desktop");
        Assert.IsFalse(Regex.IsMatch(snapshot, @"web\s*mobile|desktop\s*web"), $"the items seen are read too: {snapshot}");
        await ExpectCurrentAsync("trt-basic", 1);
        Assert.AreEqual(snapshot, await Page.Locator("#trt-sentence").AriaSnapshotAsync(), "what is read changed with the item shown");

        // What is selected and copied across the rotator is the item that is seen, not every item after it.
        var selected = await Page.Locator("#trt-sentence").EvaluateAsync<string>(
            "p => { const s = getSelection(); s.selectAllChildren(p); const t = s.toString(); s.removeAllRanges(); return t; }");
        TestContext.WriteLine($"selected: {selected}");
        Assert.IsFalse(selected.Contains("web, mobile", StringComparison.Ordinal), $"the text for assistive technologies is selected: {selected}");

        await Expect(Root("trt-aria")).ToHaveAttributeAsync("aria-label", "Supported platforms");
        await Expect(Root("trt-basic")).Not.ToHaveAttributeAsync("aria-label", new Regex(".*"));
    }

    [TestMethod]
    public async Task TabIndex_AFocusableRotator_DrawsTheFocusRingFromTheKeyboardOnly()
    {
        await OpenAsync(Route);

        await Expect(Root("trt-tab")).ToHaveAttributeAsync("tabindex", "0");
        await Root("trt-aria").EvaluateAsync("e => { e.tabIndex = -1; e.focus(); }");
        await Page.Keyboard.PressAsync("Tab");
        await Expect(Root("trt-tab")).ToBeFocusedAsync();
        Assert.AreNotEqual("none", await ComputedStyleAsync("#trt-tab", "box-shadow"), "the keyboard focus draws no ring");

        await Root("trt-tab-script").FocusAsync();
        await Expect(Root("trt-tab-script")).ToBeFocusedAsync();
        Assert.AreEqual("none", await ComputedStyleAsync("#trt-tab-script", "box-shadow"));

        // A rotator the page did not make focusable is not in the tab order.
        await Expect(Root("trt-basic")).Not.ToHaveAttributeAsync("tabindex", new Regex(".*"));
    }

    [TestMethod]
    public async Task Rtl_ExplicitOrInherited_TheRotatorReadsRightToLeft_AndStillTurns()
    {
        await OpenAsync(Route);

        await Expect(Root("trt-rtl")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Root("trt-rtl")).ToHaveCSSAsync("direction", "rtl");
        await Expect(ScreenReaderText("trt-rtl")).ToHaveTextAsync("وب, موبایل, دسکتاپ");
        await ExpectCurrentAsync("trt-rtl", 1);
        await Expect(Item("trt-rtl", 1)).ToHaveCSSAsync("visibility", "visible");

        await Expect(Root("trt-rtl-inherited")).Not.ToHaveAttributeAsync("dir", new Regex(".*"));
        await Expect(Root("trt-rtl-inherited")).ToHaveCSSAsync("direction", "rtl");

        // In a right-to-left line the words after the rotator are on its left.
        var rotator = await Root("trt-rtl-inherited").BoundingBoxAsync();
        var after = await Page.Locator("#trt-rtl-after").BoundingBoxAsync();
        Assert.IsTrue(after!.X + after.Width <= rotator!.X + 1, "right to left, the text after the rotator is not on its left");
    }

    // ---------- cascade and styling ----------

    [TestMethod]
    public async Task Cascading_BitParams_SetTheDefaults_PauseAWholeRegion_AndTheRotatorsOwnParametersWin()
    {
        await OpenAsync(Route);

        Assert.AreEqual("STRONG", await Root("trt-params").EvaluateAsync<string>("e => e.tagName"));
        Assert.AreEqual("SPAN", await Root("trt-params-own").EvaluateAsync<string>("e => e.tagName"));
        await ExpectCurrentAsync("trt-params", 1, 3_000);

        // One switch for the region holds every rotator in it but the one that says otherwise.
        await Page.Locator("#trt-pause-all").ClickAsync();
        await Expect(Page.Locator("#trt-pause-all-state")).ToHaveTextAsync("Region paused");
        await RecordTurnsAsync("trt-params");
        await RecordTurnsAsync("trt-params-own-paused");
        await Page.WaitForTimeoutAsync(1_300);
        Assert.AreEqual(1, (await TurnsAsync("trt-params")).Length, "a rotator of a paused region moved on");
        Assert.IsTrue((await TurnsAsync("trt-params-own-paused")).Length >= 2, "the rotator with its own Paused=false was paused by the region");

        await Page.Locator("#trt-pause-all").ClickAsync();
        await Expect(Page.Locator("#trt-pause-all-state")).ToHaveTextAsync("Region playing");
        var held = await CurrentAsync("trt-params");
        await ExpectCurrentAsync("trt-params", (held + 1) % 3, 3_000);
    }

    [TestMethod]
    public async Task StylesAndClasses_ReachTheRootTheItemsAndTheCurrentItem_WhichFollowsTheRotation()
    {
        await OpenAsync(Route);

        var root = Root("trt-style");
        await Expect(root).ToHaveClassAsync(HasClass("trt-custom-class"));
        await Expect(root).ToHaveClassAsync(HasClass("trt-custom-root"));
        await Expect(root).ToHaveCSSAsync("color", "rgb(1, 2, 3)");
        await Expect(root).ToHaveCSSAsync("padding-top", "2px");

        for (var i = 0; i < 3; i++)
        {
            await Expect(Item("trt-style", i)).ToHaveClassAsync(HasClass("trt-custom-item"));
            await Expect(Item("trt-style", i)).ToHaveCSSAsync("letter-spacing", "2px");
        }

        await Expect(Item("trt-style", 0)).ToHaveClassAsync(HasClass("trt-custom-current"));
        await Expect(Item("trt-style", 0)).ToHaveCSSAsync("font-weight", "700");

        await ExpectCurrentAsync("trt-style", 1);
        await Expect(Item("trt-style", 1)).ToHaveClassAsync(HasClass("trt-custom-current"));
        await Expect(Item("trt-style", 1)).ToHaveCSSAsync("font-weight", "700");
        await Expect(Item("trt-style", 0)).Not.ToHaveClassAsync(HasClass("trt-custom-current"));
        await Expect(Item("trt-style", 0)).Not.ToHaveCSSAsync("font-weight", "700");
    }

    [TestMethod]
    public async Task HtmlAttributes_Splatted_AreMergedWithTheRotatorsOwn()
    {
        await OpenAsync(Route);

        var root = Root("trt-splatted");
        await Expect(root).ToHaveCountAsync(1);
        await Expect(root).ToHaveClassAsync(HasClass("bit-trt"));
        await Expect(root).ToHaveClassAsync(HasClass("from-class"));
        await Expect(root).ToHaveClassAsync(HasClass("from-attrs"));
        await Expect(root).ToHaveCSSAsync("color", "rgb(9, 8, 7)");
        await Expect(root).ToHaveCSSAsync("letter-spacing", "3px");
        await Expect(root).ToHaveAttributeAsync("data-test", "splatted");
        await Expect(root).ToHaveAttributeAsync("title", "A title");
    }

    // ---------- lifecycle ----------

    [TestMethod]
    public async Task Prerender_ThePagesHtml_ShowsTheFirstItemAtRest_AndNothingTurnsBeforeItIsInteractive()
    {
        var response = await Page.APIRequest.GetAsync($"{BaseUrl}{Route}");
        Assert.IsTrue(response.Ok);
        var html = await response.TextAsync();

        StringAssert.Matches(html, new Regex(@"<span id=""trt-basic""[^>]*class=""bit-trt""[^>]*>"));
        StringAssert.Contains(html, "<span class=\"bit-trt-itm bit-trt-cur\" aria-hidden=\"true\">web</span>");
        StringAssert.Contains(html, "<span class=\"bit-trt-itm\" aria-hidden=\"true\">mobile</span>");
        StringAssert.Contains(html, "<span class=\"bit-trt-srt\">web, mobile, desktop</span>");
        Assert.IsFalse(html.Contains("bit-trt-ent", StringComparison.Ordinal), "a prerendered item is played in");
        StringAssert.Contains(html, "<span id=\"status\">Loading</span>");

        // With the scripts held back the page stays prerendered: the first item is shown, and stays.
        await Page.RouteAsync("**/_framework/blazor.web.js", route => route.FulfillAsync(new() { Status = 200, ContentType = "text/javascript", Body = "" }));
        await OpenAsync(Route, status: "Loading");
        await Expect(Item("trt-timing", 0)).ToHaveCSSAsync("visibility", "visible");
        await RecordTurnsAsync("trt-timing");
        await Page.WaitForTimeoutAsync(1_500);
        Assert.AreEqual(1, (await TurnsAsync("trt-timing")).Length, "a prerendered rotator turned");
        await Expect(Item("trt-timing", 1)).ToHaveCSSAsync("visibility", "hidden");
    }

    [TestMethod]
    public async Task Items_ChangedAtRuntime_StartOverFromTheFirstAtRest_AndEqualItemsDoNot()
    {
        await OpenAsync(Route);

        await ExpectCurrentAsync("trt-rerender", 1);

        // Equal items handed in again: the rotation goes on where it was, and is never taken back to rest on the first.
        await RecordTurnsAsync("trt-rerender");
        await Page.Locator("#trt-rerender-same").ClickAsync();
        await Page.WaitForTimeoutAsync(1_600);
        var turns = await TurnsAsync("trt-rerender");
        TestContext.WriteLine(string.Join(" | ", turns.Select(t => $"{t.Index}{(t.Entering ? "+" : "")}")));
        Assert.IsTrue(turns.Skip(1).All(t => t.Entering), "equal items started the rotation over");
        Assert.IsTrue(turns.Length >= 2, "the rotation stopped after equal items were handed in");

        // New items: the rotation starts over from the first of them, at rest, and gives it a whole new interval.
        await Page.Locator("#trt-rerender-items").ClickAsync();
        await Expect(Page.Locator("#trt-rerender-state")).ToHaveTextAsync("alpha beta");
        await Expect(Items("trt-rerender")).ToHaveTextAsync(["alpha", "beta"]);
        await ExpectCurrentAsync("trt-rerender", 0);
        await Expect(Item("trt-rerender", 0)).Not.ToHaveClassAsync(HasClass("bit-trt-ent"));
        await Expect(ScreenReaderText("trt-rerender")).ToHaveTextAsync("alpha, beta");
        await Page.WaitForTimeoutAsync(1_000);
        await ExpectCurrentAsync("trt-rerender", 0);
        await ExpectCurrentAsync("trt-rerender", 1, 4_000);
    }

    [TestMethod]
    public async Task Unmount_TheRotator_StopsItsTimer_AndLeavesNoErrorBehind()
    {
        await OpenAsync(Route);

        await ExpectCurrentAsync("trt-mounted", 1);
        await Page.Locator("#trt-unmount").ClickAsync();
        await Expect(Page.Locator("#trt-mounted-state")).ToHaveTextAsync("Unmounted");
        await Expect(Root("trt-mounted")).ToHaveCountAsync(0);

        // Several intervals with nothing to turn.
        await Page.WaitForTimeoutAsync(1_200);

        await Page.Locator("#trt-unmount").ClickAsync();
        await ExpectCurrentAsync("trt-mounted", 0);
        await Expect(Item("trt-mounted", 0)).Not.ToHaveClassAsync(HasClass("bit-trt-ent"));
        await ExpectCurrentAsync("trt-mounted", 1, 3_000);

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }

    [TestMethod]
    [DataRow("basic")]
    [DataRow("timing")]
    [DataRow("motion")]
    [DataRow("reduced")]
    [DataRow("paused")]
    [DataRow("disabled")]
    [DataRow("items")]
    [DataRow("element")]
    [DataRow("a11y")]
    [DataRow("rtl")]
    [DataRow("params")]
    [DataRow("style")]
    [DataRow("rerender")]
    [DataRow("lifecycle")]
    public async Task Axe_EachSection_HasNoWcagAOrAAViolation(string section)
    {
        await OpenAsync(Route);
        // The page's rotators turn every few hundred milliseconds, each turn a fade in and out that axe would read
        // half-painted, and that no wait for the animations to end outlasts. Timed at 0s through their public variable,
        // every turn is made at once, so whichever item axe reads is painted at rest.
        await Page.AddStyleTagAsync(new() { Content = ".bit-trt { --bit-TextRotator-duration: 0s; }" });

        await AssertNoAxeViolationsAsync($"#{section}");
    }
}
