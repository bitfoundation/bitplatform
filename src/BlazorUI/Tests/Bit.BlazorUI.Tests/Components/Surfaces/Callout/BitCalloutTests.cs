using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Callout;

[TestClass]
public class BitCalloutTests : BunitTestContext
{
    // The calls the callout made, its open and close expanded into the steps they take (see CalloutSteps).
    private CalloutSteps Steps => CalloutSteps.Of(Context.JSInterop);

    private static RenderFragment Markup(string html) => builder => builder.AddMarkupContent(0, html);



    [TestMethod]
    public void BitCalloutShouldRenderRootAndParts()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        Assert.IsNotNull(component.Find(".bit-clo"));
        Assert.IsNotNull(component.Find(".bit-clo-ovl"));
        Assert.IsNotNull(component.Find(".bit-clo-cal"));

        // The arrow is opt-in, so a callout that was not asked for one renders none.
        Assert.AreEqual(0, component.FindAll(".bit-clo-arw").Count);
    }

    [TestMethod]
    public void BitCalloutShouldRenderAnchorWhenProvided()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button class=\"anchor-btn\">Anchor</button>"));
        });

        var anchor = component.Find(".bit-clo-acn");

        Assert.IsNotNull(anchor);
        Assert.IsTrue(anchor.OuterHtml.Contains("Anchor"));
    }

    [TestMethod]
    public void BitCalloutShouldNotRenderAnchorWhenNotProvided()
    {
        var component = RenderComponent<BitCallout>();

        Assert.AreEqual(0, component.FindAll(".bit-clo-acn").Count);
    }

    [TestMethod]
    public void BitCalloutAnchorShouldCarryThePopupRelationship()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var anchor = component.Find(".bit-clo-acn");
        var callout = component.Find(".bit-clo-cal");

        // A callout of plain content is not a menu, and `true` is what every screen reader reads
        // aria-haspopup as, so a callout that is none of the kinds the property can name carries nothing:
        // aria-expanded is what tells the user there is something to open.
        Assert.IsNull(anchor.GetAttribute("aria-haspopup"));
        Assert.AreEqual("false", anchor.GetAttribute("aria-expanded"));
        Assert.AreEqual(callout.Id, anchor.GetAttribute("aria-controls"));

        // The anchor is a container for the consumer's own trigger, so it must not become a second tab
        // stop or an interactive element wrapping an interactive element.
        Assert.IsNull(anchor.GetAttribute("role"));
        Assert.IsNull(anchor.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCalloutAnchorShouldReportTheOpenStateAndTheDialogPopup()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var anchor = component.Find(".bit-clo-acn");

        Assert.AreEqual("true", anchor.GetAttribute("aria-expanded"));
        Assert.AreEqual("dialog", anchor.GetAttribute("aria-haspopup"));
    }

    [TestMethod]
    [DataRow("menu", "menu")]
    [DataRow("listbox", "listbox")]
    [DataRow("tree", "tree")]
    [DataRow("grid", "grid")]
    [DataRow("dialog", "dialog")]
    // The role of the element that holds the popup has to match what aria-haspopup names it, so a role
    // the property cannot name leaves the anchor carrying nothing rather than naming it wrongly.
    [DataRow("tooltip", null)]
    [DataRow("region", null)]
    public void BitCalloutAnchorShouldNameTheKindOfPopupItHolds(string role, string? expected)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Role, role);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.AreEqual(expected, component.Find(".bit-clo-acn").GetAttribute("aria-haspopup"));
    }

    [TestMethod]
    public void BitCalloutAnchorShouldNotNameAGroupAsAPopup()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            // A named callout without a role of its own is reported as a group, which is not a kind of
            // popup aria-haspopup can name.
            parameters.Add(p => p.AriaLabel, "Details");
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.AreEqual("group", component.Find(".bit-clo-cal").GetAttribute("role"));
        Assert.IsNull(component.Find(".bit-clo-acn").GetAttribute("aria-haspopup"));
    }

    [TestMethod]
    public void BitCalloutShouldMirrorThePopupRelationshipOntoTheTriggerInTheAnchor()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var sync = Steps["BitBlazorUI.Utils.syncAriaPopup"];

        Assert.AreEqual(component.Find(".bit-clo-acn").Id, sync[^1].Arguments[0]);
        Assert.AreEqual(component.Find(".bit-clo-cal").Id, sync[^1].Arguments[1]);
        Assert.AreEqual(false, sync[^1].Arguments[2]);
        Assert.AreEqual("dialog", sync[^1].Arguments[3]);

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(true, Steps["BitBlazorUI.Utils.syncAriaPopup"][^1].Arguments[2]);
    }

    [TestMethod]
    public void BitCalloutShouldDropThePopupRelationshipFromTheContainerOnceTheTriggerCarriesIt()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.syncAriaPopup", _ => true).SetResult(true);
        // The open says it in its own call, which answers the same way (2: on the trigger).
        Context.JSInterop.Setup<int>("BitBlazorUI.Callouts.open", _ => true).SetResult(2);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // aria-expanded and aria-haspopup are not allowed on an element without a role, so the container only
        // declares them until they have been moved onto the button inside it.
        var anchor = component.Find(".bit-clo-acn");
        Assert.IsNull(anchor.GetAttribute("aria-expanded"));
        Assert.IsNull(anchor.GetAttribute("aria-haspopup"));
        Assert.IsNull(anchor.GetAttribute("aria-controls"));

        // Toggling keeps them on the trigger: the container never takes them back.
        anchor.Click();

        Assert.IsNull(component.Find(".bit-clo-acn").GetAttribute("aria-expanded"));
        Assert.AreEqual(true, Steps["BitBlazorUI.Utils.syncAriaPopup"][^1].Arguments[2]);
    }

    // The root claims the Escape it closes an open callout on (Utils.claimEscape) from the render that opens it, ahead of
    // the round trip that registers the popup with the JS side, so whatever the anchor sits in leaves that press alone.
    [TestMethod,
        DataRow(false, false, false, null),
        DataRow(true, false, false, "claim"),
        DataRow(true, true, false, null),
        DataRow(true, false, true, null)
    ]
    public void BitCalloutShouldClaimTheEscapeExactlyWhileItClosesOnIt(bool open, bool noDismissOnEscape, bool disabled, string? claim)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.IsOpen, open);
            parameters.Add(p => p.NoDismissOnEscape, noDismissOnEscape);
            parameters.Add(p => p.Disabled, disabled);
        });

        Assert.AreEqual(claim, component.Find(".bit-clo").GetAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitCalloutShouldNeverStopTheKeysOfItsAnchor()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // The keys pressed on the anchor carry on to whatever it sits in - a toolbar moving between its buttons with
        // the arrow keys, the page's keyboard shortcuts, the callout it is nested in - closed or open. An open one
        // keeps its Escape from also dismissing the callout it is nested in through the JS side's verdict instead.
        Assert.IsFalse(component.Markup.Contains("onkeydown:stoppropagation", StringComparison.OrdinalIgnoreCase));

        component.Find(".bit-clo-acn").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.IsFalse(component.Markup.Contains("onkeydown:stoppropagation", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void BitCalloutShouldNotMirrorThePopupRelationshipWithoutAnAnchorOfItsOwn()
    {
        RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external");
        });

        // An external anchor belongs to the consumer, who declares the relationship on it themselves.
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.syncAriaPopup"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldTakeItsNameAndDescriptionFromElementsOfTheConsumer()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.AriaLabel, "Ignored in favor of the heading");
            parameters.Add(p => p.AriaLabelledBy, "confirm-title");
            parameters.Add(p => p.AriaDescribedBy, "confirm-text");
            parameters.Add(p => p.Header, Markup("<span>Header</span>"));
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual("confirm-title", callout.GetAttribute("aria-labelledby"));
        Assert.AreEqual("confirm-text", callout.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCalloutShouldReportItselfAsAGroupWhenItIsNamedByAnElement()
    {
        // A name on a generic container is one no screen reader announces.
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AriaLabelledBy, "tip-title");
        });

        Assert.AreEqual("group", component.Find(".bit-clo-cal").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderNoNameOrDescriptionByDefault()
    {
        var component = RenderComponent<BitCallout>();

        var callout = component.Find(".bit-clo-cal");

        Assert.IsFalse(callout.HasAttribute("role"));
        Assert.IsFalse(callout.HasAttribute("aria-labelledby"));
        Assert.IsFalse(callout.HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCalloutShouldNameItselfByTheHeaderItRenders()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Header, Markup("<span>Filters</span>"));
            parameters.AddChildContent("<div>Body</div>");
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual(component.Find(".bit-clo-hdr").Id, callout.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCalloutShouldLetTheAriaLabelWinOverTheHeaderForItsName()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Filter panel");
            parameters.Add(p => p.Header, Markup("<span>Filters</span>"));
            parameters.AddChildContent("<div>Body</div>");
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.AreEqual("Filter panel", callout.GetAttribute("aria-label"));
        Assert.IsNull(callout.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCalloutShouldNotNameItselfByAHeaderItDoesNotRender()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.AddChildContent("<div>Body</div>");
        });

        Assert.IsNull(component.Find(".bit-clo-cal").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCalloutShouldShowOverlayWhenIsOpenTrue()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        var overlay = component.Find(".bit-clo-ovl");

        Assert.IsTrue(overlay.GetAttribute("style").Contains("display:block"));

        var content = component.Find(".bit-clo-cal");

        Assert.IsTrue(content.OuterHtml.Contains("Hello"));
        Assert.IsTrue(content.ClassList.Contains("bit-clo-ocl"));
    }

    [TestMethod]
    public void BitCalloutShouldHideOverlayWhenIsOpenFalse()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, false);
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        var overlay = component.Find(".bit-clo-ovl");

        Assert.IsTrue(overlay.GetAttribute("style").Contains("display:none"));
        Assert.IsFalse(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-ocl"));
    }

    [TestMethod]
    public void BitCalloutShouldPreferContentOverChildContent()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Content, Markup("<div class=\"content\">ContentFragment</div>"));
            parameters.AddChildContent("<div class=\"child\">ChildContent</div>");
        });

        var content = component.Find(".bit-clo-cal");

        Assert.IsTrue(content.OuterHtml.Contains("ContentFragment"));
        Assert.IsFalse(content.OuterHtml.Contains("ChildContent"));
    }

    [TestMethod]
    public void BitCalloutShouldRespectDisabled()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(component.Find(".bit-clo").ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    public void BitCalloutShouldNotOpenWhenDisabled()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldCloseWhenItIsDisabledWhileOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        // A callout left hanging over the page with a disabled anchor under it could never be closed again.
        Assert.IsFalse(component.Instance.IsOpen);
    }



    [TestMethod]
    public void BitCalloutShouldToggleOnAnchorClick()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var anchor = component.Find(".bit-clo-acn");

        anchor.Click();
        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-clo-acn").Click();
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldCloseOnOverlayClick()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-clo-ovl").Click();
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldNotCloseOnOverlayClickWhenNoDismissOnOutsideClick()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnOutsideClick, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-ovl").Click();

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldCloseOnEscape()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-clo-cal").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCalloutShouldListenForEscapeOnThePageWithoutAnAnchorOfItsOwn()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
        });

        await component.InvokeAsync(() => component.Instance.Open());

        // The focus is usually on the external trigger, outside of anything the component renders, so the key
        // is listened for on the whole page; the empty root is named as the trigger only to leave the callout be.
        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-cal").Id, setup[0]);
        Assert.AreEqual(true, setup[3]);
        Assert.AreEqual(component.Find(".bit-clo").Id, setup[4]);

        await component.InvokeAsync(() => component.Instance._OnEscape());

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.disposeKeyboard"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotCloseOnAPageEscapeWhenNoDismissOnEscape()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
            parameters.Add(p => p.NoDismissOnEscape, true);
        });

        await component.InvokeAsync(() => component.Instance.Open());
        await component.InvokeAsync(() => component.Instance._OnEscape());

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCalloutShouldLeaveTheEscapeInsideItToThePageListenerWithoutAnAnchorOfItsOwn()
    {
        var dismissed = 0;

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
            parameters.Add(p => p.OnDismiss, () => dismissed++);
        });

        await component.InvokeAsync(() => component.Instance.Open());

        // The JS listener reports this very key as well, so answering it here too would close the callout twice.
        component.Find(".bit-clo-cal").AssertDoesNotHear("onkeydown");

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(0, dismissed);
    }

    [TestMethod]
    public void BitCalloutShouldNotListenForEscapeOnThePageWithAnAnchorOfItsOwn()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(false, Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments[3]);
    }

    [TestMethod]
    public void BitCalloutShouldFocusItsTriggerWhenAClickOpensIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        // WebKit leaves the focus where it was on a click, and Escape is answered on the root around the anchor.
        var focus = Steps["BitBlazorUI.Utils.focusClickedTrigger"];

        Assert.AreEqual(1, focus.Count);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, focus[0].Arguments[0]);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveTheFocusToTheContentWhenAClickOpensItWithAutoFocus()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.AutoFocus, true);
        });

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.focusClickedTrigger"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldPutItsContentInTheTabOrderRightAfterItsAnchor()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        // The callout is relocated to the end of the body while it is open, so without this a Tab on the trigger
        // would run straight past it, and one from its last element off the end of the page.
        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-cal").Id, setup[0]);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, setup[6]);
    }

    [TestMethod]
    public async Task BitCalloutShouldHandTheKeyboardOverInOneCallAsItOpens()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
            parameters.Add(p => p.Modal, true);
        });

        await component.InvokeAsync(() => component.Instance.Open());

        // Each piece is a round trip of its own on a server-rendered page, all standing between the click and the
        // focus moving into the callout, so the focus origin, the page-level Escape and the focus trap go together.
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.setupKeyboard"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.storeFocus"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.setupEscape"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.setupFocusTrap"].Count);

        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(true, setup[2]);
        Assert.AreEqual(true, setup[3]);
        Assert.AreEqual(true, setup[5]);

        await component.InvokeAsync(() => component.Instance.Close());

        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.disposeKeyboard"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.disposeEscape"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.disposeFocusTrap"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldNotDivertTheTabIntoItWhenItWasOpenedByHovering()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo").MouseEnter();
        Assert.IsTrue(component.Instance.IsOpen);

        // The keyboard user never asked for a tip the pointer passed over, so a Tab on the trigger moves on.
        Assert.IsNull(Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments[6]);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.setupTabOut"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldPutItsContentInTheTabOrderRightAfterAnExternalAnchor()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
        });

        await component.InvokeAsync(() => component.Instance.Open());

        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual("external-anchor", setup[6]);
    }

    [TestMethod]
    public async Task BitCalloutShouldCloseWhenTheKeyboardTabsOutOfIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        await component.InvokeAsync(() => component.Instance._OnTabOut());

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.disposeKeyboard"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldIgnoreATabOutThatArrivesAfterItClosed()
    {
        var dismissed = 0;

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.OnDismiss, () => dismissed++);
        });

        component.Find(".bit-clo-acn").Click();
        await component.InvokeAsync(() => component.Instance.Close());

        var toggles = Steps["BitBlazorUI.Callouts.toggle"].Count;

        // The report was on its way while something else closed the callout: nothing is left to close, and the JS
        // side is not asked to reposition a callout that is not shown.
        await component.InvokeAsync(() => component.Instance._OnTabOut());
        await component.InvokeAsync(() => component.Instance._OnClose());

        Assert.AreEqual(toggles, Steps["BitBlazorUI.Callouts.toggle"].Count);
        Assert.AreEqual(1, dismissed);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveTheTabOrderToTheFocusTrapWhenItKeepsTheFocus()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(true, setup[5]);
        Assert.IsNull(setup[6]);
    }

    [TestMethod]
    public void BitCalloutShouldHandTheTabOrderOverWhenTrapFocusIsTurnedOnWhileItIsOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        component.Render(parameters => parameters.Add(p => p.TrapFocus, true));

        Assert.AreEqual(1, Steps["BitBlazorUI.Utils.disposeTabOut"].Count);
        Assert.AreEqual(1, Steps["BitBlazorUI.Utils.setupFocusTrap"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotTakePartInTheTabOrderWhenItIsOpenedAtAPoint()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // There is no trigger for the content to sit after.
        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));

        component.WaitForAssertion(() => Assert.AreNotEqual(0, Steps["BitBlazorUI.Callouts.setupKeyboard"].Count));

        Assert.IsNull(Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments[6]);
    }

    [TestMethod]
    public async Task BitCalloutShouldHandTheKeyboardToThePageWhenAnOpenCalloutIsMovedToAPoint()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // Opened from its anchor: the anchor answers Escape, and the content sits after it in the tab order.
        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(false, Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments[3]);

        // Moved to a point while it stays open: the focus is on whatever the point was picked over, so the page
        // takes over Escape and the origin is remembered, and the anchor is no longer the trigger to sit after.
        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));

        component.WaitForAssertion(() => Assert.AreEqual(1, Steps["BitBlazorUI.Utils.disposeTabOut"].Count));

        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(true, setup[2]);
        Assert.AreEqual(true, setup[3]);
        Assert.IsNull(setup[6]);
        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCalloutShouldCloseOnAnEscapePressedBeforeThePageListensForIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        // The call that has the page listen is still on its way as the key goes down inside the callout.
        var setup = Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.setupKeyboard", _ => true);
        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));
        component.WaitForAssertion(() => Assert.AreEqual(1, setup.Invocations.Count));

        component.Find("[id$='-content']").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.IsOpen));
    }

    [TestMethod]
    public void BitCalloutShouldNotCloseOnEscapeWhenNoDismissOnEscape()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-cal").AssertDoesNotHear("onkeydown");

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldCloseOnEscapeFromTheAnchor()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        // The focus stays on the trigger unless the callout was asked to take it, so Escape has to reach
        // the callout from the anchor as well as from inside the callout.
        component.Find(".bit-clo").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldNotCloseOnEscapeFromTheAnchorWhenNoDismissOnEscape()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo").AssertDoesNotHear("onkeydown");

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldIgnoreEscapeFromTheAnchorWhileItIsClosed()
    {
        var toggled = new List<bool>();

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OnToggle, v => toggled.Add(v));
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo").AssertDoesNotHear("onkeydown");

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(0, toggled.Count);
    }

    [TestMethod]
    public void BitCalloutShouldNotCloseOnAnEscapeAnotherOwnsInsideIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        // A field inside the callout clearing, a dropdown inside it closing its list, an IME cancelling a candidate.
        component.InvokeAsync(() => component.Instance._OnEscapeVerdict(true));
        component.Find(".bit-clo-cal").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(component.Instance.IsOpen);

        // The next press is the callout's.
        component.InvokeAsync(() => component.Instance._OnEscapeVerdict(false));
        component.Find(".bit-clo-cal").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldNotCloseOnAnEscapeAnotherOwnsInItsAnchor()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<input />"));
        });

        component.Find(".bit-clo-acn").Click();

        // A field in the anchor that the callout opens from, the way suggestions open under a search field.
        component.InvokeAsync(() => component.Instance._OnEscapeVerdict(true));
        component.Find(".bit-clo").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(component.Instance.IsOpen);

        component.InvokeAsync(() => component.Instance._OnEscapeVerdict(false));
        component.Find(".bit-clo").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldReadTheVerdictOfAnEscapeOnlyOnce()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        component.InvokeAsync(() => component.Instance._OnEscapeVerdict(true));
        component.Find(".bit-clo-cal").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(component.Instance.IsOpen);

        // The answer was given for the press that has been handled, so it does not hold back the one after it.
        component.Find(".bit-clo-cal").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldNotLetANestedEscapeDismissTheCalloutItIsNestedIn()
    {
        var component = RenderComponent<BitCalloutNestedTest>();

        component.Find(".outer-callout .bit-clo-acn").Click();
        component.Find(".inner-callout .bit-clo-acn").Click();

        Assert.IsTrue(component.Instance.Outer.IsOpen);
        Assert.IsTrue(component.Instance.Inner.IsOpen);

        // The anchor of the nested callout sits inside the content of the one it is nested in, and no key is
        // stopped there, so the Escape reaches the outer one's handler too. What Utils.watchNestedEscape sends the
        // outer one as the key goes down through its callout, after the inner one's root has spoken for it.
        component.Instance.Outer._OnEscapeVerdict(true);

        component.Find(".inner-callout").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Instance.Inner.IsOpen);
        Assert.IsTrue(component.Instance.Outer.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldReadEachNestedEscapeVerdictOnce()
    {
        var component = RenderComponent<BitCalloutNestedTest>();

        component.Find(".outer-callout .bit-clo-acn").Click();

        // A verdict answers the one key it was sent for, so the next Escape - pressed in the outer callout itself -
        // is the outer one's again.
        // The outer callout is the first of the two in the page; the inner one sits inside it.
        component.Instance.Outer._OnEscapeVerdict(true);
        component.FindAll(".bit-clo-cal")[0].KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsTrue(component.Instance.Outer.IsOpen);

        component.FindAll(".bit-clo-cal")[0].KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Instance.Outer.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldWatchItsRootAndCalloutForNestedEscapesWhileItIsOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        // The watch rides on the open itself (Callouts.toggle), so it costs no round trip of its own, and goes with
        // the close in the same way.
        var open = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-cal").Id, open[3]);
        Assert.AreEqual(true, open[6]);
        Assert.AreEqual(component.Find(".bit-clo").Id, open[^2]);
        Assert.AreEqual(true, open[^1]);

        component.Find(".bit-clo-acn").Click();

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(false, Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments[6]);
    }

    [TestMethod]
    public void BitCalloutShouldNotLetANestedAnchorClickAutoCloseTheCalloutItIsNestedIn()
    {
        var component = RenderComponent<BitCalloutNestedTest>(parameters =>
        {
            parameters.Add(p => p.AutoCloseOuter, true);
        });

        component.Find(".outer-callout .bit-clo-acn").Click();
        component.Find(".inner-callout .bit-clo-acn").Click();

        // Opening the nested callout is not the interaction an AutoClose callout is waiting to complete,
        // and closing the outer one would take the callout just opened from it along with it.
        Assert.IsTrue(component.Instance.Inner.IsOpen);
        Assert.IsTrue(component.Instance.Outer.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldIgnoreOtherKeys()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-cal").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldCloseOnContentClickWhenAutoClose()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button class=\"item\">Item</button>");
        });

        component.Find(".bit-clo-acn").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-clo-cal").Click();
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldStayOpenOnContentClickWithoutAutoClose()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button class=\"item\">Item</button>");
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-cal").Click();

        Assert.IsTrue(component.Instance.IsOpen);
    }



    [TestMethod]
    public async Task BitCalloutShouldOpenAndCloseProgrammatically()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        await component.InvokeAsync(() => component.Instance.Open());
        Assert.IsTrue(component.Instance.IsOpen);

        // Opening an already open callout is a no-op rather than a re-entry.
        await component.InvokeAsync(() => component.Instance.Open());
        Assert.IsTrue(component.Instance.IsOpen);

        await component.InvokeAsync(() => component.Instance.Close());
        Assert.IsFalse(component.Instance.IsOpen);

        await component.InvokeAsync(() => component.Instance.Toggle());
        Assert.IsTrue(component.Instance.IsOpen);

        await component.InvokeAsync(() => component.Instance.Toggle());
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCalloutShouldOpenAtAPointOnTheScreen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // The point is only rendered for a callout that was opened at one.
        Assert.AreEqual(0, component.FindAll(".bit-clo-pnt").Count);

        await component.InvokeAsync(() => component.Instance.OpenAt(120, 240));

        Assert.IsTrue(component.Instance.IsOpen);

        var point = component.Find(".bit-clo-pnt");
        var style = point.GetAttribute("style");

        Assert.IsTrue(style!.Contains("left:120px"));
        Assert.IsTrue(style.Contains("top:240px"));
        Assert.AreEqual("true", point.GetAttribute("aria-hidden"));

        // The placement is measured against that point rather than against the anchor.
        component.WaitForAssertion(() => Assert.AreNotEqual(0, Steps["BitBlazorUI.Callouts.toggle"].Count));

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(point.Id, arguments[1]);
    }

    [TestMethod]
    public async Task BitCalloutShouldMoveAnOpenCalloutToANewPointWithoutReopeningIt()
    {
        var opened = 0;
        var toggled = new List<bool>();

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnToggle, v => toggled.Add(v));
        });

        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));
        await component.InvokeAsync(() => component.Instance.OpenAt(30, 40));

        var style = component.Find(".bit-clo-pnt").GetAttribute("style");

        Assert.IsTrue(style!.Contains("left:30px"));
        Assert.IsTrue(style.Contains("top:40px"));

        // Nothing about the open state changed for the second call, so nothing is reported for it.
        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(1, opened);
        CollectionAssert.AreEqual(new[] { true }, toggled);

        // The callout never went anywhere, so it is laid out again rather than toggled again: going back
        // through the toggle would replay the entry animation of a menu that has only moved.
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.toggle"].Count);
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.reposition"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldLayTheOpenCalloutOutAgainOnDemand()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // A closed callout has nothing to lay out, and reaching the JS side would place one that is hidden.
        await component.InvokeAsync(() => component.Instance.Reposition());

        Assert.AreEqual(0, Steps["BitBlazorUI.Callouts.reposition"].Count);

        component.Find(".bit-clo-acn").Click();

        await component.InvokeAsync(() => component.Instance.Reposition());

        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.reposition"].Count);

        // Laying it out again is not opening it again: the open state, and what the consumer hears about
        // it, are left exactly as they were.
        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.toggle"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldGiveThePlacementBackToTheAnchorWhenItIsOpenedNormally()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));
        await component.InvokeAsync(() => component.Instance.Close());

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(0, component.FindAll(".bit-clo-pnt").Count);

        var arguments = CalloutSteps.ToggleArguments(Steps.Opens[^1]);

        Assert.AreEqual(component.Find(".bit-clo-acn").Id, arguments[1]);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotOpenAtAPointWhenDisabled()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(0, component.FindAll(".bit-clo-pnt").Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotOpenProgrammaticallyWhenDisabled()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        await component.InvokeAsync(() => component.Instance.Open());
        Assert.IsFalse(component.Instance.IsOpen);

        await component.InvokeAsync(() => component.Instance.Toggle());
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCalloutShouldCloseFromTheJsSideWhenAnotherCalloutTakesOver()
    {
        var dismissed = 0;
        var toggled = new List<bool>();

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OnDismiss, () => dismissed++);
            parameters.Add(p => p.OnToggle, v => toggled.Add(v));
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        await component.InvokeAsync(() => component.Instance.CloseCalloutBeforeAnotherCalloutIsOpened());

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, dismissed);
        CollectionAssert.AreEqual(new[] { true, false }, toggled);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotReportADismissalThatNeverHappened()
    {
        var dismissed = 0;

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OnDismiss, () => dismissed++);
        });

        await component.InvokeAsync(() => component.Instance.CloseCalloutBeforeAnotherCalloutIsOpened());

        Assert.AreEqual(0, dismissed);
    }



    [TestMethod]
    public void BitCalloutShouldFireTheOpenAndToggleCallbacks()
    {
        var opened = 0;
        var dismissed = 0;
        var toggled = new List<bool>();

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnDismiss, () => dismissed++);
            parameters.Add(p => p.OnToggle, v => toggled.Add(v));
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-ovl").Click();

        Assert.AreEqual(1, opened);
        Assert.AreEqual(1, dismissed);
        CollectionAssert.AreEqual(new[] { true, false }, toggled);
    }

    [TestMethod]
    public void BitCalloutShouldFireTheCallbacksForAnIsOpenSetFromOutside()
    {
        var opened = 0;
        var dismissed = 0;

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnDismiss, () => dismissed++);
            parameters.Add(p => p.IsOpen, false);
        });

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));
        component.WaitForAssertion(() => Assert.AreEqual(1, opened));

        component.Render(parameters => parameters.Add(p => p.IsOpen, false));
        component.WaitForAssertion(() => Assert.AreEqual(1, dismissed));
    }

    [TestMethod]
    public void BitCalloutShouldSupportTwoWayBindingOfIsOpen()
    {
        var isOpen = false;

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        Assert.IsTrue(isOpen);

        component.Find(".bit-clo-ovl").Click();
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitCalloutShouldNotChangeAnIsOpenTheParentHoldsWithoutACallback()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-ovl").Click();

        // The state is the parent's to own: without a change callback the callout stays as it was told.
        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldTakeTheDefaultIsOpenWhenIsOpenIsNotSet()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.DefaultIsOpen, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-ocl"));

        // It is only the starting state: the callout manages it itself from there.
        component.Find(".bit-clo-ovl").Click();
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldIgnoreTheDefaultIsOpenWhenIsOpenIsSet()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.DefaultIsOpen, true);
            parameters.Add(p => p.IsOpen, false);
        });

        Assert.IsFalse(component.Instance.IsOpen);
    }



    [TestMethod]
    public void BitCalloutShouldRenderTheArrowWhenAsked()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
        });

        var arrow = component.Find(".bit-clo-arw");

        Assert.AreEqual("true", arrow.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheArrowSizeCustomProperty()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.ArrowSize, 20);
            parameters.Add(p => p.Styles, new BitCalloutClassStyles { Arrow = "opacity:0.5;" });
        });

        var style = component.Find(".bit-clo-arw").GetAttribute("style");

        Assert.IsTrue(style!.Contains("--bit-clo-arw-siz:20px"));

        // The consumer's own styles are still applied, and after the size so they win over it.
        Assert.IsTrue(style.Contains("opacity:0.5"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(0)]
    [DataRow(-4)]
    public void BitCalloutShouldRenderNoArrowStyleWhenNoUsableSizeIsAsked(int? size)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.ArrowSize, size);
        });

        // A size of zero or less would leave no beak at all, so the theme's own size is kept instead.
        Assert.IsNull(component.Find(".bit-clo-arw").GetAttribute("style"));
    }

    [TestMethod]
    public void BitCalloutArrowShouldTakeTheSurfaceOfTheCallout()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.Background, BitColorKind.Secondary);
            parameters.Add(p => p.Border, BitColorKind.Tertiary);
        });

        var arrow = component.Find(".bit-clo-arw");
        var callout = component.Find(".bit-clo-cal");

        foreach (var cssClass in new[] { "bit-clo-bsg", "bit-clo-brd", "bit-clo-btr" })
        {
            Assert.IsTrue(arrow.ClassList.Contains(cssClass), $"arrow is missing {cssClass}");
            Assert.IsTrue(callout.ClassList.Contains(cssClass), $"callout is missing {cssClass}");
        }
    }

    [TestMethod]
    [DataRow(BitColorKind.Primary, "bit-clo-bpg")]
    [DataRow(BitColorKind.Secondary, "bit-clo-bsg")]
    [DataRow(BitColorKind.Tertiary, "bit-clo-btg")]
    [DataRow(BitColorKind.Transparent, "bit-clo-brg")]
    public void BitCalloutShouldRenderTheBackgroundKind(BitColorKind kind, string expectedClass)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Background, kind);
        });

        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    [DataRow(BitColorKind.Primary, "bit-clo-bpr")]
    [DataRow(BitColorKind.Secondary, "bit-clo-bsr")]
    [DataRow(BitColorKind.Tertiary, "bit-clo-btr")]
    [DataRow(BitColorKind.Transparent, "bit-clo-brr")]
    public void BitCalloutShouldRenderTheBorderKind(BitColorKind kind, string expectedClass)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Border, kind);
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.IsTrue(callout.ClassList.Contains("bit-clo-brd"));
        Assert.IsTrue(callout.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheNoShadowClass()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoShadow, true);
        });

        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-nsh"));
    }

    [TestMethod]
    public void BitCalloutShouldDimTheOverlayWhenModal()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
        });

        Assert.IsTrue(component.Find(".bit-clo-ovl").ClassList.Contains("bit-clo-ovm"));
    }

    [TestMethod]
    public void BitCalloutShouldNotDimTheOverlayByDefault()
    {
        var component = RenderComponent<BitCallout>();

        Assert.IsFalse(component.Find(".bit-clo-ovl").ClassList.Contains("bit-clo-ovm"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderNoOverlayWhenThePageKeepsItsOwnClicks()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoOverlay, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-clo-ovl").Count);

        // Everything else about the callout is unchanged: only the element between it and the page is gone.
        Assert.IsNotNull(component.Find(".bit-clo-cal"));
    }

    [TestMethod]
    public void BitCalloutShouldKeepTheOverlayOfAModalCalloutAskedForNone()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.NoOverlay, true);
        });

        // The overlay is what dims the page and holds it still, so a modal callout keeps it.
        Assert.IsTrue(component.Find(".bit-clo-ovl").ClassList.Contains("bit-clo-ovm"));
    }

    [TestMethod]
    public void BitCalloutShouldPassNoOverlayIdToThePositioningWhenItRendersNone()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoOverlay, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        // An empty id is how the JS side is told that there is no overlay to take the outside clicks for
        // this callout, and that the page-level handler has to dismiss it instead.
        Assert.AreEqual(string.Empty, arguments[5]);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheOverlayIdToThePositioningWhenItRendersOne()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-ovl").Id, arguments[5]);
    }

    [TestMethod]
    public void BitCalloutShouldHoldThePageStillWhileAModalOneIsOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var opened = Steps["BitBlazorUI.Utils.lockScroll"][^1];

        // The first argument is the key the hold is counted under; the scroller is the second. The callout has always
        // let the page shift by the width of its scrollbar, so no room is given back.
        CollectionAssert.AreEqual(new object?[] { component.Instance.UniqueId, "body", false }, opened.Arguments.ToArray());

        component.Find(".bit-clo-ovl").Click();

        // The page is handed back its scrolling when the callout that took it away goes, by the key it was held under.
        var closed = Steps["BitBlazorUI.Utils.unlockScroll"][^1];

        Assert.AreEqual(component.Instance.UniqueId, closed.Arguments[0]);
    }

    [TestMethod]
    public void BitCalloutShouldNotHoldThePageStillWhenItIsNotModal()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.lockScroll"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldReleaseThePageWhenModalIsTurnedOffWhileItIsOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        component.Render(parameters =>
        {
            parameters.Add(p => p.Modal, false);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var released = Steps["BitBlazorUI.Utils.unlockScroll"][^1];

        Assert.AreEqual(component.Instance.UniqueId, released.Arguments[0]);
    }



    [TestMethod]
    public void BitCalloutShouldRenderTheSizingCustomProperties()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Width, "20rem");
            parameters.Add(p => p.MinWidth, "10rem");
            parameters.Add(p => p.MaxWidth, "30rem");
            parameters.Add(p => p.MaxHeight, "12rem");
        });

        var callout = component.Find(".bit-clo-cal");
        var style = callout.GetAttribute("style");

        Assert.IsTrue(style!.Contains("--bit-clo-wid:20rem"));
        Assert.IsTrue(style.Contains("--bit-clo-mnw:10rem"));
        Assert.IsTrue(style.Contains("--bit-clo-mxw:30rem"));
        Assert.IsTrue(style.Contains("--bit-clo-mxh:12rem"));

        Assert.IsTrue(callout.ClassList.Contains("bit-clo-mxh"));
        Assert.IsTrue(callout.ClassList.Contains("bit-clo-mxw"));
        Assert.IsTrue(callout.ClassList.Contains("bit-clo-wid"));

        // A callout the consumer caps by hand is no longer the positioning code's to cap.
        Assert.IsFalse(callout.ClassList.Contains("bit-clo-fit"));
    }

    [TestMethod]
    public void BitCalloutShouldDropTheContentWidthFloorForAWidthOfItsOwn()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Width, "20rem");
        });

        // A callout is as wide as its content asks to be, which is a min-width of max-content; that floor
        // would win over the width the consumer asked for, so a callout given one drops it and lets the
        // content wrap inside the width instead of stretching the callout past it.
        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-wid"));
    }

    [TestMethod]
    public void BitCalloutShouldKeepTheContentWidthFloorWhenNoWidthIsAsked()
    {
        var component = RenderComponent<BitCallout>();

        var callout = component.Find(".bit-clo-cal");

        Assert.IsFalse(callout.ClassList.Contains("bit-clo-wid"));
        Assert.IsFalse(callout.ClassList.Contains("bit-clo-mxw"));
    }

    [TestMethod]
    public void BitCalloutShouldCapItselfToTheViewportWhenNothingElseDoes()
    {
        var component = RenderComponent<BitCallout>();

        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-fit"));
    }

    [TestMethod]
    [DataRow(BitResponsiveMode.Panel)]
    [DataRow(BitResponsiveMode.Top)]
    [DataRow(BitResponsiveMode.Bottom)]
    public void BitCalloutShouldCapItselfToTheViewportWhenResponsiveToo(BitResponsiveMode mode)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ResponsiveMode, mode);
        });

        // On the wider screens it is an ordinary callout, and on the small ones a panel no taller than the screen, so
        // the content that does not fit has to scroll in either.
        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-fit"));
    }

    [TestMethod]
    public void BitCalloutShouldLeaveTheCappingToTheNamedScrollContainer()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ScrollContainerId, "scroller");
        });

        Assert.IsFalse(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-fit"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderNoSizingStyleWhenNoneIsAsked()
    {
        var component = RenderComponent<BitCallout>();

        Assert.IsNull(component.Find(".bit-clo-cal").GetAttribute("style"));
    }



    [TestMethod]
    public void BitCalloutShouldRenderTheContentUpFrontByDefault()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        Assert.IsTrue(component.Find(".bit-clo-cal").OuterHtml.Contains("Hello"));
    }

    [TestMethod]
    public void BitCalloutShouldKeepALazyContentOutOfThePageUntilItIsOpened()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        // The callout itself is always rendered: it is the element the positioning code shows and measures.
        Assert.IsNotNull(component.Find(".bit-clo-cal"));
        Assert.AreEqual(0, component.FindAll(".content").Count);

        component.Find(".bit-clo-acn").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".content").Count));

        // Once rendered the content stays, so whatever state it holds survives the callout closing.
        component.Find(".bit-clo-ovl").Click();

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, component.FindAll(".content").Count);
    }

    [TestMethod]
    public void BitCalloutShouldPlaceALazyContentOnlyOnceItIsInThePage()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        component.Find(".bit-clo-acn").Click();

        // The placement is measured against what is in the callout, so the opening waits for the render
        // that puts the content there - but it still gets there.
        component.WaitForAssertion(() => Assert.AreNotEqual(0, Steps["BitBlazorUI.Callouts.toggle"].Count));

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(true, arguments[6]);
    }

    [TestMethod]
    public void BitCalloutShouldRenderALazyContentThatStartsOutOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.DefaultIsOpen, true);
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        Assert.AreEqual(1, component.FindAll(".content").Count);
    }

    [TestMethod]
    public void BitCalloutShouldRenderALazyContentForAnIsOpenSetFromOutside()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.IsOpen, false);
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        Assert.AreEqual(0, component.FindAll(".content").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.IsOpen, true);
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".content").Count));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCalloutShouldPassTheForcedSideToThePositioning(bool noFlip)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Placement, BitPlacement.Top);
            parameters.Add(p => p.NoFlip, noFlip);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(noFlip, arguments[23]);
    }

    [TestMethod]
    [DataRow(nameof(BitCallout.Direction), BitDropDirection.All, 1, (int)BitDropDirection.All)]
    [DataRow(nameof(BitCallout.Dir), BitDir.Rtl, 2, true)]
    [DataRow(nameof(BitCallout.MaxWindowWidth), 500, 3, 500)]
    [DataRow(nameof(BitCallout.Gap), 16, 4, 16)]
    [DataRow(nameof(BitCallout.Placement), BitPlacement.Top, 5, "top")]
    [DataRow(nameof(BitCallout.Alignment), BitPlacement.Center, 6, "center")]
    [DataRow(nameof(BitCallout.NoFlip), true, 7, true)]
    [DataRow(nameof(BitCallout.CollisionPadding), 24, 8, 24)]
    [DataRow(nameof(BitCallout.AlignmentOffset), 12, 9, 12)]
    [DataRow(nameof(BitCallout.ArrowPadding), 20, 10, 20)]
    public void BitCalloutShouldPlaceTheOpenCalloutAnewWhenAPlacementParameterChanges(string name, object value, int index, object expected)
    {
        const string updatePlacement = "BitBlazorUI.Callouts.updatePlacement";

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();
        component.Render();

        // The open itself carries the placement, and a render that changes none of it has nothing to say.
        Assert.AreEqual(0, Steps[updatePlacement].Count);

        component.Render(parameters => parameters.TryAdd(name, value));

        Assert.AreEqual(1, Steps[updatePlacement].Count);
        Assert.AreEqual(component.Find(".bit-clo-cal").Id, Steps[updatePlacement][0].Arguments[0]);
        Assert.AreEqual(expected, Steps[updatePlacement][0].Arguments[index]);

        // It is laid out again, not opened again.
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.toggle"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveAClosedCalloutAloneWhenAPlacementParameterChanges()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Render(parameters => parameters.Add(p => p.CollisionPadding, 24));

        Assert.AreEqual(0, Steps["BitBlazorUI.Callouts.updatePlacement"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheCollisionPaddingToThePositioning()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.CollisionPadding, 24);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(24, arguments[24]);
    }

    [TestMethod]
    public void BitCalloutShouldKeepAFewPixelsFromTheEdgesOfTheScreenByDefault()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(8, arguments[24]);
    }

    [TestMethod]
    public async Task BitCalloutShouldStayClosedWhenALazyOpeningIsClosedAgainImmediately()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        // The first opening of a lazy callout waits for the render that puts its content in the page, so a
        // close that lands around that render must not leave the deferred opening to go through afterwards.
        await component.InvokeAsync(() => component.Instance.Open());
        await component.InvokeAsync(() => component.Instance.Close());

        component.Render();

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.IsFalse(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-ocl"));
    }



    [TestMethod]
    public void BitCalloutShouldRenderNoSectionsByDefault()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        Assert.AreEqual(0, component.FindAll(".bit-clo-hdr").Count);
        Assert.AreEqual(0, component.FindAll(".bit-clo-bdy").Count);
        Assert.AreEqual(0, component.FindAll(".bit-clo-ftr").Count);
        Assert.IsFalse(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-sec"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheHeaderTheBodyAndTheFooter()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Header, Markup("<span>Title</span>"));
            parameters.Add(p => p.Footer, Markup("<span>Actions</span>"));
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.IsTrue(callout.ClassList.Contains("bit-clo-sec"));
        Assert.IsTrue(component.Find(".bit-clo-hdr").OuterHtml.Contains("Title"));
        Assert.IsTrue(component.Find(".bit-clo-bdy").OuterHtml.Contains("Hello"));
        Assert.IsTrue(component.Find(".bit-clo-ftr").OuterHtml.Contains("Actions"));

        // The body is the scroller between them, so the callout is no longer the one being capped.
        Assert.IsFalse(callout.ClassList.Contains("bit-clo-fit"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheBodyForAFooterAlone()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Footer, Markup("<span>Actions</span>"));
            parameters.AddChildContent("<div class=\"content\">Hello</div>");
        });

        Assert.AreEqual(0, component.FindAll(".bit-clo-hdr").Count);
        Assert.IsTrue(component.Find(".bit-clo-bdy").OuterHtml.Contains("Hello"));
        Assert.IsTrue(component.Find(".bit-clo-ftr").OuterHtml.Contains("Actions"));
    }

    [TestMethod]
    public void BitCalloutShouldWireTheSectionsUpInThePositioning()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Header, Markup("<span>Title</span>"));
            parameters.Add(p => p.Footer, Markup("<span>Actions</span>"));
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-bdy").Id, arguments[10]);
        Assert.AreEqual(component.Find(".bit-clo-hdr").Id, arguments[12]);
        Assert.AreEqual(component.Find(".bit-clo-ftr").Id, arguments[13]);
    }

    [TestMethod]
    public void BitCalloutShouldLetTheNamedElementsWinOverTheSectionsItRenders()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Header, Markup("<span>Title</span>"));
            parameters.Add(p => p.Footer, Markup("<span>Actions</span>"));
            parameters.Add(p => p.ScrollContainerId, "scroller");
            parameters.Add(p => p.HeaderId, "my-header");
            parameters.Add(p => p.FooterId, "my-footer");
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual("scroller", arguments[10]);
        Assert.AreEqual("my-header", arguments[12]);
        Assert.AreEqual("my-footer", arguments[13]);
    }

    [TestMethod]
    public void BitCalloutShouldApplyTheCustomClassesAndStylesToTheSections()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Header, Markup("<span>Title</span>"));
            parameters.Add(p => p.Footer, Markup("<span>Actions</span>"));
            parameters.Add(p => p.Classes, new BitCalloutClassStyles
            {
                Header = "custom-header",
                Body = "custom-body",
                Footer = "custom-footer"
            });
            parameters.Add(p => p.Styles, new BitCalloutClassStyles
            {
                Header = "color:red;",
                Body = "color:green;",
                Footer = "color:blue;"
            });
        });

        Assert.IsTrue(component.Find(".bit-clo-hdr").ClassList.Contains("custom-header"));
        Assert.IsTrue(component.Find(".bit-clo-bdy").ClassList.Contains("custom-body"));
        Assert.IsTrue(component.Find(".bit-clo-ftr").ClassList.Contains("custom-footer"));

        Assert.IsTrue(component.Find(".bit-clo-hdr").GetAttribute("style")!.Contains("color:red"));
        Assert.IsTrue(component.Find(".bit-clo-bdy").GetAttribute("style")!.Contains("color:green"));
        Assert.IsTrue(component.Find(".bit-clo-ftr").GetAttribute("style")!.Contains("color:blue"));
    }



    [TestMethod]
    [DataRow(BitResponsiveMode.Panel, null, "bit-clo-end")]
    [DataRow(BitResponsiveMode.Panel, BitPlacement.Start, "bit-clo-sta")]
    [DataRow(BitResponsiveMode.Panel, BitPlacement.End, "bit-clo-end")]
    [DataRow(BitResponsiveMode.Panel, BitPlacement.Left, "bit-clo-lft")]
    [DataRow(BitResponsiveMode.Panel, BitPlacement.Right, "bit-clo-rgt")]
    [DataRow(BitResponsiveMode.Panel, BitPlacement.Center, "bit-clo-end")]
    [DataRow(BitResponsiveMode.Top, null, "bit-clo-top")]
    [DataRow(BitResponsiveMode.Bottom, null, "bit-clo-btm")]
    public void BitCalloutShouldRenderTheResponsivePanelClasses(BitResponsiveMode mode, BitPlacement? position, string expectedClass)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ResponsiveMode, mode);
            parameters.Add(p => p.PanelPlacement, position);
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.IsTrue(callout.ClassList.Contains("bit-clo-res"));
        Assert.IsTrue(callout.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitCalloutShouldNotRenderTheResponsiveClassesWhenTheModeIsNone()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ResponsiveMode, BitResponsiveMode.None);
        });

        Assert.IsFalse(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-res"));
    }



    [TestMethod]
    public void BitCalloutShouldReportItselfAsADialogWhenItTrapsTheFocus()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual("true", callout.GetAttribute("aria-modal"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderNoRoleByDefault()
    {
        var component = RenderComponent<BitCallout>();

        var callout = component.Find(".bit-clo-cal");

        Assert.IsNull(callout.GetAttribute("role"));
        Assert.IsNull(callout.GetAttribute("aria-modal"));

        // The callout takes the focus itself when its content holds nothing focusable of its own.
        Assert.AreEqual("-1", callout.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheGivenRoleAndAriaLabel()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Role, "status");
            parameters.Add(p => p.AriaLabel, "Sync status");
        });

        var callout = component.Find(".bit-clo-cal");

        Assert.AreEqual("status", callout.GetAttribute("role"));
        Assert.AreEqual("Sync status", callout.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCalloutShouldReportItselfAsAGroupWhenItIsGivenANameAndNoRole()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Filters");
        });

        var callout = component.Find(".bit-clo-cal");

        // A name on a plain container is one no screen reader announces.
        Assert.AreEqual("group", callout.GetAttribute("role"));
        Assert.AreEqual("Filters", callout.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCalloutShouldStillReportItselfAsADialogWhenItIsNamedAndTrapsTheFocus()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.AriaLabel, "Filters");
        });

        Assert.AreEqual("dialog", component.Find(".bit-clo-cal").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCalloutShouldLetTheGivenRoleWinOverTheDialogOne()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Role, "alertdialog");
        });

        Assert.AreEqual("alertdialog", component.Find(".bit-clo-cal").GetAttribute("role"));
    }



    [TestMethod]
    public void BitCalloutShouldCarryTheDirectionOverToTheCallout()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        var callout = component.Find(".bit-clo-cal");

        // The callout is relocated to the body while it is open, so it cannot inherit either of these.
        Assert.AreEqual("rtl", callout.GetAttribute("dir"));
        Assert.IsTrue(callout.ClassList.Contains("bit-rtl"));
    }

    [TestMethod]
    public void BitCalloutShouldCarryForceAnimationOverToTheCallout()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ForceAnimation, true);
        });

        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("bit-fam"));
        Assert.IsTrue(component.Find(".bit-clo").ClassList.Contains("bit-fam"));
    }

    [TestMethod]
    public void BitCalloutShouldMarkTheRootWhileItIsOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.IsTrue(component.Find(".bit-clo").ClassList.Contains("bit-clo-opn"));
    }



    [TestMethod]
    public void BitCalloutShouldApplyTheCustomClasses()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.Classes, new BitCalloutClassStyles
            {
                Root = "custom-root",
                Opened = "custom-opened",
                AnchorContainer = "custom-anchor",
                Arrow = "custom-arrow",
                Content = "custom-content",
                Overlay = "custom-overlay"
            });
        });

        Assert.IsTrue(component.Find(".bit-clo").ClassList.Contains("custom-root"));
        Assert.IsTrue(component.Find(".bit-clo").ClassList.Contains("custom-opened"));
        Assert.IsTrue(component.Find(".bit-clo-acn").ClassList.Contains("custom-anchor"));
        Assert.IsTrue(component.Find(".bit-clo-arw").ClassList.Contains("custom-arrow"));
        Assert.IsTrue(component.Find(".bit-clo-cal").ClassList.Contains("custom-content"));
        Assert.IsTrue(component.Find(".bit-clo-ovl").ClassList.Contains("custom-overlay"));
    }

    [TestMethod]
    public void BitCalloutShouldApplyTheCustomStyles()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.Styles, new BitCalloutClassStyles
            {
                Root = "color:red;",
                Opened = "background:blue;",
                AnchorContainer = "padding:4px;",
                Arrow = "opacity:0.5;",
                Content = "margin:2px;",
                Overlay = "cursor:pointer;"
            });
        });

        Assert.IsTrue(component.Find(".bit-clo").GetAttribute("style")!.Contains("color:red"));
        Assert.IsTrue(component.Find(".bit-clo").GetAttribute("style")!.Contains("background:blue"));
        Assert.IsTrue(component.Find(".bit-clo-acn").GetAttribute("style")!.Contains("padding:4px"));
        Assert.IsTrue(component.Find(".bit-clo-arw").GetAttribute("style")!.Contains("opacity:0.5"));
        Assert.IsTrue(component.Find(".bit-clo-cal").GetAttribute("style")!.Contains("margin:2px"));
        Assert.IsTrue(component.Find(".bit-clo-ovl").GetAttribute("style")!.Contains("cursor:pointer"));
    }

    [TestMethod]
    public void BitCalloutShouldNotApplyTheOpenedClassAndStyleWhileClosed()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitCalloutClassStyles { Opened = "custom-opened" });
            parameters.Add(p => p.Styles, new BitCalloutClassStyles { Opened = "background:blue;" });
        });

        var root = component.Find(".bit-clo");

        Assert.IsFalse(root.ClassList.Contains("custom-opened"));
        Assert.IsFalse(root.GetAttribute("style")?.Contains("background:blue") ?? false);
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheIdClassAndStyleOnTheRoot()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Id, "my-callout");
            parameters.Add(p => p.Class, "my-class");
            parameters.Add(p => p.Style, "color:green;");
        });

        var root = component.Find(".bit-clo");

        Assert.AreEqual("my-callout", root.Id);
        Assert.IsTrue(root.ClassList.Contains("my-class"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("color:green"));
    }

    [TestMethod]
    public void BitCalloutShouldRenderTheUnmatchedHtmlAttributesOnTheRoot()
    {
        var component = RenderComponent<BitCalloutHtmlAttributesTest>();

        var root = component.Find(".bit-clo");

        Assert.AreEqual("bit", root.GetAttribute("data-val-test"));
    }

    [TestMethod]
    [DataRow(null, "")]
    [DataRow(BitPlacement.Top, "top")]
    [DataRow(BitPlacement.Bottom, "bottom")]
    [DataRow(BitPlacement.Start, "start")]
    [DataRow(BitPlacement.End, "end")]
    [DataRow(BitPlacement.Left, "left")]
    [DataRow(BitPlacement.Right, "right")]
    public void BitCalloutShouldPassThePreferredSideToThePositioning(BitPlacement? side, string expected)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Placement, side);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var toggle = Steps["BitBlazorUI.Callouts.toggle"];

        // The preferred side, the alignment and the forced side are the last three arguments.
        Assert.AreEqual(expected, toggle[^1].Arguments[21]);
    }

    [TestMethod]
    [DataRow(null, "")]
    [DataRow(BitPlacement.Start, "")]
    [DataRow(BitPlacement.Center, "center")]
    [DataRow(BitPlacement.End, "end")]
    [DataRow(BitPlacement.Left, "left")]
    [DataRow(BitPlacement.Right, "right")]
    [DataRow(BitPlacement.Top, "top")]
    [DataRow(BitPlacement.Bottom, "bottom")]
    [DataRow(BitPlacement.TopAndBottom, "")]
    [DataRow(BitPlacement.StartAndEnd, "")]
    public void BitCalloutShouldPassTheAlignmentToThePositioning(BitPlacement? alignment, string expected)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Alignment, alignment);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var toggle = Steps["BitBlazorUI.Callouts.toggle"];

        // The start-edge default travels as an empty string, which is what every component without the
        // choice passes.
        Assert.AreEqual(expected, toggle[^1].Arguments[22]);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheArrowTheGapAndTheDismissalOptOutToThePositioning()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.Gap, 12);
            parameters.Add(p => p.NoDismissOnOutsideClick, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-arw").Id, arguments[18]);
        Assert.AreEqual(12, arguments[19]);
        Assert.AreEqual(true, arguments[20]);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheScrollDismissalOptOutToThePositioningOnItsOwn()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.NoDismissOnScroll, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        // The page moving under it re-anchors the callout, while an outside click still dismisses it.
        Assert.AreEqual(false, arguments[20]);
        Assert.AreEqual(true, arguments[27]);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheAlignmentOffsetAndTheArrowPaddingToThePositioning()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AlignmentOffset, 24);
            parameters.Add(p => p.ArrowPadding, 32);
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual(24, arguments[25]);
        Assert.AreEqual(32, arguments[26]);
    }

    [TestMethod]
    public void BitCalloutShouldPassNoAlignmentOffsetAndNoArrowPaddingByDefault()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        // Zero is what leaves the callout on the edge the alignment lined it up with, and what leaves the
        // arrow the distance from the corners the placement keeps on its own.
        Assert.AreEqual(0, arguments[25]);
        Assert.AreEqual(0, arguments[26]);
    }

    [TestMethod]
    public void BitCalloutShouldNotPassAnArrowIdWhenNoArrowIsShown()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual("", arguments[18]);
        Assert.AreEqual(false, arguments[20]);
    }

    [TestMethod]
    public void BitCalloutShouldTakeOverTheCappingOfItsOwnContentWhenNothingElseDoesIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        // With no scroll container named, the callout itself is what the positioning code caps to the
        // room the viewport leaves, so a content taller than the screen scrolls inside it.
        Assert.AreEqual(component.Find(".bit-clo-cal").Id, arguments[10]);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveTheCappingToTheNamedScrollContainerInThePositioning()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ScrollContainerId, "scroller");
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual("scroller", arguments[10]);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheRemainingPositioningOptionsToThePositioning()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Direction, BitDropDirection.All);
            parameters.Add(p => p.ResponsiveMode, BitResponsiveMode.Panel);
            parameters.Add(p => p.ScrollOffset, 18);
            parameters.Add(p => p.SetCalloutWidth, true);
            parameters.Add(p => p.FixedCalloutWidth, true);
            parameters.Add(p => p.MaxWindowWidth, 640);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        Assert.AreEqual((int)BitResponsiveMode.Panel, arguments[7]);
        Assert.AreEqual((int)BitDropDirection.All, arguments[8]);
        Assert.AreEqual(true, arguments[9]);
        Assert.AreEqual(18, arguments[11]);
        Assert.AreEqual(true, arguments[14]);
        Assert.AreEqual(true, arguments[15]);
        Assert.AreEqual(640, arguments[16]);
    }

    [TestMethod]
    public void BitCalloutShouldPassTheDefaultPositioningOptions()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var arguments = Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments;

        // A callout that asks for nothing drops above or below its anchor, leaves its direction to the page
        // (the script reads the one the anchor is laid out in), takes the width of its content and is kept
        // within the screen at every window width.
        Assert.AreEqual((int)BitResponsiveMode.None, arguments[7]);
        Assert.AreEqual((int)BitDropDirection.TopAndBottom, arguments[8]);
        Assert.IsNull(arguments[9]);
        Assert.AreEqual(0, arguments[11]);
        Assert.AreEqual(false, arguments[14]);
        Assert.AreEqual(false, arguments[15]);
        Assert.AreEqual(0, arguments[16]);

        // The cap on the scrollable content is the callout's own stylesheet business, so the positioning
        // is always left to decide it against the room the viewport leaves.
        Assert.AreEqual(0, arguments[17]);
    }

    // The placement mirrors a Start and an End in a right-to-left layout. A direction Dir names is handed over as it
    // is; one it leaves to the page (unset) or to the content (Auto) is handed over as unknown, and the script reads
    // the one the anchor is laid out in whenever it places the callout, rather than taking it for left to right.
    [TestMethod,
        DataRow(null, null),
        DataRow(BitDir.Auto, null),
        DataRow(BitDir.Rtl, true),
        DataRow(BitDir.Ltr, false)
    ]
    public void BitCalloutShouldHandTheDirectionItsDirNamesToThePlacement(BitDir? dir, bool? expected)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(expected, Steps["BitBlazorUI.Callouts.toggle"][^1].Arguments[9]);
    }

    [TestMethod]
    public void BitCalloutShouldMoveTheFocusIntoItWhenItOpensWithAutoFocus()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();

        var focus = Steps["BitBlazorUI.Utils.focusFirstElement"];

        Assert.AreEqual(1, focus.Count);
        Assert.AreEqual(component.Find(".bit-clo-cal").Id, focus[^1].Arguments[0]);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveTheFocusOnTheTriggerWithoutAutoFocus()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();

        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.focusFirstElement"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldTakeTheFocusForItselfWhenItTrapsIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            // A trapped callout has to hold the focus to trap it: left on the trigger, the very first Tab
            // would run out of the callout, which only ever sees the keys pressed inside of it.
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();

        var calloutId = component.Find(".bit-clo-cal").Id;
        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(calloutId, Steps["BitBlazorUI.Utils.focusFirstElement"][^1].Arguments[0]);
        Assert.AreEqual(calloutId, setup[0]);
        Assert.AreEqual(true, setup[5]);
    }

    [TestMethod]
    public void BitCalloutShouldTrapTheFocusWhenItIsModal()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            // A dimmed page the keyboard can still Tab into is modal to the eye alone.
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();

        var callout = component.Find(".bit-clo-cal");
        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(callout.Id, setup[0]);
        Assert.AreEqual(true, setup[5]);
        Assert.AreEqual(callout.Id, Steps["BitBlazorUI.Utils.focusFirstElement"][^1].Arguments[0]);
        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual("true", callout.GetAttribute("aria-modal"));
        Assert.AreEqual("dialog", component.Find(".bit-clo-acn").GetAttribute("aria-haspopup"));
    }

    [TestMethod]
    public void BitCalloutShouldLetTheKeyboardBackOutWhenItCloses()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.TrapFocus, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-ovl").Click();

        Assert.AreEqual(component.Find(".bit-clo-cal").Id,
                        Steps["BitBlazorUI.Callouts.disposeKeyboard"][^1].Arguments[0]);
    }

    [TestMethod]
    public void BitCalloutShouldTrapTheFocusWhenItIsTurnedOnWhileItIsOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.setupFocusTrap"].Count);

        component.Render(parameters => parameters.Add(p => p.TrapFocus, true));

        Assert.AreEqual(1, Steps["BitBlazorUI.Utils.setupFocusTrap"].Count);

        component.Render(parameters => parameters.Add(p => p.TrapFocus, false));

        Assert.AreEqual(1, Steps["BitBlazorUI.Utils.disposeFocusTrap"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldHandTheFocusBackToTheAnchorWhenItWasItsToHandBack()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();
        component.Find(".bit-clo-ovl").Click();

        // The element the focus was on goes with the callout, which would leave the keyboard back at the top of the page,
        // so the close hands it back where it was inside - to the anchor it came from, with no origin remembered. Whether
        // it was inside is read by the script, in the same call, before it hides the callout (the browser tests).
        var close = Steps.Closes[^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-cal").Id, close[0]);
        Assert.AreEqual(true, close[1]);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, close[3]);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotNameAnAnchorToHandTheFocusToWithoutOneOfItsOwn()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
            parameters.AddChildContent("<button>Inside</button>");
        });

        await component.InvokeAsync(() => component.Instance.Open());
        await component.InvokeAsync(() => component.Instance.Close());

        var close = Steps.Closes[^1].Arguments;

        Assert.AreEqual(true, close[1]);
        Assert.IsNull(close[3]);
    }

    [TestMethod]
    public void BitCalloutShouldOpenOnHoverOnADeviceThatCanHover()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo").MouseEnter();

        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-clo").MouseLeave();

        // The close waits out HoverCloseDelay on the clock, so the wait is given room for a loaded machine.
        component.WaitForAssertion(() => Assert.IsFalse(component.Instance.IsOpen), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitCalloutShouldStayOpenWhileThePointerIsInTheCallout()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            // Long enough that the pointer arrives in the callout well inside it on a loaded machine too.
            parameters.Add(p => p.HoverCloseDelay, 300);
        });

        component.Find(".bit-clo").MouseEnter();
        component.Find(".bit-clo").MouseLeave();

        // The close is what bridges the gap between the anchor and the callout, so arriving in the callout
        // before the delay is up calls it off: the pointer is on its way to what it is about to read.
        component.Find(".bit-clo-cal").MouseEnter();

        // Well past the delay: a close that was not called off would have landed by now. Read at once, the
        // assertion would pass before the close was ever due.
        await Task.Delay(700);

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCalloutShouldListenForEscapeOnThePageWhenItOpensOnHover()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo").MouseEnter();

        // A hover card is shown while the focus is wherever the user left it, and has to be dismissible from
        // there (WCAG 1.4.13), so the key is listened for on the whole page, leaving the root to its own handler.
        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(component.Find(".bit-clo-cal").Id, setup[0]);
        Assert.AreEqual(true, setup[3]);
        Assert.AreEqual(component.Find(".bit-clo").Id, setup[4]);

        await component.InvokeAsync(() => component.Instance._OnEscape());

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.disposeKeyboard"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldStillCloseOnEscapeFromTheAnchorWhenItOpensOnHover()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo").MouseEnter();
        Assert.IsTrue(component.Instance.IsOpen);

        // The page-level listener leaves the anchor out, so the key pressed on it is the root's to answer.
        component.Find(".bit-clo").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveTheEscapeInsideItToThePageListenerWhenItOpensOnHover()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var dismissed = 0;

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.OnDismiss, () => dismissed++);
        });

        component.Find(".bit-clo").MouseEnter();

        // The JS listener reports this very key as well, so answering it here too would close the callout twice.
        component.Find(".bit-clo-cal").AssertDoesNotHear("onkeydown");

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(0, dismissed);
    }

    [TestMethod]
    public void BitCalloutShouldNotOpenOnHoverOnADeviceThatCannotHover()
    {
        // A tap on a touch screen reports a mouseover of its own, which would fight the click that is also
        // meant to toggle the callout, so the mode turns itself off there.
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(false);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo").MouseEnter();

        Assert.IsFalse(component.Instance.IsOpen);

        // The click is what is left to reach it with.
        component.Find(".bit-clo-acn").Click();

        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitCalloutShouldLetTheOverlayPassThePointerThroughInTheHoverMode()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.OpenOnHover, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // The overlay covers the whole page while the callout is open, so it would otherwise swallow the
        // very mouseover events the mode is driven by.
        Assert.IsTrue(component.Find(".bit-clo-ovl").ClassList.Contains("bit-clo-ovh"));
    }

    [TestMethod]
    public void BitCalloutShouldNotLetTheOverlayPassThePointerThroughWithoutTheHoverMode()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.IsFalse(component.Find(".bit-clo-ovl").ClassList.Contains("bit-clo-ovh"));
    }

    [TestMethod]
    public void BitCalloutShouldRegisterTheSwipeGesturesForAResponsivePanel()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ResponsiveMode, BitResponsiveMode.Bottom);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var setup = Steps["BitBlazorUI.Swipes.setup"];

        Assert.AreEqual(1, setup.Count);
        Assert.AreEqual(component.Find(".bit-clo-cal").Id, setup[^1].Arguments[0]);
        // A sheet is swiped away along the axis it slid in on, and the lock is what takes that axis from
        // the page underneath it.
        Assert.AreEqual("bottom", setup[^1].Arguments[2]);
        Assert.AreEqual((int)BitSwipeOrientation.Vertical, setup[^1].Arguments[4]);
    }

    [TestMethod]
    public void BitCalloutShouldNotRegisterTheSwipeGesturesWithoutAResponsiveMode()
    {
        RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.AreEqual(0, Steps["BitBlazorUI.Swipes.setup"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldRegisterTheSwipeGesturesAgainWhenTheirGeometryChanges()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ResponsiveMode, BitResponsiveMode.Panel);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        // Every input of that geometry is a parameter that can change at runtime - the responsive mode
        // itself can be bound to a media query - so the gestures follow it rather than the first render.
        component.Render(parameters => parameters.Add(p => p.PanelPlacement, BitPlacement.Start));

        Assert.AreEqual(1, Steps["BitBlazorUI.Swipes.dispose"].Count);
        Assert.AreEqual(2, Steps["BitBlazorUI.Swipes.setup"].Count);
        Assert.AreEqual("start", Steps["BitBlazorUI.Swipes.setup"][^1].Arguments[2]);
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, null)]
    [DataRow(BitVisibility.Hidden, "visibility:hidden")]
    [DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitCalloutShouldRespectVisibility(BitVisibility visibility, string? expectedStyle)
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-clo").GetAttribute("style") ?? string.Empty;

        if (expectedStyle is null)
        {
            // A visible callout is the absence of both of the other two, so it is the one case an
            // expected substring cannot state: it is asserted by neither of them being there.
            Assert.IsFalse(style.Contains("visibility:hidden"));
            Assert.IsFalse(style.Contains("display:none"));
        }
        else
        {
            Assert.IsTrue(style.Contains(expectedStyle));
        }
    }

    [TestMethod]
    public void BitCalloutShouldRespectCascadingParams()
    {
        var component = RenderComponent<BitCalloutCascadingParamsTest>();

        var callouts = component.FindComponents<BitCallout>();

        Assert.AreEqual(2, callouts.Count);

        // The first one takes everything from the cascading parameters.
        var first = callouts[0];
        var firstCallout = first.Find(".bit-clo-cal");

        Assert.IsTrue(first.Find(".bit-clo").ClassList.Contains("cascaded"));
        StringAssert.Contains(first.Find(".bit-clo").GetAttribute("style")!, "margin:1px");
        Assert.IsTrue(firstCallout.ClassList.Contains("cascaded-content"));
        Assert.IsTrue(firstCallout.ClassList.Contains("bit-clo-bsg"));
        Assert.IsTrue(firstCallout.ClassList.Contains("bit-clo-btr"));
        Assert.IsTrue(firstCallout.ClassList.Contains("bit-clo-nsh"));
        Assert.IsTrue(firstCallout.ClassList.Contains("bit-clo-res"));
        Assert.IsTrue(firstCallout.ClassList.Contains("bit-clo-sta"));
        Assert.AreEqual("dialog", firstCallout.GetAttribute("role"));
        StringAssert.Contains(firstCallout.GetAttribute("style")!, "--bit-clo-wid:18rem");
        StringAssert.Contains(firstCallout.GetAttribute("style")!, "--bit-clo-mnw:10rem");
        StringAssert.Contains(firstCallout.GetAttribute("style")!, "--bit-clo-mxw:24rem");
        StringAssert.Contains(firstCallout.GetAttribute("style")!, "--bit-clo-mxh:20rem");
        StringAssert.Contains(first.Find(".bit-clo-arw").GetAttribute("style")!, "--bit-clo-arw-siz:16px");

        // A modal callout keeps the overlay the cascade asked it to leave out, and dims it.
        Assert.IsTrue(first.Find(".bit-clo-ovl").ClassList.Contains("bit-clo-ovm"));

        // The lazy content is kept out of the page until the callout is opened.
        Assert.IsFalse(firstCallout.TextContent.Contains("First content"));

        var instance = first.Instance;

        Assert.AreEqual(BitPlacement.Center, instance.Alignment);
        Assert.AreEqual(4, instance.AlignmentOffset);
        Assert.AreEqual(20, instance.ArrowPadding);
        Assert.IsTrue(instance.AutoClose);
        Assert.IsTrue(instance.AutoFocus);
        Assert.AreEqual(12, instance.CollisionPadding);
        Assert.AreEqual(BitDropDirection.All, instance.Direction);
        Assert.IsTrue(instance.FixedCalloutWidth);
        Assert.AreEqual(8, instance.Gap);
        Assert.AreEqual(300, instance.HoverCloseDelay);
        Assert.AreEqual(100, instance.HoverOpenDelay);
        Assert.AreEqual(480, instance.MaxWindowWidth);
        Assert.IsTrue(instance.NoDismissOnEscape);
        Assert.IsTrue(instance.NoDismissOnOutsideClick);
        Assert.IsTrue(instance.NoDismissOnScroll);
        Assert.IsTrue(instance.NoFlip);
        Assert.IsTrue(instance.NoOverlay);
        Assert.IsTrue(instance.OpenOnHover);
        Assert.AreEqual(6, instance.ScrollOffset);
        Assert.IsTrue(instance.SetCalloutWidth);
        Assert.AreEqual(BitPlacement.End, instance.Placement);

        // The second one sets its own values, which the cascading parameters must not overwrite.
        var second = callouts[1];
        var secondCallout = second.Find(".bit-clo-cal");

        Assert.IsTrue(second.Find(".bit-clo").ClassList.Contains("own"));
        Assert.IsFalse(second.Find(".bit-clo").ClassList.Contains("cascaded"));
        Assert.IsTrue(secondCallout.ClassList.Contains("bit-clo-bpg"));
        Assert.IsFalse(secondCallout.ClassList.Contains("bit-clo-bsg"));
        Assert.IsFalse(secondCallout.ClassList.Contains("bit-clo-nsh"));
        Assert.IsNull(secondCallout.GetAttribute("role"));
        StringAssert.Contains(secondCallout.GetAttribute("style")!, "--bit-clo-wid:12rem");
        Assert.AreEqual(0, second.FindAll(".bit-clo-arw").Count);
        Assert.AreEqual(2, second.Instance.Gap);
        Assert.AreEqual(BitPlacement.Top, second.Instance.Placement);

        // What it did not set itself still comes from the cascade.
        Assert.IsTrue(secondCallout.ClassList.Contains("bit-clo-btr"));
        Assert.AreEqual(BitPlacement.Center, second.Instance.Alignment);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveItsPublicCssVariablesOnTheRoot()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.Style, "--bit-Callout-background: tomato; color: blue");
            parameters.Add(p => p.Styles, new BitCalloutClassStyles { Root = "--bit-Callout-radius:0;margin:2px" });
        });

        // The root keeps all of what was written for it, the public variables included.
        var root = component.Find(".bit-clo").GetAttribute("style")!;

        StringAssert.Contains(root, "--bit-Callout-background: tomato");
        StringAssert.Contains(root, "color: blue");
        StringAssert.Contains(root, "--bit-Callout-radius:0");
        StringAssert.Contains(root, "margin:2px");

        // Nothing of it is copied onto the callout, its arrow or its overlay: the variables reach them through the
        // root once they are relocated to the body, so each part writes only what the component composes for it.
        Assert.IsNull(component.Find(".bit-clo-cal").GetAttribute("style"));
        Assert.IsNull(component.Find(".bit-clo-arw").GetAttribute("style"));
        Assert.AreEqual("display:none;", component.Find(".bit-clo-ovl").GetAttribute("style"));
    }

    [TestMethod]
    public void BitCalloutShouldWriteOnlyTheStylesOfAPartOnIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ShowArrow, true);
            parameters.Add(p => p.MaxHeight, "20rem");
            parameters.Add(p => p.ArrowSize, 10);
            parameters.Add(p => p.Style, "--bit-Callout-background: tomato");
            parameters.Add(p => p.Styles, new BitCalloutClassStyles
            {
                Content = "--bit-Callout-background: teal",
                Arrow = "--bit-Callout-background: navy",
                Overlay = "--bit-Callout-overlay-background: gold",
            });
        });

        // The sizing the component composes comes first and the styles of the part last, with nothing of the
        // root's Style between them.
        Assert.AreEqual("--bit-clo-mxh:20rem;--bit-Callout-background: teal", component.Find(".bit-clo-cal").GetAttribute("style"));
        Assert.AreEqual("--bit-clo-arw-siz:10px;--bit-Callout-background: navy", component.Find(".bit-clo-arw").GetAttribute("style"));
        Assert.AreEqual("display:none;--bit-Callout-overlay-background: gold", component.Find(".bit-clo-ovl").GetAttribute("style"));
    }

    [TestMethod]
    public async Task BitCalloutShouldHandTheFocusBackToWhatOpenedItWithoutAnAnchorOfItsOwn()
    {
        // 1: the script remembered an origin.
        Context.JSInterop.Setup<int>("BitBlazorUI.Callouts.open", _ => true).SetResult(1);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
            parameters.AddChildContent("<button>Inside</button>");
        });

        var contentId = component.Find(".bit-clo-cal").Id;

        await component.InvokeAsync(() => component.Instance.Open());

        // What held the focus is remembered before anything moves it, since the callout has no anchor of its
        // own to hand the keyboard back to.
        var setup = Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments;

        Assert.AreEqual(contentId, setup[0]);
        Assert.AreEqual(true, setup[2]);

        await component.InvokeAsync(() => component.Instance.Close());

        // The close hands the focus back where it was inside - to the origin the script remembered under the callout's
        // id, and to no anchor of its own after that.
        var close = Steps.Closes[^1].Arguments;

        Assert.AreEqual(contentId, close[0]);
        Assert.AreEqual(true, close[1]);
        Assert.IsNull(close[3]);
    }

    [TestMethod]
    public async Task BitCalloutShouldRememberTheFocusOriginAnewEveryTimeItOpens()
    {
        Context.JSInterop.Setup<int>("BitBlazorUI.Callouts.open", _ => true).SetResult(1);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
        });

        await component.InvokeAsync(() => component.Instance.Open());
        await component.InvokeAsync(() => component.Instance.Close());
        await component.InvokeAsync(() => component.Instance.Open());

        // The close forgot the origin or handed the focus back to it, so the next opening remembers what has the focus then.
        Assert.HasCount(2, Steps.Opens);
        Assert.AreEqual(true, Steps.Opens[1].Arguments[2]);
    }

    [TestMethod]
    public void BitCalloutShouldNotRememberAFocusOriginWithAnAnchorOfItsOwn()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        // The anchor it renders is where the focus goes back to, so there is nothing else to remember.
        Assert.AreEqual(false, Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments[2]);
    }

    [TestMethod]
    public async Task BitCalloutShouldHandTheFocusToItsAnchorWhenNoOriginIsLeftAtAPoint()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        await component.InvokeAsync(() => component.Instance.OpenAt(10, 20));
        component.WaitForAssertion(() => Assert.AreNotEqual(0, Steps["BitBlazorUI.Callouts.setupKeyboard"].Count));

        // At a point the callout remembers what had the focus, as it has no anchor of its own there.
        Assert.AreEqual(true, Steps["BitBlazorUI.Callouts.setupKeyboard"][^1].Arguments[2]);

        await component.InvokeAsync(() => component.Instance.Close());

        // Where the focus was on the body when the menu opened, or the element it was opened over has left the page, the
        // script finds no origin to hand the focus back to, and left on the body the keyboard would be back at the top of
        // the page: the anchor the callout renders takes it.
        var close = Steps.Closes[^1].Arguments;

        Assert.AreEqual(true, close[1]);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, close[3]);
    }

    [TestMethod]
    public void BitCalloutShouldStopWatchingItsAnchorWhenTheAnchorIsTakenAway()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.disposeAriaPopup"].Count);

        // The JS side watches the container to keep the relationship on whatever the trigger inside it becomes,
        // and the container goes with the anchor.
        component.Render(parameters => parameters.Add(p => p.Anchor, (RenderFragment?)null));

        Assert.AreEqual(1, Steps["BitBlazorUI.Utils.disposeAriaPopup"].Count);

        // An anchor given back is a new container, which is synced from scratch.
        var syncs = Steps["BitBlazorUI.Utils.syncAriaPopup"].Count;

        component.Render(parameters => parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>")));

        Assert.AreEqual(syncs + 1, Steps["BitBlazorUI.Utils.syncAriaPopup"].Count);
    }

    [TestMethod]
    public void BitCalloutShouldLeaveItsOpenedStylesOnTheRootAndNameTheRootToTheCallout()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.Add(p => p.Styles, new BitCalloutClassStyles { Opened = "--bit-Callout-background:red;margin:1px" });
        });

        // The root only carries Styles.Opened while the callout is open.
        Assert.IsFalse((component.Find(".bit-clo").GetAttribute("style") ?? string.Empty).Contains("--bit-Callout-background"));

        component.Find(".bit-clo-acn").Click();

        var root = component.Find(".bit-clo");

        StringAssert.Contains(root.GetAttribute("style")!, "--bit-Callout-background:red");
        StringAssert.Contains(root.GetAttribute("style")!, "margin:1px");
        Assert.IsFalse((component.Find(".bit-clo-cal").GetAttribute("style") ?? string.Empty).Contains("--bit-Callout-"));

        // The callout is a sibling of the root, so the root is named to Callouts.toggle - its last argument - for
        // what it declares, Styles.Opened included, to go on reaching the callout once it is relocated to the body.
        var toggle = Steps["BitBlazorUI.Callouts.toggle"][^1];

        Assert.AreEqual(root.Id, toggle.Arguments[^2]);

        component.Find(".bit-clo-ovl").Click();

        Assert.IsFalse((component.Find(".bit-clo").GetAttribute("style") ?? string.Empty).Contains("--bit-Callout-background"));
    }

    [TestMethod]
    public async Task BitCalloutShouldTakeBackWhatItRegisteredWhenItIsDisposedWhileOpen()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        component.Find(".bit-clo-acn").Click();

        var calloutId = component.Find(".bit-clo-cal").Id;
        var anchorId = component.Find(".bit-clo-acn").Id;

        await Context.DisposeComponentsAsync();

        // The popup is cleared from the JS side, the keyboard handed back with the remembered origin forgotten,
        // the anchor no longer watched, and the page it was holding still let go of - with nothing left on the page
        // to release any of it otherwise.
        Assert.AreEqual(calloutId, Steps["BitBlazorUI.Callouts.clear"][^1].Arguments[0]);

        var keyboard = Steps["BitBlazorUI.Callouts.disposeKeyboard"][^1].Arguments;
        Assert.AreEqual(calloutId, keyboard[0]);
        Assert.AreEqual(true, keyboard[1]);

        Assert.AreEqual(anchorId, Steps["BitBlazorUI.Utils.disposeAriaPopup"][^1].Arguments[0]);

        var held = Steps["BitBlazorUI.Utils.lockScroll"][^1].Arguments;
        Assert.AreEqual(held[0], Steps["BitBlazorUI.Utils.unlockScroll"][^1].Arguments[0]);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotReleaseAPageItNeverHeldWhenItIsDisposed()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        await Context.DisposeComponentsAsync();

        Assert.AreEqual(1, Steps["BitBlazorUI.Callouts.clear"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.lockScroll"].Count);
        Assert.AreEqual(0, Steps["BitBlazorUI.Utils.unlockScroll"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldReleaseTheSwipeGesturesWhenItIsDisposed()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.ResponsiveMode, BitResponsiveMode.Panel);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var calloutId = component.Find(".bit-clo-cal").Id;

        Assert.AreEqual(1, Steps["BitBlazorUI.Swipes.setup"].Count);

        await Context.DisposeComponentsAsync();

        var dispose = Steps["BitBlazorUI.Swipes.dispose"];

        Assert.AreEqual(1, dispose.Count);
        Assert.AreEqual(calloutId, dispose[0].Arguments[0]);
    }

    [TestMethod]
    public void BitCalloutShouldHandTheFocusBackWhenTheParentClosesIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Done</button>");
        });

        // A Done button in the content that closes the callout through the bound IsOpen.
        component.Render(parameters => parameters.Add(p => p.IsOpen, false));

        component.WaitForAssertion(() => Assert.HasCount(1, Steps.Closes));

        var close = Steps.Closes[^1].Arguments;

        Assert.AreEqual(true, close[1]);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, close[3]);
    }

    // On a circuit every call is a round trip the next one waits for, so the callout opens in one call (Callouts.open)
    // and closes in one (Callouts.close), the steps each used to be a call of their own taken in the script.
    [TestMethod]
    public void BitCalloutShouldOpenAndCloseInOneCallEach()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        string[] steps =
        [
            "BitBlazorUI.Callouts.setupKeyboard", "BitBlazorUI.Callouts.toggle", "BitBlazorUI.Utils.lockScroll",
            "BitBlazorUI.Utils.focusFirstElement", "BitBlazorUI.Utils.focusClickedTrigger", "BitBlazorUI.Utils.syncAriaPopup",
            "BitBlazorUI.Utils.containsActiveElement", "BitBlazorUI.Callouts.disposeKeyboard", "BitBlazorUI.Utils.unlockScroll",
            "BitBlazorUI.Utils.restoreFocus"
        ];
        // The relationship is written on the first render, closed, before anything opens.
        var before = steps.ToDictionary(s => s, s => Context.JSInterop.Invocations[s].Count);

        component.Find(".bit-clo-acn").Click();

        Assert.HasCount(1, Steps.Opens);
        Assert.HasCount(0, Steps.Closes);

        component.Find(".bit-clo-ovl").Click();

        Assert.HasCount(1, Steps.Opens);
        Assert.HasCount(1, Steps.Closes);

        foreach (var step in steps)
        {
            Assert.AreEqual(before[step], Context.JSInterop.Invocations[step].Count, $"{step} was called on its own.");
        }

        // What each took: the keyboard trapped, the page held, the focus moved in, the trigger saying it is open; then all
        // of it taken back, the focus handed back and the trigger saying it is closed.
        var anchorId = component.Find(".bit-clo-acn").Id;
        var open = Steps.Opens[0].Arguments;
        Assert.AreEqual(true, open[5]);
        Assert.AreEqual(component.Instance.UniqueId, open[7]);
        Assert.AreEqual(true, open[8]);
        Assert.IsNull(open[9]);
        Assert.AreEqual(anchorId, open[10]);
        Assert.AreEqual(true, CalloutSteps.ToggleArguments(Steps.Opens[0])[6]);

        var close = Steps.Closes[0].Arguments;
        Assert.AreEqual(true, close[1]);
        Assert.AreEqual(component.Instance.UniqueId, close[2]);
        Assert.AreEqual(anchorId, close[4]);
        Assert.AreEqual(false, CalloutSteps.ToggleArguments(Steps.Closes[0])[6]);
    }

    [TestMethod]
    public void BitCalloutShouldFocusTheClickedTriggerInTheCallThatOpensIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        var open = Steps.Opens[^1].Arguments;
        Assert.AreEqual(false, open[8]);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, open[9]);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.focusClickedTrigger"].Count);
    }

    [TestMethod]
    public async Task BitCalloutShouldNotFocusATriggerWhenNothingClickedIt()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        await component.InvokeAsync(() => component.Instance.Open());

        Assert.IsNull(Steps.Opens[^1].Arguments[9]);
    }

    // An opening that waits for the render putting a lazy content in says it is open in the call that opens it, rather
    // than in a call of its own ahead of it; the click it waited from has focused the trigger at once, as before.
    [TestMethod]
    public void BitCalloutShouldSayItIsOpenInTheCallThatOpensItAfterARender()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.LazyRender, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
            parameters.AddChildContent("<button>Inside</button>");
        });

        var syncs = Context.JSInterop.Invocations["BitBlazorUI.Utils.syncAriaPopup"].Count;

        component.Find(".bit-clo-acn").Click();

        component.WaitForAssertion(() => Assert.HasCount(1, Steps.Opens));

        Assert.AreEqual(syncs, Context.JSInterop.Invocations["BitBlazorUI.Utils.syncAriaPopup"].Count);
        Assert.AreEqual(component.Find(".bit-clo-acn").Id, Steps.Opens[0].Arguments[10]);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.focusClickedTrigger"].Count);
        Assert.IsNull(Steps.Opens[0].Arguments[9]);
    }

    // The script hides a callout another one takes over from itself, so what the open set up is taken back in one call
    // without a toggle, and the focus is left to what took over.
    [TestMethod]
    public async Task BitCalloutShouldReleaseWhatItHeldInOneCallWhenAnotherCalloutTakesOver()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        component.Find(".bit-clo-acn").Click();

        await component.InvokeAsync(() => component.Instance.CloseCalloutBeforeAnotherCalloutIsOpened());

        var close = Steps.Closes[^1].Arguments;
        Assert.HasCount(6, close);
        Assert.AreEqual(false, close[1]);
        Assert.AreEqual(component.Instance.UniqueId, close[2]);
        Assert.IsNull(close[3]);
        Assert.IsNull(close[4]);
    }

    [TestMethod]
    public async Task BitCalloutShouldReleaseNothingWhenItHeldNothingAsAnotherCalloutTakesOver()
    {
        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.AnchorId, "external-anchor");
            parameters.Add(p => p.OpenOnHover, false);
        });

        // Opened by its parent before anything was set up for it: nothing to release.
        await component.InvokeAsync(() => component.Instance.CloseCalloutBeforeAnotherCalloutIsOpened());

        Assert.HasCount(0, Steps.Closes);
    }

    // Each step is recorded as taken before the call that takes it, so a close that overtakes an open still on its way takes
    // back exactly what the open took - the page it holds among them.
    [TestMethod]
    public async Task BitCalloutShouldTakeBackWhatAnOpenStillOnItsWayTookWhenItCloses()
    {
        var pending = Context.JSInterop.Setup<int>("BitBlazorUI.Callouts.open", _ => true);

        var component = RenderComponent<BitCallout>(parameters =>
        {
            parameters.Add(p => p.Modal, true);
            parameters.Add(p => p.Anchor, Markup("<button>Anchor</button>"));
        });

        var click = component.Find(".bit-clo-acn").ClickAsync(new MouseEventArgs());

        await component.InvokeAsync(() => component.Instance.Close());

        var close = Steps.Closes[^1].Arguments;
        Assert.AreEqual(component.Instance.UniqueId, close[2]);

        pending.SetResult(0);
        await click;

        // Nothing is left held for the next close to take back again.
        await component.InvokeAsync(() => component.Instance.CloseCalloutBeforeAnotherCalloutIsOpened());
        Assert.HasCount(1, Steps.Closes);
    }
}
