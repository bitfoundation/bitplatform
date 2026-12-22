using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// An event reaches .NET only where something answers it, and renders only where it changed something on screen (R1.3-R1.29
/// of docs/plans/Performance/02-render-scoping.md). On Blazor Server an event that does neither is still a message each
/// way, and in every hosting model a render of the component and its content.
/// </summary>
[TestClass]
public class BitEventRenderTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIServices();
    }

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private static IElement[] Hearing(IRenderedComponent<IComponent> component, string eventName)
        => [.. component.FindAll("*").Where(e => e.Hears(eventName))];

    /// <summary>The renders of the component the act costs.</summary>
    private int Renders(IRenderedComponent<IComponent> component, Action act)
    {
        using var log = RenderLog.Start(Renderer, component);
        act();
        return log.Root;
    }

    // ------------------------------------------------------------------ R1.3, R1.4 spin buttons

    private IRenderedComponent<IComponent> RenderSpinButtons(string name) => name switch
    {
        "NumberField" => (IRenderedComponent<IComponent>)RenderComponent<BitNumberField<int>>(p => p.Add(c => c.Mode, BitSpinButtonMode.Inline)),
        "DatePicker" => RenderComponent<BitDatePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.ShowTimePicker, true)),
        "DateRangePicker" => RenderComponent<BitDateRangePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.ShowTimePicker, true)),
        "TimePicker" => RenderComponent<BitTimePicker>(p => p.Add(c => c.Standalone, true)),
        "Calendar" => RenderComponent<BitCalendar>(p => p.Add(c => c.ShowTimePicker, true)),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    [TestMethod]
    [DataRow("NumberField")]
    [DataRow("DatePicker")]
    [DataRow("DateRangePicker")]
    [DataRow("TimePicker")]
    [DataRow("Calendar")]
    public void ThePointerPassingOverASpinButtonShouldRenderNothing(string name)
    {
        var component = RenderSpinButtons(name);

        // pointerout also fires for every move between the button and the icon inside it.
        Assert.AreEqual(0, Hearing(component, "onpointerout").Length);

        var buttons = Hearing(component, "onpointerleave").Length;
        Assert.IsTrue(buttons >= 2, $"{buttons} spin buttons listen to the pointer leaving them.");

        Assert.AreEqual(0, Renders(component, () =>
        {
            for (var i = 0; i < buttons; i++)
            {
                Hearing(component, "onpointerleave")[i].TriggerEvent("onpointerleave", new PointerEventArgs());
                Hearing(component, "onpointerup")[i].TriggerEvent("onpointerup", new PointerEventArgs());
            }
        }));
    }

    [TestMethod]
    public async Task APressEndedByThePointerLeavingShouldStopSpinning()
    {
        var component = RenderComponent<BitNumberField<int>>(p => p.Add(c => c.Mode, BitSpinButtonMode.Inline));

        var button = Hearing(component, "onpointerdown")[0];
        var press = button.TriggerEventAsync("onpointerdown", new PointerEventArgs { Button = 0 });
        Hearing(component, "onpointerleave")[0].TriggerEvent("onpointerleave", new PointerEventArgs());

        var value = component.Instance.Value;
        Assert.AreNotEqual(0, value);

        await Task.Delay(900);

        Assert.AreEqual(value, component.Instance.Value);
        await press;
    }

    // ------------------------------------------------------------------ R1.8-R1.11 inputs

    private static readonly string[] FieldEvents = ["onclick", "onkeydown", "onkeyup", "onfocus", "onblur"];

    [TestMethod]
    [DataRow(false, "none", "")]
    [DataRow(true, "none", "")]
    [DataRow(false, "OnClick", "onclick")]
    [DataRow(true, "OnClick", "onclick")]
    [DataRow(false, "OnKeyUp", "onkeyup")]
    [DataRow(true, "OnKeyUp", "onkeyup")]
    [DataRow(false, "OnFocus", "onfocus")]
    [DataRow(true, "OnFocus", "onfocus")]
    [DataRow(false, "OnBlur", "onblur")]
    [DataRow(true, "OnBlur", "onblur")]
    [DataRow(false, "OnKeyDown", "onkeydown")]
    [DataRow(true, "OnKeyDown", "onkeydown")]
    [DataRow(false, "OnEnter", "onkeydown")]
    [DataRow(true, "OnEnter", "onkeydown")]
    [DataRow(false, "OnEscape", "onkeydown")]
    [DataRow(true, "OnEscape", "onkeydown")]
    [DataRow(false, "ClearOnEscape", "onkeydown")]
    [DataRow(true, "ClearOnEscape", "onkeydown")]
    public void ATextFieldShouldHearOnlyWhatSomethingAnswers(bool multiline, string setup, string heard)
    {
        var raised = 0;
        var component = RenderComponent<BitTextField>(p =>
        {
            p.Add(c => c.Multiline, multiline);
            p.Add(c => c.DefaultValue, "text");
            if (setup is "OnClick") p.Add(c => c.OnClick, (MouseEventArgs _) => raised++);
            if (setup is "OnKeyUp") p.Add(c => c.OnKeyUp, (KeyboardEventArgs _) => raised++);
            if (setup is "OnFocus") p.Add(c => c.OnFocus, (FocusEventArgs _) => raised++);
            if (setup is "OnBlur") p.Add(c => c.OnBlur, (FocusEventArgs _) => raised++);
            if (setup is "OnKeyDown") p.Add(c => c.OnKeyDown, (KeyboardEventArgs _) => raised++);
            if (setup is "OnEnter") p.Add(c => c.OnEnter, (KeyboardEventArgs _) => raised++);
            if (setup is "OnEscape") p.Add(c => c.OnEscape, (KeyboardEventArgs _) => raised++);
            if (setup is "ClearOnEscape") p.Add(c => c.ClearOnEscape, true).Add(c => c.OnClear, () => raised++);
        });
        var input = component.Find(".bit-tfl-inp");

        CollectionAssert.AreEqual(heard is "" ? [] : new[] { heard }, FieldEvents.Where(input.Hears).ToArray());
        Assert.IsTrue(input.Hears("onfocusin") && input.Hears("onfocusout"), "The focus is followed for the Focused class.");

        if (heard is "") return;

        EventArgs args = heard switch
        {
            "onclick" => new MouseEventArgs(),
            "onkeydown" or "onkeyup" => new KeyboardEventArgs { Key = setup is "OnEnter" ? "Enter" : "Escape" },
            _ => new FocusEventArgs()
        };
        input.TriggerEvent(heard, args);

        Assert.AreEqual(1, raised);
    }

    [TestMethod]
    [DataRow("none", "")]
    [DataRow("OnClick", "onclick")]
    [DataRow("OnKeyUp", "onkeyup")]
    [DataRow("OnFocus", "onfocus")]
    public void ASearchBoxShouldHearOnlyWhatSomethingAnswers(string setup, string heard)
    {
        var component = RenderComponent<BitSearchBox>(p =>
        {
            if (setup is "OnClick") p.Add(c => c.OnClick, (MouseEventArgs _) => { });
            if (setup is "OnKeyUp") p.Add(c => c.OnKeyUp, (KeyboardEventArgs _) => { });
            if (setup is "OnFocus") p.Add(c => c.OnFocus, (FocusEventArgs _) => { });
        });
        var input = component.Find("input");

        CollectionAssert.AreEqual(heard is "" ? [] : new[] { heard }, new[] { "onclick", "onkeyup", "onfocus" }.Where(input.Hears).ToArray());
        Assert.IsTrue(input.Hears("onfocusin"));
    }

    [TestMethod]
    [DataRow("none", "")]
    [DataRow("OnClick", "onclick")]
    [DataRow("OnKeyUp", "onkeyup")]
    [DataRow("OnFocus", "onfocus")]
    [DataRow("OnBlur", "onblur")]
    public void ANumberFieldShouldHearOnlyWhatSomethingAnswers(string setup, string heard)
    {
        var component = RenderComponent<BitNumberField<int>>(p =>
        {
            if (setup is "OnClick") p.Add(c => c.OnClick, (MouseEventArgs _) => { });
            if (setup is "OnKeyUp") p.Add(c => c.OnKeyUp, (KeyboardEventArgs _) => { });
            if (setup is "OnFocus") p.Add(c => c.OnFocus, (FocusEventArgs _) => { });
            if (setup is "OnBlur") p.Add(c => c.OnBlur, (FocusEventArgs _) => { });
        });
        var input = component.Find("input");

        CollectionAssert.AreEqual(heard is "" ? [] : new[] { heard }, FieldEvents.Where(e => e is not "onkeydown" && input.Hears(e)).ToArray());
        Assert.IsTrue(input.Hears("onfocusin") && input.Hears("onfocusout"));
    }

    [TestMethod]
    [DataRow("none")]
    [DataRow("onfocus")]
    [DataRow("onblur")]
    [DataRow("onfocusin")]
    [DataRow("onfocusout")]
    public void ACheckboxAndAToggleShouldHearTheFocusOnlyWhereItIsPassedOn(string heard)
    {
        var raised = 0;
        Action<FocusEventArgs> note = _ => raised++;

        var checkbox = RenderComponent<BitCheckbox>(p =>
        {
            if (heard is "onfocus") p.Add(c => c.OnFocus, note);
            if (heard is "onblur") p.Add(c => c.OnBlur, note);
            if (heard is "onfocusin") p.Add(c => c.OnFocusIn, note);
            if (heard is "onfocusout") p.Add(c => c.OnFocusOut, note);
        });
        var toggle = RenderComponent<BitToggle>(p =>
        {
            if (heard is "onfocus") p.Add(c => c.OnFocus, note);
            if (heard is "onblur") p.Add(c => c.OnBlur, note);
            if (heard is "onfocusin") p.Add(c => c.OnFocusIn, note);
            if (heard is "onfocusout") p.Add(c => c.OnFocusOut, note);
        });

        foreach (var component in new IRenderedComponent<IComponent>[] { checkbox, toggle })
        {
            foreach (var name in new[] { "onfocus", "onblur", "onfocusin", "onfocusout" })
            {
                var hearing = Hearing(component, name);
                Assert.AreEqual(name == heard ? 1 : 0, hearing.Length, $"{component.Instance.GetType().Name} {name}");
                if (name == heard) hearing[0].TriggerEvent(name, new FocusEventArgs());
            }
        }

        Assert.AreEqual(heard is "none" ? 0 : 2, raised);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFieldOfAPickerShouldRenderOncePerFocus(bool listened)
    {
        Action note = () => { };
        IRenderedComponent<IComponent>[] pickers =
        [
            RenderComponent<BitDatePicker>(p => { if (listened) p.Add(c => c.OnFocus, note); }),
            RenderComponent<BitDateRangePicker>(p => { if (listened) p.Add(c => c.OnFocus, note); }),
            RenderComponent<BitTimePicker>(p => { if (listened) p.Add(c => c.OnFocus, note); }),
            RenderComponent<BitCircularTimePicker>(p => { if (listened) p.Add(c => c.OnFocus, note); }),
        ];

        foreach (var picker in pickers)
        {
            var name = picker.Instance.GetType().Name;
            var input = picker.Find("input");
            Assert.AreEqual(listened, input.Hears("onfocus"), name);

            if (listened) continue;

            Assert.AreEqual(1, Renders(picker, () => picker.Find("input").FocusIn()), name);
        }
    }

    // ------------------------------------------------------------------ R1.12-R1.14, R1.23, R1.28

    [TestMethod]
    public void TheDaysOfADateRangePickerShouldRenderOncePerDayPointedAt()
    {
        var component = RenderComponent<BitDateRangePicker>(p =>
        {
            p.Add(c => c.Standalone, true);
            p.Add(c => c.Today, new DateTimeOffset(2024, 6, 12, 0, 0, 0, TimeSpan.Zero));
        });
        IElement Day(int index) => component.FindAll(".bit-dtrp-dbt")[index];

        Assert.AreEqual(0, Hearing(component, "onpointerenter").Length);
        Assert.AreEqual(0, component.FindAll("*").Count(e => e.Hears("onpointerleave") && e.QuerySelector(".bit-dtrp-dbt") is not null));

        Day(10).Click();

        Assert.AreEqual(1, Renders(component, () => Day(14).PointerEnter()));
        Assert.AreEqual(0, Renders(component, () => Day(14).PointerEnter()));

        var grid = component.FindAll("*").Single(e => e.Hears("onpointerleave") && e.QuerySelector(".bit-dtrp-dbt") is not null);
        Assert.AreEqual(1, Renders(component, () => grid.TriggerEvent("onpointerleave", new PointerEventArgs())));
        grid = component.FindAll("*").Single(e => e.Hears("onpointerleave") && e.QuerySelector(".bit-dtrp-dbt") is not null);
        Assert.AreEqual(0, Renders(component, () => grid.TriggerEvent("onpointerleave", new PointerEventArgs())));
        Assert.AreEqual(0, component.FindAll(".bit-dtrp-dhr").Count);
    }

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(true, 0)]
    public void TheDialOfACircularTimePickerShouldRenderItsFocusOnlyForTheWheel(bool noMouseWheel, int renders)
    {
        var component = RenderComponent<BitCircularTimePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.NoMouseWheel, noMouseWheel));

        Assert.AreEqual(renders, Renders(component, () => component.Find(".bit-ctp-clf").Focus()));
        Assert.AreEqual(renders > 0, component.Find(".bit-ctp-clf").Hears("onwheel"));

        // Followed all the same, so a wheel turned on while the dial holds the focus is taken.
        component.Render(p => p.Add(c => c.NoMouseWheel, false));
        Assert.IsTrue(component.Find(".bit-ctp-clf").Hears("onwheel"));
    }

    [TestMethod]
    [DataRow(false, false, false, false, false)]
    [DataRow(true, false, false, true, false)]
    [DataRow(false, true, false, true, true)]
    [DataRow(false, false, true, true, true)]
    public void AnOtpInputShouldFollowTheFocusOnlyWhereItCounts(bool sequential, bool styled, bool listened, bool focusIn, bool focusOut)
    {
        var component = RenderComponent<BitOtpInput>(p =>
        {
            p.Add(c => c.Length, 4);
            p.Add(c => c.Sequential, sequential);
            if (styled) p.Add(c => c.Classes, new BitOtpInputClassStyles { Focused = "focused" });
            if (listened) p.Add(c => c.OnFocusIn, ((FocusEventArgs, int) _) => { }).Add(c => c.OnFocusOut, ((FocusEventArgs, int) _) => { });
        });
        var input = component.FindAll(".bit-otp-inp")[0];

        Assert.AreEqual(focusIn, input.Hears("onfocusin"));
        Assert.AreEqual(focusOut, input.Hears("onfocusout"));

        if (focusIn is false) return;

        // The first input of an empty code is where a Sequential one wants the focus, so only the styling shows it.
        Assert.AreEqual(styled ? 1 : 0, Renders(component, () => component.FindAll(".bit-otp-inp")[0].FocusIn()));
        Assert.AreEqual(styled ? 1 : 0, component.FindAll(".focused").Count);

        // Pulled back from a later input, which costs no render either.
        if (sequential) Assert.AreEqual(0, Renders(component, () => component.FindAll(".bit-otp-inp")[3].FocusIn()));
    }

    [TestMethod]
    public void AnOtpInputShouldNotBringBackAFocusRecordedForAStyleSinceTakenAway()
    {
        var classes = new BitOtpInputClassStyles { Focused = "focused" };
        var component = RenderComponent<BitOtpInput>(p => p.Add(c => c.Length, 4).Add(c => c.Classes, classes));

        component.FindAll(".bit-otp-inp")[1].FocusIn();
        Assert.AreEqual(1, component.FindAll(".focused").Count);

        component.Render(p => p.Add(c => c.Classes, null));
        component.Render(p => p.Add(c => c.Classes, classes));

        Assert.AreEqual(0, component.FindAll(".focused").Count);
    }

    [TestMethod]
    public void ARatingShouldRenderAHoverOnlyWhenItMovesThePreview()
    {
        var component = RenderComponent<BitRating>(p => p.Add(c => c.DefaultValue, 1));

        Assert.AreEqual(1, Renders(component, () => component.FindAll(".bit-rtg-btn")[3].MouseOver()));
        Assert.AreEqual(0, Renders(component, () => component.FindAll(".bit-rtg-btn")[3].MouseOver()));

        var root = Hearing(component, "onmouseleave").Single();
        Assert.AreEqual(1, Renders(component, () => root.TriggerEvent("onmouseleave", new MouseEventArgs())));
        root = Hearing(component, "onmouseleave").Single();
        Assert.AreEqual(0, Renders(component, () => root.TriggerEvent("onmouseleave", new MouseEventArgs())));
    }

    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    public void ARatingShouldHearTheHoverOnlyWhereSomethingFollowsIt(bool listened, bool noPreview)
    {
        var component = RenderComponent<BitRating>(p =>
        {
            p.Add(c => c.NoHoverPreview, noPreview);
            if (listened) p.Add(c => c.OnHoverChange, (double? _) => { });
        });
        var heard = listened || noPreview is false;

        Assert.AreEqual(heard, Hearing(component, "onmouseover").Length > 0);
        Assert.AreEqual(heard, Hearing(component, "onmouseleave").Length > 0);
    }

    [TestMethod]
    public void TheTimeInputsOfADatePickerShouldRenderNothingOnFocus()
    {
        var component = RenderComponent<BitDatePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.ShowTimePicker, true).Add(c => c.ShowSeconds, true));

        var inputs = Hearing(component, "onfocus").Length;
        Assert.AreEqual(3, inputs);

        Assert.AreEqual(0, Renders(component, () =>
        {
            for (var i = 0; i < inputs; i++) Hearing(component, "onfocus")[i].Focus();
        }));
    }

    // ------------------------------------------------------------------ R1.5-R1.7, R1.15-R1.17 surfaces

    private static RenderFragment Markup(string markup) => builder => builder.AddMarkupContent(0, markup);

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public void AModalShouldHearTheKeysOnlyToReportAnEscape(bool own, bool cascaded)
    {
        var reported = 0;
        Action<KeyboardEventArgs> report = _ => reported++;

        var component = Context.Render(builder =>
        {
            builder.OpenComponent<CascadingValue<BitModalParameters>>(0);
            builder.AddComponentParameter(1, "Value", cascaded ? new BitModalParameters { OnEscapeKeyDown = EventCallback.Factory.Create(this, report) } : null);
            builder.AddComponentParameter(2, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<BitModal>(0);
                content.AddComponentParameter(1, nameof(BitModal.IsOpen), true);
                if (own) content.AddComponentParameter(2, nameof(BitModal.OnEscapeKeyDown), EventCallback.Factory.Create(this, report));
                content.CloseComponent();
            }));
            builder.CloseComponent();
        });

        Assert.AreEqual(own || cascaded, component.Find(".bit-mdl").Hears("onkeydown"));
        if ((own || cascaded) is false) return;

        var modal = component.FindComponent<BitModal>();
        Assert.AreEqual(0, Renders((IRenderedComponent<IComponent>)modal, () =>
        {
            component.Find(".bit-mdl").KeyDown(Key.Get('a'));
            component.Find(".bit-mdl").KeyDown(Key.Escape);
        }));
        Assert.AreEqual(1, reported);
    }

    [TestMethod]
    public void APanelShouldHearTheKeysOnlyWhileAnEscapeDoesSomething()
    {
        var component = RenderComponent<BitPanel>();
        bool Hears() => component.Find(".bit-pnl").Hears("onkeydown");

        Assert.IsFalse(Hears(), "closed");

        component.Render(p => p.Add(c => c.IsOpen, true));
        Assert.IsTrue(Hears(), "open");
        Assert.AreEqual(0, Renders(component, () => component.Find(".bit-pnl").KeyDown(Key.Get('a'))));

        component.Render(p => p.Add(c => c.NoDismissOnEscape, true));
        Assert.IsFalse(Hears(), "open, not dismissed by Escape");

        component.Render(p => p.Add(c => c.OnEscapeKeyDown, (KeyboardEventArgs _) => { }));
        Assert.IsTrue(Hears(), "open, not dismissed by Escape but reporting it");

        component.Render(p => p.Add(c => c.Disabled, true));
        Assert.IsFalse(Hears(), "disabled");
    }

    [TestMethod]
    public void ACalloutShouldHearTheKeysOnlyWhileAnEscapeClosesIt()
    {
        var component = RenderComponent<BitCallout>(p =>
        {
            p.Add(c => c.Anchor, Markup("<input />"));
            p.Add(c => c.Content, Markup("<p>content</p>"));
        });

        component.Find(".bit-clo").AssertDoesNotHear("onkeydown", "onmouseenter", "onmouseleave");
        component.Find(".bit-clo-cal").AssertDoesNotHear("onkeydown", "onmouseenter", "onmouseleave");

        component.Find(".bit-clo-acn").Click();

        // Bound by the render that writes the claim, so a press right after it is answered.
        Assert.AreEqual("claim", component.Find(".bit-clo").GetAttribute("data-bit-esc"));
        Assert.AreEqual(0, Renders(component, () =>
        {
            component.Find(".bit-clo").KeyDown(Key.Get('a'));
            component.Find(".bit-clo-cal").KeyDown(Key.Get('a'));
        }));

        component.Find(".bit-clo").KeyDown(Key.Escape);

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.IsFalse(component.Find(".bit-clo-cal").ClassList.Contains("bit-clo-opn"));
        component.Find(".bit-clo").AssertDoesNotHear("onkeydown");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(30)]
    public void ACalloutOpenedAndClosedByTheHoverShouldRenderOnlyForThat(int delay)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);
        var component = RenderComponent<BitCallout>(p =>
        {
            p.Add(c => c.OpenOnHover, true);
            p.Add(c => c.HoverOpenDelay, delay);
            p.Add(c => c.HoverCloseDelay, delay);
            p.Add(c => c.Anchor, Markup("<button>anchor</button>"));
        });

        using var log = RenderLog.Start(Renderer, component);

        component.Find(".bit-clo").MouseEnter();
        component.WaitForAssertion(() => Assert.AreEqual("claim", component.Find(".bit-clo").GetAttribute("data-bit-esc")), Wait);
        var opened = log.Root;
        Assert.IsTrue(opened is 1 or 2, $"{opened} renders to open.");

        // Into the callout and out of it again, which cancels one close and starts another.
        component.Find(".bit-clo-cal").MouseEnter();
        Assert.AreEqual(opened, log.Root);

        component.Find(".bit-clo").MouseLeave();
        component.WaitForAssertion(() => Assert.IsNull(component.Find(".bit-clo").GetAttribute("data-bit-esc")), Wait);
        Assert.IsTrue(log.Root - opened is 1 or 2, $"{log.Root - opened} renders to close.");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ADropMenuShouldHearTheHoverOnlyToOpenOnIt(bool openOnHover)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isHoverDevice").SetResult(true);
        var component = RenderComponent<BitDropMenu>(p => p.Add(c => c.OpenOnHover, openOnHover).Add(c => c.HoverOpenDelay, 20).Add(c => c.HoverCloseDelay, 20));

        foreach (var selector in new[] { ".bit-drm", ".bit-drm-cal" })
        {
            Assert.AreEqual(openOnHover, component.Find(selector).Hears("onmouseenter"));
            Assert.AreEqual(openOnHover, component.Find(selector).Hears("onmouseleave"));
        }

        if (openOnHover is false) return;

        using var log = RenderLog.Start(Renderer, component);

        component.Find(".bit-drm").MouseEnter();
        component.WaitForAssertion(() => Assert.AreEqual("true", component.Find("button").GetAttribute("aria-expanded")), Wait);
        var opened = log.Root;
        Assert.IsTrue(opened is 1 or 2, $"{opened} renders to open.");

        component.Find(".bit-drm").MouseLeave();
        component.WaitForAssertion(() => Assert.AreNotEqual("true", component.Find("button").GetAttribute("aria-expanded")), Wait);
        Assert.IsTrue(log.Root - opened is 1 or 2, $"{log.Root - opened} renders to close.");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(30)]
    public void ATooltipShouldRenderOnceToShowAndOnceToHide(int delay)
    {
        var shown = new List<bool>();
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(c => c.Text, "Tip");
            p.Add(c => c.ShowDelay, delay);
            p.Add(c => c.HideDelay, delay);
            p.AddChildContent("<button>anchor</button>");
        });
        bool Visible() => component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis");
        void Raise(string name, EventArgs args) => component.Find(".bit-ttp").TriggerEvent(name, args);
        var mouse = new PointerEventArgs { PointerType = "mouse" };

        component.Find(".bit-ttp").AssertDoesNotHear("onkeydown");

        using var log = RenderLog.Start(Renderer, component);

        Raise("onpointerenter", mouse);
        component.WaitForAssertion(() => Assert.IsTrue(Visible()), Wait);
        Assert.AreEqual(1, log.Root);
        Assert.IsTrue(component.Find(".bit-ttp").Hears("onkeydown"), "A shown tooltip is dismissed by Escape.");

        Raise("onpointerdown", mouse);
        Raise("onfocusin", new FocusEventArgs());
        Raise("onfocusout", new FocusEventArgs());
        Assert.AreEqual(1, log.Root);

        Raise("onpointerleave", mouse);
        component.WaitForAssertion(() => Assert.IsFalse(Visible()), Wait);
        Assert.AreEqual(2, log.Root);
    }

    [TestMethod]
    public void ATooltipShouldBeOnTheScreenBeforeItsCallbacksHaveAnswered()
    {
        var answer = new TaskCompletionSource();
        var component = RenderComponent<BitTooltip>(p =>
        {
            p.Add(c => c.Text, "Tip");
            p.Add(c => c.OnShow, () => answer.Task);
            p.AddChildContent("<button>anchor</button>");
        });

        component.Find(".bit-ttp").TriggerEvent("onpointerenter", new PointerEventArgs { PointerType = "mouse" });

        Assert.IsTrue(component.Find(".bit-ttp-wrp").ClassList.Contains("bit-ttp-vis"));
        answer.SetResult();
    }

    // ------------------------------------------------------------------ R1.18, R1.24-R1.26, R1.29 lists and navs

    [TestMethod]
    [DataRow(false, true, true, false, false)]
    [DataRow(true, true, true, true, true)]
    [DataRow(true, false, true, false, true)]
    [DataRow(true, true, false, true, false)]
    public void ASwiperShouldFollowThePointerAndTheFocusOnlyForItsAutoPlay(bool autoPlay, bool onHover, bool onFocus, bool mouse, bool focus)
    {
        var component = RenderComponent<BitSwiper>(p =>
        {
            p.Add(c => c.AutoPlay, autoPlay);
            p.Add(c => c.AutoPlayInterval, 60_000);
            p.Add(c => c.PauseOnHover, onHover);
            p.Add(c => c.PauseOnFocus, onFocus);
        });
        var root = component.Find(".bit-swp");

        Assert.AreEqual(mouse, root.Hears("onmouseenter"));
        Assert.AreEqual(mouse, root.Hears("onmouseleave"));
        Assert.AreEqual(focus, root.Hears("onfocusin"));
        Assert.AreEqual(focus, root.Hears("onfocusout"));
    }

    [TestMethod]
    public void ASwiperShouldStillHearTheLeaveOfAPointerItsAutoPlayWasTurnedOffUnder()
    {
        var component = RenderComponent<BitSwiper>(p => p.Add(c => c.AutoPlay, true).Add(c => c.AutoPlayInterval, 60_000).Add(c => c.PauseOnHover, true).Add(c => c.PauseOnFocus, true));

        component.Find(".bit-swp").MouseEnter();
        component.Find(".bit-swp").FocusIn();
        component.Render(p => p.Add(c => c.AutoPlay, false));
        component.Find(".bit-swp").AssertDoesNotHear("onmouseenter", "onfocusin");

        component.Find(".bit-swp").MouseLeave();
        component.Find(".bit-swp").FocusOut();
        component.Render();

        component.Find(".bit-swp").AssertDoesNotHear("onmouseleave", "onfocusout");
    }

    [TestMethod]
    public void TheKeysTypedOnASlideShouldRenderNothing()
    {
        var component = RenderComponent<BitSwiper>();

        Assert.AreEqual(0, Renders(component, () =>
        {
            component.Find(".bit-swp").KeyDown(Key.Get('a'));
            component.Find(".bit-swp").KeyDown(Key.Right + Key.Shift);
        }));

        component.Render(p => p.Add(c => c.Disabled, true));
        component.Find(".bit-swp").AssertDoesNotHear("onkeydown");
    }

    [TestMethod]
    public async Task ASnackBarItemShouldRenderOnlyWhenItsCountdownStopsOrGoesOn()
    {
        var component = RenderComponent<BitSnackBar>(p => p.Add(c => c.AutoDismiss, true).Add(c => c.AutoDismissTime, TimeSpan.FromMinutes(5)));
        await component.InvokeAsync(() => component.Instance.Show("title"));
        IElement Item() => component.Find(".bit-snb-itm");

        Assert.AreEqual(0, Renders(component, () =>
        {
            Item().TriggerEvent("onpointerdown", new PointerEventArgs());
            Item().KeyDown(Key.Get('a'));
            Item().KeyUp(Key.Get('a'));
        }));

        Assert.AreEqual(1, Renders(component, () => Item().PointerEnter()));
        Assert.IsTrue(Item().ClassList.Contains("bit-snb-pau"));

        // Held back twice, and let go only by the second one.
        Assert.AreEqual(0, Renders(component, () => Item().FocusIn()));
        Assert.AreEqual(0, Renders(component, () => Item().PointerLeave()));
        Assert.AreEqual(1, Renders(component, () => Item().FocusOut()));
        Assert.IsFalse(Item().ClassList.Contains("bit-snb-pau"));

        // A leave is still heard once the pause is turned off under the pointer.
        Item().PointerEnter();
        component.Render(p => p.Add(c => c.PauseOnHover, false));
        Assert.IsFalse(Item().Hears("onpointerenter"));
        Item().PointerLeave();
        Assert.IsFalse(Item().ClassList.Contains("bit-snb-pau"));
        Item().AssertDoesNotHear("onpointerleave");
    }

    [TestMethod]
    public void TheFocusOfANavItemShouldRenderNothing()
    {
        var items = Enumerable.Range(0, 3).Select(i => new BitNavItem { Text = $"Item {i}", Key = $"{i}", IsExpanded = true, ChildItems = [new() { Text = "Child", Key = $"{i}-0" }] }).ToList();
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items));

        using var log = RenderLog.Start(Renderer, component);

        for (var i = 0; i < 6; i++) Hearing(component, "onfocusin")[i].FocusIn();

        Assert.AreEqual(0, log.Of(typeof(_BitNavChild<>)));
        Assert.AreEqual(0, log.Root);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheFocusOfANavBarItemShouldRenderOnlyTheTabStopItMoves(bool singleTabStop)
    {
        var items = Enumerable.Range(0, 3).Select(i => new BitNavBarItem { Text = $"Item {i}", Key = $"{i}" }).ToList();
        var component = RenderComponent<BitNavBar<BitNavBarItem>>(p => p.Add(c => c.Items, items).Add(c => c.SingleTabStop, singleTabStop));

        using var log = RenderLog.Start(Renderer, component);
        Hearing(component, "onfocusin")[1].FocusIn();

        Assert.AreEqual(singleTabStop ? 1 : 0, log.Root);
        Assert.AreEqual(singleTabStop ? 3 : 0, log.Of(typeof(_BitNavBarItem<>)));
        if (singleTabStop) CollectionAssert.AreEqual(new[] { "-1", "0", "-1" }, Hearing(component, "onfocusin").Select(e => e.GetAttribute("tabindex")).ToArray());

        Hearing(component, "onfocusin")[1].FocusIn();
        Assert.AreEqual(singleTabStop ? 1 : 0, log.Root);
    }

    [TestMethod]
    public void TheTagsOfATagsInputShouldHearADragOnlyWhileOneOfThemIsDragged()
    {
        var component = RenderComponent<BitTagsInput>(p => p.Add(c => c.AllowReorder, true).Add(c => c.DefaultValue, new List<string> { "a", "b", "c" }));
        IElement Tag(int index) => component.FindAll(".bit-tgi-tag")[index];

        Tag(1).AssertDoesNotHear("ondragenter");
        Assert.IsTrue(Tag(1).Hears("ondrop"));

        Tag(0).DragStart();

        Assert.AreEqual(1, Renders(component, () => Tag(1).DragEnter()));
        Assert.AreEqual(0, Renders(component, () => Tag(1).DragEnter()));
        Assert.IsTrue(Tag(1).ClassList.Contains("bit-tgi-tag-dro"));

        Tag(0).DragEnd();
        Tag(1).AssertDoesNotHear("ondragenter");
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheTabsOfAPivotShouldHearADragOnlyWhileTheyCanBeReordered(bool reorderable)
    {
        var component = RenderComponent<BitPivot>(p =>
        {
            p.Add(c => c.Reorderable, reorderable);
            p.AddChildContent<BitPivotItem>(i => i.Add(c => c.HeaderText, "One"));
            p.AddChildContent<BitPivotItem>(i => i.Add(c => c.HeaderText, "Two"));
        });
        IElement Tab(int index) => component.FindAll("[role=tab]")[index];

        Assert.AreEqual(reorderable, Tab(1).Hears("ondragenter"));
        if (reorderable is false) return;

        // A drag from outside the tabs changes none of them.
        using (var log = RenderLog.Start(Renderer, component))
        {
            Tab(1).DragEnter();
            Assert.AreEqual(0, log.Of<BitPivotItem>());
        }

        Tab(0).DragStart();
        Tab(1).DragEnter();
        Assert.IsTrue(Tab(1).ClassList.Contains("bit-pvti-dro"));
    }
}
