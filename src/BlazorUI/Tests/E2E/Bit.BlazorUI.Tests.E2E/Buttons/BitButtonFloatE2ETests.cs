namespace Bit.BlazorUI.Tests.E2E.Buttons;

/// <summary>
/// The end-to-end tests of the floating BitButton against /e2e/button/float, a page of its own since a floating
/// button sits over whatever is under it: Float pinned to the viewport at every FloatPosition, FloatOffset as a
/// length and as a bare number, FloatAbsolute pinned inside its container, the elevation, and Draggable - the pointer
/// drag and the click it swallows, a drag the browser cancels, a second pointer left out of the drag, the arrow keys and their coarser Shift step, the clamping to the box the button is
/// positioned in, the move and the touch-action kept through a change of the button's own class, style, id and element,
/// through a smaller viewport and while dragging is off, the transform and margin the app gives the button, the reset
/// when the anchor or the box changes, turning dragging and floating off at runtime, and unmounting.
/// </summary>
[TestClass]
[E2ERetry]
public class BitButtonFloatE2ETests : E2ETestBase
{
    private const double Tolerance = 1.5;

    private ILocator FloatBtn => Page.Locator("#float-btn");

    private Task<double> ViewportWidth() => Page.EvaluateAsync<double>("() => document.documentElement.clientWidth");

    private Task<double> ViewportHeight() => Page.EvaluateAsync<double>("() => document.documentElement.clientHeight");

    // a round trip through the circuit, after which every event sent before it has been handled
    private async Task PingAsync()
    {
        var pings = int.Parse(await Page.Locator("#pings").TextContentAsync() ?? "0");
        await Page.Locator("#btn-ping").ClickAsync();
        await Expect(Page.Locator("#pings")).ToHaveTextAsync((pings + 1).ToString());
    }

    [TestMethod]
    [DataRow("TopLeft", "tlf")]
    [DataRow("TopCenter", "tcr")]
    [DataRow("TopRight", "trg")]
    [DataRow("TopStart", "tst")]
    [DataRow("TopEnd", "ten")]
    [DataRow("CenterLeft", "clf")]
    [DataRow("Center", "ctr")]
    [DataRow("CenterRight", "crg")]
    [DataRow("CenterStart", "cst")]
    [DataRow("CenterEnd", "cen")]
    [DataRow("BottomLeft", "blf")]
    [DataRow("BottomCenter", "bcr")]
    [DataRow("BottomRight", "brg")]
    [DataRow("BottomStart", "bst")]
    [DataRow("BottomEnd", "ben")]
    public async Task FloatPosition_EachValue_PinsTheButtonToThatAnchorOfTheViewport(string position, string suffix)
    {
        await OpenAsync("/e2e/button/float");

        await Page.Locator("#float-position").SelectOptionAsync(position);

        await Expect(FloatBtn).ToHaveClassAsync(HasClass($"bit-btn-{suffix}"));
        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-ffx"));
        await Expect(FloatBtn).ToHaveCSSAsync("position", "fixed");
        await NextFramesAsync();

        var box = await FloatBtn.BoxAsync();
        var width = await ViewportWidth();
        var height = await ViewportHeight();
        const double offset = 16;

        var vertical = position.StartsWith("Top") ? "top" : position.StartsWith("Bottom") ? "bottom" : "center";
        var horizontal = position.EndsWith("Left") || position.EndsWith("Start") ? "left"
                       : position.EndsWith("Right") || position.EndsWith("End") ? "right"
                       : "center";

        switch (vertical)
        {
            case "top": ButtonsE2EHelpers.AreClose(offset, box.Y, Tolerance, "top"); break;
            case "bottom": ButtonsE2EHelpers.AreClose(height - offset, box.Y + box.Height, Tolerance, "bottom"); break;
            default: ButtonsE2EHelpers.AreClose(height / 2, box.Y + box.Height / 2, Tolerance, "vertical center"); break;
        }

        switch (horizontal)
        {
            case "left": ButtonsE2EHelpers.AreClose(offset, box.X, Tolerance, "left"); break;
            case "right": ButtonsE2EHelpers.AreClose(width - offset, box.X + box.Width, Tolerance, "right"); break;
            default: ButtonsE2EHelpers.AreClose(width / 2, box.X + box.Width / 2, Tolerance, "horizontal center"); break;
        }
    }

    [TestMethod]
    public async Task FloatOffset_AsANumberOrALength_SetsTheDistanceFromTheAnchor()
    {
        await OpenAsync("/e2e/button/float");

        var width = await ViewportWidth();

        await Page.Locator("#float-offset").FillAsync("40");
        await Expect(FloatBtn).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("--bit-Button-float-offset:\\s*40px"));
        await NextFramesAsync();
        ButtonsE2EHelpers.AreClose(width - 40, (await FloatBtn.BoxAsync()).X + (await FloatBtn.BoxAsync()).Width, Tolerance, "a bare number is read as pixels");

        await Page.Locator("#float-offset").FillAsync("5rem");
        await Expect(FloatBtn).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("--bit-Button-float-offset:\\s*5rem"));
        await NextFramesAsync();
        var rem = await Page.ResolvePxAsync("5rem");
        ButtonsE2EHelpers.AreClose(width - rem, (await FloatBtn.BoxAsync()).X + (await FloatBtn.BoxAsync()).Width, Tolerance, "a CSS length is used as it is");

        await Page.Locator("#float-offset").FillAsync("");
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("float-offset"));
        await NextFramesAsync();
        var spacing = await Page.ResolvePxAsync("calc(var(--bit-spa-scaling-factor) * 2)");
        ButtonsE2EHelpers.AreClose(width - spacing, (await FloatBtn.BoxAsync()).X + (await FloatBtn.BoxAsync()).Width, Tolerance, "no offset falls back to the default spacing");
    }

    [TestMethod]
    public async Task Float_IsRaisedOffTheContentWithTheFloatShadow()
    {
        await OpenAsync("/e2e/button/float");

        Assert.AreNotEqual("none", await FloatBtn.StyleAsync("box-shadow"));
        Assert.AreNotEqual("auto", await FloatBtn.StyleAsync("z-index"));

        await Page.Locator("#btn-toggle-float").ClickAsync();
        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-ffx"));
        // Back in the flow: the position of every button, which holds its visually hidden label (.bit-btn-srl).
        await Expect(FloatBtn).ToHaveCSSAsync("position", "relative");
        await Expect(FloatBtn).ToHaveCSSAsync("box-shadow", "none");
    }

    [TestMethod]
    public async Task FloatAbsolute_InAContainer_PinsTheButtonInsideItAtItsPositionAndOffset()
    {
        await OpenAsync("/e2e/button/float");

        var button = Page.Locator("#float-abs-btn");
        var container = Page.Locator("#float-container");

        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-fab"));
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-brg"));
        await Expect(button).ToHaveCSSAsync("position", "absolute");

        // the container has a 1px border, and an absolutely positioned box is placed inside its padding box
        var box = await button.BoxAsync();
        var outer = await container.BoxAsync();
        ButtonsE2EHelpers.AreClose(outer.X + outer.Width - 1 - 10, box.X + box.Width, Tolerance, "right");
        ButtonsE2EHelpers.AreClose(outer.Y + outer.Height - 1 - 10, box.Y + box.Height, Tolerance, "bottom");

        await Page.Locator("#btn-abs-topleft").ClickAsync();
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-tlf"));
        await NextFramesAsync();
        box = await button.BoxAsync();
        ButtonsE2EHelpers.AreClose(outer.X + 1 + 10, box.X, Tolerance, "left");
        ButtonsE2EHelpers.AreClose(outer.Y + 1 + 10, box.Y, Tolerance, "top");

        await Page.Locator("#btn-abs-offset").ClickAsync();
        await Expect(button).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("--bit-Button-float-offset:\\s*30px"));
        await NextFramesAsync();
        box = await button.BoxAsync();
        ButtonsE2EHelpers.AreClose(outer.X + 1 + 30, box.X, Tolerance, "left after the new offset");

        await button.ClickAsync();
        await Expect(Page.Locator("#float-abs-clicks")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task Draggable_WhenFloating_SaysSoWithTheCursorAndTheKeyShortcuts()
    {
        await OpenAsync("/e2e/button/float");

        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-drg"));
        await Expect(FloatBtn).ToHaveCSSAsync("cursor", "grab");
        await Expect(FloatBtn).ToHaveAttributeAsync("aria-keyshortcuts", "ArrowUp ArrowDown ArrowLeft ArrowRight");
        await Expect(FloatBtn).ToHaveAccessibleNameAsync("Add");

        await FloatBtn.ClickAsync();
        await Expect(Page.Locator("#float-clicks")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task Draggable_DraggedByThePointer_MovesWithItAndSwallowsTheClickThatEndsTheDrag()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        var x = before.X + before.Width / 2;
        var y = before.Y + before.Height / 2;

        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(x - 120, y - 90, new() { Steps = 12 });
        await Page.Mouse.UpAsync();

        var after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(before.X - 120, after.X, Tolerance, "dragged left");
        ButtonsE2EHelpers.AreClose(before.Y - 90, after.Y, Tolerance, "dragged up");
        await Expect(FloatBtn).ToHaveCSSAsync("cursor", "grab");

        await PingAsync();
        await Expect(Page.Locator("#float-clicks")).ToHaveTextAsync("0");

        await FloatBtn.ClickAsync();
        await Expect(Page.Locator("#float-clicks")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task Draggable_PointerCancelledMidDrag_EndsTheDrag()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        var x = before.X + before.Width / 2;
        var y = before.Y + before.Height / 2;

        // A drag the browser takes away: pointerdown and the moves, then a pointercancel and no pointerup. The script
        // ends the drag itself and tells .NET nothing - a drag is no round trip at all - so every call of a .NET
        // reference (each is a DotNet.DotNetObject) is followed here to check none is made.
        var dragCalls = await Page.EvaluateAsync<int>(@"async ([x, y]) => {
            const button = document.querySelector('#float-btn');
            const fire = (target, type, px, py) => target.dispatchEvent(new PointerEvent(type,
                { pointerId: 3, pointerType: 'touch', isPrimary: true, clientX: px, clientY: py, buttons: type === 'pointercancel' ? 0 : 1, bubbles: true, cancelable: type !== 'pointercancel', composed: true }));
            const frame = () => new Promise(resolve => setTimeout(resolve, 16));

            const proto = DotNet.DotNetObject.prototype;
            const invoke = proto.invokeMethodAsync;
            const dragCalls = [];
            proto.invokeMethodAsync = function (method, ...args) {
                if (method.startsWith('OnDrag')) dragCalls.push(method);
                return invoke.call(this, method, ...args);
            };
            try {
                fire(button, 'pointerdown', x, y);
                await frame();
                for (let i = 1; i <= 12; i++) {
                    fire(document, 'pointermove', x - 10 * i, y - 7.5 * i);
                    await frame();
                }

                fire(document, 'pointercancel', x - 120, y - 90);
            } finally {
                proto.invokeMethodAsync = invoke;
            }

            return dragCalls.length;
        }", new object[] { (double)x, (double)y }); // the box is in floats, which the argument serializer does not carry

        Assert.AreEqual(0, dragCalls, "a drag, cancelled or not, makes no call into .NET");

        var dragged = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(before.X - 120, dragged.X, Tolerance, "dragged left before the cancel");
        ButtonsE2EHelpers.AreClose(before.Y - 90, dragged.Y, Tolerance, "dragged up before the cancel");

        // The drag is over: a pointer merely moving over the page afterwards no longer carries the button along.
        await Page.Mouse.MoveAsync(x - 200, y - 150, new() { Steps = 8 });
        await NextFramesAsync();
        var after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(dragged.X, after.X, Tolerance, "left where the cancelled drag put it");
        ButtonsE2EHelpers.AreClose(dragged.Y, after.Y, Tolerance, "left where the cancelled drag put it");
        await Expect(FloatBtn).ToHaveCSSAsync("cursor", "grab");

        // ...and a cancelled pointer makes no click, so nothing is swallowed: the next click is a click.
        await FloatBtn.ClickAsync();
        await Expect(Page.Locator("#float-clicks")).ToHaveTextAsync("1");
    }

    [TestMethod]
    public async Task Draggable_ASecondPointer_NeitherMovesTheButtonNorEndsTheDrag()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        var x = before.X + before.Width / 2;
        var y = before.Y + before.Height / 2;

        // Two fingers on the button: the first drags it to the left, the second lands on it, moves up and lifts while
        // the first is still down, and the first then drags it on to the left before it lifts.
        await Page.EvaluateAsync(@"async ([x, y]) => {
            const button = document.querySelector('#float-btn');
            const fire = (target, type, id, px, py) => target.dispatchEvent(new PointerEvent(type,
                { pointerId: id, pointerType: 'touch', isPrimary: id === 3, clientX: px, clientY: py, buttons: type === 'pointerup' ? 0 : 1, bubbles: true, cancelable: true, composed: true }));
            const frame = () => new Promise(resolve => setTimeout(resolve, 16));

            fire(button, 'pointerdown', 3, x, y);
            await frame();
            for (let i = 1; i <= 6; i++) {
                fire(document, 'pointermove', 3, x - 10 * i, y);
                await frame();
            }

            fire(button, 'pointerdown', 4, x - 60, y);
            await frame();
            for (let i = 1; i <= 6; i++) {
                fire(document, 'pointermove', 4, x - 60, y - 15 * i);
                await frame();
            }
            fire(document, 'pointerup', 4, x - 60, y - 90);
            await frame();

            for (let i = 7; i <= 12; i++) {
                fire(document, 'pointermove', 3, x - 10 * i, y);
                await frame();
            }
            fire(document, 'pointerup', 3, x - 120, y);
        }", new object[] { (double)x, (double)y }); // the box is in floats, which the argument serializer does not carry

        var after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(before.X - 120, after.X, Tolerance, "carried by the first finger all the way");
        ButtonsE2EHelpers.AreClose(before.Y, after.Y, Tolerance, "not carried by the second finger");
    }

    [TestMethod]
    public async Task Draggable_WithTheArrowKeys_MovesByAStepAndShiftMovesByACoarserOne()
    {
        await OpenAsync("/e2e/button/float");

        await Page.Locator("#float-position").SelectOptionAsync("Center");
        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-ctr"));
        await NextFramesAsync();

        await FloatBtn.FocusAsync();
        var start = await FloatBtn.BoxAsync();

        await Page.Keyboard.PressAsync("ArrowLeft");
        ButtonsE2EHelpers.AreClose(start.X - 8, (await FloatBtn.BoxAsync()).X, Tolerance, "ArrowLeft");

        await Page.Keyboard.PressAsync("ArrowUp");
        ButtonsE2EHelpers.AreClose(start.Y - 8, (await FloatBtn.BoxAsync()).Y, Tolerance, "ArrowUp");

        await Page.Keyboard.PressAsync("Shift+ArrowRight");
        ButtonsE2EHelpers.AreClose(start.X - 8 + 24, (await FloatBtn.BoxAsync()).X, Tolerance, "Shift+ArrowRight");

        await Page.Keyboard.PressAsync("Shift+ArrowDown");
        ButtonsE2EHelpers.AreClose(start.Y - 8 + 24, (await FloatBtn.BoxAsync()).Y, Tolerance, "Shift+ArrowDown");

        await Page.Keyboard.PressAsync("Control+ArrowDown");
        ButtonsE2EHelpers.AreClose(start.Y - 8 + 24, (await FloatBtn.BoxAsync()).Y, Tolerance, "a modified arrow does not move it");

        await Expect(FloatBtn).ToBeFocusedAsync();
        await PingAsync();
        await Expect(Page.Locator("#float-clicks")).ToHaveTextAsync("0");
    }

    [TestMethod]
    public async Task Draggable_MovedPastAnEdge_IsKeptInsideTheViewport()
    {
        await OpenAsync("/e2e/button/float");

        var width = await ViewportWidth();
        var height = await ViewportHeight();

        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("Shift+ArrowRight");
        await Page.Keyboard.PressAsync("Shift+ArrowDown");

        var box = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(width, box.X + box.Width, Tolerance, "clamped to the right edge");
        ButtonsE2EHelpers.AreClose(height, box.Y + box.Height, Tolerance, "clamped to the bottom edge");

        var x = box.X + box.Width / 2;
        var y = box.Y + box.Height / 2;
        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync();
        // the pointer stays inside the viewport (an engine dispatches nothing past its edge); its corner is far
        // enough for the button to be carried past the top-left edge it is clamped to
        await Page.Mouse.MoveAsync(1, 1, new() { Steps = 10 });
        await Page.Mouse.UpAsync();

        box = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(0, box.X, Tolerance, "clamped to the left edge");
        ButtonsE2EHelpers.AreClose(0, box.Y, Tolerance, "clamped to the top edge");
    }

    [TestMethod]
    public async Task Draggable_AfterAMove_SettingTheAnchorAgainDropsTheMove()
    {
        await OpenAsync("/e2e/button/float");

        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("Shift+ArrowLeft");
        await Page.Keyboard.PressAsync("Shift+ArrowUp");
        await Expect(FloatBtn).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("left:"));

        await Page.Locator("#float-position").SelectOptionAsync("TopLeft");

        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-tlf"));
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("left:"));
        await NextFramesAsync();
        var box = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(16, box.X, Tolerance, "back at the new anchor's left");
        ButtonsE2EHelpers.AreClose(16, box.Y, Tolerance, "back at the new anchor's top");

        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowRight");
        await Expect(FloatBtn).ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("left:"));
        await Page.Locator("#float-offset").FillAsync("30");
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("left:"));
        await NextFramesAsync();
        ButtonsE2EHelpers.AreClose(30, (await FloatBtn.BoxAsync()).X, Tolerance, "a new offset drops the move too");
    }

    // The browser takes a touch for a scroll wherever touch-action lets it, which would end the drag as it starts. It is
    // read off the icon too: that is what the finger lands on, and a touch answers to the element under it as well.
    [TestMethod]
    public async Task Draggable_WhenItsClassChanges_StillKeepsTheTouchFromTheBrowser()
    {
        await OpenAsync("/e2e/button/float");

        var icon = FloatBtn.Locator(".bit-btn-icn");
        await Expect(FloatBtn).ToHaveCSSAsync("touch-action", "none");
        await Expect(icon).ToHaveCSSAsync("touch-action", "none");

        await Page.Locator("#btn-toggle-class").ClickAsync();
        await Expect(FloatBtn).ToHaveClassAsync(HasClass("e2e-marked"));
        await Expect(FloatBtn).ToHaveCSSAsync("touch-action", "none");
        await Expect(icon).ToHaveCSSAsync("touch-action", "none");

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-drg"));
        await Expect(FloatBtn).ToHaveCSSAsync("touch-action", "auto");
    }

    [TestMethod]
    public async Task Draggable_AfterAMove_ChangingItsStyleKeepsTheMove()
    {
        await OpenAsync("/e2e/button/float");

        var styled = new System.Text.RegularExpressions.Regex("--e2e-styled:\\s*1");

        var before = await FloatBtn.BoxAsync();
        var x = before.X + before.Width / 2;
        var y = before.Y + before.Height / 2;

        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(x - 120, y - 90, new() { Steps = 12 });
        await Page.Mouse.UpAsync();

        // The style attribute set to a new value...
        await Page.Locator("#btn-toggle-style").ClickAsync();
        await Expect(FloatBtn).ToHaveAttributeAsync("style", styled);
        await NextFramesAsync();
        var after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(before.X - 120, after.X, Tolerance, "x kept as the style is set");
        ButtonsE2EHelpers.AreClose(before.Y - 90, after.Y, Tolerance, "y kept as the style is set");

        // ...and back again, after a move made by the keys on top of the restored one.
        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await Page.Locator("#btn-toggle-style").ClickAsync();
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", styled);
        await NextFramesAsync();
        after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(before.X - 128, after.X, Tolerance, "x kept as the style is taken away");
        ButtonsE2EHelpers.AreClose(before.Y - 90, after.Y, Tolerance, "y kept as the style is taken away");

        // A move the anchor dropped stays dropped: a later style change does not bring it back.
        await Page.Locator("#float-position").SelectOptionAsync("TopLeft");
        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-tlf"));
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", new System.Text.RegularExpressions.Regex("left:"));
        await Page.Locator("#btn-toggle-style").ClickAsync();
        await Expect(FloatBtn).ToHaveAttributeAsync("style", styled);
        await NextFramesAsync();
        after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(16, after.X, Tolerance, "at the new anchor's left");
        ButtonsE2EHelpers.AreClose(16, after.Y, Tolerance, "at the new anchor's top");
    }

    private static readonly System.Text.RegularExpressions.Regex Moved = new("left:");

    private async Task DragAsync(ILocator button, float dx, float dy, MouseButton pressed = MouseButton.Left, int steps = 12)
    {
        var box = await button.BoxAsync();
        var x = (float)(box.X + box.Width / 2);
        var y = (float)(box.Y + box.Height / 2);

        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync(new() { Button = pressed });
        await Page.Mouse.MoveAsync(x + dx, y + dy, new() { Steps = steps });
        await Page.Mouse.UpAsync(new() { Button = pressed });
    }

    private static async Task ExpectAtAsync(ILocator button, double x, double y, string what)
    {
        var box = await button.BoxAsync();
        ButtonsE2EHelpers.AreClose(x, box.X, Tolerance, $"x: {what}");
        ButtonsE2EHelpers.AreClose(y, box.Y, Tolerance, $"y: {what}");
    }

    [TestMethod]
    public async Task Draggable_TurnedOffAfterAMove_KeepsTheMoveUntilTheAnchorChanges()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -120, -90);

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-drg"));
        await PingAsync();
        await Page.Locator("#btn-toggle-style").ClickAsync();
        await PingAsync();
        await ExpectAtAsync(FloatBtn, before.X - 120, before.Y - 90, "kept through a new style while locked");

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await PingAsync();
        await Page.Locator("#btn-toggle-style").ClickAsync();
        await PingAsync();
        await ExpectAtAsync(FloatBtn, before.X - 120, before.Y - 90, "kept once it is draggable again");

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await PingAsync();
        await Page.Locator("#float-position").SelectOptionAsync("TopLeft");
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, 16, 16, "a new anchor drops the move of a locked button");
    }

    [TestMethod]
    public async Task Draggable_InASmallerViewport_StaysInsideItAndGoesBackWithIt()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -40, -30);

        await Page.SetViewportSizeAsync(800, 500);
        await Page.Locator("#btn-toggle-style").ClickAsync();
        await PingAsync();
        var box = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(await ViewportWidth(), box.X + box.Width, Tolerance, "at the right edge");
        ButtonsE2EHelpers.AreClose(await ViewportHeight(), box.Y + box.Height, Tolerance, "at the bottom edge");

        await Page.SetViewportSizeAsync(1280, 720);
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, before.X - 40, before.Y - 30, "back where it was dragged");
    }

    [TestMethod]
    public async Task Draggable_WhenItsIdChanges_IsStillMovedAndResetAsOneButton()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -120, -90);

        await Page.Locator("#btn-toggle-id").ClickAsync();
        var renamed = Page.Locator("#float-btn-renamed");
        await Expect(renamed).ToBeVisibleAsync();

        // Off and on again under the new id, then a key: one step, and a page that still answers.
        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await PingAsync();
        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await PingAsync();
        await renamed.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await ExpectAtAsync(renamed, before.X - 128, before.Y - 90, "moved by a single step");

        await Page.Locator("#float-position").SelectOptionAsync("TopLeft");
        await Expect(renamed).Not.ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        await ExpectAtAsync(renamed, 16, 16, "at the new anchor");
    }

    [TestMethod]
    public async Task Draggable_GivenAnHref_KeepsTheMoveAndIsStillDragged()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -120, -90);

        await Page.Locator("#btn-toggle-href").ClickAsync();
        await Expect(Page.Locator("a#float-btn")).ToBeVisibleAsync();
        await Expect(FloatBtn).ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, before.X - 120, before.Y - 90, "taken over by the link");

        // In short steps, which is what starts the browser's own drag of a link.
        await DragAsync(FloatBtn, -60, -45, steps: 30);
        await ExpectAtAsync(FloatBtn, before.X - 180, before.Y - 135, "the link is dragged all the way");
        Assert.IsFalse(Page.Url.Contains("#float-link"), "the click of the drop does not navigate");
    }

    [TestMethod]
    public async Task Draggable_GivenAnHrefWhileTurnedOff_KeepsTheMoveUntilTheAnchorChanges()
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -120, -90);

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await PingAsync();
        await Page.Locator("#btn-toggle-href").ClickAsync();
        await Expect(Page.Locator("a#float-btn")).ToBeVisibleAsync();
        await Expect(FloatBtn).ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, before.X - 120, before.Y - 90, "taken over by the link of a locked button");

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await PingAsync();
        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        await ExpectAtAsync(FloatBtn, before.X - 128, before.Y - 90, "moved on from there once it is draggable again");

        await Page.Locator("#float-position").SelectOptionAsync("TopLeft");
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, 16, 16, "at the new anchor");
    }

    [TestMethod]
    public async Task Draggable_AcrossAnIframe_IsCarriedAllTheWayAndLetGoOf()
    {
        await OpenAsync("/e2e/button/float");

        await Page.EvaluateAsync(@"() => new Promise(resolve => {
            const frame = document.createElement('iframe');
            frame.srcdoc = 'An embedded map';
            frame.style.cssText = 'position:fixed;left:100px;top:60px;width:900px;height:600px;border:0';
            frame.onload = () => resolve();
            document.body.appendChild(frame);
        })");

        var before = await FloatBtn.BoxAsync();
        // In long steps, so that the pointer is over the frame before the button has caught up with it.
        await DragAsync(FloatBtn, -560, -220, steps: 14);
        await ExpectAtAsync(FloatBtn, before.X - 560, before.Y - 220, "carried over the frame");

        await Page.Mouse.MoveAsync(1150, 300, new() { Steps = 4 });
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, before.X - 560, before.Y - 220, "let go of over the frame");
        await Expect(Page.Locator("#float-clicks")).ToHaveTextAsync("0");
    }

    [TestMethod]
    [DataRow(MouseButton.Right)]
    [DataRow(MouseButton.Middle)]
    public async Task Draggable_WithAnotherMouseButton_IsNotMoved(MouseButton pressed)
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -60, -45, pressed);
        await ExpectAtAsync(FloatBtn, before.X, before.Y, "not dragged");
    }

    [TestMethod]
    public async Task Draggable_AfterAMove_AnotherBoxOrNoneDropsTheMove()
    {
        await OpenAsync("/e2e/button/float");

        var button = Page.Locator("#float-abs-btn");
        await DragAsync(button, -120, -90);
        await Expect(button).ToHaveAttributeAsync("style", Moved);

        await Page.Locator("#btn-abs-box").ClickAsync();
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-ffx"));
        await Expect(button).Not.ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        var box = await button.BoxAsync();
        ButtonsE2EHelpers.AreClose(await ViewportWidth() - 10, box.X + box.Width, Tolerance, "at the viewport's right");
        ButtonsE2EHelpers.AreClose(await ViewportHeight() - 10, box.Y + box.Height, Tolerance, "at the viewport's bottom");

        await DragAsync(FloatBtn, -120, -90);
        await Page.Locator("#btn-toggle-float").ClickAsync();
        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-ffx"));
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", Moved);
    }

    [TestMethod]
    public async Task Draggable_InAnotherBoxMidDrag_LetsGoOfTheDrag()
    {
        await OpenAsync("/e2e/button/float");

        // It sits in the very corner the other one is about to be pinned to, over it.
        await Page.Locator("#btn-remove-float").ClickAsync();
        await Expect(FloatBtn).ToHaveCountAsync(0);

        var button = Page.Locator("#float-abs-btn");
        var box = await button.BoxAsync();
        var x = (float)(box.X + box.Width / 2);
        var y = (float)(box.Y + box.Height / 2);

        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(x - 60, y - 45, new() { Steps = 6 });
        await Expect(button).ToHaveAttributeAsync("style", Moved);

        // The mouse is on the button, so the box is changed by a script's click.
        await Page.EvaluateAsync("() => document.querySelector('#btn-abs-box').click()");
        await Expect(button).ToHaveClassAsync(HasClass("bit-btn-ffx"));
        await Expect(button).Not.ToHaveAttributeAsync("style", Moved);

        await Page.Mouse.MoveAsync(x - 120, y - 90, new() { Steps = 6 });
        await Page.Mouse.UpAsync();
        await NextFramesAsync();
        await Expect(button).Not.ToHaveAttributeAsync("style", Moved);
        box = await button.BoxAsync();
        ButtonsE2EHelpers.AreClose(await ViewportWidth() - 10, box.X + box.Width, Tolerance, "at the viewport's right");
        ButtonsE2EHelpers.AreClose(await ViewportHeight() - 10, box.Y + box.Height, Tolerance, "at the viewport's bottom");
        await Expect(Page.Locator("#float-abs-clicks")).ToHaveTextAsync("0");

        await DragAsync(button, -120, -90);
        await ExpectAtAsync(button, box.X - 120, box.Y - 90, "the next drag moves it again");
    }

    // The app's new style lets go of the very edges a move does, which is no sign of it being the move's own.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Draggable_AfterAMove_GivenCoordinatesByTheApp_GoesToThemOnceTheMoveIsDropped(bool locked)
    {
        await OpenAsync("/e2e/button/float");

        var before = await FloatBtn.BoxAsync();
        await DragAsync(FloatBtn, -120, -90);

        if (locked)
        {
            await Page.Locator("#btn-toggle-draggable").ClickAsync();
            await PingAsync();
        }

        await Page.Locator("#float-style").FillAsync("left: 100px; top: 80px; right: unset; bottom: unset");
        await Page.Locator("#float-style").BlurAsync();
        await PingAsync();
        await ExpectAtAsync(FloatBtn, before.X - 120, before.Y - 90, "the move holds over the new style");

        // The same anchor by another name.
        await Page.Locator("#float-position").SelectOptionAsync("BottomEnd");
        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-ben"));
        await PingAsync();
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, 100, 80, "where the app's latest style puts it");
    }

    [TestMethod]
    [DataRow("margin: 20px")]
    [DataRow("transform: rotate(45deg)")]
    [DataRow("bottom: 90px")]
    public async Task Draggable_WithAStyleOfItsOwn_MovesByTheStepAndGetsTheStyleBack(string style)
    {
        await OpenAsync("/e2e/button/float");

        await Page.Locator("#float-style").FillAsync(style);
        await Page.Locator("#float-style").BlurAsync();
        await PingAsync();
        var before = await FloatBtn.BoxAsync();

        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        await Page.Keyboard.PressAsync("ArrowUp");
        await ExpectAtAsync(FloatBtn, before.X, before.Y - 16, "two steps up");

        await Page.Locator("#btn-toggle-style").ClickAsync();
        await PingAsync();
        await ExpectAtAsync(FloatBtn, before.X, before.Y - 16, "kept through a new style");

        // The same anchor by another name: the move is dropped, and the app's own style is what is left.
        await Page.Locator("#float-position").SelectOptionAsync("BottomEnd");
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("style", Moved);
        await NextFramesAsync();
        await ExpectAtAsync(FloatBtn, before.X, before.Y, "back at the anchor with its own style");
    }

    // On WebAssembly the callout is opened by the very task that rendered the style, ahead of the script's observer.
    [TestMethod]
    public async Task Draggable_AfterAMove_ACalloutOpenedAsTheStyleChangesIsPlacedAgainstTheButton()
    {
        await OpenAsync("/e2e/button/float");

        await DragAsync(FloatBtn, -400, -300);
        var button = await FloatBtn.BoxAsync();

        await Page.Locator("#btn-open-callout").ClickAsync();
        var content = Page.Locator("#float-callout-content");
        await Expect(content).ToBeVisibleAsync();
        await NextFramesAsync();
        var callout = await content.BoxAsync();

        await ExpectAtAsync(FloatBtn, button.X, button.Y, "the button stays where it was dragged");
        Assert.IsTrue(Math.Abs(callout.X - button.X) < 100 && Math.Abs(callout.Y - button.Y) < 100,
                      $"the callout is beside the button: {callout.X},{callout.Y} against {button.X},{button.Y}");
    }

    [TestMethod]
    public async Task Draggable_TurnedOff_StopsAnsweringTheKeysAndThePointer()
    {
        await OpenAsync("/e2e/button/float");

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await Expect(Page.Locator("#float-draggable")).ToHaveTextAsync("False");
        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-drg"));
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("aria-keyshortcuts", ButtonsE2EHelpers.AnyValue);
        await Expect(FloatBtn).ToHaveCSSAsync("cursor", "pointer");
        // The script lets go of the button after the render that took the class away, once that render has come back
        // to the circuit (OnAfterRenderAsync): a round trip after it, the keys and the pointer are no longer listened to.
        await PingAsync();

        var before = await FloatBtn.BoxAsync();
        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");

        var x = before.X + before.Width / 2;
        var y = before.Y + before.Height / 2;
        await Page.Mouse.MoveAsync(x, y);
        await Page.Mouse.DownAsync();
        await Page.Mouse.MoveAsync(x - 100, y - 100, new() { Steps = 10 });
        await Page.Mouse.UpAsync();

        var after = await FloatBtn.BoxAsync();
        ButtonsE2EHelpers.AreClose(before.X, after.X, 0.5, "x unchanged");
        ButtonsE2EHelpers.AreClose(before.Y, after.Y, 0.5, "y unchanged");

        await Page.Locator("#btn-toggle-draggable").ClickAsync();
        await Expect(FloatBtn).ToHaveClassAsync(HasClass("bit-btn-drg"));
        // Taken up again by the script the same way, a round trip after the render.
        await PingAsync();
        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        ButtonsE2EHelpers.AreClose(before.X - 8, (await FloatBtn.BoxAsync()).X, Tolerance, "dragging is back");
    }

    [TestMethod]
    public async Task Draggable_WithoutFloat_IsNotDraggable()
    {
        await OpenAsync("/e2e/button/float");

        await Page.Locator("#btn-toggle-float").ClickAsync();

        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-drg"));
        await Expect(FloatBtn).Not.ToHaveClassAsync(HasClass("bit-btn-brg"));
        await Expect(FloatBtn).Not.ToHaveAttributeAsync("aria-keyshortcuts", ButtonsE2EHelpers.AnyValue);

        var before = await FloatBtn.BoxAsync();
        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");
        ButtonsE2EHelpers.AreClose(before.X, (await FloatBtn.BoxAsync()).X, 0.5, "a button in the flow does not move");
    }

    [TestMethod]
    public async Task Unmount_ADraggableFloatingButton_LeavesNoErrorBehind()
    {
        await OpenAsync("/e2e/button/float");

        await FloatBtn.FocusAsync();
        await Page.Keyboard.PressAsync("ArrowLeft");

        await Page.Locator("#btn-remove-float").ClickAsync();
        await Expect(FloatBtn).ToHaveCountAsync(0);
        await PingAsync();

        await Page.Locator("#btn-remove-float").ClickAsync();
        await Expect(FloatBtn).ToBeVisibleAsync();
        // The remounted button is made draggable after its first render, once that render has come back to the
        // circuit (OnAfterRenderAsync): a round trip after it, the keys are listened to.
        await PingAsync();
        await FloatBtn.FocusAsync();
        var before = await FloatBtn.BoxAsync();
        await Page.Keyboard.PressAsync("ArrowUp");
        ButtonsE2EHelpers.AreClose(before.Y - 8, (await FloatBtn.BoxAsync()).Y, Tolerance, "a remounted button is draggable again");

        Assert.IsFalse(await IsCircuitDeadAsync());
        await AssertNoServerErrorsAsync();
    }
}
