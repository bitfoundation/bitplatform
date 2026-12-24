using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Panel;

[TestClass]
public class BitPanelTests : BunitTestContext
{
    private static RenderFragment Markup(string html) => builder => builder.AddMarkupContent(0, html);

    // The panel takes either of two holds under the one key: the hold on the page, which gives the room the
    // scrollbar took back as padding, and the one AutoToggleScroll takes on its scroller, which asks for no such
    // compensation - and that is what tells the two apart.
    private System.Collections.Generic.List<JSRuntimeInvocation> PageHolds() =>
        SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Where(i => i.Arguments.Count == 2).ToList();

    private System.Collections.Generic.List<JSRuntimeInvocation> ToggleHolds() =>
        SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Where(i => i.Arguments.Count == 3 && i.Arguments[2] is false).ToList();



    [TestMethod]
    public void BitPanelShouldRenderRootAndParts()
    {
        var com = RenderComponent<BitPanel>();

        Assert.IsNotNull(com.Find(".bit-pnl"));
        // The overlay stays in the page while the panel is closed so that it can fade out with it.
        Assert.IsNotNull(com.Find(".bit-pnl-ovl"));
        Assert.IsNotNull(com.Find(".bit-pnl-cnt"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelIsOpenTest(bool isOpen)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, isOpen);
        });

        var container = com.Find(".bit-pnl-cnt");
        var overlay = com.Find(".bit-pnl-ovl");

        Assert.AreEqual(isOpen, container.ClassList.Contains("bit-pnl-opn"));
        Assert.AreEqual(isOpen, overlay.ClassList.Contains("bit-pnl-ovl-opn"));
    }

    // A closed panel keeps its content in the page so that closing it has something to slide out, so the
    // content has to be taken out of the tab order and out of the accessibility tree some other way. The
    // root is what carries it, so the whole of the panel is covered - the focus a press on the overlay
    // leaves on the root included, which would otherwise stay there for as long as the panel is closed.
    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelShouldMarkTheClosedPanelInert(bool isOpen)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, isOpen);
        });

        var root = com.Find(".bit-pnl");

        Assert.AreEqual(isOpen is false, root.HasAttribute("inert"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelModelessTest(bool modeless)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Modeless, modeless);
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.AreEqual(modeless ? 0 : 1, com.FindAll(".bit-pnl-ovl").Count);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelBlockingTest(bool blocking)
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Blocking, blocking);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl-ovl").Click();

        Assert.AreEqual(blocking, isOpen);
        Assert.AreEqual(blocking, com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-opn"));
    }

    [TestMethod]
    public void BitPanelCloseWhenClickOutOfPanelTest()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-opn"));

        com.Find(".bit-pnl-ovl").Click();

        Assert.IsFalse(isOpen);
        Assert.IsFalse(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-opn"));
    }

    [TestMethod]
    public void BitPanelContentTest()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.AddChildContent("<div>Test Content</div>");
        });

        Assert.AreEqual("Test Content", com.Find(".bit-pnl-cnt").TextContent);
    }

    [TestMethod]
    public void BitPanelKeepMountedShouldKeepTheContentInThePageOnceItHasBeenOpened()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.KeepMounted, true);
            parameters.Add(p => p.IsOpen, false);
            parameters.AddChildContent("<div class=\"kept\">Kept Content</div>");
        });

        // Nothing of it is rendered until the first opening either way.
        Assert.AreEqual(0, com.FindAll(".kept").Count);

        com.Render(p => p.Add(x => x.IsOpen, true));
        Assert.AreEqual(1, com.FindAll(".kept").Count);

        // Once rendered it stays, so the state the content holds survives the panel closing.
        com.Render(p => p.Add(x => x.IsOpen, false));
        Assert.AreEqual(1, com.FindAll(".kept").Count);
    }

    // A panel builds its content when it opens, so one that has never been opened costs nothing at all.
    [TestMethod]
    public void BitPanelShouldNotRenderItsContentBeforeTheFirstOpen()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
            parameters.AddChildContent("<div class=\"body\">Body</div>");
        });

        Assert.AreEqual(0, com.FindAll(".body").Count);
    }

    [TestMethod,
        DataRow(BitPlacement.End),
        DataRow(BitPlacement.Start),
        DataRow(BitPlacement.Top),
        DataRow(BitPlacement.Bottom),
        DataRow(null)
    ]
    public void BitPanelPositionTest(BitPlacement? position)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            if (position.HasValue)
            {
                parameters.Add(p => p.Placement, position.Value);
            }
        });

        var positionClass = position switch
        {
            BitPlacement.End => "bit-pnl-end",
            BitPlacement.Start => "bit-pnl-start",
            BitPlacement.Top => "bit-pnl-top",
            BitPlacement.Bottom => "bit-pnl-bottom",
            _ => "bit-pnl-end",
        };

        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains(positionClass));
    }

    // A physical side is drawn physically whatever the direction, given or not: a panel given no Dir reads the way
    // the page around it does, which is not known until it is laid out, so resolving Left to Start or End here would
    // land it on the wrong side of a right-to-left page. The swipe is registered with the same edge, so the class the
    // panel draws and the edge the gesture returns it to never disagree.
    [TestMethod,
        DataRow(BitPlacement.Left, null, "bit-pnl-left", "left"),
        DataRow(BitPlacement.Right, null, "bit-pnl-right", "right"),
        DataRow(BitPlacement.Left, BitDir.Ltr, "bit-pnl-left", "left"),
        DataRow(BitPlacement.Right, BitDir.Ltr, "bit-pnl-right", "right"),
        DataRow(BitPlacement.Left, BitDir.Rtl, "bit-pnl-left", "left"),
        DataRow(BitPlacement.Right, BitDir.Rtl, "bit-pnl-right", "right"),
        DataRow(BitPlacement.Center, BitDir.Ltr, "bit-pnl-end", "end")
    ]
    public void BitPanelShouldKeepAPhysicalSideWhereItIsNamed(BitPlacement position, BitDir? dir, string expectedClass, string expectedEdge)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placement, position);
            parameters.Add(p => p.Dir, dir);
        });

        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains(expectedClass));

        var setup = SurfaceSteps.Of(Context.JSInterop).Last(i => i.Identifier == "BitBlazorUI.Swipes.setup");
        Assert.AreEqual(expectedEdge, setup.Arguments[2]);
    }

    [TestMethod,
        DataRow(BitPlacement.Start, "width"),
        DataRow(BitPlacement.End, "width"),
        DataRow(BitPlacement.Top, "height"),
        DataRow(BitPlacement.Bottom, "height")
    ]
    public void BitPanelSizeShouldFollowTheAxisThePanelSlidesOn(BitPlacement position, string property)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placement, position);
            parameters.Add(p => p.Size, 320);
        });

        StringAssert.Contains(com.Find(".bit-pnl-cnt").GetAttribute("style"), $"{property}:320px");
    }

    [TestMethod]
    public void BitPanelFullSizeShouldReplaceTheSize()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.FullSize, true);
            parameters.Add(p => p.Size, 320);
        });

        var container = com.Find(".bit-pnl-cnt");

        Assert.IsTrue(container.ClassList.Contains("bit-pnl-fsz"));
        Assert.IsFalse((container.GetAttribute("style") ?? string.Empty).Contains("320px"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelAbsolutePositionTest(bool absolute)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AbsolutePosition, absolute);
        });

        Assert.AreEqual(absolute, com.Find(".bit-pnl").ClassList.Contains("bit-pnl-abs"));
    }

    [TestMethod]
    public void BitPanelShouldRenderTheAccessibilityContract()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AriaLabel, "Settings");
        });

        var container = com.Find(".bit-pnl-cnt");

        Assert.AreEqual("dialog", container.GetAttribute("role"));
        Assert.AreEqual("Settings", container.GetAttribute("aria-label"));
        Assert.AreEqual("true", container.GetAttribute("aria-modal"));
        // A panel that holds nothing focusable still needs somewhere to put the keyboard.
        Assert.AreEqual("-1", container.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPanelShouldReportTheAlertDialogRole()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Alert, true);
        });

        Assert.AreEqual("alertdialog", com.Find(".bit-pnl-cnt").GetAttribute("role"));
    }

    // A panel that leaves the page usable is not a modal one, and saying so would tell a screen reader
    // something the user can prove wrong by clicking. Neither is a panel that is not open at all.
    [TestMethod]
    public void BitPanelShouldNotReportAModelessOrClosedPanelAsModal()
    {
        var modeless = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Modeless, true);
        });
        Assert.IsNull(modeless.Find(".bit-pnl-cnt").GetAttribute("aria-modal"));

        var closed = RenderComponent<BitPanel>();
        Assert.IsNull(closed.Find(".bit-pnl-cnt").GetAttribute("aria-modal"));
    }

    [TestMethod]
    public void BitPanelShouldPointAtTheElementsThatNameAndDescribeIt()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TitleAriaId, "the-title");
            parameters.Add(p => p.SubtitleAriaId, "the-subtitle");
        });

        var container = com.Find(".bit-pnl-cnt");

        Assert.AreEqual("the-title", container.GetAttribute("aria-labelledby"));
        Assert.AreEqual("the-subtitle", container.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitPanelShouldDismissOnEscape()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldNotDismissOnEscapeWhenAskedNotTo()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl").AssertDoesNotHear("onkeydown");

        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldIgnoreOtherKeys()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldNotDismissWhenDisabled()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl-ovl").Click();
        com.Find(".bit-pnl").AssertDoesNotHear("onkeydown");

        Assert.IsTrue(isOpen);
        Assert.IsTrue(com.Find(".bit-pnl").ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    public void BitPanelOnDismissShouldWorkCorrect()
    {
        var isOpen = true;
        var currentCount = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, newValue => isOpen = newValue);
            parameters.Add(p => p.OnDismiss, () => currentCount++);
        });

        com.Find(".bit-pnl-ovl").Click();

        Assert.IsFalse(isOpen);
        com.WaitForAssertion(() => Assert.AreEqual(1, currentCount));
    }

    // Every way the panel can be closed reaches the same callback, so a consumer that cleans up in it never
    // has to also watch the flag it bound.
    [TestMethod]
    public async Task BitPanelOnDismissShouldBeCalledForEveryWayOfClosing()
    {
        var isOpen = true;
        var dismissed = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnDismiss, () => dismissed++);
        });

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        com.WaitForAssertion(() => Assert.AreEqual(1, dismissed));

        com.Render(p => p.Add(x => x.IsOpen, true));
        await com.InvokeAsync(() => com.Instance.Close());
        com.WaitForAssertion(() => Assert.AreEqual(2, dismissed));

        com.Render(p => p.Add(x => x.IsOpen, true));
        com.Render(p => p.Add(x => x.IsOpen, false));
        com.WaitForAssertion(() => Assert.AreEqual(3, dismissed));
    }

    [TestMethod]
    public void BitPanelOnOverlayClickShouldBeCalledEvenWhenBlocking()
    {
        var isOpen = true;
        var clicked = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Blocking, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnOverlayClick, () => clicked++);
        });

        com.Find(".bit-pnl-ovl").Click();

        com.WaitForAssertion(() => Assert.AreEqual(1, clicked));
        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitPanelOnOpenAndOnToggleShouldWorkCorrect()
    {
        var isOpen = false;
        var opened = 0;
        var toggles = new System.Collections.Generic.List<bool>();

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnToggle, (bool v) => toggles.Add(v));
        });

        com.Render(p => p.Add(x => x.IsOpen, true));
        com.WaitForAssertion(() => Assert.AreEqual(1, opened));

        com.Render(p => p.Add(x => x.IsOpen, false));
        com.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { true, false }, toggles));
    }

    [TestMethod]
    public async Task BitPanelOpenCloseAndToggleShouldWorkCorrect()
    {
        var isOpen = false;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await com.InvokeAsync(() => com.Instance.Open());
        Assert.IsTrue(isOpen);

        await com.InvokeAsync(() => com.Instance.Toggle());
        Assert.IsFalse(isOpen);

        await com.InvokeAsync(() => com.Instance.Toggle());
        Assert.IsTrue(isOpen);

        await com.InvokeAsync(() => com.Instance.Close());
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public async Task BitPanelOpenShouldDoNothingWhenDisabled()
    {
        var isOpen = false;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await com.InvokeAsync(() => com.Instance.Open());

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldTakeTheScrollbarOffThePageWhileItIsOpen()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
        });

        com.Render(p => p.Add(x => x.IsOpen, true));

        com.WaitForAssertion(() =>
        {
            // A panel pointed at no scroller of its own names none: the script resolves that to the page.
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.IsNull(locked.Arguments[1]);
        });

        com.Render(p => p.Add(x => x.IsOpen, false));

        com.WaitForAssertion(() =>
        {
            Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count);
        });
    }

    [TestMethod]
    public void BitPanelShouldTakeTheScrollbarOffTheNamedScroller()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.ScrollerSelector, ".scroller");
            parameters.Add(p => p.IsOpen, false);
        });

        com.Render(p => p.Add(x => x.IsOpen, true));

        com.WaitForAssertion(() =>
        {
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.AreEqual(".scroller", locked.Arguments[1]);
        });
    }

    [TestMethod]
    public void BitPanelShouldNotTouchThePageScrollingWhenNotAskedTo()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoScrollLock, true);
            parameters.Add(p => p.IsOpen, false);
        });

        com.Render(p => p.Add(x => x.IsOpen, true));

        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count);
    }

    // A modeless panel leaves the page usable on purpose, so it never holds it.
    [TestMethod]
    public void BitPanelModelessShouldNotHoldThePage()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Modeless, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));
    }

    // A panel out of view carries none of the behaviours that only make sense for one the user can see.
    [TestMethod]
    public void BitPanelShouldNotHoldThePageWhileItIsCollapsed()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Visibility, BitVisibility.Collapsed);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));
    }

    // AutoToggleScroll is the panel holding the scroller itself, so the hold it would else take is stood
    // down for it - the two would otherwise both be holding the same page.
    [TestMethod]
    public void BitPanelAutoToggleScrollShouldTakeTheOverflowRatherThanTheHold()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var toggled = ToggleHolds()[^1];
            Assert.AreEqual(com.Find(".bit-pnl-cnt").Id, toggled.Arguments[0]);
            Assert.AreEqual("body", toggled.Arguments[1]);
        });

        Assert.AreEqual(0, PageHolds().Count);
    }

    [TestMethod]
    public void BitPanelAutoToggleScrollShouldHandTheOverflowBackWhenItCloses()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, ToggleHolds().Count));

        com.Render(p => p.Add(x => x.IsOpen, false));

        // Released by the key it was taken under, which is what hands back the scroller it was taken on.
        com.WaitForAssertion(() =>
        {
            var released = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"];
            Assert.AreEqual(1, released.Count);
            Assert.AreEqual(ToggleHolds()[0].Arguments[0], released[0].Arguments[0]);
        });
    }

    // A panel that covers the page without holding it hands the gestures that land on it to the scroller
    // behind it: the layer they land on is fixed to the viewport, so the browser would else chain them to a
    // document that does not scroll.
    [TestMethod]
    public void BitPanelShouldForwardTheGesturesOfAPanelThatHoldsNothing()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoScrollLock, true);
            parameters.Add(p => p.ScrollerSelector, ".scroller");
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var forwarded = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.forwardScroll"][^1];
            Assert.AreEqual(".scroller", forwarded.Arguments[2]);
        });

        com.Render(p => p.Add(x => x.IsOpen, false));

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.stopForwardScroll"].Count));
    }

    // One holding the page has nothing to forward, and one aimed at no scroller of its own cannot use it:
    // the page is what the browser already chains to.
    [TestMethod]
    public void BitPanelShouldNotForwardTheGesturesOfAPanelThatHoldsThePage()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.ScrollerSelector, ".scroller");
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));

        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.forwardScroll"].Count);
    }

    // An absolutely positioned panel covers a container of the page rather than the page, so the page it
    // never covered is not its to take the scrollbar off.
    [TestMethod]
    public void BitPanelShouldNotTakeTheScrollbarOffThePageForAnAbsolutelyPositionedPanel()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AbsolutePosition, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));
    }

    // A scroller it was pointed at by hand is still held: that is how a contained panel holds the container
    // it is laid out in.
    [TestMethod]
    public void BitPanelShouldTakeTheScrollbarOffTheNamedScrollerOfAnAbsolutelyPositionedPanel()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AbsolutePosition, true);
            parameters.Add(p => p.ScrollerSelector, ".scroller");
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.AreEqual(".scroller", locked.Arguments[1]);
        });
    }

    // Its layer is laid out inside the container rather than fixed to the viewport, so its gestures already
    // reach what scrolls behind it and forwarding them would move that scroller twice over.
    [TestMethod]
    public void BitPanelShouldNotForwardTheGesturesOfAnAbsolutelyPositionedPanel()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AbsolutePosition, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.forwardScroll"].Count));
    }

    [TestMethod]
    public void BitPanelShouldNotForwardTheGesturesOfAPanelAimedAtNoScrollerOfItsOwn()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoScrollLock, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.forwardScroll"].Count));
    }

    // A panel taken off the page while it was open would otherwise leave the page without its scrollbar.
    [TestMethod]
    public void BitPanelShouldGiveTheScrollbarBackWhenItIsDisposedWhileOpen()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));

        com.Instance.DisposeAsync().AsTask().GetAwaiter().GetResult();

        var released = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"][^1];
        Assert.AreEqual(SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1].Arguments[0], released.Arguments[0]);
    }

    [TestMethod]
    public void BitPanelOverlayShouldLeaveThePressItsDefaultAndKeepTheFocusOnTheRoot()
    {
        var com = RenderComponent<BitPanel>(parameters => parameters.Add(p => p.IsOpen, true));

        // The press on the overlay keeps its default action, which is what blurs the input the user was
        // typing into - and an input only commits what was typed once it loses the focus, before the click
        // the press turns into reaches any dismissal handler.
        Assert.IsFalse(com.Find(".bit-pnl-ovl").HasAttribute("blazor:onmousedown:preventdefault"));

        // The focus that press moves lands on the root rather than on the body: the browser moves it to the
        // nearest element that can hold it, and the root is made focusable for exactly that. The focus trap
        // then passes it on into the container, where the dialog role is: the trap stays on the container,
        // and the root is named to it as the anchor the press lands on.
        Assert.AreEqual("-1", com.Find(".bit-pnl").GetAttribute("tabindex"));

        Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count);

        var setup = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"][^1];
        Assert.AreEqual(com.Find(".bit-pnl-cnt").Id, setup.Arguments[0]);
        Assert.AreEqual(com.Find(".bit-pnl").Id, setup.Arguments[1]);
    }

    // The tabindex the panel writes is the one it needs to be able to hold the focus itself, which is a
    // default rather than a decision about where the panel sits in the tab sequence: a consumer who names
    // one keeps it, the way they keep every other attribute they pass.
    [TestMethod]
    public void BitPanelShouldLetATabIndexOfTheConsumerWin()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TabIndex, "0");
        });

        Assert.AreEqual("0", com.Find(".bit-pnl").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitPanelShouldTrapTheFocusOfAModalPanelAndMoveTheFocusIntoIt()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
        });

        com.Render(p => p.Add(x => x.IsOpen, true));

        com.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count);
            Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.focusFirstElement"].Count);
            Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.storeFocus"].Count);
        });

        var containerId = com.Find(".bit-pnl-cnt").Id;

        // Stored under the container's id with the container as its scope: a focus already inside the panel is no origin.
        CollectionAssert.AreEqual(new object?[] { containerId, containerId }, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.storeFocus"][^1].Arguments.ToArray());

        com.Render(p => p.Add(x => x.IsOpen, false));

        com.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.disposeFocusTrap"].Count);
            Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.restoreFocus"].Count);
        });

        // Handed back only while the focus is lost - on the body, or still inside the sliding-out container.
        CollectionAssert.AreEqual(new object?[] { containerId, true, containerId }, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.restoreFocus"][^1].Arguments.ToArray());
    }

    [TestMethod]
    public void BitPanelShouldNotTrapTheFocusOfAModelessPanel()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Modeless, true);
            parameters.Add(p => p.IsOpen, false);
        });

        com.Render(p => p.Add(x => x.IsOpen, true));

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.focusFirstElement"].Count));

        // The page behind a modeless panel is meant to be reached, so the keyboard is left free to go there.
        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count);
    }

    [TestMethod]
    public void BitPanelNoFocusTrapAndNoAutoFocusShouldLeaveTheKeyboardAlone()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoAutoFocus, true);
            parameters.Add(p => p.NoFocusTrap, true);
            parameters.Add(p => p.IsOpen, false);
        });

        com.Render(p => p.Add(x => x.IsOpen, true));

        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count);
        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.focusFirstElement"].Count);
        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.storeFocus"].Count);
    }

    // The trap is registered against the open panel, so turning it off while the panel is open has to reach
    // the registration rather than wait for the next time the panel opens.
    [TestMethod]
    public void BitPanelShouldReleaseTheFocusTrapWhenItIsTurnedOffWhileOpen()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count));

        com.Render(p => p.Add(x => x.NoFocusTrap, true));

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.disposeFocusTrap"].Count));
    }

    [TestMethod]
    public void BitPanelShouldRegisterTheSwipeGestureWithTheGeometryOfThePanel()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placement, BitPlacement.Bottom);
            parameters.Add(p => p.SwipeTrigger, 0.5m);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));

        var arguments = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments;

        Assert.AreEqual(0.5m, arguments[1]);
        Assert.AreEqual("bottom", arguments[2]);
        // Given no direction, the gesture follows the one the panel is laid out in, which the script reads.
        Assert.IsNull(arguments[3]);
        Assert.AreEqual((int)BitSwipeOrientation.Vertical, arguments[4]);
    }

    // The start, the moves and the end of a swipe reach .NET only to be forwarded to OnSwipeStart, OnSwipeMove and
    // OnSwipeEnd, so the script is told to report only the ones a consumer listens to (each move is a round trip on the
    // server), and the gesture is registered again when that changes.
    [TestMethod]
    public void BitPanelShouldHaveTheSwipeReportOnlyTheStepsAConsumerListensTo()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placement, BitPlacement.End);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));
        Assert.AreEqual(0 /* none */, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[8]);

        com.Render(p => p.Add(x => x.OnSwipeMove, (decimal _) => { }));

        com.WaitForAssertion(() => Assert.AreEqual(2, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));
        Assert.AreEqual(2 /* the moves */, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[8]);

        com.Render(p =>
        {
            p.Add(x => x.OnSwipeStart, (decimal _) => { });
            p.Add(x => x.OnSwipeEnd, (decimal _) => { });
        });

        com.WaitForAssertion(() => Assert.AreEqual(3, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));
        Assert.AreEqual(1 | 2 | 4 /* start, moves, end */, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[8]);
    }

    // Every input of the geometry the gesture was registered with is a parameter that can change at runtime.
    [TestMethod]
    public void BitPanelShouldRegisterTheSwipeGestureAgainWhenTheGeometryChanges()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placement, BitPlacement.End);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));

        com.Render(p => p.Add(x => x.Placement, BitPlacement.Top));

        com.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.dispose"].Count);
            Assert.AreEqual(2, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count);
        });

        var arguments = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments;

        Assert.AreEqual("top", arguments[2]);
        Assert.AreEqual((int)BitSwipeOrientation.Vertical, arguments[4]);
    }

    // A fraction of the size of the panel that is zero or negative would dismiss the panel on the first pixel
    // of a drag, and one above the whole of it would never dismiss the panel at all.
    [TestMethod,
        DataRow(null, 0.25),
        DataRow(0.0, 0.25),
        DataRow(-0.5, 0.25),
        DataRow(1.5, 0.25),
        DataRow(0.4, 0.4)
    ]
    public void BitPanelShouldClampTheSwipeTrigger(double? trigger, double expected)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            if (trigger.HasValue)
            {
                parameters.Add(p => p.SwipeTrigger, (decimal)trigger.Value);
            }
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));

        Assert.AreEqual((decimal)expected, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[1]);
    }

    [TestMethod]
    public void BitPanelNoSwipeShouldRegisterNoGesture()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoSwipe, true);
        });

        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count);
    }

    [TestMethod]
    public void BitPanelShouldRenderTheClassesAndStylesOfItsParts()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, new BitPanelClassStyles
            {
                Root = "custom-root",
                Overlay = "custom-overlay",
                Container = "custom-container"
            });
            parameters.Add(p => p.Styles, new BitPanelClassStyles
            {
                Root = "color:red",
                Overlay = "background-color:blue",
                Container = "padding:1rem"
            });
        });

        Assert.IsTrue(com.Find(".bit-pnl").ClassList.Contains("custom-root"));
        Assert.IsTrue(com.Find(".bit-pnl-ovl").ClassList.Contains("custom-overlay"));
        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains("custom-container"));

        StringAssert.Contains(com.Find(".bit-pnl").GetAttribute("style"), "color:red");
        StringAssert.Contains(com.Find(".bit-pnl-ovl").GetAttribute("style"), "background-color:blue");
        StringAssert.Contains(com.Find(".bit-pnl-cnt").GetAttribute("style"), "padding:1rem");
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelModeFullShouldGiveTheOverlayABackgroundOfItsOwn(bool modeFull)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.ModeFull, modeFull);
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.AreEqual(modeFull, com.Find(".bit-pnl-ovl").ClassList.Contains("bit-pnl-ovl-mfl"));
    }

    // A panel that is not a dialog at all - one left beside the page rather than over it - is better
    // announced as something the user can walk past.
    [TestMethod]
    public void BitPanelRoleShouldTakeOverFromTheDialogItIsAnnouncedAs()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Modeless, true);
            parameters.Add(p => p.Role, "complementary");
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.AreEqual("complementary", com.Find(".bit-pnl-cnt").GetAttribute("role"));

        // It wins over the alert dialog of an Alert panel too.
        com.Render(p => p.Add(x => x.Alert, true));
        Assert.AreEqual("complementary", com.Find(".bit-pnl-cnt").GetAttribute("role"));
    }

    // aria-modal belongs to the two dialog roles and to nothing else, so a panel announced as something the
    // user can walk past never carries it.
    [TestMethod]
    public void BitPanelShouldNotReportAModalOnARoleThatIsNotADialog()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Role, "complementary");
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.IsFalse(com.Find(".bit-pnl-cnt").HasAttribute("aria-modal"));

        com.Render(p => p.Add(x => x.Role, "alertdialog"));
        Assert.AreEqual("true", com.Find(".bit-pnl-cnt").GetAttribute("aria-modal"));
    }

    // The panel and the overlay it comes with are lifted as a pair, and the panel stays above the overlay.
    [TestMethod]
    public void BitPanelZIndexShouldLiftThePanelAndItsOverlayTogether()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.ZIndex, 1310);
        });

        var style = com.Find(".bit-pnl").GetAttribute("style");

        StringAssert.Contains(style, "--bit-pnl-zin-ovl:1310");
        StringAssert.Contains(style, "--bit-pnl-zin-cnt:1311");

        com.Render(p => p.Add(x => x.ZIndex, null));

        Assert.IsFalse((com.Find(".bit-pnl").GetAttribute("style") ?? string.Empty).Contains("--bit-pnl-zin"));
    }

    [TestMethod]
    public void BitPanelOnDismissingShouldTellTheOverlayFromTheEscapeKey()
    {
        var isOpen = true;
        var reasons = new System.Collections.Generic.List<BitPanelDismissReason>();

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnDismissing, (BitPanelDismissArgs args) => reasons.Add(args.Reason));
        });

        com.Find(".bit-pnl-ovl").Click();
        com.Render(p => p.Add(x => x.IsOpen, true));

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        CollectionAssert.AreEqual(
            new[] { BitPanelDismissReason.Overlay, BitPanelDismissReason.Escape },
            reasons);
    }

    [TestMethod]
    public async Task BitPanelOnDismissingShouldReportTheSwipeAndTheCloseMethod()
    {
        var isOpen = true;
        var reasons = new System.Collections.Generic.List<BitPanelDismissReason>();

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnDismissing, (BitPanelDismissArgs args) => reasons.Add(args.Reason));
        });

        await com.InvokeAsync(() => com.Instance._OnClose());
        com.Render(p => p.Add(x => x.IsOpen, true));

        await com.InvokeAsync(() => com.Instance.Close());

        CollectionAssert.AreEqual(
            new[] { BitPanelDismissReason.Swipe, BitPanelDismissReason.Programmatic },
            reasons);
    }

    // The click that dismissed the panel is handed to the callback, so a consumer never has to reach for the
    // pointer through the reason.
    [TestMethod]
    public void BitPanelOnDismissingShouldCarryTheClickOfAnOverlayDismissal()
    {
        var isOpen = true;
        BitPanelDismissArgs? received = null;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnDismissing, (BitPanelDismissArgs args) => received = args);
        });

        com.Find(".bit-pnl-ovl").Click(new MouseEventArgs { ClientX = 12, ClientY = 34 });

        Assert.IsNotNull(received);
        Assert.AreEqual(BitPanelDismissReason.Overlay, received.Reason);
        Assert.IsNotNull(received.Mouse);
        Assert.AreEqual(12, received.Mouse.ClientX);

        // Nothing but a pointer dismissal has a click to carry.
        com.Render(p => p.Add(x => x.IsOpen, true));
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(BitPanelDismissReason.Escape, received.Reason);
        Assert.IsNull(received.Mouse);
    }

    [TestMethod]
    public async Task BitPanelOnDismissingShouldBeAbleToRefuseTheDismissal()
    {
        var isOpen = true;
        var dismissed = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnDismiss, () => dismissed++);
            parameters.Add(p => p.OnDismissing, (BitPanelDismissArgs args) => args.Cancel = true);
        });

        com.Find(".bit-pnl-ovl").Click();
        Assert.IsTrue(isOpen);

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsTrue(isOpen);

        await com.InvokeAsync(() => com.Instance.Close());
        Assert.IsTrue(isOpen);

        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-opn"));
        // A dismissal that never happened is never reported.
        Assert.AreEqual(0, dismissed);
    }

    // The flag has already been set by the time the panel sees it, so there is nothing left to refuse.
    [TestMethod]
    public void BitPanelOnDismissingShouldNotSeeTheFlagBeingSetFromTheOutside()
    {
        var called = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.OnDismissing, (BitPanelDismissArgs args) => { called++; args.Cancel = true; });
        });

        com.Render(p => p.Add(x => x.IsOpen, false));

        Assert.AreEqual(0, called);
        Assert.IsFalse(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-opn"));
    }

    // A disabled panel takes nothing from the user, but the code that owns it can always close it.
    [TestMethod]
    public async Task BitPanelCloseShouldStillWorkOnADisabledPanel()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await com.InvokeAsync(() => com.Instance.Close());

        Assert.IsFalse(isOpen);
    }

    // The lock is named after the panel that holds it, so an element several panels are holding still at once
    // gets its scrolling back when the last of them lets go rather than when the first one does.
    [TestMethod]
    public void BitPanelShouldNameItselfAsTheHolderOfTheScrollLock()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.AreEqual(2, locked.Arguments.Count);
            Assert.IsNotNull(locked.Arguments[0]);
            StringAssert.Contains(locked.Arguments[0]!.ToString(), "container");
        });
    }

    // The scrollbar was taken off the element the selector named when the panel opened, so a selector that has
    // changed since has to be followed.
    [TestMethod]
    public void BitPanelShouldFollowTheScrollerSelectorWhileItIsOpen()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.ScrollerSelector, ".first");
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));

        com.Render(p => p.Add(x => x.ScrollerSelector, ".second"));

        com.WaitForAssertion(() =>
        {
            var invocations = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"];

            Assert.IsTrue(invocations.Any(i => Equals(i.Arguments[1], ".first")));
            Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count);

            var locked = invocations[^1];
            Assert.AreEqual(".second", locked.Arguments[1]);
        });
    }

    // The end of the movement is only known to the page, so the panel is told about it from there.
    [TestMethod]
    public async Task BitPanelOnTransitionEndShouldReportTheStateThePanelSettledIn()
    {
        var settled = new System.Collections.Generic.List<bool>();

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
            parameters.Add(p => p.OnTransitionEnd, (bool v) => settled.Add(v));
        });

        // Listened to, the end of the transition is reported from the first render, ahead of the slide the first opening
        // starts - and not set up again by that opening.
        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupTransitionEnd"].Count));

        com.Render(p => p.Add(x => x.IsOpen, true));
        com.WaitForAssertion(() => Assert.HasCount(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.openSurface"]));
        Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupTransitionEnd"].Count);
        await com.InvokeAsync(() => com.Instance._OnTransitionEnd());

        com.Render(p => p.Add(x => x.IsOpen, false));
        await com.InvokeAsync(() => com.Instance._OnTransitionEnd());

        CollectionAssert.AreEqual(new[] { true, false }, settled);
    }

    // Opening takes its steps in one call to the script and closing in one, where each step was a round trip.
    [TestMethod]
    public void BitPanelShouldOpenAndCloseInOneCallEach()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.openSurface"].Count));

        com.Render(parameters => parameters.Add(p => p.IsOpen, false));

        com.WaitForAssertion(() => Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.closeSurface"].Count));

        string[] steps = ["storeFocus", "setupFocusTrap", "lockScroll", "focusFirstElement", "disposeFocusTrap", "unlockScroll", "restoreFocus"];
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => steps.Contains(i.Identifier.Replace("BitBlazorUI.Utils.", ""))),
                       "no step is a call of its own any more");
    }

    // The open sequence makes round trips of its own before it calls OnToggle and OnOpen, and a short transition can
    // end in the browser while it is under way; its end is still reported after them.
    [TestMethod]
    public async Task BitPanelOnTransitionEndShouldComeAfterTheCallbacksOfTheChangeItEnds()
    {
        var log = new System.Collections.Generic.List<string>();
        var toggleHold = Context.JSInterop.Setup<float>("BitBlazorUI.Utils.openSurface", _ => true);

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.OnToggle, (bool v) => log.Add($"OnToggle:{v}"));
            parameters.Add(p => p.OnOpen, () => log.Add("OnOpen"));
            parameters.Add(p => p.OnTransitionEnd, (bool v) => log.Add($"OnTransitionEnd:{v}"));
        });

        // The open sequence is held on its round trip - the one call that opens the panel - when the transition ends.
        com.Render(p => p.Add(x => x.IsOpen, true));
        com.WaitForAssertion(() => Assert.AreEqual(1, ToggleHolds().Count));
        Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupTransitionEnd"].Count);

        var transitionEnd = com.InvokeAsync(() => com.Instance._OnTransitionEnd());

        Assert.AreEqual(0, log.Count);

        toggleHold.SetResult(0);
        await transitionEnd;

        com.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "OnToggle:True", "OnOpen", "OnTransitionEnd:True" }, log));
    }

    // The content is only taken out once the panel has finished sliding away with it, so the closing is still
    // seen with something in it.
    [TestMethod]
    public async Task BitPanelShouldKeepTheContentUntilThePanelHasSlidAway()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
            parameters.AddChildContent("<div class=\"body\">Body</div>");
        });

        // Nothing of it is rendered until the first opening.
        Assert.AreEqual(0, com.FindAll(".body").Count);

        com.Render(p => p.Add(x => x.IsOpen, true));
        Assert.AreEqual(1, com.FindAll(".body").Count);

        com.Render(p => p.Add(x => x.IsOpen, false));
        Assert.AreEqual(1, com.FindAll(".body").Count);

        await com.InvokeAsync(() => com.Instance._OnTransitionEnd());
        Assert.AreEqual(0, com.FindAll(".body").Count);

        // And the next opening builds it again.
        com.Render(p => p.Add(x => x.IsOpen, true));
        Assert.AreEqual(1, com.FindAll(".body").Count);
    }

    // A panel that keeps its content keeps it whatever the page reports about the movement.
    [TestMethod]
    public async Task BitPanelKeepMountedShouldKeepTheContentAfterTheTransition()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.KeepMounted, true);
            parameters.Add(p => p.IsOpen, true);
            parameters.AddChildContent("<div class=\"body\">Body</div>");
        });

        com.Render(p => p.Add(x => x.IsOpen, false));
        await com.InvokeAsync(() => com.Instance._OnTransitionEnd());

        Assert.AreEqual(1, com.FindAll(".body").Count);
    }

    [TestMethod]
    public void BitPanelRtlShouldFlipTheTransformFactor()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        Assert.IsTrue(com.Find(".bit-pnl").ClassList.Contains("bit-rtl"));

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));

        // The gesture has to know the direction too, since the edge the panel slides in from is a logical one.
        Assert.AreEqual(true, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[3]);
    }

    // A direction given explicitly is passed on as it is, so a left-to-right panel inside a right-to-left page
    // is swiped the way it is laid out.
    [TestMethod]
    public void BitPanelShouldHandAnExplicitLeftToRightToTheGesture()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Dir, BitDir.Ltr);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));

        Assert.AreEqual(false, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[3]);
    }

    // Auto leaves the direction to the content, which only the browser resolves, so the gesture reads it off
    // the layout as it does for a panel given no direction at all.
    [TestMethod]
    [DataRow(BitDir.Auto)]
    [DataRow(null)]
    public void BitPanelShouldLeaveADirectionItWasNotGivenToTheGesture(BitDir? dir)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            // Opened: a panel sets up what it keeps for the rest of its life as it first opens.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Dir, dir);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"].Count));

        Assert.IsNull(SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[3]);
    }

    // A panel given none of the header, the footer or the close button is the plain surface it has always
    // been: nothing is laid out around its content and the panel itself keeps the scrolling.
    [TestMethod]
    public void BitPanelShouldBuildNoChromeWhenItWasGivenNone()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.AddChildContent("<div>Test Content</div>");
        });

        Assert.AreEqual(0, com.FindAll(".bit-pnl-hcn").Count);
        Assert.AreEqual(0, com.FindAll(".bit-pnl-bdy").Count);
        Assert.AreEqual(0, com.FindAll(".bit-pnl-ftr").Count);
        Assert.IsFalse(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-sec"));
    }

    [TestMethod,
        DataRow("HeaderText"),
        DataRow("FooterText"),
        DataRow("ShowCloseButton")
    ]
    public void BitPanelShouldBuildTheChromeAroundABodyOfItsOwn(string parameter)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);

            if (parameter is "HeaderText") parameters.Add(p => p.HeaderText, "Header Text");
            if (parameter is "FooterText") parameters.Add(p => p.FooterText, "Footer Text");
            if (parameter is "ShowCloseButton") parameters.Add(p => p.ShowCloseButton, true);

            parameters.AddChildContent("<div>Test Content</div>");
        });

        com.Find(".bit-pnl-bdy").MarkupMatches("<div class=\"bit-pnl-bdy\"><div>Test Content</div></div>");

        // The scrolling moves from the panel to the body, so the parts around it stay put while it scrolls.
        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-sec"));
    }

    [TestMethod,
        DataRow(false, false, true),
        DataRow(true, false, false),
        DataRow(false, true, false)
    ]
    public void BitPanelCloseButtonShouldSitBesideTheBodyOnlyWithoutAHeader(bool headerText, bool header, bool beside)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);

            if (headerText) parameters.Add(p => p.HeaderText, "Header Text");
            if (header) parameters.Add(p => p.Header, Markup("<div>Header</div>"));

            parameters.AddChildContent("<div>Test Content</div>");
        });

        Assert.AreEqual(beside, com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-cor"));
        Assert.AreEqual(beside ? 0 : 1, com.FindAll(".bit-pnl-hcn").Count);
        Assert.AreEqual(1, com.FindAll(".bit-pnl-cls").Count);
        Assert.AreEqual(1, com.FindAll(beside ? ".bit-pnl-cnt > .bit-pnl-cls" : ".bit-pnl-hcn > .bit-pnl-cls").Count);
    }

    [TestMethod]
    public void BitPanelBodyAliasTest()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HeaderText, "Header Text");
            parameters.Add(p => p.Body, Markup("<div>Aliased Body</div>"));
        });

        Assert.AreEqual("Aliased Body", com.Find(".bit-pnl-bdy").TextContent);
    }

    [TestMethod]
    public void BitPanelHeaderContentTest()
    {
        const string headerContent = "<div>Test Header Content</div>";

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Header, headerContent);
        });

        com.Find(".bit-pnl-hcn :first-child :first-child").MarkupMatches(headerContent);
    }

    [TestMethod]
    public void BitPanelFooterContentTest()
    {
        const string footerContent = "<div>Test Footer Content</div>";

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Footer, footerContent);
        });

        com.Find(".bit-pnl-ftr :first-child").MarkupMatches(footerContent);
    }

    [TestMethod]
    public void BitPanelShouldRenderHeaderTextAndCloseButton()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HeaderText, "Header Text");
            parameters.Add(p => p.ShowCloseButton, true);
        });

        Assert.IsNotNull(com.Find(".bit-pnl-cls"));
        Assert.AreEqual("Header Text", com.Find(".bit-pnl-hdr").TextContent);
    }

    // The template is the richer of the two, so it is what a panel given both renders.
    [TestMethod]
    public void BitPanelHeaderAndFooterTemplatesShouldWinOverTheirText()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Header, "<div>Header Template</div>");
            parameters.Add(p => p.HeaderText, "Header Text");
            parameters.Add(p => p.Footer, "<div>Footer Template</div>");
            parameters.Add(p => p.FooterText, "Footer Text");
        });

        Assert.AreEqual("Header Template", com.Find(".bit-pnl-hdr").TextContent);
        Assert.AreEqual("Footer Template", com.Find(".bit-pnl-ftr").TextContent);
    }

    // A title the panel renders itself is a heading a screen reader can move to; a template keeps whatever
    // semantics its own markup gives it, so the wrapper around it claims none.
    [TestMethod]
    public void BitPanelHeaderTextShouldBeAHeadingAndTheTemplateShouldNot()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HeaderText, "Header Text");
        });

        var header = com.Find(".bit-pnl-hdr");
        Assert.AreEqual("heading", header.GetAttribute("role"));
        Assert.AreEqual("2", header.GetAttribute("aria-level"));

        com.Render(parameters => parameters.Add(p => p.Header, "<h3>Header Template</h3>"));

        Assert.IsFalse(com.Find(".bit-pnl-hdr").HasAttribute("role"));
    }

    [TestMethod]
    public void BitPanelShouldRenderFooterTextWhenFooterTemplateMissing()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.FooterText, "Footer Text");
        });

        Assert.AreEqual("Footer Text", com.Find(".bit-pnl-ftr").TextContent);
    }

    [TestMethod]
    public void BitPanelShouldDismissOnTheCloseButton()
    {
        var dismissed = 0;
        var isOpen = true;
        BitPanelDismissReason? reason = null;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.OnDismiss, EventCallback.Factory.Create<MouseEventArgs>(this, () => dismissed++));
            parameters.Add(p => p.OnDismissing, EventCallback.Factory.Create<BitPanelDismissArgs>(this, args => reason = args.Reason));
        });

        com.Find(".bit-pnl-cls").Click();

        com.WaitForAssertion(() =>
        {
            Assert.IsFalse(isOpen);
            // The dismissal is reported once, by the render that closed the panel, however it was closed.
            Assert.AreEqual(1, dismissed);
            // The close button is a dismissal of its own, so a panel that refuses the gestures which could be
            // a slip can still let through the button the user aimed at.
            Assert.AreEqual(BitPanelDismissReason.CloseButton, reason);
        });
    }

    [TestMethod]
    public void BitPanelOnDismissingShouldBeAbleToRefuseTheCloseButton()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.OnDismissing, EventCallback.Factory.Create<BitPanelDismissArgs>(this, args => args.Cancel = true));
        });

        com.Find(".bit-pnl-cls").Click();

        com.WaitForAssertion(() => Assert.IsTrue(isOpen));
    }

    [TestMethod]
    public void BitPanelCloseButtonShouldDoNothingWhenDisabled()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.Disabled, true);
        });

        var button = com.Find(".bit-pnl-cls");

        Assert.IsTrue(button.HasAttribute("disabled"));

        button.Click();

        com.WaitForAssertion(() => Assert.IsTrue(isOpen));
    }

    // A dialog needs an accessible name, and a panel that renders a header of its own is already showing the
    // name it should be given.
    [TestMethod]
    public void BitPanelShouldNameTheDialogByItsHeader()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HeaderText, "Header Text");
        });

        Assert.AreEqual(com.Find(".bit-pnl-hdr").Id, com.Find(".bit-pnl-cnt").GetAttribute("aria-labelledby"));

        // A name set by hand wins over the header the panel is already showing.
        com.Render(p => p.Add(x => x.TitleAriaId, "named-by-hand"));
        Assert.AreEqual("named-by-hand", com.Find(".bit-pnl-cnt").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitPanelAriaLabelShouldWinOverTheHeader()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HeaderText, "Header Text");
            parameters.Add(p => p.AriaLabel, "Named by hand");
        });

        var container = com.Find(".bit-pnl-cnt");

        Assert.IsNull(container.GetAttribute("aria-labelledby"));
        Assert.AreEqual("Named by hand", container.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitPanelShouldNameTheCloseButton()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);
        });

        Assert.AreEqual("Close", com.Find(".bit-pnl-cls").GetAttribute("aria-label"));
        Assert.AreEqual("Close", com.Find(".bit-pnl-cls").GetAttribute("title"));

        com.Render(p => p.Add(x => x.CloseButtonTitle, "Dismiss"));

        Assert.AreEqual("Dismiss", com.Find(".bit-pnl-cls").GetAttribute("aria-label"));
        Assert.AreEqual("Dismiss", com.Find(".bit-pnl-cls").GetAttribute("title"));
    }

    [TestMethod]
    public void BitPanelCloseIconShouldTakeOverFromTheBuiltInOne()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);
        });

        Assert.IsTrue(com.Find(".bit-pnl-cli").ClassList.Contains("bit-icon--Cancel"));

        com.Render(p => p.Add(x => x.CloseIconName, "ChromeClose"));
        Assert.IsTrue(com.Find(".bit-pnl-cli").ClassList.Contains("bit-icon--ChromeClose"));

        // The external icon takes precedence over the built-in one named beside it.
        com.Render(p => p.Add(x => x.CloseIcon, BitIconInfo.Fa("solid xmark")));
        Assert.IsFalse(com.Find(".bit-pnl-cli").ClassList.Contains("bit-icon--ChromeClose"));
    }

    [TestMethod]
    public void BitPanelShouldRenderTheClassesAndStylesOfItsSections()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HeaderText, "Header Text");
            parameters.Add(p => p.FooterText, "Footer Text");
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.Classes, new BitPanelClassStyles
            {
                HeaderContainer = "custom-header-container",
                Header = "custom-header",
                CloseButton = "custom-close-button",
                CloseIcon = "custom-close-icon",
                Body = "custom-body",
                Footer = "custom-footer"
            });
            parameters.Add(p => p.Styles, new BitPanelClassStyles
            {
                HeaderContainer = "color:red",
                Header = "color:blue",
                CloseButton = "color:green",
                CloseIcon = "color:purple",
                Body = "padding:1rem",
                Footer = "margin:1rem"
            });
        });

        Assert.IsTrue(com.Find(".bit-pnl-hcn").ClassList.Contains("custom-header-container"));
        Assert.IsTrue(com.Find(".bit-pnl-hdr").ClassList.Contains("custom-header"));
        Assert.IsTrue(com.Find(".bit-pnl-cls").ClassList.Contains("custom-close-button"));
        Assert.IsTrue(com.Find(".bit-pnl-cli").ClassList.Contains("custom-close-icon"));
        Assert.IsTrue(com.Find(".bit-pnl-bdy").ClassList.Contains("custom-body"));
        Assert.IsTrue(com.Find(".bit-pnl-ftr").ClassList.Contains("custom-footer"));

        StringAssert.Contains(com.Find(".bit-pnl-hcn").GetAttribute("style"), "color:red");
        StringAssert.Contains(com.Find(".bit-pnl-hdr").GetAttribute("style"), "color:blue");
        StringAssert.Contains(com.Find(".bit-pnl-cls").GetAttribute("style"), "color:green");
        StringAssert.Contains(com.Find(".bit-pnl-cli").GetAttribute("style"), "color:purple");
        StringAssert.Contains(com.Find(".bit-pnl-bdy").GetAttribute("style"), "padding:1rem");
        StringAssert.Contains(com.Find(".bit-pnl-ftr").GetAttribute("style"), "margin:1rem");
    }

    // An application shell scrolls a region of its own, so the body of such an app never scrolls and a hold
    // taken on it would hold nothing. BitAppShell cascades its scroller under this name, and a panel that
    // has not been pointed at a scroller of its own holds that one instead of the page.
    [TestMethod]
    public void BitPanelShouldHoldTheScrollerOfTheApplicationShellItIsInside()
    {
        var shell = new ElementReference("shell-container");

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.AddCascadingValue("BitAppShell.Container", (ElementReference?)shell);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.AreEqual(shell, locked.Arguments[1]);
        });
    }

    // The shell is the fallback, not the answer: a panel told which scroller to hold holds that one.
    [TestMethod]
    public void BitPanelShouldPreferTheScrollerItWasPointedAtOverTheOneOfTheShell()
    {
        var shell = new ElementReference("shell-container");

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.AddCascadingValue("BitAppShell.Container", (ElementReference?)shell);
            parameters.Add(p => p.ScrollerSelector, "#own-scroller");
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.AreEqual("#own-scroller", locked.Arguments[1]);
        });
    }

    // An element the consumer hands over beats both the selector and the shell.
    [TestMethod]
    public void BitPanelShouldHoldTheScrollerElementItWasGivenOverEverythingElse()
    {
        var shell = new ElementReference("shell-container");
        var own = new ElementReference("own-container");

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.AddCascadingValue("BitAppShell.Container", (ElementReference?)shell);
            parameters.Add(p => p.ScrollerSelector, "#own-scroller");
            parameters.Add(p => p.ScrollerElement, (ElementReference?)own);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var locked = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"][^1];
            Assert.AreEqual(own, locked.Arguments[1]);
        });
    }

    // The hold is registered against the element the parameters resolved to, so a panel pointed somewhere
    // else while it is open lets the old one go before taking the new one.
    [TestMethod]
    public void BitPanelShouldFollowTheScrollerElementWhileItIsOpen()
    {
        var first = new ElementReference("first-container");
        var second = new ElementReference("second-container");

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.ScrollerElement, (ElementReference?)first);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count));

        com.Render(p => p.Add(x => x.ScrollerElement, (ElementReference?)second));

        com.WaitForAssertion(() =>
        {
            var invocations = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"];

            Assert.IsTrue(invocations.Any(i => Equals(i.Arguments[1], first)));
            Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count);
            Assert.AreEqual(second, invocations[^1].Arguments[1]);
        });
    }

    // Nothing is handed back by a panel that was told not to hand anything back, so nothing is recorded for
    // it either.
    [TestMethod]
    public void BitPanelShouldNotRememberTheFocusWhenItWillNotHandItBack()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoRestoreFocus, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count));

        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.storeFocus"].Count);
    }

    [TestMethod]
    public void BitPanelShouldNotHandTheFocusBackWhenAskedNotTo()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoRestoreFocus, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Render(p => p.Add(x => x.IsOpen, false));

        com.WaitForAssertion(() => Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.restoreFocus"].Count));
    }

    // The counterpart of OnOverlayClick for the keyboard: the place to react to a dismissal that was refused.
    [TestMethod]
    public void BitPanelShouldReportEveryEscapeEvenTheOnesItRefusesToBeDismissedBy()
    {
        var escapes = 0;
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Add(p => p.OnEscapeKeyDown, EventCallback.Factory.Create<KeyboardEventArgs>(this, () => escapes++));
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(1, escapes);
        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldReportTheEscapeItIsDismissedBy()
    {
        var escapes = 0;
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.OnEscapeKeyDown, EventCallback.Factory.Create<KeyboardEventArgs>(this, () => escapes++));
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(1, escapes);
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldNotReportAnyKeyButEscapeAsAnEscape()
    {
        var escapes = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.OnEscapeKeyDown, EventCallback.Factory.Create<KeyboardEventArgs>(this, () => escapes++));
            parameters.Add(p => p.IsOpen, true);
        });

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "a" });

        Assert.AreEqual(0, escapes);
    }

    // A disabled panel takes nothing from the user, the key included.
    [TestMethod]
    public void BitPanelShouldNotReportAnEscapeItIsInNoStateToActOn()
    {
        var escapes = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.OnEscapeKeyDown, EventCallback.Factory.Create<KeyboardEventArgs>(this, () => escapes++));
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.Find(".bit-pnl").AssertDoesNotHear("onkeydown");

        Assert.AreEqual(0, escapes);
    }

    // An inner panel that refuses the key lets it carry on up, but the escape guard of the outer panel finds it
    // was pressed inside an open panel nested in it: acting on it would dismiss the outer panel - and with it
    // the inner one the user is still working in.
    [TestMethod]
    public void BitPanelShouldLeaveAnEscapeARefusingPanelNestedInItAlone()
    {
        var outerOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, outerOpen, v => outerOpen = v);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitPanel>(0);
                builder.AddAttribute(1, nameof(BitPanel.IsOpen), true);
                builder.AddAttribute(2, nameof(BitPanel.NoDismissOnEscape), true);
                builder.AddAttribute(3, nameof(BitPanel.Class), "inner-panel");
                builder.CloseComponent();
            }));
        });

        // What Utils.setupEscapeGuard sends the outer panel as the key goes down through its root.
        com.Instance._OnEscapeVerdict(true);

        com.Find(".inner-panel .bit-pnl-cnt").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(outerOpen);
    }

    // A panel keeps no key from the page around it, whose keyboard shortcuts keep working while it is open -
    // one that refuses the Escape included (BitSurfaceKeyPropagationContractTests has one that acts on it).
    [TestMethod]
    public void BitPanelThatRefusesTheEscapeShouldLetTheKeysThroughToThePage()
    {
        var keys = 0;

        var com = Context.Render(builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => keys++));
            builder.OpenComponent<BitPanel>(2);
            builder.AddAttribute(3, nameof(BitPanel.IsOpen), true);
            builder.AddAttribute(4, nameof(BitPanel.NoDismissOnEscape), true);
            builder.CloseComponent();
            builder.CloseElement();
        });

        com.Find(".bit-pnl-cnt").KeyDown(new KeyboardEventArgs { Key = "s", CtrlKey = true });
        com.Find(".bit-pnl-cnt").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(2, keys);
    }

    // The Escape a panel nested in another one closes on bubbles on to the outer one's handler too, since no key
    // is stopped at a panel; the escape guard tells the outer one the press was the inner one's, so one press
    // closes one panel.
    [TestMethod]
    public void BitPanelShouldLeaveTheEscapeAPanelNestedInItClosesOnAlone()
    {
        var outerOpen = true;
        var innerOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, outerOpen, v => outerOpen = v);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitPanel>(0);
                builder.AddAttribute(1, nameof(BitPanel.IsOpen), innerOpen);
                builder.AddAttribute(2, nameof(BitPanel.IsOpenChanged), EventCallback.Factory.Create<bool>(this, v => innerOpen = v));
                builder.AddAttribute(3, nameof(BitPanel.Class), "inner-panel");
                builder.CloseComponent();
            }));
        });

        // What Utils.setupEscapeGuard sends the outer panel as the key goes down through its root, after the
        // inner panel's guard has spoken for it.
        com.Instance._OnEscapeVerdict(true);

        com.Find(".inner-panel .bit-pnl-cnt").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(innerOpen);
        Assert.IsTrue(outerOpen);
    }

    [TestMethod]
    public void BitPanelShouldLetAnEscapeFromItsContentThroughToThePanelItIsNestedIn()
    {
        var outerOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, outerOpen, v => outerOpen = v);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitPanel>(0);
                builder.AddAttribute(1, nameof(BitPanel.IsOpen), false);
                builder.AddAttribute(2, nameof(BitPanel.Class), "inner-panel");
                builder.CloseComponent();
            }));
        });

        // A closed inner panel is none of the key's business, so the outer one still hears it.
        com.Find(".inner-panel").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(outerOpen);
    }

    // An Escape that closes an open popup of the content (a dropdown's list) is the popup's: one press must
    // not take the panel away along with the list.
    [TestMethod]
    public void BitPanelShouldLeaveAnEscapeThatBelongsToItsContentAlone()
    {
        var escapes = 0;
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.OnEscapeKeyDown, EventCallback.Factory.Create<KeyboardEventArgs>(this, () => escapes++));
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Instance._OnEscapeVerdict(true);

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, escapes);
        Assert.IsTrue(isOpen);
    }

    // Each verdict answers the one Escape it was sent ahead of: the next Escape is the panel's again unless
    // the guard says otherwise for it too.
    [TestMethod]
    public void BitPanelShouldReadAnEscapeVerdictOnce()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Instance._OnEscapeVerdict(true);
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(isOpen);

        com.Instance._OnEscapeVerdict(false);
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(isOpen);
    }

    // The verdict is taken by the Escape it was sent for even when the panel is in no state to act on it,
    // so it is never left over for a later one.
    [TestMethod]
    public void BitPanelShouldNotKeepAVerdictForALaterEscape()
    {
        var isOpen = true;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Add(p => p.OnEscapeKeyDown, () => { });
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        com.Instance._OnEscapeVerdict(true);
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        com.Render(p => p.Add(x => x.NoDismissOnEscape, false));

        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitPanelShouldGuardTheEscapeOfItsRoot()
    {
        var com = RenderComponent<BitPanel>(parameters => parameters.Add(p => p.IsOpen, true));

        var root = com.Find(".bit-pnl");

        com.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupEscapeGuard"].Count));

        var arguments = SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupEscapeGuard"].Single().Arguments;

        Assert.AreEqual(root.Id, arguments[0]);
        // The guard answers each Escape through the panel itself, as it goes down.
        Assert.IsInstanceOfType<DotNetObjectReference<BitPanel>>(arguments[1]);
    }

    // A drag that starts on the overlay of a panel opened from inside another one must not swipe that one
    // away, although the overlay sits inside the surface it is swiped by.
    [TestMethod]
    public void BitPanelOverlayShouldNotBeSwipedFrom()
    {
        var com = RenderComponent<BitPanel>();

        Assert.IsTrue(com.Find(".bit-pnl-ovl").HasAttribute("data-no-swipe"));
    }

    // The gesture reports both axes; the panel hands its consumer the one it slides on.
    [TestMethod,
        DataRow(BitPlacement.Start, true),
        DataRow(BitPlacement.End, true),
        DataRow(BitPlacement.Left, true),
        DataRow(BitPlacement.Right, true),
        DataRow(BitPlacement.Top, false),
        DataRow(BitPlacement.Bottom, false)
    ]
    public async Task BitPanelSwipeCallbacksShouldReportTheAxisThePanelSlidesOn(BitPlacement placement, bool horizontal)
    {
        var starts = new System.Collections.Generic.List<decimal>();
        var moves = new System.Collections.Generic.List<decimal>();
        var ends = new System.Collections.Generic.List<decimal>();

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placement, placement);
            parameters.Add(p => p.OnSwipeStart, (decimal v) => starts.Add(v));
            parameters.Add(p => p.OnSwipeMove, (decimal v) => moves.Add(v));
            parameters.Add(p => p.OnSwipeEnd, (decimal v) => ends.Add(v));
        });

        await com.InvokeAsync(() => com.Instance._OnStart(10, 20));
        await com.InvokeAsync(() => com.Instance._OnMove(30, 40));
        await com.InvokeAsync(() => com.Instance._OnEnd(50, 60));

        CollectionAssert.AreEqual(new[] { horizontal ? 10m : 20m }, starts);
        CollectionAssert.AreEqual(new[] { horizontal ? 30m : 40m }, moves);
        CollectionAssert.AreEqual(new[] { horizontal ? 50m : 60m }, ends);
    }

    // The room the scrollbar gave back is what an absolutely positioned panel is pushed down by, so it stays
    // where the eye left it rather than jumping to the top of the scroller it is laid out in.
    [TestMethod]
    public void BitPanelLaidOutInABoxShouldBePushedDownByTheRoomTheScrollbarGaveBack()
    {
        Context.JSInterop.Setup<float>("BitBlazorUI.Utils.openSurface", _ => true).SetResult(48);

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AbsolutePosition, true);
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => StringAssert.Contains(com.Find(".bit-pnl").GetAttribute("style"), "top:48px"));
    }

    // A panel anchored to the screen is positioned against the viewport, which never moved.
    [TestMethod]
    public void BitPanelAnchoredToTheScreenShouldNotBePushedDownByTheScrollbar()
    {
        Context.JSInterop.Setup<float>("BitBlazorUI.Utils.openSurface", _ => true).SetResult(48);

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreNotEqual(0, ToggleHolds().Count));

        Assert.IsFalse((com.Find(".bit-pnl").GetAttribute("style") ?? string.Empty).Contains("top:"));
    }

    // The overflow is taken off the scroller the panel was pointed at, as an element where one is to be had.
    [TestMethod]
    public void BitPanelAutoToggleScrollShouldTakeTheOverflowOffTheScrollerElementItWasGiven()
    {
        var own = new ElementReference("own-container");

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.ScrollerSelector, ".ignored");
            parameters.Add(p => p.ScrollerElement, (ElementReference?)own);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var toggled = ToggleHolds()[^1];
            Assert.AreEqual(own, toggled.Arguments[1]);
        });
    }

    [TestMethod]
    public void BitPanelAutoToggleScrollShouldTakeTheOverflowOffTheNamedScroller()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.ScrollerSelector, ".scroller");
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() =>
        {
            var toggled = ToggleHolds()[^1];
            Assert.AreEqual(".scroller", toggled.Arguments[1]);
        });
    }

    // The close reuses the decision taken at open time: an overflow that was taken away is handed back even when
    // AutoToggleScroll was turned off in the meantime, and one that was never taken is never handed back.
    [TestMethod]
    public void BitPanelShouldHandTheOverflowBackIfAndOnlyIfItWasTaken()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, ToggleHolds().Count));

        com.Render(p => p.Add(x => x.AutoToggleScroll, false));
        com.Render(p => p.Add(x => x.IsOpen, false));

        // The scroller is handed back as the panel closes. Turning AutoToggleScroll off while it was open stood the
        // page hold up under the same key - which the counted hold takes as the one it already has - so the close
        // lets go of that key for both, and the second release finds nothing left to hand back.
        com.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, ToggleHolds().Count);
            Assert.AreEqual(1, PageHolds().Count);
            Assert.AreEqual(2, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count);
        });

        // Opened with it off and turned on while open, there was nothing taken, so there is nothing to hand back:
        // the only release is the page hold being stood down for AutoToggleScroll while the panel was open.
        com.Render(p => p.Add(x => x.IsOpen, true));
        com.WaitForAssertion(() => Assert.AreEqual(2, PageHolds().Count));

        com.Render(p => p.Add(x => x.AutoToggleScroll, true));
        com.WaitForAssertion(() => Assert.AreEqual(3, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count));

        com.Render(p => p.Add(x => x.IsOpen, false));

        com.WaitForAssertion(() => Assert.AreNotEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.restoreFocus"].Count));
        Assert.AreEqual(1, ToggleHolds().Count);
        Assert.AreEqual(3, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count);
    }

    // Everything the panel registered on the page goes with it, under the ids it was registered with.
    [TestMethod]
    public void BitPanelShouldReleaseEverythingItRegisteredWhenDisposed()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.AutoToggleScroll, true);
            parameters.Add(p => p.IsOpen, true);
        });

        com.WaitForAssertion(() => Assert.AreEqual(1, ToggleHolds().Count));

        var rootId = com.Find(".bit-pnl").Id;
        var containerId = com.Find(".bit-pnl-cnt").Id;

        com.Instance.DisposeAsync().AsTask().GetAwaiter().GetResult();

        Assert.AreEqual(containerId, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.disposeFocusTrap"][^1].Arguments[0]);
        Assert.AreEqual(containerId, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.forgetFocus"][^1].Arguments[0]);
        Assert.AreEqual(containerId, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.dispose"][^1].Arguments[0]);
        Assert.AreEqual(containerId, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.disposeTransitionEnd"][^1].Arguments[0]);
        Assert.AreEqual(rootId, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.disposeEscapeGuard"][^1].Arguments[0]);

        // The overflow it took off its scroller is handed back too.
        Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"].Count);
        Assert.AreEqual(containerId, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.unlockScroll"][^1].Arguments[0]);
    }

    [TestMethod]
    public void BitPanelShouldSurviveBeingDisposedTwice()
    {
        var com = RenderComponent<BitPanel>(parameters => parameters.Add(p => p.IsOpen, true));

        com.Instance.DisposeAsync().AsTask().GetAwaiter().GetResult();
        com.Instance.DisposeAsync().AsTask().GetAwaiter().GetResult();

        Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.disposeEscapeGuard"].Count);
    }

    // A native control rendered disabled writes both attributes, so :disabled and [aria-disabled="true"] each find it.
    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitPanelCloseButtonShouldPairDisabledWithAriaDisabled(bool disabled)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.Disabled, disabled);
        });

        var button = com.Find(".bit-pnl-cls");

        Assert.AreEqual(disabled, button.HasAttribute("disabled"));
        Assert.AreEqual(disabled ? "true" : null, button.GetAttribute("aria-disabled"));
        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual("true", com.Find(".bit-pnl-cli").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitPanelShouldRenderTheBaseParametersOnItsRoot()
    {
        // An arbitrary attribute reaches the panel through the render tree, as real markup hands it over: HtmlAttributes
        // is a plain parameter on BitComponentBase rather than a CaptureUnmatchedValues one, so bUnit's AddUnmatched
        // cannot feed it.
        var com = Context.Render(builder =>
        {
            builder.OpenComponent<BitPanel>(0);
            builder.AddAttribute(1, nameof(BitPanel.Id), "the-panel");
            builder.AddAttribute(2, nameof(BitPanel.Class), "custom-class");
            builder.AddAttribute(3, nameof(BitPanel.Style), "margin:1px");
            builder.AddAttribute(4, nameof(BitPanel.Dir), (BitDir?)BitDir.Rtl);
            builder.AddAttribute(5, "data-test", "value");
            builder.AddAttribute(6, nameof(BitPanel.IsOpen), true);
            builder.CloseComponent();
        });

        var root = com.Find(".bit-pnl");

        Assert.AreEqual("the-panel", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "margin:1px");
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.AreEqual("value", root.GetAttribute("data-test"));

        // The parts are named after the root, so a consumer who names the panel can find them.
        Assert.AreEqual("the-panel", SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupEscapeGuard"][^1].Arguments[0]);
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitPanelVisibilityShouldBeWrittenOnTheRoot(BitVisibility visibility, string? expected)
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = com.Find(".bit-pnl").GetAttribute("style") ?? string.Empty;

        if (expected is null)
        {
            Assert.IsFalse(style.Contains("visibility") || style.Contains("display"));
        }
        else
        {
            StringAssert.Contains(style, expected);
        }
    }

    // Body is an alias of ChildContent, so it wins whether or not the panel builds a body of its own.
    [TestMethod]
    public void BitPanelBodyShouldWinOverChildContentOnAPlainPanelToo()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Body, Markup("<div>Aliased Body</div>"));
            parameters.AddChildContent("<div>Child Content</div>");
        });

        Assert.AreEqual("Aliased Body", com.Find(".bit-pnl-cnt").TextContent.Trim());
        Assert.AreEqual(0, com.FindAll(".bit-pnl-bdy").Count);
    }

    [TestMethod]
    public void BitPanelSizeAndContainerStyleShouldBothReachTheContainer()
    {
        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Size, 320);
            parameters.Add(p => p.Styles, new BitPanelClassStyles { Container = "padding:1rem" });
        });

        Assert.AreEqual("width:320px;padding:1rem", com.Find(".bit-pnl-cnt").GetAttribute("style"));
    }

    // The click that dismissed the panel is handed on, and a dismissal with no click carries an empty one rather
    // than nothing, so a consumer reading it never has to guard against null.
    [TestMethod]
    public void BitPanelOnDismissShouldCarryTheClickThatDismissedThePanel()
    {
        var isOpen = true;
        MouseEventArgs? received = null;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnDismiss, (MouseEventArgs e) => received = e);
        });

        com.Find(".bit-pnl-ovl").Click(new MouseEventArgs { ClientX = 12, ClientY = 34 });

        com.WaitForAssertion(() =>
        {
            Assert.IsNotNull(received);
            Assert.AreEqual(12, received.ClientX);
            Assert.AreEqual(34, received.ClientY);
        });

        received = null;
        com.Render(p => p.Add(x => x.IsOpen, true));
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        com.WaitForAssertion(() =>
        {
            Assert.IsNotNull(received);
            Assert.AreEqual(0, received.ClientX);
        });
    }

    // A panel opened through Open is reported the way one opened through the flag is.
    [TestMethod]
    public async Task BitPanelOpenShouldReportTheOpening()
    {
        var isOpen = false;
        var opened = 0;
        var toggles = new System.Collections.Generic.List<bool>();

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnToggle, (bool v) => toggles.Add(v));
        });

        await com.InvokeAsync(() => com.Instance.Open());

        com.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, opened);
            CollectionAssert.AreEqual(new[] { true }, toggles);
        });

        // Opening an open panel is nothing to report again.
        await com.InvokeAsync(() => com.Instance.Open());
        Assert.AreEqual(1, opened);
    }

    // A one-way IsOpen is the consumer's to change: the panel leaves it as it was given.
    [TestMethod]
    public async Task BitPanelShouldNotCloseAOneWayBoundPanel()
    {
        var dismissed = 0;

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.OnDismiss, () => dismissed++);
        });

        com.Find(".bit-pnl-ovl").Click();
        com.Find(".bit-pnl").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        await com.InvokeAsync(() => com.Instance.Close());

        Assert.IsTrue(com.Instance.IsOpen);
        Assert.IsTrue(com.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-opn"));
        Assert.AreEqual(0, dismissed);
    }

    // A panel sets up the end of its transition, the guard of its Escapes and its swipe as it first opens, rather than
    // as it first renders: a closed panel is inert and hears nothing, and one that never opens needs none of the three.
    // The first two ride on the call that opens it.
    [TestMethod]
    public void BitPanelShouldSetUpNothingUntilItFirstOpens()
    {
        string[] setups = ["BitBlazorUI.Utils.setupTransitionEnd", "BitBlazorUI.Utils.setupEscapeGuard", "BitBlazorUI.Swipes.setup"];

        var com = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.End);
        });

        // Not even when what the swipe would be registered with changes.
        com.Render(p => p.Add(x => x.Placement, BitPlacement.Top));

        foreach (var setup in setups)
        {
            Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)[setup].Count, $"{setup} was made for a closed panel.");
        }

        com.Render(p => p.Add(x => x.IsOpen, true));
        com.WaitForAssertion(() => Assert.HasCount(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"]));

        var root = com.Find(".bit-pnl");
        var open = Context.JSInterop.Invocations["BitBlazorUI.Utils.openSurface"][^1].Arguments;

        Assert.IsInstanceOfType<DotNetObjectReference<BitPanel>>(open[2]);
        Assert.AreEqual(root.QuerySelector(".bit-pnl-cnt")!.Id, open[16]);
        Assert.AreEqual(root.Id, open[17]);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.setupTransitionEnd"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.setupEscapeGuard"].Count);
        Assert.AreEqual("top", SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"][^1].Arguments[2]);

        // Once is enough: the next opening sets none of it up again.
        com.Render(p => p.Add(x => x.IsOpen, false));
        com.Render(p => p.Add(x => x.IsOpen, true));
        com.WaitForAssertion(() => Assert.HasCount(2, Context.JSInterop.Invocations["BitBlazorUI.Utils.openSurface"]));

        var reopen = Context.JSInterop.Invocations["BitBlazorUI.Utils.openSurface"][^1].Arguments;
        Assert.IsNull(reopen[2]);
        Assert.IsNull(reopen[16]);
        Assert.IsNull(reopen[17]);
        Assert.HasCount(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"]);

        // And from then on the swipe follows its geometry, open or closed.
        com.Render(p => p.Add(x => x.IsOpen, false));
        com.Render(p => p.Add(x => x.Placement, BitPlacement.Bottom));
        com.WaitForAssertion(() => Assert.HasCount(2, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"]));
    }

    [TestMethod]
    public async Task BitPanelShouldTearDownNothingWhenItNeverOpened()
    {
        RenderComponent<BitPanel>();

        await Context.DisposeComponentsAsync();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.disposeTransitionEnd"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.disposeEscapeGuard"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Swipes.dispose"].Count);
    }

    [TestMethod]
    public async Task BitPanelShouldTearDownWhatItSetUpWhenItOpened()
    {
        var com = RenderComponent<BitPanel>(parameters => parameters.Add(p => p.IsOpen, true));
        com.WaitForAssertion(() => Assert.HasCount(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Swipes.setup"]));

        var root = com.Find(".bit-pnl");
        var containerId = root.QuerySelector(".bit-pnl-cnt")!.Id;
        var rootId = root.Id;

        await Context.DisposeComponentsAsync();

        Assert.AreEqual(containerId, Context.JSInterop.Invocations["BitBlazorUI.Utils.disposeTransitionEnd"][^1].Arguments[0]);
        Assert.AreEqual(rootId, Context.JSInterop.Invocations["BitBlazorUI.Utils.disposeEscapeGuard"][^1].Arguments[0]);
        Assert.AreEqual(containerId, Context.JSInterop.Invocations["BitBlazorUI.Swipes.dispose"][^1].Arguments[0]);
    }
}
