using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using System.Diagnostics;

namespace Bit.BlazorUI.Tests.Components.Inputs.CircularTimePicker;

[TestClass]
public class BitCircularTimePickerTests : BunitTestContext
{
    // The dial reports a pointer as an angle clockwise from 12 o'clock and a distance as a fraction of the
    // radius, so a press on a given number is expressed the same way the JS side would express it.
    private const double OuterRing = 0.9;
    private const double InnerRing = 0.5;

    private static double HourAngle(int hour) => (hour % 12) * 30;

    private static double MinuteAngle(int minute) => minute * 6;

    private static Task Press(IRenderedComponent<BitCircularTimePicker> com, double angle, double distance)
    {
        return com.InvokeAsync(async () =>
        {
            await com.Instance._HandlePointerDown(angle, distance);
            await com.Instance._HandlePointerUp();
        });
    }

    private static Task KeyDown(IRenderedComponent<BitCircularTimePicker> com, string key)
    {
        return com.InvokeAsync(() => com.Find(".bit-ctp-clf").KeyDown(new KeyboardEventArgs { Key = key }));
    }

    private CultureInfo _culture = default!;
    private CultureInfo _uiCulture = default!;

    // A picker left without a Culture reads and writes its time in the culture of the machine, so a test typing
    // "21:00" would be refused on a machine whose culture writes the time with another separator (fi-FI writes
    // "21.00"): the thread is pinned to the invariant culture for every test, and put back afterwards.
    [TestInitialize]
    public void PinCulture()
    {
        _culture = CultureInfo.CurrentCulture;
        _uiCulture = CultureInfo.CurrentUICulture;

        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }

    [TestCleanup]
    public void RestoreCulture()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }



    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerTest(bool isEnabled)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitCircularTimePicker = component.Find(".bit-ctp");

        Assert.AreEqual(isEnabled is false, bitCircularTimePicker.ClassList.Contains("bit-dis"));

        // the callout is a sibling of the root, so the disabled state has to be carried onto it separately
        Assert.AreEqual(isEnabled is false, component.Find(".bit-ctp-cal").ClassList.Contains("bit-dis"));

        // a disabled dial leaves the tab order instead of only looking greyed out
        Assert.AreEqual(isEnabled ? "0" : "-1", component.Find(".bit-ctp-clf").GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow("<div>This is labelTemplate</div>")
    ]
    public void BitCircularTimePickerShouldRenderLabelTemplate(string labelTemplate)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, builder =>
            {
                builder.AddMarkupContent(0, labelTemplate);
            });
        });

        var labelChild = component.Find(".bit-ctp > label").ChildNodes;
        labelChild.MarkupMatches(labelTemplate);
    }

    [TestMethod,
        DataRow("ClockAria")
    ]
    public void BitCircularTimePickerShouldRespectCalloutAriaLabel(string calloutAriaLabel)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutAriaLabel, calloutAriaLabel);
        });

        var callout = component.Find(".bit-ctp-cac");

        Assert.AreEqual(calloutAriaLabel, callout.GetAttribute("aria-label"));
        Assert.AreEqual("dialog", callout.GetAttribute("role"));
    }

    [TestMethod,
        DataRow(true, 1),
        DataRow(false, 0)
    ]
    public void BitCircularTimePickerShouldHandleOnClickEvent(bool isEnabled, int count)
    {
        var clickedValue = 0;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnClick, () => clickedValue++);
        });

        component.Find(".bit-ctp-wrp").Click();

        Assert.AreEqual(count, clickedValue);
    }

    [TestMethod,
        DataRow("HourGlass")
    ]
    public void BitCircularTimePickerShouldAcceptIcon(string iconName)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
        });

        var icon = component.Find(".bit-ctp-ico");

        Assert.IsTrue(icon.ClassList.Contains($"bit-icon--{iconName}"));
    }

    [TestMethod,
        DataRow("Select a time..."),
        DataRow(null)
    ]
    public void BitCircularTimePickerShouldRespectPlaceholder(string placeholder)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Placeholder, placeholder);
        });

        var input = component.Find(".bit-ctp-inp");

        if (placeholder is not null)
        {
            Assert.IsTrue(input.HasAttribute("placeholder"));
            Assert.AreEqual(placeholder, input.GetAttribute("placeholder"));
        }
        else
        {
            Assert.IsFalse(input.HasAttribute("placeholder"));
        }
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRenderStandaloneInput()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        Assert.IsNotNull(component.Find("input.bit-input-hidden"));

        // a standalone picker has no callout to dismiss, so it renders neither the overlay nor a close button
        Assert.AreEqual(0, component.FindAll(".bit-ctp-ovl").Count);
        Assert.AreEqual(0, component.FindAll(".bit-ctp-cbn").Count);
    }

    [TestMethod]
    public void BitCircularTimePickerCalloutHtmlAttributesTest()
    {
        var calloutHtmlAttributes = new Dictionary<string, object>
        {
            { "data-test", "data-value" }
        };

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutHtmlAttributes, calloutHtmlAttributes);
        });

        var callout = component.Find(".bit-ctp-cac");

        Assert.AreEqual("data-value", callout.GetAttribute("data-test"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectDefaultValue()
    {
        var defaultValue = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, defaultValue);
            // the field writes the value with the time separator of the culture, so the one it is read
            // back against is pinned rather than left to whatever the machine running the test is set to
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        Assert.AreEqual(defaultValue, component.Instance.Value);
        Assert.AreEqual("10:30", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }



    #region dial geometry

    [TestMethod,
        DataRow(12, 0),   // the top of the 12-hour ring is 12, which is midnight in the AM half
        DataRow(1, 1),
        DataRow(3, 3),
        DataRow(11, 11)
    ]
    public async Task BitCircularTimePickerTwelveHourDialShouldSelectTheNumberItPointsAt(int number, int expectedHour)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(0, 0, 0));
        });

        await Press(component, HourAngle(number), OuterRing);

        Assert.AreEqual(expectedHour, component.Instance.Value!.Value.Hours);
    }

    [TestMethod,
        DataRow(0, 0),    // the top of the outer ring is 00
        DataRow(1, 13),
        DataRow(5, 17),
        DataRow(11, 23)
    ]
    public async Task BitCircularTimePickerTwentyFourHourOuterRingShouldSelectTheAfternoonHours(int section, int expectedHour)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, new TimeSpan(0, 0, 0));
        });

        await Press(component, section * 30, OuterRing);

        Assert.AreEqual(expectedHour, component.Instance.Value!.Value.Hours);
    }

    [TestMethod,
        DataRow(0, 12),   // the top of the inner ring is 12
        DataRow(1, 1),
        DataRow(5, 5),
        DataRow(11, 11)
    ]
    public async Task BitCircularTimePickerTwentyFourHourInnerRingShouldSelectTheMorningHours(int section, int expectedHour)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, new TimeSpan(0, 0, 0));
        });

        await Press(component, section * 30, InnerRing);

        Assert.AreEqual(expectedHour, component.Instance.Value!.Value.Hours);
    }

    [TestMethod,
        DataRow(0),      // the top of the minute ring is 00
        DataRow(5),
        DataRow(30),
        DataRow(59)
    ]
    public async Task BitCircularTimePickerMinuteDialShouldSelectTheMinuteItPointsAt(int minute)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
        });

        await Press(component, MinuteAngle(minute), OuterRing);

        Assert.AreEqual(minute, component.Instance.Value!.Value.Minutes);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldMoveToTheMinuteViewAfterAnHourIsPicked()
    {
        var views = new List<BitCircularTimePickerView>();

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.OnViewChange, v => views.Add(v));
        });

        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);

        await Press(component, HourAngle(3), OuterRing);

        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);
        CollectionAssert.AreEqual(new[] { BitCircularTimePickerView.Minute }, views);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldNotChangeTheTimeWhenReadOnly()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(4, 20, 0));
        });

        await Press(component, HourAngle(9), OuterRing);

        Assert.AreEqual(new TimeSpan(4, 20, 0), component.Instance.Value);

        // a read-only dial does not move on to the minutes either, since there was no pick to follow
        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
    }

    #endregion



    #region am / pm

    [TestMethod]
    public async Task BitCircularTimePickerPmShouldKeepNoonAsNoon()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(12, 0, 0));
        });

        await component.InvokeAsync(() => component.FindAll(".bit-ctp-apb")[1].Click());

        Assert.AreEqual(new TimeSpan(12, 0, 0), component.Instance.Value);
    }

    [TestMethod,
        DataRow(0, 12),
        DataRow(5, 17),
        DataRow(11, 23),
        DataRow(17, 17)
    ]
    public async Task BitCircularTimePickerPmShouldMoveTheHourIntoTheAfternoon(int hour, int expected)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(hour, 0, 0));
        });

        await component.InvokeAsync(() => component.FindAll(".bit-ctp-apb")[1].Click());

        Assert.AreEqual(new TimeSpan(expected, 0, 0), component.Instance.Value);
    }

    [TestMethod,
        DataRow(12, 0),
        DataRow(17, 5),
        DataRow(23, 11),
        DataRow(5, 5)
    ]
    public async Task BitCircularTimePickerAmShouldMoveTheHourIntoTheMorning(int hour, int expected)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(hour, 0, 0));
        });

        await component.InvokeAsync(() => component.FindAll(".bit-ctp-apb")[0].Click());

        Assert.AreEqual(new TimeSpan(expected, 0, 0), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerWithoutAValueShouldReadAsAm()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
        });

        var buttons = component.FindAll(".bit-ctp-apb");

        Assert.AreEqual("true", buttons[0].GetAttribute("aria-pressed"));
        Assert.AreEqual("false", buttons[1].GetAttribute("aria-pressed"));
    }

    #endregion



    #region edit modes

    [TestMethod]
    public void BitCircularTimePickerOnlyMinutesShouldStartOnTheMinuteView()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
        });

        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);

        // the minute ring carries the twelve five-minute marks
        var numbers = component.FindAll(".bit-ctp-num");
        Assert.AreEqual(12, numbers.Count);
        Assert.AreEqual("00", numbers[0].TextContent);
        Assert.AreEqual("55", numbers[11].TextContent);
    }

    [TestMethod]
    public async Task BitCircularTimePickerOnlyHoursShouldProduceAValueFromASingleHourPick()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyHours);
        });

        await Press(component, HourAngle(0), InnerRing);

        Assert.AreEqual(new TimeSpan(12, 0, 0), component.Instance.Value);

        // and it stays on the hours, since the minutes are not editable in this mode
        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerOnlyMinutesShouldProduceAValueFromASingleMinutePick()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
        });

        await Press(component, MinuteAngle(45), OuterRing);

        Assert.AreEqual(new TimeSpan(0, 45, 0), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerSingleEditModesShouldNotRenderTheViewSwitchButtons()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyHours);
        });

        Assert.AreEqual(0, component.FindAll(".bit-ctp-txt button").Count);
        Assert.AreEqual(0, component.FindAll("button.bit-ctp-txt").Count);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldRespectStartView()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Minute);
        });

        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);

        // the toolbar reflects it: the minute button is the pressed one
        var buttons = component.FindAll("button.bit-ctp-txt");
        Assert.AreEqual("false", buttons[0].GetAttribute("aria-pressed"));
        Assert.AreEqual("true", buttons[1].GetAttribute("aria-pressed"));

        await component.InvokeAsync(() => component.Instance.SwitchView(BitCircularTimePickerView.Hour));

        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerSwitchViewShouldBeRefusedByASingleEditMode()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyHours);
        });

        await component.InvokeAsync(() => component.Instance.SwitchView(BitCircularTimePickerView.Minute));

        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
    }

    #endregion



    #region steps

    [TestMethod,
        DataRow(2, 0),
        DataRow(3, 5),
        DataRow(7, 5),
        DataRow(8, 10),
        DataRow(58, 0)   // rounding past the top of the hour wraps back onto 00
    ]
    public async Task BitCircularTimePickerShouldSnapTheMinuteToTheStep(int pointedAt, int expected)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.MinuteStep, 5);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 20, 0));
        });

        await Press(component, MinuteAngle(pointedAt), OuterRing);

        Assert.AreEqual(expected, component.Instance.Value!.Value.Minutes);
    }

    [TestMethod]
    public void BitCircularTimePickerHourStepShouldDimTheHoursInBetween()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 3);
        });

        var numbers = component.FindAll(".bit-ctp-num");

        // the 24-hour dial renders 13..23 and 00 on the outer ring, then 01..12 on the inner one
        var enabled = numbers.Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                             .Select(n => int.Parse(n.TextContent))
                             .OrderBy(h => h)
                             .ToArray();

        CollectionAssert.AreEqual(new[] { 0, 3, 6, 9, 12, 15, 18, 21 }, enabled);
    }

    [TestMethod]
    public void BitCircularTimePickerMinuteStepShouldDimTheMarksInBetween()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 0, 15, 30, 45 }, enabled);
    }

    // A step as large as the whole ring leaves :00 as its only value, so a press has to round onto it rather
    // than onto a value the same step then refuses - which used to leave the whole ring dead to the pointer.
    [TestMethod]
    public async Task BitCircularTimePickerAFullRangeMinuteStepShouldRoundOntoTheOnlyValueItLeaves()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.MinuteStep, 60);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 20, 0));
        });

        await Press(component, MinuteAngle(35), OuterRing);

        Assert.AreEqual(0, component.Instance.Value!.Value.Minutes);
    }

    #endregion



    #region selectable range

    [TestMethod]
    public void BitCircularTimePickerShouldDimTheHoursOutsideTheRange()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 30, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 15, 0));
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .OrderBy(h => h)
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 }, enabled);
    }

    // A bound outside of a day is a time of day all the same. The dial used to read the parts of it - a MaxTime
    // of 26:00 has an Hours of 2, which left only the first three hours on the ring - while the typed input
    // compared the whole span and accepted everything, so the two disagreed about the same value.
    [TestMethod]
    public void BitCircularTimePickerShouldClampABoundThatFallsOutsideOfADay()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.MaxTime, new TimeSpan(26, 0, 0));
        });

        var dimmed = component.FindAll(".bit-ctp-num").Where(n => n.ClassList.Contains("bit-ctp-dis")).ToArray();

        Assert.AreEqual(0, dimmed.Length);

        component.Find(".bit-ctp-inp").Input("21:00");

        Assert.AreEqual(new TimeSpan(21, 0, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldRefuseAnHourOutsideTheRange()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
            // pinned to the hours so the second press below lands on the hour ring rather than on the minute
            // ring the picker would otherwise have moved on to
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyHours);
        });

        await Press(component, 3 * 30, OuterRing); // 15 on the outer ring - inside the range

        Assert.AreEqual(15, component.Instance.Value!.Value.Hours);

        await Press(component, 9 * 30, OuterRing); // 21 on the outer ring - outside it

        Assert.AreEqual(15, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerARefusedPressShouldNotSettleTheView()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.AllowedHours, h => h == 9);
        });

        await Press(component, 3 * 30, OuterRing); // 15 on the outer ring - ruled out

        Assert.IsNull(component.Instance.Value);

        // nothing was picked, so the dial has nothing to move on from
        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);

        await Press(component, HourAngle(9), InnerRing); // 09 on the inner ring - allowed

        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);
        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerARefusedPressShouldNotCloseAnAutoClosePicker()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyHours);
            parameters.Add(p => p.AllowedHours, h => h == 9);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await Press(component, 3 * 30, OuterRing);

        Assert.IsTrue(isOpen);

        await Press(component, HourAngle(9), InnerRing);

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitCircularTimePickerTwelveHourDialShouldOpenOnTheHalfThatCanBeUsed()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.MinTime, new TimeSpan(14, 0, 0));
        });

        // every morning hour is ruled out, so an empty picker starts on the afternoon rather than on twelve
        // dimmed numbers
        var buttons = component.FindAll(".bit-ctp-apb");
        Assert.AreEqual("false", buttons[0].GetAttribute("aria-pressed"));
        Assert.AreEqual("true", buttons[1].GetAttribute("aria-pressed"));

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Count();

        Assert.AreEqual(10, enabled); // 14 through 23
    }

    [TestMethod]
    public void BitCircularTimePickerShouldBoundTheMinutesInsideTheBoundaryHourOnly()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 30, 0));
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
            parameters.Add(p => p.DefaultValue, new TimeSpan(8, 30, 0));
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 30, 35, 40, 45, 50, 55 }, enabled);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectTheAllowedValuePredicates()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedHours, h => h is >= 9 and <= 11);
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .OrderBy(h => h)
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 9, 10, 11 }, enabled);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldMarkTheUnselectableNumbersAsAriaDisabled()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedHours, h => h == 9);
        });

        var numbers = component.FindAll(".bit-ctp-num");

        Assert.AreEqual(23, numbers.Count(n => n.GetAttribute("aria-disabled") == "true"));
        Assert.AreEqual(1, numbers.Count(n => n.HasAttribute("aria-disabled") is false));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRejectATypedTimeOutsideTheRange()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.InvalidErrorMessage, "out of range");
        });

        component.Find(".bit-ctp-inp").Input("07:00");

        Assert.IsNull(component.Instance.Value);

        component.Find(".bit-ctp-inp").Input("09:00");

        Assert.AreEqual(new TimeSpan(9, 0, 0), component.Instance.Value);

        component.Find(".bit-ctp-inp").Input("18:00");

        Assert.AreEqual(new TimeSpan(9, 0, 0), component.Instance.Value);
    }

    #endregion



    #region seconds

    [TestMethod]
    public void BitCircularTimePickerShowSecondsShouldAddAThirdPartToTheToolbar()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 15));
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        var buttons = component.FindAll("button.bit-ctp-txt");

        Assert.AreEqual(3, buttons.Count);
        Assert.AreEqual("09", buttons[0].TextContent.Trim());
        Assert.AreEqual("30", buttons[1].TextContent.Trim());
        Assert.AreEqual("15", buttons[2].TextContent.Trim());

        // and the value is written with the seconds it now carries
        Assert.AreEqual("09:30:15", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitCircularTimePickerWithoutShowSecondsShouldKeepTheToolbarAtTwoParts()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 15));
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        Assert.AreEqual(2, component.FindAll("button.bit-ctp-txt").Count);
        Assert.AreEqual("09:30", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldWalkTheHourMinuteSecondViewsInTurn()
    {
        var views = new List<BitCircularTimePickerView>();

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.OnViewChange, v => views.Add(v));
        });

        await Press(component, HourAngle(3), OuterRing);
        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);

        await Press(component, MinuteAngle(20), OuterRing);
        Assert.AreEqual(BitCircularTimePickerView.Second, component.Instance.View);

        await Press(component, MinuteAngle(45), OuterRing);

        // the second is the last part, so the dial stays on it
        Assert.AreEqual(BitCircularTimePickerView.Second, component.Instance.View);
        Assert.AreEqual(new TimeSpan(15, 20, 45), component.Instance.Value);

        CollectionAssert.AreEqual(new[] { BitCircularTimePickerView.Minute, BitCircularTimePickerView.Second }, views);
    }

    [TestMethod]
    public async Task BitCircularTimePickerAutoCloseShouldWaitForTheSecondWhenTheSecondsAreShown()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await Press(component, HourAngle(3), OuterRing);
        Assert.IsTrue(isOpen);

        await Press(component, MinuteAngle(30), OuterRing);
        Assert.IsTrue(isOpen);

        await Press(component, MinuteAngle(10), OuterRing);
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public async Task BitCircularTimePickerOnlySecondsShouldEditNothingElse()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlySeconds);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 0));
        });

        Assert.AreEqual(BitCircularTimePickerView.Second, component.Instance.View);

        // the mode brings the seconds along on its own, so the read-out has all three parts
        Assert.AreEqual("09:30:00", component.Find("span.bit-ctp-txt").TextContent.Trim());

        await Press(component, MinuteAngle(25), OuterRing);

        Assert.AreEqual(new TimeSpan(9, 30, 25), component.Instance.Value);
        Assert.AreEqual(BitCircularTimePickerView.Second, component.Instance.View);
    }

    [TestMethod]
    public void BitCircularTimePickerSecondStepShouldDimTheMarksInBetween()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.SecondStep, 15);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlySeconds);
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 0, 15, 30, 45 }, enabled);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldSnapTheSecondToTheStep()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.SecondStep, 10);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlySeconds);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await Press(component, MinuteAngle(24), OuterRing);

        Assert.AreEqual(20, component.Instance.Value!.Value.Seconds);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectTheAllowedSeconds()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedSeconds, s => s is 0 or 30);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlySeconds);
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 0, 30 }, enabled);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldBoundTheSecondsInsideTheBoundaryMinuteOnly()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 30, 20));
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlySeconds);
            parameters.Add(p => p.DefaultValue, new TimeSpan(8, 30, 20));
        });

        var enabled = component.FindAll(".bit-ctp-num")
                               .Where(n => n.ClassList.Contains("bit-ctp-dis") is false)
                               .Select(n => int.Parse(n.TextContent))
                               .ToArray();

        CollectionAssert.AreEqual(new[] { 20, 25, 30, 35, 40, 45, 50, 55 }, enabled);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldPullTheSecondBackIntoRangeWithTheMinute()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 30, 40));
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Minute);
            parameters.Add(p => p.DefaultValue, new TimeSpan(8, 45, 0));
        });

        // 08:30 is the boundary minute, so a second before :40 cannot stay
        await Press(component, MinuteAngle(30), OuterRing);

        Assert.AreEqual(new TimeSpan(8, 30, 40), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldKeepTheSecondsOfTheValueWithoutShowingThem()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 45));
        });

        await Press(component, 3 * 30, OuterRing); // 15 on the outer ring

        Assert.AreEqual(new TimeSpan(15, 30, 45), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerKeyboardShouldMoveTheSecond()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.SecondStep, 5);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlySeconds);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 10));
        });

        await KeyDown(component, "ArrowUp");
        Assert.AreEqual(15, component.Instance.Value!.Value.Seconds);

        await KeyDown(component, "ArrowDown");
        Assert.AreEqual(10, component.Instance.Value!.Value.Seconds);

        await KeyDown(component, "End");
        Assert.AreEqual(55, component.Instance.Value!.Value.Seconds);

        await KeyDown(component, "Home");
        Assert.AreEqual(0, component.Instance.Value!.Value.Seconds);
    }

    [TestMethod]
    public async Task BitCircularTimePickerSwitchViewShouldRefuseTheSecondsWhenTheyAreNotShown()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        await component.InvokeAsync(() => component.Instance.SwitchView(BitCircularTimePickerView.Second));

        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);

        component.Render(parameters => parameters.Add(p => p.ShowSeconds, true));

        await component.InvokeAsync(() => component.Instance.SwitchView(BitCircularTimePickerView.Second));

        Assert.AreEqual(BitCircularTimePickerView.Second, component.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldLeaveTheSecondViewWhenTheSecondsAreTakenAway()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
        });

        await component.InvokeAsync(() => component.Instance.SwitchView(BitCircularTimePickerView.Second));

        Assert.AreEqual(BitCircularTimePickerView.Second, component.Instance.View);

        component.Render(parameters => parameters.Add(p => p.ShowSeconds, false));

        // the dial cannot stay on a ring the picker no longer carries
        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
        Assert.AreEqual(2, component.FindAll("button.bit-ctp-txt").Count);
    }

    [TestMethod]
    public void BitCircularTimePickerASecondStartViewShouldFallBackWhenTheSecondsAreNotShown()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Second);
        });

        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);

        var withSeconds = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Second);
        });

        Assert.AreEqual(BitCircularTimePickerView.Second, withSeconds.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerClearShouldEmptyTheSecondsToo()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 45));
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        Assert.IsNull(component.Instance.Value);
        Assert.AreEqual("--", component.FindAll("button.bit-ctp-txt")[2].TextContent.Trim());
    }

    [TestMethod]
    public void BitCircularTimePickerShouldKeepWhatIsTypedUntilTheValueMoves()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.NoValidate, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, new TimeSpan(9, 30, 0));
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        component.AssertBoundToTheBrowsersText(Renderer, "bit-ctp-inp");

        var firstText = component.Find(".bit-ctp-inp").GetAttribute("value");

        // NoValidate leaves the value alone on a text that does not parse, and the field goes on showing that text
        // rather than the value's: the input is bound, so the text of the value would be written over the keys typed.
        component.Find(".bit-ctp-inp").Input("not a time");

        Assert.AreEqual(new TimeSpan(9, 30, 0), component.Instance.Value);
        Assert.AreEqual("not a time", component.Find(".bit-ctp-inp").GetAttribute("value"));

        // A text that parses moves the value.
        component.Find(".bit-ctp-inp").Input("14:15");

        Assert.AreEqual(new TimeSpan(14, 15, 0), component.Instance.Value);

        // A value set from outside takes the field back.
        component.Render(parameters => parameters.Add(p => p.Value, new TimeSpan(14, 45, 0)));

        var secondText = component.Find(".bit-ctp-inp").GetAttribute("value");
        Assert.AreNotEqual("not a time", secondText);
        Assert.AreNotEqual(firstText, secondText);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldParseTheSecondsWithTheDefaultFormat()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        component.Find(".bit-ctp-inp").Input("07:45:12");

        Assert.AreEqual(new TimeSpan(7, 45, 12), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerSecondViewShouldCarryItsOwnAriaNames()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.SecondButtonTitle, "Pick a second");
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Second);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 15));
        });

        var clock = component.Find(".bit-ctp-clf");

        Assert.AreEqual("Pick a second", clock.GetAttribute("aria-label"));

        // the name of the button carries the value it is showing as well as the part it switches to, so what a
        // screen reader reads out contains the number a sighted user is pressing
        Assert.AreEqual("Pick a second", component.FindAll("button.bit-ctp-txt")[2].GetAttribute("title"));
        Assert.AreEqual("Pick a second 15", component.FindAll("button.bit-ctp-txt")[2].GetAttribute("aria-label"));
        Assert.AreEqual("true", component.FindAll("button.bit-ctp-txt")[2].GetAttribute("aria-pressed"));

        var selected = component.FindAll("[role=option]").Single(o => o.GetAttribute("aria-selected") == "true");

        Assert.AreEqual("15", selected.TextContent);
        Assert.AreEqual(selected.Id, clock.GetAttribute("aria-activedescendant"));

        // the three views share the same numbers, so their options must not share ids either
        StringAssert.EndsWith(selected.Id, "-s15");
    }

    #endregion



    #region keyboard

    [TestMethod]
    public async Task BitCircularTimePickerArrowKeysShouldMoveTheHour()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "ArrowUp");
        Assert.AreEqual(10, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "ArrowRight");
        Assert.AreEqual(11, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "ArrowDown");
        Assert.AreEqual(10, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "ArrowLeft");
        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "PageUp");
        Assert.AreEqual(14, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "PageDown");
        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerArrowKeysShouldFollowTheStep()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "ArrowUp");
        Assert.AreEqual(15, component.Instance.Value!.Value.Minutes);

        await KeyDown(component, "ArrowUp");
        Assert.AreEqual(30, component.Instance.Value!.Value.Minutes);

        await KeyDown(component, "ArrowDown");
        Assert.AreEqual(15, component.Instance.Value!.Value.Minutes);
    }

    [TestMethod]
    public async Task BitCircularTimePickerHomeAndEndShouldJumpToTheEdgesOfTheRange()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.DefaultValue, new TimeSpan(12, 0, 0));
        });

        await KeyDown(component, "Home");
        Assert.AreEqual(8, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "End");
        Assert.AreEqual(17, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerArrowKeysShouldStepOverTheRefusedValues()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.AllowedHours, h => h is 9 or 14);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "ArrowUp");

        Assert.AreEqual(14, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerEnterShouldSettleTheCurrentView()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "Enter");

        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerEnterShouldNotSettleAnEmptyView()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await KeyDown(component, "Enter");

        // nothing has been picked, so there is no selection for Enter to settle
        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShiftWheelShouldMoveTheFocusedDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        var clock = component.Find(".bit-ctp-clf");

        await component.InvokeAsync(() => clock.Focus());

        await component.InvokeAsync(() => clock.Wheel(new WheelEventArgs { DeltaY = -1, ShiftKey = true }));
        Assert.AreEqual(10, component.Instance.Value!.Value.Hours);

        await component.InvokeAsync(() => clock.Wheel(new WheelEventArgs { DeltaY = 1, ShiftKey = true }));
        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShiftWheelShouldMoveTheDialOnTheHorizontalAxisTheBrowserReportsIt()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        var clock = component.Find(".bit-ctp-clf");

        await component.InvokeAsync(() => clock.Focus());

        // holding Shift is how a browser is asked to scroll sideways, and some of them answer it by
        // reporting the turn of the wheel as deltaX with no deltaY at all
        await component.InvokeAsync(() => clock.Wheel(new WheelEventArgs { DeltaX = -1, ShiftKey = true }));
        Assert.AreEqual(10, component.Instance.Value!.Value.Hours);

        await component.InvokeAsync(() => clock.Wheel(new WheelEventArgs { DeltaX = 1, ShiftKey = true }));
        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);

        // a wheel that carries neither axis is not a turn of it
        await component.InvokeAsync(() => clock.Wheel(new WheelEventArgs { ShiftKey = true }));
        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerDigitsShouldTypeTheMinute()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Minute);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "4");
        Assert.AreEqual(new TimeSpan(9, 4, 0), component.Instance.Value);

        // the second digit joins the first one
        await KeyDown(component, "5");
        Assert.AreEqual(new TimeSpan(9, 45, 0), component.Instance.Value);

        // a number is at most two digits, so a third one starts over
        await KeyDown(component, "7");
        Assert.AreEqual(new TimeSpan(9, 7, 0), component.Instance.Value);

        // a digit that takes the number past the sixty minutes of the ring starts a number of its own
        await KeyDown(component, "8");
        Assert.AreEqual(new TimeSpan(9, 8, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerDigitsShouldTypeTheHourOfTheDialFormat()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "2");
        await KeyDown(component, "1");
        Assert.AreEqual(21, component.Instance.Value!.Value.Hours);

        var twelveHour = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(15, 0, 0));
        });

        // the 12-hour dial reads the number in the half of the day it is showing
        await KeyDown(twelveHour, "1");
        await KeyDown(twelveHour, "1");
        Assert.AreEqual(23, twelveHour.Instance.Value!.Value.Hours);

        // "13" is no hour of that dial, so the "3" is read as a number of its own
        await KeyDown(twelveHour, "1");
        await KeyDown(twelveHour, "3");
        Assert.AreEqual(15, twelveHour.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerDigitsShouldStartANewNumberOnTheNextView()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "4");
        await KeyDown(component, "Enter");
        await KeyDown(component, "5");

        // the "4" was the hour, so the "5" is a minute of its own rather than the second digit of 45
        Assert.AreEqual(new TimeSpan(4, 5, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerDigitsShouldNotTypeARefusedValue()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.AllowedHours, h => h != 7);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "7");

        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerDigitsShouldNotTypeIntoAReadOnlyPicker()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "5");

        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerAAndPShouldPickTheHalfOfTheDay()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.DefaultValue, new TimeSpan(15, 0, 0));
        });

        await KeyDown(component, "a");
        Assert.AreEqual(3, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "P");
        Assert.AreEqual(15, component.Instance.Value!.Value.Hours);

        // a key held with a modifier is a shortcut, not a letter typed at the dial
        await component.InvokeAsync(() => component.Find(".bit-ctp-clf")
            .KeyDown(new KeyboardEventArgs { Key = "a", CtrlKey = true }));
        Assert.AreEqual(15, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerMeridiemKeysShouldFollowTheDesignatorsOfTheCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.AMDesignator = "vm";
        culture.DateTimeFormat.PMDesignator = "nm";

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.DefaultValue, new TimeSpan(15, 0, 0));
        });

        await KeyDown(component, "v");
        Assert.AreEqual(3, component.Instance.Value!.Value.Hours);

        await KeyDown(component, "n");
        Assert.AreEqual(15, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerMeridiemKeysShouldDoNothingOnTheTwentyFourHourDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(15, 0, 0));
        });

        await KeyDown(component, "a");

        Assert.AreEqual(15, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerWheelShouldLeaveAnUnfocusedOrUnshiftedDialAlone()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        var clock = component.Find(".bit-ctp-clf");

        // scrolling the page over a dial nobody is using must not change the time
        clock.AssertDoesNotHear("onwheel");

        await component.InvokeAsync(() => clock.Focus());

        // nor must a plain scroll over a focused one
        await component.InvokeAsync(() => component.Find(".bit-ctp-clf").Wheel(new WheelEventArgs { DeltaY = -1 }));
        Assert.AreEqual(9, component.Instance.Value!.Value.Hours);

        // and once the focus has moved on, neither does the shifted one
        await component.InvokeAsync(() => component.Find(".bit-ctp-clf").Blur());
        component.Find(".bit-ctp-clf").AssertDoesNotHear("onwheel");
    }

    [TestMethod]
    public async Task BitCircularTimePickerNoMouseWheelShouldTurnTheWheelOff()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.NoMouseWheel, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        var clock = component.Find(".bit-ctp-clf");

        // the script that cancels the browser's own Shift+wheel scrolling reads the same flag off the dial
        Assert.IsFalse(clock.HasAttribute("data-bit-wheel"));

        await component.InvokeAsync(() => clock.Focus());
        component.Find(".bit-ctp-clf").AssertDoesNotHear("onwheel");
    }

    [TestMethod]
    public async Task BitCircularTimePickerInvertMouseWheelShouldReverseTheDirection()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.InvertMouseWheel, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        var clock = component.Find(".bit-ctp-clf");

        // the flag the script reads is on a dial the wheel is left enabled on, which is what makes its
        // absence in the tests above the answer to the parameter rather than the default
        Assert.IsTrue(clock.HasAttribute("data-bit-wheel"));

        await component.InvokeAsync(() => clock.Focus());
        await component.InvokeAsync(() => clock.Wheel(new WheelEventArgs { DeltaY = -1, ShiftKey = true }));

        Assert.AreEqual(8, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public async Task BitCircularTimePickerWheelShouldNotMoveAReadOnlyDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        var clock = component.Find(".bit-ctp-clf");

        Assert.IsFalse(clock.HasAttribute("data-bit-wheel"));

        await component.InvokeAsync(() => clock.Focus());
        component.Find(".bit-ctp-clf").AssertDoesNotHear("onwheel");
    }

    [TestMethod]
    public async Task BitCircularTimePickerKeyboardShouldNotMoveAReadOnlyDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        await KeyDown(component, "ArrowUp");
        await KeyDown(component, "Home");

        Assert.AreEqual(new TimeSpan(9, 0, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerKeyboardShouldNotSeedAReadOnlyDialFromTheStartingValue()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.StartingValue, new TimeSpan(9, 30, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await KeyDown(component, "Home");
        await KeyDown(component, "End");

        // The starting value only says where the first change would land, so a dial that refuses the change
        // must not come to rest on it either: the picker is still empty, and no number is pointed at.
        Assert.IsNull(value);
        Assert.IsFalse(component.FindAll(".bit-ctp-num").Any(n => n.GetAttribute("aria-selected") == "true"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerInputKeysShouldOpenAndCloseTheCallout()
    {
        var isOpen = false;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        var input = component.Find(".bit-ctp-inp");

        await component.InvokeAsync(() => input.KeyDown(new KeyboardEventArgs { Key = "Enter" }));
        Assert.IsTrue(isOpen);

        await component.InvokeAsync(() => input.KeyDown(new KeyboardEventArgs { Key = "Escape" }));
        Assert.IsFalse(isOpen);

        await component.InvokeAsync(() => input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" }));
        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldTellAnUnreadableTimeFromAnOutOfRangeOne()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.InvalidErrorMessage, "not a time");
            parameters.Add(p => p.OutOfRangeErrorMessage, "outside the range");
        });

        // Text that does not read as a time at all and text that reads fine but falls outside of the range
        // are different mistakes, so they no longer share the one message.
        component.Find(".bit-ctp-inp").Input("nonsense");
        component.Find("form").Submit();
        Assert.AreEqual("not a time", component.Find(".validation-message").TextContent);

        component.Find(".bit-ctp-inp").Input("19:00");
        component.Find("form").Submit();
        Assert.AreEqual("outside the range", component.Find(".validation-message").TextContent);

        component.Find(".bit-ctp-inp").Input("10:00");
        component.Find("form").Submit();
        Assert.AreEqual(new TimeSpan(10, 0, 0), component.Instance.TestModel.Time);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldReportATypedTimeThePredicatesRuleOutAsItsOwnMistake()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.AllowedMinutes, m => m is 0 or 30);
            parameters.Add(p => p.OutOfRangeErrorMessage, "outside the range");
            parameters.Add(p => p.DisallowedTimeErrorMessage, "not an allowed time");
        });

        // inside the range, but on a minute the application itself ruled out - a different mistake from
        // falling outside of the bounds, and one the dial would never have produced
        component.Find(".bit-ctp-inp").Input("10:10");
        component.Find("form").Submit();
        Assert.AreEqual("not an allowed time", component.Find(".validation-message").TextContent);

        // the bounds are still reported as the bounds
        component.Find(".bit-ctp-inp").Input("19:00");
        component.Find("form").Submit();
        Assert.AreEqual("outside the range", component.Find(".validation-message").TextContent);

        component.Find(".bit-ctp-inp").Input("10:30");
        component.Find("form").Submit();
        Assert.AreEqual(new TimeSpan(10, 30, 0), component.Instance.TestModel.Time);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldFallBackToADefaultMessageForADisallowedTypedTime()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.AllowedMinutes, m => m is 0 or 30);
        });

        component.Find(".bit-ctp-inp").Input("10:10");
        component.Find("form").Submit();

        Assert.Contains("not an allowed time", component.Find(".validation-message").TextContent);
    }

    [TestMethod,
        DataRow(BitCircularTimePickerEditMode.Normal, true),
        DataRow(BitCircularTimePickerEditMode.OnlyHours, true),
        DataRow(BitCircularTimePickerEditMode.OnlyMinutes, false),
        DataRow(BitCircularTimePickerEditMode.OnlySeconds, false)
    ]
    public async Task BitCircularTimePickerShouldOnlyOfferTheMeridiemWhereTheHourIsEditable(
        BitCircularTimePickerEditMode editMode, bool enabled)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.EditMode, editMode);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 0));
        });

        var pm = component.FindAll(".bit-ctp-apb")[1];

        // the pair moves the hour by twelve, so a mode that edits only the minutes or the seconds shows the
        // half the read-out is read against without letting it be moved
        Assert.AreEqual(enabled is false, pm.HasAttribute("disabled"));

        await component.InvokeAsync(() => pm.Click());

        Assert.AreEqual(enabled ? 21 : 9, component.Instance.Value!.Value.Hours);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldNameAToolbarButtonWithoutTheDashesOfAnUnsetPart()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
        });

        // the dashes are a placeholder rather than a value, and "select hour dash dash" is not a name
        var buttons = component.FindAll(".bit-ctp-tlb button.bit-ctp-txt");

        Assert.AreEqual("Select hour", buttons[0].GetAttribute("aria-label"));
        Assert.AreEqual("Select minute", buttons[1].GetAttribute("aria-label"));
        Assert.AreEqual("Select second", buttons[2].GetAttribute("aria-label"));

        var set = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(7, 5, 9));
        });

        buttons = set.FindAll(".bit-ctp-tlb button.bit-ctp-txt");

        Assert.AreEqual("Select hour 07", buttons[0].GetAttribute("aria-label"));
        Assert.AreEqual("Select minute 05", buttons[1].GetAttribute("aria-label"));
        Assert.AreEqual("Select second 09", buttons[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldStartAnEmptyPickerFromTheStartingValue()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.StartingValue, new TimeSpan(9, 30, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // An untouched picker stays empty; the starting value only says where the first change lands, so
        // stepping the hour keeps the 30 minutes rather than resetting them to the top of the hour.
        Assert.IsNull(value);

        var clockFace = component.Find(".bit-ctp-clf");

        await component.InvokeAsync(() => clockFace.KeyDown(new KeyboardEventArgs { Key = "ArrowUp" }));

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldReportTheClearButton()
    {
        var cleared = 0;
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.OnClear, () => cleared++);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var clearButton = component.Find(".bit-ctp-abn");

        await component.InvokeAsync(() => clearButton.Click());

        Assert.IsNull(value);
        Assert.AreEqual(1, cleared);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public async Task BitCircularTimePickerClearShouldHandTheFocusToTheDial(bool standalone)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Standalone, standalone);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(10, 30, 0));
        });

        var focusCalls = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        // the button disables itself on the empty value, which would drop the focus onto the document
        Assert.IsTrue(component.Find(".bit-ctp-abn").HasAttribute("disabled"));

        var invocations = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(focusCalls + 1, invocations.Count);
        Assert.AreNotEqual(component.Instance.InputElement.Id, ((ElementReference)invocations.Last().Arguments[0]!).Id);
    }

    [TestMethod]
    public async Task BitCircularTimePickerNowShouldKeepTheHiddenSecondsInsideTheConstraints()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.AllowedSeconds, s => s >= 30);
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        // the seconds are not shown, so they go to the first one the constraints allow rather than to a zero
        // they rule out
        Assert.AreEqual(30, component.Instance.Value!.Value.Seconds);
    }

    [TestMethod]
    public void BitCircularTimePickerCalloutShouldBeAModalDialogOnlyWhenItFloats()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        var callout = component.Find(".bit-ctp-cac");

        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual("true", callout.GetAttribute("aria-modal"));

        component.Render(parameters => parameters.Add(p => p.Standalone, true));

        callout = component.Find(".bit-ctp-cac");

        // Standalone the dial is part of the page, where announcing a dialog would announce one the user can
        // never leave.
        Assert.AreEqual("group", callout.GetAttribute("role"));
        Assert.IsFalse(callout.HasAttribute("aria-modal"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldHandItsFieldToTheKeyDefaultCanceller()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        // Blazor cannot preventDefault per key, so the keys the field works the callout with have their
        // defaults cancelled on the JS side - which only works if the field itself is handed to the setup.
        var setup = Context.JSInterop.Invocations["BitBlazorUI.CircularTimePicker.setup"].Single();

        Assert.AreEqual(component.Instance.InputElement.Id, ((ElementReference)setup.Arguments[2]!).Id);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldHandItsCalloutTheTabOrderAndTheFocusLeavingIt()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        component.Find(".bit-ctp-wrp").Click();

        // The callout is relocated to the end of the document while it is open, so the tab order of the page
        // does not run through it: the JS side holds the tab order inside it and dismisses it once the focus has
        // moved on from both the field and it - which only works if the toggle is asked to.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(true, toggle.Arguments[28]); // trapFocus
        Assert.AreEqual(true, toggle.Arguments[29]); // dismissOnFocusLeave
    }

    [TestMethod]
    public void BitCircularTimePickerShouldNotTrapTheFocusInAStandaloneCallout()
    {
        RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        // Standalone there is no dialog and no overlay, so the focus is free to leave the way it leaves any
        // other part of the page: the callout is never toggled, and nothing is trapped.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Callouts.toggle"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerEnterShouldNotOpenAnEditableInput()
    {
        var isOpen = false;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-inp").KeyDown(new KeyboardEventArgs { Key = "Enter" }));

        Assert.IsFalse(isOpen);
    }

    #endregion



    #region actions

    [TestMethod]
    public void BitCircularTimePickerShouldRenderTheActionsOnlyWhenAsked()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters => parameters.Add(p => p.IsOpen, true));

        Assert.AreEqual(0, component.FindAll(".bit-ctp-act").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.ShowClearButton, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-ctp-act").Count);
        Assert.AreEqual(2, component.FindAll(".bit-ctp-abn").Count);
    }

    [TestMethod]
    public async Task BitCircularTimePickerClearButtonShouldEmptyTheValue()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 0));
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        Assert.IsNull(component.Instance.Value);

        // and the toolbar goes back to showing nothing rather than a stale time
        Assert.AreEqual("--", component.FindAll("button.bit-ctp-txt")[0].TextContent.Trim());
        Assert.AreEqual("--", component.FindAll("button.bit-ctp-txt")[1].TextContent.Trim());
    }

    [TestMethod]
    public void BitCircularTimePickerClearButtonShouldBeDisabledWithoutAValue()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowClearButton, true);
        });

        Assert.IsTrue(component.Find(".bit-ctp-abn").HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerNowButtonShouldSnapToTheStepsAndTheRange()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.AllowedHours, h => h is 9 or 10);
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        var value = component.Instance.Value;

        Assert.IsNotNull(value);
        Assert.IsTrue(value!.Value.Hours is 9 or 10);
        Assert.AreEqual(0, value.Value.Minutes % 15);
    }

    [TestMethod]
    public async Task BitCircularTimePickerAutoCloseShouldCloseOnceTheSelectionIsComplete()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // the hour only moves the dial on to the minutes
        await Press(component, HourAngle(3), OuterRing);
        Assert.IsTrue(isOpen);

        await Press(component, MinuteAngle(30), OuterRing);
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public async Task BitCircularTimePickerAutoCloseDelayShouldHoldTheClockOpenForTheLengthOfIt()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.AutoCloseDelay, 150);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // the hour only moves the dial on to the minutes, so nothing is waited for yet: the press is over by the
        // time its handlers return. It is checked in one turn of the renderer's dispatcher, which is where a wait
        // would resume, rather than against a clock that a slow machine can run past without any wait at all.
        await component.InvokeAsync(() =>
        {
            var down = component.Instance._HandlePointerDown(HourAngle(3), OuterRing);
            var up = component.Instance._HandlePointerUp();

            Assert.IsTrue(down.IsCompleted && up.IsCompleted, "The press that only moves the dial on waited for something.");
        });

        Assert.IsTrue(isOpen);

        // the pick that completes the selection is also the one the clock would be taken away on, so the
        // wait is what lets it be seen being made
        var elapsed = Stopwatch.StartNew();
        await Press(component, MinuteAngle(30), OuterRing);
        elapsed.Stop();

        Assert.IsFalse(isOpen);
        Assert.IsGreaterThanOrEqualTo(100, elapsed.ElapsedMilliseconds);

        // the outer ring of the 24-hour dial carries 13 to 00, so a press at three o'clock is 15:00
        Assert.AreEqual(new TimeSpan(15, 30, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerAutoCloseShouldNotWaitWithoutADelay()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await Press(component, HourAngle(3), OuterRing);

        // Without a delay the close is made by the very press that completes the selection, so the press is over -
        // and the picker closed - by the time its handlers return. It is checked in one turn of the renderer's
        // dispatcher, which is where a wait would resume, rather than against a clock that a slow machine can run
        // past without any wait at all.
        await component.InvokeAsync(() =>
        {
            var down = component.Instance._HandlePointerDown(MinuteAngle(30), OuterRing);
            var up = component.Instance._HandlePointerUp();

            Assert.IsTrue(down.IsCompleted && up.IsCompleted, "The press that completes the selection waited before closing.");
            Assert.IsFalse(isOpen);
        });

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public async Task BitCircularTimePickerNowShouldHonorTheAutoCloseDelayAsWell()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.AutoCloseDelay, 150);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // the button sets every part at once, so the selection is complete - and the wait it is closed
        // after is the same one a pick on the dial gets. The picker is checked to be open in the same turn of the
        // renderer's dispatcher as the click, where the wait resumes: read afterwards from the test, a slow machine
        // could let the 150 ms run out first.
        await component.InvokeAsync(() =>
        {
            component.Find(".bit-ctp-abn").Click();

            Assert.IsTrue(isOpen);
        });

        component.WaitForState(() => isOpen is false, TimeSpan.FromSeconds(5));

        Assert.IsNotNull(component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerCloseButtonShouldCloseTheCallout()
    {
        var isOpen = true;
        var closed = 0;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-cbn").Click());

        Assert.IsFalse(isOpen);
        Assert.AreEqual(1, closed);
    }

    [TestMethod]
    public async Task BitCircularTimePickerNowShouldCompleteTheSelectionOfAnAutoClosePicker()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        // the button sets every part at once, so there is nothing left to move the dial on to
        Assert.IsFalse(isOpen);
        Assert.IsNotNull(component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerNowShouldFillTheSecondsWhenTheyAreShown()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.SecondStep, 15);
        });

        await component.InvokeAsync(() => component.Find(".bit-ctp-abn").Click());

        Assert.AreEqual(0, component.Instance.Value!.Value.Seconds % 15);
    }

    #endregion



    #region aria

    [TestMethod]
    public void BitCircularTimePickerClockShouldBeAListboxOfTheCurrentView()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 0));
            parameters.Add(p => p.HourButtonTitle, "Pick an hour");
        });

        var clock = component.Find(".bit-ctp-clf");

        Assert.AreEqual("listbox", clock.GetAttribute("role"));
        Assert.AreEqual("Pick an hour", clock.GetAttribute("aria-label"));

        var options = component.FindAll("[role=option]");
        Assert.AreEqual(24, options.Count);

        var selected = options.Single(o => o.GetAttribute("aria-selected") == "true");
        Assert.AreEqual("09", selected.TextContent);
        Assert.AreEqual(selected.Id, clock.GetAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldDropTheActiveDescendantBetweenTwoMarks()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
        });

        Assert.IsTrue(component.Find(".bit-ctp-clf").HasAttribute("aria-activedescendant"));

        await Press(component, MinuteAngle(7), OuterRing);

        Assert.IsFalse(component.Find(".bit-ctp-clf").HasAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public void BitCircularTimePickerInputShouldExposeItsPopupState()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Label, "Time");
        });

        var input = component.Find(".bit-ctp-inp");

        Assert.AreEqual("combobox", input.GetAttribute("role"));
        Assert.AreEqual("dialog", input.GetAttribute("aria-haspopup"));
        Assert.AreEqual("false", input.GetAttribute("aria-expanded"));
        Assert.IsFalse(input.HasAttribute("aria-controls"));

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));

        Assert.AreEqual("true", component.Find(".bit-ctp-inp").GetAttribute("aria-expanded"));
        Assert.IsTrue(component.Find(".bit-ctp-inp").HasAttribute("aria-controls"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldAnnounceThePartTheDialMovesOnTo()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.MinuteButtonTitle, "Meeting minute");
        });

        var live = component.Find(".bit-ctp-lvr");

        Assert.AreEqual("polite", live.GetAttribute("aria-live"));
        Assert.AreEqual("Select hour", live.TextContent.Trim());

        // the focus never leaves the listbox as the dial moves on, so nothing else would say so
        await Press(component, HourAngle(3), OuterRing);

        Assert.AreEqual("Meeting minute", component.Find(".bit-ctp-lvr").TextContent.Trim());

        await Press(component, MinuteAngle(20), OuterRing);

        Assert.AreEqual("Select second", component.Find(".bit-ctp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldSpellOutAValueNoNumberStandsFor()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Minute);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 30, 0));
        });

        // :30 is one of the twelve marks, so the option the dial rests on is announced along with the view
        // and the live region only has to carry the name of the part
        Assert.AreEqual("Select minute", component.Find(".bit-ctp-lvr").TextContent.Trim());

        await KeyDown(component, "ArrowUp");

        // :31 has no number of its own, so aria-activedescendant has nothing to point at and the value is
        // spelled out here instead - a step of a single minute must not move the dial in silence
        Assert.IsNull(component.Find(".bit-ctp-clf").GetAttribute("aria-activedescendant"));
        Assert.AreEqual("Select minute 31", component.Find(".bit-ctp-lvr").TextContent.Trim());

        await KeyDown(component, "ArrowDown");

        Assert.AreEqual("Select minute", component.Find(".bit-ctp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitCircularTimePickerStandaloneShouldKeepItsHiddenInputOutOfTheTabOrder()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        // the field of a standalone picker is invisible, so a tab stop on it is a place the focus disappears
        // into on the way to the dial - which is the part that is actually being operated
        Assert.AreEqual("-1", component.Find("input.bit-input-hidden").GetAttribute("tabindex"));
        Assert.AreEqual("0", component.Find(".bit-ctp-clf").GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public async Task BitCircularTimePickerFocusAsyncShouldLandOnWhatIsOnTheScreen(bool standalone)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, standalone);
        });

        await component.InvokeAsync(() => component.Instance.FocusAsync());

        var focused = (ElementReference)Context.JSInterop
            .Invocations["Blazor._internal.domWrapper.focus"].Last().Arguments[0]!;

        // the field of a standalone picker is invisible, so the focus goes on the dial instead - the part that
        // is actually on the screen and the one every key of the picker acts on
        if (standalone)
        {
            Assert.AreNotEqual(component.Instance.InputElement.Id, focused.Id);
        }
        else
        {
            Assert.AreEqual(component.Instance.InputElement.Id, focused.Id);
        }
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectTabIndexOnTheDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.TabIndex, "3");
        });

        Assert.AreEqual("3", component.Find(".bit-ctp-inp").GetAttribute("tabindex"));
        Assert.AreEqual("3", component.Find(".bit-ctp-clf").GetAttribute("tabindex"));

        // a picker that is switched off is out of the tab order whatever the tab index says
        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual("-1", component.Find(".bit-ctp-clf").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCircularTimePickerReadOnlyShouldBeAnnouncedRatherThanDisabled()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        Assert.AreEqual("true", component.Find(".bit-ctp-inp").GetAttribute("aria-readonly"));
        Assert.AreEqual("true", component.Find(".bit-ctp-clf").GetAttribute("aria-readonly"));

        // it is still reachable, unlike a disabled picker
        Assert.AreEqual("0", component.Find(".bit-ctp-clf").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldAttachTheLabelToTheInputOfAPickerThatHasOne()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Label, "Meeting time");
        });

        Assert.AreEqual(component.Find(".bit-ctp-inp").Id, component.Find(".bit-ctp-lbl").GetAttribute("for"));

        // the field carries the name, so the dial only says which part of the time it is on
        Assert.AreEqual("Select hour", component.Find(".bit-ctp-clf").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldNameTheDialOfAStandalonePickerAfterItsLabel()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Label, "Meeting time");
        });

        // the label of a standalone picker is attached to nothing: the only input it has is the hidden one
        // carrying the value, and sending the focus there would take it off the screen
        Assert.IsNull(component.Find(".bit-ctp-lbl").GetAttribute("for"));
        Assert.AreEqual("Meeting time Select hour", component.Find(".bit-ctp-clf").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldPreferTheAriaLabelOverTheLabelOnTheDialOfAStandalonePicker()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Label, "Meeting time");
            parameters.Add(p => p.AriaLabel, "Start of the meeting");
            parameters.Add(p => p.StartView, BitCircularTimePickerView.Minute);
        });

        Assert.AreEqual("Start of the meeting Select minute", component.Find(".bit-ctp-clf").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldKeepTheHiddenInputOfAStandalonePickerOutOfTheAccessibilityTree()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        var input = component.Find(".bit-input-hidden");

        Assert.AreEqual("true", input.GetAttribute("aria-hidden"));
        Assert.AreEqual("-1", input.GetAttribute("tabindex"));
    }

    #endregion



    #region appearance

    [TestMethod,
        DataRow(BitColor.Primary, "bit-ctp-pri"),
        DataRow(BitColor.Success, "bit-ctp-suc"),
        DataRow(BitColor.Error, "bit-ctp-err")
    ]
    public void BitCircularTimePickerShouldRespectColor(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains(expectedClass));

        // the callout is a sibling of the root, so it has to carry the accent itself
        Assert.IsTrue(component.Find(".bit-ctp-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-ctp-sm"),
        DataRow(BitSize.Medium, "bit-ctp-md"),
        DataRow(BitSize.Large, "bit-ctp-lg")
    ]
    public void BitCircularTimePickerShouldRespectSize(BitSize size, string expectedClass)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains(expectedClass));
        Assert.IsTrue(component.Find(".bit-ctp-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        // An unset Color or Size publishes nothing - on the root or on the callout rendered beside it - so the public
        // --bit-CircularTimePicker-* variables restyle the default while an explicit value, which does publish its
        // class, wins over them.
        var published = new[]
        {
            "bit-ctp-pri", "bit-ctp-sec", "bit-ctp-ter", "bit-ctp-inf", "bit-ctp-suc", "bit-ctp-wrn", "bit-ctp-swr", "bit-ctp-err",
            "bit-ctp-pbg", "bit-ctp-sbg", "bit-ctp-tbg", "bit-ctp-pfg", "bit-ctp-sfg", "bit-ctp-tfg", "bit-ctp-pbr", "bit-ctp-sbr", "bit-ctp-tbr",
            "bit-ctp-sm", "bit-ctp-md", "bit-ctp-lg",
        };

        foreach (var element in new[] { component.Find(".bit-ctp"), component.Find(".bit-ctp-cal") })
        {
            foreach (var cssClass in published)
            {
                Assert.IsFalse(element.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
            }
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerShouldRespectUnderlined(bool underlined)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Underlined, underlined);
        });

        Assert.AreEqual(underlined, component.Find(".bit-ctp").ClassList.Contains("bit-ctp-und"));
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(false, true)
    ]
    public void BitCircularTimePickerShouldRespectHasBorder(bool hasBorder, bool expectsNoBorderClass)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.HasBorder, hasBorder);
        });

        Assert.AreEqual(expectsNoBorderClass, component.Find(".bit-ctp").ClassList.Contains("bit-ctp-nbd"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectIconPlacement()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IconPlacement, BitPlacement.Start);
        });

        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-lic"));
    }

    [TestMethod]
    public void BitCircularTimePickerAmPmInClockShouldMoveTheMeridiemOutOfTheToolbar()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(21, 45, 0));
        });

        Assert.AreEqual(1, component.FindAll(".bit-ctp-tlb .bit-ctp-apc").Count);
        Assert.AreEqual(0, component.FindAll(".bit-ctp-apk").Count);

        component.Render(parameters => parameters.Add(p => p.AmPmInClock, true));

        Assert.AreEqual(0, component.FindAll(".bit-ctp-tlb .bit-ctp-apc").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-apk").Count);

        // the pair still works, and the half that is on is the one the value is in
        var buttons = component.FindAll(".bit-ctp-apb");
        Assert.AreEqual(2, buttons.Count);
        Assert.AreEqual("false", buttons[0].GetAttribute("aria-pressed"));
        Assert.IsTrue(buttons[1].ClassList.Contains("bit-ctp-aps"));
    }

    [TestMethod]
    public void BitCircularTimePickerAmPmInClockShouldBeIgnoredByTheTwentyFourHourDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AmPmInClock, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-ctp-apc").Count);
    }

    [TestMethod]
    public void BitCircularTimePickerStandaloneShouldNotCarryTheResponsiveClass()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
        });

        Assert.IsTrue(component.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-res"));

        // the class parks the callout off the top of a small screen until the JS slides it in, which a
        // standalone picker never runs - it would simply stay invisible
        component.Render(parameters => parameters.Add(p => p.Standalone, true));

        Assert.IsFalse(component.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-res"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldCarryTheDirectionOntoTheCallout()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
        });

        // the callout is rendered outside the root element, so without a dir of its own it would fall back
        // to the direction of the page
        Assert.AreEqual("rtl", component.Find(".bit-ctp-cal").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldApplyTheClassStyleSlots()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 0, 0));
            parameters.Add(p => p.AllowedHours, h => h == 9);
            parameters.Add(p => p.Classes, new BitCircularTimePickerClassStyles
            {
                ClockNumber = "num",
                ClockSelectedNumber = "sel",
                ClockDisabledNumber = "dis",
                ClockPointer = "ptr",
                Actions = "act",
                ClearButton = "clr"
            });
        });

        Assert.AreEqual(24, component.FindAll(".bit-ctp-num.num").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-num.sel").Count);
        Assert.AreEqual(23, component.FindAll(".bit-ctp-num.dis").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-ptr.ptr").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-act.act").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-abn.clr").Count);

        // the pointer class must not leak into the style attribute of the hand
        StringAssert.DoesNotMatch(component.Find(".bit-ctp-ptr").GetAttribute("style") ?? string.Empty,
                                  new System.Text.RegularExpressions.Regex("ptr"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldApplyTheStyleSlots()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles
            {
                ClockPointer = "opacity:0.5"
            });
        });

        StringAssert.Contains(component.Find(".bit-ctp-ptr").GetAttribute("style"), "opacity:0.5");
    }

    [TestMethod]
    public void BitCircularTimePickerBodyShouldHoldEverythingUnderTheToolbar()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AmPmInClock, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Classes, new BitCircularTimePickerClassStyles { Body = "bdy" });
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles { Body = "opacity:0.5" });
        });

        var body = component.Find(".bit-ctp-bdy");

        Assert.IsTrue(body.ClassList.Contains("bdy"));
        StringAssert.Contains(body.GetAttribute("style"), "opacity:0.5");

        // the column the landscape layout sets the toolbar beside: the clock, the meridiem pair where
        // AmPmInClock puts it, and the actions - and the toolbar itself outside of it
        Assert.AreEqual(1, component.FindAll(".bit-ctp-bdy > .bit-ctp-clk").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-bdy > .bit-ctp-apk").Count);
        Assert.AreEqual(1, component.FindAll(".bit-ctp-bdy > .bit-ctp-act").Count);
        Assert.AreEqual(0, component.FindAll(".bit-ctp-bdy .bit-ctp-tlb").Count);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerShouldRespectLandscape(bool landscape)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Landscape, landscape);
        });

        // the layout lives on the callout, which is rendered as a sibling of the root rather than inside it
        Assert.AreEqual(landscape, component.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-lnd"));
        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-lnd"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerShouldCarryForceAnimationToTheCallout(bool forceAnimation)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ForceAnimation, forceAnimation);
        });

        // the class that opts a subtree out of the reduced-motion collapse never reaches the callout from
        // the root, since the callout is a sibling of it - and the slide it opens with is exactly the
        // motion ForceAnimation is asked for
        Assert.AreEqual(forceAnimation, component.Find(".bit-ctp").ClassList.Contains("bit-fam"));
        Assert.AreEqual(forceAnimation, component.Find(".bit-ctp-cal").ClassList.Contains("bit-fam"));
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, ""),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitCircularTimePickerShouldCarryVisibilityToTheCalloutOfAStandalonePicker(BitVisibility visibility, string expected)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Visibility, visibility);
        });

        // the whole visible self of a standalone picker is the callout, which is a sibling of the root the
        // visibility style is registered on
        var style = component.Find(".bit-ctp-cal").GetAttribute("style") ?? string.Empty;

        Assert.AreEqual(expected, style);
        Assert.Contains(expected, component.Find(".bit-ctp").GetAttribute("style") ?? string.Empty);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldLeaveTheCalloutOfAPickerWithAFieldAlone()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Visibility, BitVisibility.Collapsed);
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles { Callout = "color:red" });
        });

        // the callout of a hidden field is a closed one, and the script that opens a callout writes the
        // display of the element itself - so an inline display here would only be the thing it overwrites
        Assert.AreEqual("color:red", component.Find(".bit-ctp-cal").GetAttribute("style"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldMarkTheCalloutWhereTheCloseButtonSitsOnTheToolbar()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowCloseButton, true);
        });

        Assert.IsTrue(component.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-wcb"));

        // a header template takes the corner the button is laid over, so the button is no longer on the
        // accent of the toolbar and must not be painted for it
        component.Render(parameters =>
        {
            parameters.Add(p => p.CalloutHeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "header")));
        });

        Assert.IsFalse(component.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-wcb"));

        // and a standalone picker renders no close button at all
        var standalone = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowCloseButton, true);
        });

        Assert.IsFalse(standalone.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-wcb"));
    }

    #endregion



    #region value

    [TestMethod]
    [DataRow(-60, "23:00")]     // an hour before midnight, written the way the field writes it
    [DataRow(25 * 60, "01:00")] // an hour past the end of the day
    public void BitCircularTimePickerShouldReadADialFromTheTimeOfDayAValueOutsideOfADayLandsOn(int minutes, string expected)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.DefaultValue, TimeSpan.FromMinutes(minutes));
        });

        // the toolbar and the field agree about the same value, and neither of them spells it with a minus
        var toolbar = component.FindAll(".bit-ctp-tlb .bit-ctp-txt");

        Assert.AreEqual(expected, $"{toolbar[0].TextContent.Trim()}:{toolbar[2].TextContent.Trim()}");
        Assert.AreEqual(expected, component.Find(".bit-input-hidden").GetAttribute("value"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldFormatTheValueWithTheValueFormat()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ValueFormat, "hh-mm tt");
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.DefaultValue, new TimeSpan(13, 5, 0));
        });

        Assert.AreEqual("01-05 PM", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldKeepTheSeparatorsOfTheCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "H.mm";

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(13, 45, 0));
        });

        // The default format is the pattern of the culture, so it is what the value is written with and
        // what a typed time is read back with.
        Assert.AreEqual("13.45", component.Find(".bit-ctp-inp").GetAttribute("value"));

        component.Find(".bit-ctp-inp").Input("07.15");

        Assert.AreEqual(new TimeSpan(7, 15, 0), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldPadTheValueOfACultureThatWritesTheHourNarrow()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "h:mm tt"; // en-US writes the hour like this

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 5, 0));
        });

        // The separators, the order and the designators come from the culture, but the parts are padded:
        // a clock face reads a time as two digits either side of the separator.
        Assert.AreEqual("09:05 AM", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldPadTheValueOfATwentyFourHourCultureThatWritesTheHourNarrow()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "h:mm tt";

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwentyFourHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(9, 5, 0));
        });

        Assert.AreEqual("09:05", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldReadATypedTimeWithoutTheLeadingZeros()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "H:mm";

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.AllowTextInput, true);
        });

        // The field is written padded, but the padded pattern would accept nothing but a padded value,
        // so the narrow one is read with as well.
        component.Find(".bit-ctp-inp").Input("9:05");

        Assert.AreEqual(new TimeSpan(9, 5, 0), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldNotRewriteTheQuotedLiteralsOfThePatternOfTheCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "HH'h'mm";

        // The 'h' is a literal, not the hour specifier of a 12-hour culture, so the conversion to the
        // 12-hour clock has to leave it where it is.
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(13, 45, 0));
        });

        Assert.AreEqual("01h45 PM", component.Find(".bit-ctp-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldParseTheTypedTextWithTheValueFormat()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        component.Find(".bit-ctp-inp").Input("07:45");

        Assert.AreEqual(new TimeSpan(7, 45, 0), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldNotParseTheTypedTextWithoutAllowTextInput()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        component.Find(".bit-ctp-inp").Input("07:45");

        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldReportEveryChange()
    {
        TimeSpan? selected = null;
        TimeSpan? changed = null;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.OnSelectTime, v => selected = v);
            parameters.Add(p => p.OnChange, v => changed = v);
        });

        await Press(component, HourAngle(0), InnerRing);

        Assert.AreEqual(new TimeSpan(12, 0, 0), selected);
        Assert.AreEqual(new TimeSpan(12, 0, 0), changed);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldSupportTwoWayBinding()
    {
        TimeSpan? bound = new TimeSpan(1, 0, 0);

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Bind(p => p.Value, bound, v => bound = v);
        });

        await Press(component, HourAngle(0), InnerRing);

        Assert.AreEqual(new TimeSpan(12, 0, 0), bound);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldNotChangeAnUnboundValue()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Value, new TimeSpan(1, 0, 0));
        });

        await Press(component, HourAngle(3), OuterRing);

        Assert.AreEqual(new TimeSpan(1, 0, 0), component.Instance.Value);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldShowTheHourInTheFormatOfTheDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(0, 5, 0));
        });

        var buttons = component.FindAll("button.bit-ctp-txt");

        Assert.AreEqual("12", buttons[0].TextContent.Trim());
        Assert.AreEqual("05", buttons[1].TextContent.Trim());
    }

    #endregion



    #region open state

    [TestMethod]
    public void BitCircularTimePickerShouldOpenFromTheIsOpenParameter()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.AreEqual("block", GetOverlayDisplay(component));

        component.Render(parameters => parameters.Add(p => p.IsOpen, false));

        Assert.AreEqual("none", GetOverlayDisplay(component));
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldReportOpenAndClose()
    {
        var opened = 0;
        var closed = 0;
        var isOpen = false;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await component.InvokeAsync(() => component.Instance.OpenCallout());
        Assert.AreEqual(1, opened);
        Assert.IsTrue(isOpen);

        await component.InvokeAsync(() => component.Instance.DismissCallout());
        Assert.AreEqual(1, closed);
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    [DataRow(".bit-ctp-clf")]
    [DataRow(".bit-ctp-abn")]
    [DataRow(".bit-ctp-txt")]
    public async Task BitCircularTimePickerShouldCloseTheCalloutOnEscapeFromAnywhereInsideIt(string selector)
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        await component.InvokeAsync(() =>
            component.Find(selector).KeyDown(new KeyboardEventArgs { Key = "Escape" }));

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldReportNothingWhenTheOpenStateDoesNotChange()
    {
        var opened = 0;
        var closed = 0;
        var isOpen = false;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // the key that dismisses the picker reaches it whether or not it was open at the time
        await component.InvokeAsync(() =>
            component.Find(".bit-ctp-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" }));

        Assert.AreEqual(0, closed);

        await component.InvokeAsync(() => component.Instance.OpenCallout());
        await Press(component, HourAngle(3), OuterRing);

        Assert.AreEqual(1, opened);
        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);

        // opening what is already open must neither report itself again nor throw away the part of the time
        // the dial has been moved on to
        await component.InvokeAsync(() =>
            component.Find(".bit-ctp-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" }));

        Assert.AreEqual(1, opened);
        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldGoBackToTheStartViewOnEveryOpening()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        await component.InvokeAsync(() => component.Instance.OpenCallout());
        await Press(component, HourAngle(3), OuterRing);

        Assert.AreEqual(BitCircularTimePickerView.Minute, component.Instance.View);

        await component.InvokeAsync(() => component.Instance.DismissCallout());
        await component.InvokeAsync(() => component.Instance.OpenCallout());

        Assert.AreEqual(BitCircularTimePickerView.Hour, component.Instance.View);
    }

    [TestMethod]
    public void BitCircularTimePickerTabOnTheInputShouldLeaveTheCalloutToWhereTheFocusLands()
    {
        var closed = 0;
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // Whether a Tab dismisses the callout depends on where the focus lands - the clear button beside the
        // field keeps it open, a control elsewhere on the page does not - which only the JS side knows.
        component.Find(".bit-ctp-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        Assert.IsTrue(isOpen);
        Assert.AreEqual(0, closed);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldCloseWithoutTakingTheFocusBackWhenTheJsSideDismissesIt()
    {
        var closed = 0;
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        var before = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        // The JS side dismisses the callout once the focus has moved on from both the field and it, which
        // reaches the picker as the CloseCallout callback.
        await component.InvokeAsync(() => component.Instance._CloseCalloutBeforeAnotherCalloutIsOpened());

        Assert.IsFalse(isOpen);
        Assert.AreEqual(1, closed);

        // The focus is already on whatever it was moved to, so it is not pulled back onto the field.
        Assert.AreEqual(before, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldKeepTheFocusStateWhileTheCalloutIsOpen()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        component.Find(".bit-ctp-inp").FocusIn();

        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-foc"));

        // Opening hands the focus to the dial, which sits in the callout - a sibling of the root - so the input
        // reports a focusout even though the picker is still the control being operated.
        component.Find(".bit-ctp-wrp").Click();
        component.Find(".bit-ctp-inp").FocusOut();

        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-foc"));

        component.Find(".bit-ctp-ovl").Click();

        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-foc"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldHandTheFocusBackToTheFieldWhenItCloses()
    {
        var isOpen = true;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        var before = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        await component.InvokeAsync(() => component.Find(".bit-ctp-cbn").Click());

        // whatever held the focus inside the callout is now hidden, so the field has to take it back
        var invocations = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(before + 1, invocations.Count);
        Assert.AreEqual(component.Instance.InputElement.Id, ((ElementReference)invocations.Last().Arguments[0]!).Id);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldNotTakeTheFocusWhenAnotherCalloutOpens()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        var before = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        // the focus is on its way to the callout being opened in this one's place
        await component.InvokeAsync(() => component.Instance._CloseCalloutBeforeAnotherCalloutIsOpened());

        Assert.AreEqual(before, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldPutTheKeyboardOnTheDialWhenItIsOpenedFromOutside()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        var before = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));

        var invocations = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        // the dial, not the field: an opened picker is the one the arrow keys have to move
        Assert.AreEqual(before + 1, invocations.Count);
        Assert.AreNotEqual(component.Instance.InputElement.Id, ((ElementReference)invocations.Last().Arguments[0]!).Id);

        // and brought into view: an open through a parameter may be of a picker the person has to be taken to
        Assert.AreEqual(false, invocations.Last().Arguments[1]);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldNotFocusTheDialOfACalloutClosedWhileItWasOpening()
    {
        IRenderedComponent<BitCircularTimePicker>? component = null;

        component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            // closed again before the open has got as far as handing the focus to the dial
            parameters.Add(p => p.OnOpen, () => component!.Instance.DismissCallout());
        });

        var before = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        await component.InvokeAsync(() => component.Find(".bit-ctp-wrp").Click());

        // the dial is in a panel on its way out, so the focus stays where the close left it
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(before, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldFocusTheDialOfAStandalonePickerWithoutScrollingWhenItsLabelIsClicked()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Label, "Time");
        });

        var before = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count;

        await component.InvokeAsync(() => component.Find(".bit-ctp-lbl").Click());

        var invocations = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        // the click is what says the picker is in view, so the focus moves without a jump of the page
        Assert.AreEqual(before + 1, invocations.Count);
        Assert.AreEqual(true, invocations.Last().Arguments[1]);
    }

    [TestMethod]
    public async Task BitCircularTimePickerStandaloneShouldIgnoreTheCallout()
    {
        var opened = 0;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.OnOpen, () => opened++);
        });

        await component.InvokeAsync(() => component.Instance.OpenCallout());

        Assert.AreEqual(0, opened);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitCircularTimePickerShouldNameItsRootToTheCallout()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "--bit-CircularTimePicker-color: red;");
        });

        await component.InvokeAsync(() => component.Instance.OpenCallout());

        // The callout is anchored to the input wrapper, but what the dial goes on inheriting once it is
        // relocated to the body is the root, which is the last argument of Callouts.toggle.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(component.Find(".bit-ctp").Id, toggle.Arguments[^2]);
        Assert.AreNotEqual(component.Find(".bit-ctp-wrp").Id, toggle.Arguments[^1]);
        Assert.IsFalse((component.Find(".bit-ctp-cal").GetAttribute("style") ?? "").Contains("--bit-CircularTimePicker-"));
    }

    [TestMethod]
    public void BitCircularTimePickerStandaloneShouldCarryThePublicCssVariablesOfTheStyleOntoTheDial()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Style, "margin:1rem;--bit-CircularTimePicker-color:red");
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles { Root = "--bit-CircularTimePicker-text-color:blue", Callout = "padding:2px" });
        });

        // A standalone dial is never relocated, so the chain Callouts.ts carries the root's declarations through is
        // never built for it: the public variables of Style and Styles.Root are copied onto it, ahead of its own
        // style - and nothing else of the Style travels.
        Assert.AreEqual("--bit-CircularTimePicker-color:red;--bit-CircularTimePicker-text-color:blue;padding:2px",
                        component.Find(".bit-ctp-cal").GetAttribute("style"));
    }

    [TestMethod]
    public void BitCircularTimePickerStandaloneShouldKeepASemicolonInsideAValueWhenItCopiesTheVariables()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Style, "--bit-CircularTimePicker-color:url(data:image/png;base64,AAA);color:blue;--bit-CircularTimePicker-text-color:'a;b'");
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles { Callout = "padding:2px" });
        });

        // A semicolon inside brackets or quotes is part of the value: cut there, the copy would leave an unclosed url(
        // or quote that swallows everything written after it on the dial, its own style included.
        Assert.AreEqual("--bit-CircularTimePicker-color:url(data:image/png;base64,AAA);--bit-CircularTimePicker-text-color:'a;b';padding:2px",
                        component.Find(".bit-ctp-cal").GetAttribute("style"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldCopyNothingOntoTheDialUnlessItIsStandalone()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "--bit-CircularTimePicker-color:red");
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles { Callout = "padding:2px" });
        });

        Assert.AreEqual("padding:2px", component.Find(".bit-ctp-cal").GetAttribute("style"));
    }

    private static string GetOverlayDisplay(IRenderedComponent<BitCircularTimePicker> component)
    {
        var style = component.Find(".bit-ctp-ovl").GetAttribute("style") ?? string.Empty;

        // Both of the two the overlay is ever rendered with are matched, so a style that stops carrying
        // either of them - a renamed declaration, a reformatted one - fails the test instead of passing
        // it as a hidden overlay.
        if (style.Contains("display:block")) return "block";
        if (style.Contains("display:none")) return "none";

        Assert.Fail($"The overlay carries neither display:block nor display:none but '{style}'.");
        return string.Empty;
    }

    #endregion



    #region round trip

    [TestMethod]
    public async Task BitCircularTimePickerMeridiemShouldEnterTheHalfAtItsFirstSelectableHour()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.MinTime, new TimeSpan(14, 0, 0));
        });

        // the morning half is entirely ruled out, so the PM button has to be able to move on its own
        await component.InvokeAsync(() => component.FindAll(".bit-ctp-apb")[1].Click());

        Assert.AreEqual(new TimeSpan(14, 0, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerMeridiemShouldDoNothingWhenTheWholeHalfIsRuledOut()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.AllowedHours, h => h is >= 13 and <= 15);
            parameters.Add(p => p.DefaultValue, new TimeSpan(14, 0, 0));
        });

        await component.InvokeAsync(() => component.FindAll(".bit-ctp-apb")[0].Click());

        Assert.AreEqual(new TimeSpan(14, 0, 0), component.Instance.Value);
    }

    [TestMethod]
    public async Task BitCircularTimePickerOpenCalloutShouldNotReportAClick()
    {
        var clicked = 0;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        await component.InvokeAsync(() => component.Instance.OpenCallout());

        Assert.AreEqual(0, clicked);

        component.Find(".bit-ctp-wrp").Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectTheActionTexts()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.NowButtonText, "Maintenant");
            parameters.Add(p => p.ClearButtonText, "Effacer");
        });

        var buttons = component.FindAll(".bit-ctp-abn");

        Assert.AreEqual("Maintenant", buttons[0].TextContent.Trim());
        Assert.AreEqual("Effacer", buttons[1].TextContent.Trim());
    }

    [TestMethod]
    public void BitCircularTimePickerTwentyFourHourDialShouldMarkTheInnerRing()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(5, 0, 0));
        });

        var inner = component.FindAll(".bit-ctp-num.bit-ctp-inn");

        Assert.AreEqual(12, inner.Count);
        CollectionAssert.AreEqual(new[] { "01", "02", "03", "04", "05", "06", "07", "08", "09", "10", "11", "12" },
                                  inner.Select(n => n.TextContent).ToArray());

        // an hour on the inner ring shortens the hand to that radius, one on the outer ring leaves it full length
        Assert.IsTrue(component.Find(".bit-ctp-ptr").ClassList.Contains("bit-ctp-pti"));

        var afternoon = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DefaultValue, new TimeSpan(21, 0, 0));
        });

        Assert.IsFalse(afternoon.Find(".bit-ctp-ptr").ClassList.Contains("bit-ctp-pti"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerHandShouldNotClaimASelectionThereIsNotOne()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        // nothing is picked, so the hand rests at the top with the hollow ring rather than the filled disc that
        // would read as "12 is selected" while the toolbar reads "--"
        Assert.IsTrue(component.Find(".bit-ctp-pth").ClassList.Contains("bit-ctp-ptm"));

        await Press(component, HourAngle(0), InnerRing);

        Assert.IsFalse(component.Find(".bit-ctp-pth").ClassList.Contains("bit-ctp-ptm"));
    }

    [TestMethod]
    public void BitCircularTimePickerTwelveHourDialShouldHaveASingleRing()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
        });

        var numbers = component.FindAll(".bit-ctp-num");

        Assert.AreEqual(12, numbers.Count);
        Assert.AreEqual(0, component.FindAll(".bit-ctp-inn").Count);
        CollectionAssert.AreEqual(Enumerable.Range(1, 12).Select(i => i.ToString()).ToArray(),
                                  numbers.Select(n => n.TextContent).ToArray());
    }

    [TestMethod]
    public void BitCircularTimePickerShouldTakeTheMeridiemDesignatorsFromTheCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.AMDesignator = "vm";
        culture.DateTimeFormat.PMDesignator = "nm";

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Culture, culture);
        });

        var buttons = component.FindAll(".bit-ctp-apb");

        Assert.AreEqual("vm", buttons[0].TextContent.Trim());
        Assert.AreEqual("nm", buttons[1].TextContent.Trim());
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRenderTheIconTemplateInPlaceOfTheIcon()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, builder => builder.AddMarkupContent(0, "<span class=\"my-icon\"></span>"));
        });

        Assert.AreEqual(1, component.FindAll(".my-icon").Count);
        Assert.AreEqual(0, component.FindAll(".bit-ctp-ico").Count);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRespectTheCloseButtonIconAndTitle()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.CloseButtonIconName, "ChromeClose");
            parameters.Add(p => p.CloseButtonTitle, "Dismiss");
        });

        var button = component.Find(".bit-ctp-cbn");

        Assert.AreEqual("Dismiss", button.GetAttribute("title"));
        Assert.AreEqual("Dismiss", button.GetAttribute("aria-label"));
        Assert.IsTrue(component.Find(".bit-ctp-cbi").ClassList.Contains("bit-icon--ChromeClose"));
    }

    [TestMethod]
    public async Task BitCircularTimePickerStandaloneShouldIgnoreAutoClose()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.AutoClose, true);
            parameters.Add(p => p.EditMode, BitCircularTimePickerEditMode.OnlyMinutes);
        });

        await Press(component, MinuteAngle(30), OuterRing);

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(new TimeSpan(0, 30, 0), component.Instance.Value);
    }

    #endregion



    #region validation

    [TestMethod]
    public void BitCircularTimePickerValidationShouldFlagAMissingRequiredValue()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>();

        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-inv"));

        component.Find("form").Submit();

        Assert.AreEqual(0, component.Instance.ValidCount);
        Assert.AreEqual(1, component.Instance.InvalidCount);
        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-ctp-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitCircularTimePickerValidationShouldPassOnceAValueIsSet()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitCircularTimePickerTestModel { Time = new TimeSpan(9, 0, 0) });
        });

        component.Find("form").Submit();

        Assert.AreEqual(1, component.Instance.ValidCount);
        Assert.AreEqual(0, component.Instance.InvalidCount);
        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldUseTheCustomInvalidErrorMessage()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.InvalidErrorMessage, "nope");
        });

        component.Find(".bit-ctp-inp").Input("not a time");

        StringAssert.Contains(component.Find(".validation-message").TextContent, "nope");
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRejectAnOutOfRangeTypedTimeInsideAForm()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.InvalidErrorMessage, "out of range");
        });

        component.Find(".bit-ctp-inp").Input("19:00");

        Assert.IsNull(component.Instance.TestModel.Time);
        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-inv"));

        component.Find(".bit-ctp-inp").Input("09:00");

        Assert.AreEqual(new TimeSpan(9, 0, 0), component.Instance.TestModel.Time);
        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldReportTheStateOfAStandaloneValueOnItsDial()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Required, true);
        });

        var clock = component.Find(".bit-ctp-clf");

        // the input a standalone picker posts through is hidden from assistive technology, so the dial is
        // where both the requirement and the rejection have to be announced
        Assert.AreEqual("true", clock.GetAttribute("aria-required"));
        Assert.IsNull(clock.GetAttribute("aria-invalid"));
        Assert.IsFalse(component.Find(".bit-ctp-cal").ClassList.Contains("bit-inv"));

        component.Find("form").Submit();

        Assert.AreEqual("true", component.Find(".bit-ctp-clf").GetAttribute("aria-invalid"));
        Assert.IsTrue(component.Find(".bit-ctp-cal").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldLeaveTheStateOfTheValueOnTheFieldOfAPickerThatHasOne()
    {
        var component = RenderComponent<BitCircularTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.Required, true);
        });

        component.Find("form").Submit();

        // the field carries aria-invalid and the root turns red, so the dial is left alone
        Assert.AreEqual("true", component.Find(".bit-ctp-inp").GetAttribute("aria-invalid"));
        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-inv"));
        Assert.IsNull(component.Find(".bit-ctp-clf").GetAttribute("aria-invalid"));
        Assert.IsNull(component.Find(".bit-ctp-clf").GetAttribute("aria-required"));
    }

    #endregion

    [TestMethod]
    public void BitCircularTimePickerShouldFocusTheInputBeforeAnInitialIsOpenPlacesTheCallout()
    {
        RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AutoFocus, true);
        });

        var identifiers = Context.JSInterop.Invocations.Select(i => i.Identifier).ToList();
        var focus = identifiers.IndexOf("Blazor._internal.domWrapper.focus");
        var toggle = identifiers.IndexOf("BitBlazorUI.Callouts.toggle");

        // A focus() brings the field into view, and a field it scrolled the page to after the callout was placed
        // against it would be moved out from under the callout - which the scroll then dismisses.
        Assert.IsTrue(focus >= 0);
        Assert.IsTrue(toggle >= 0);
        Assert.IsTrue(focus < toggle);
    }


    #region base contract

    /// <summary>
    /// A disabled picker says so the same way everywhere: the root and the callout beside it carry bit-dis, and the
    /// field carries both the disabled attribute and aria-disabled="true".
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerDisabledShouldPairTheNativeAndTheAriaAttributes(bool disabled)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, disabled);
        });

        var input = component.Find(".bit-ctp-inp");

        Assert.AreEqual(disabled, input.HasAttribute("disabled"));
        Assert.AreEqual(disabled ? "true" : null, input.GetAttribute("aria-disabled"));
        Assert.AreEqual(disabled, component.Find(".bit-ctp").ClassList.Contains("bit-dis"));
        Assert.AreEqual(disabled, component.Find(".bit-ctp-cal").ClassList.Contains("bit-dis"));
        Assert.AreEqual(disabled ? "true" : null, component.Find(".bit-ctp-clf").GetAttribute("aria-disabled"));

        // The hidden field of a standalone picker carries the same pair.
        var standalone = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Disabled, disabled);
        });

        Assert.AreEqual(disabled, standalone.Find(".bit-input-hidden").HasAttribute("disabled"));
        Assert.AreEqual(disabled ? "true" : null, standalone.Find(".bit-input-hidden").GetAttribute("aria-disabled"));
    }

    /// <summary>
    /// A disabled picker runs none of the page's activation handlers: the ones splatted onto it for a click are left
    /// off its root while it is disabled, and put back once it is enabled; a hover handler stays either way.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerShouldDropTheSplattedActivationHandlersWhileDisabled(bool disabled)
    {
        var clicks = 0;

        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitCircularTimePicker>(0);
            builder.AddAttribute(1, nameof(BitCircularTimePicker.Disabled), disabled);
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++));
            builder.AddAttribute(3, "onmouseover", EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.CloseComponent();
        });

        var root = component.Find(".bit-ctp");

        Assert.AreEqual(disabled is false, root.HasAttribute("blazor:onclick"));
        Assert.IsTrue(root.HasAttribute("blazor:onmouseover"));

        if (disabled) return;

        root.Click();

        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRenderTheBaseParameters()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Id, "the-id");
            parameters.Add(p => p.Class, "the-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-test"] = "root" });
        });

        var root = component.Find(".bit-ctp");

        Assert.AreEqual("the-id", root.Id);
        Assert.IsTrue(root.ClassList.Contains("the-class"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("margin: 1px;"));
        Assert.AreEqual("root", root.GetAttribute("data-test"));

        // The field keeps an id of its own, which the label and the callout point at.
        Assert.AreNotEqual("the-id", component.Find(".bit-ctp-inp").Id);
        Assert.AreEqual(component.Instance.InputId, component.Find(".bit-ctp-inp").Id);
    }

    [TestMethod]
    public void BitCircularTimePickerShouldSplatTheInputHtmlAttributesAndNameTheField()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Name, "meeting");
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["data-test"] = "field", ["autocomplete"] = "off" });
        });

        var input = component.Find(".bit-ctp-inp");

        Assert.AreEqual("meeting", input.GetAttribute("name"));
        Assert.AreEqual("field", input.GetAttribute("data-test"));
        Assert.AreEqual("off", input.GetAttribute("autocomplete"));
        Assert.IsTrue(input.HasAttribute("required"));
        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-req"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldRenderTheLabelAndAttachItToTheField()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Label, "Meeting time");
            parameters.Add(p => p.Classes, new BitCircularTimePickerClassStyles { Label = "custom-label", Input = "custom-input", Icon = "custom-icon" });
            parameters.Add(p => p.Styles, new BitCircularTimePickerClassStyles { Label = "color: red;", Input = "padding: 1px;", Icon = "opacity: 0.5;" });
        });

        var label = component.Find(".bit-ctp-lbl");
        var input = component.Find(".bit-ctp-inp");

        Assert.AreEqual("Meeting time", label.TextContent.Trim());
        Assert.AreEqual(label.Id, input.GetAttribute("aria-labelledby"));
        Assert.IsTrue(label.ClassList.Contains("custom-label"));
        Assert.AreEqual("color: red;", label.GetAttribute("style"));
        Assert.IsTrue(input.ClassList.Contains("custom-input"));
        Assert.AreEqual("padding: 1px;", input.GetAttribute("style"));
        Assert.IsTrue(component.Find(".bit-ctp-ico").ClassList.Contains("custom-icon"));
        Assert.AreEqual("opacity: 0.5;", component.Find(".bit-ctp-ico").GetAttribute("style"));

        // Without a label there is nothing for the field to be labelled by.
        var unlabeled = RenderComponent<BitCircularTimePicker>();

        Assert.AreEqual(0, unlabeled.FindAll(".bit-ctp-lbl").Count);
        Assert.IsFalse(unlabeled.Find(".bit-ctp-inp").HasAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCircularTimePickerIconShouldWinOverTheIconName()
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.IconName, "HourGlass");
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid clock"));
        });

        var icon = component.Find(".bit-ctp-ico");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(icon.ClassList.Contains("fa-clock"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--HourGlass"));
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCircularTimePickerReadOnlyShouldMarkTheRootAndTheField(bool readOnly)
    {
        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ReadOnly, readOnly);
        });

        var input = component.Find(".bit-ctp-inp");

        // An editable field is only read-only while the picker is; a field that takes no text is read-only regardless.
        Assert.AreEqual(readOnly, input.HasAttribute("readonly"));
        Assert.AreEqual(readOnly ? "true" : null, input.GetAttribute("aria-readonly"));
        Assert.IsTrue(input.ClassList.Contains("bit-ctp-ein"));
        Assert.AreEqual(readOnly, component.Find(".bit-ctp").ClassList.Contains("bit-ctp-rdl"));
        Assert.AreEqual(readOnly, component.Find(".bit-ctp-cal").ClassList.Contains("bit-ctp-rdl"));

        var noText = RenderComponent<BitCircularTimePicker>();

        Assert.IsTrue(noText.Find(".bit-ctp-inp").HasAttribute("readonly"));
        Assert.IsFalse(noText.Find(".bit-ctp-inp").ClassList.Contains("bit-ctp-ein"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldReportTheFocusOfItsField()
    {
        var focus = 0;
        var focusIn = 0;
        var focusOut = 0;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.OnFocus, () => focus++);
            parameters.Add(p => p.OnFocusIn, () => focusIn++);
            parameters.Add(p => p.OnFocusOut, () => focusOut++);
        });

        var input = component.Find(".bit-ctp-inp");

        input.Focus();
        input.FocusIn();

        Assert.AreEqual(1, focus);
        Assert.AreEqual(1, focusIn);
        Assert.IsTrue(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-foc"));

        input.FocusOut();

        Assert.AreEqual(1, focusOut);
        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-foc"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldNotReportTheFocusOfADisabledField()
    {
        var focus = 0;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnFocus, () => focus++);
            parameters.Add(p => p.OnFocusIn, () => focus++);
            parameters.Add(p => p.OnFocusOut, () => focus++);
        });

        var input = component.Find(".bit-ctp-inp");

        input.Focus();
        input.FocusIn();
        input.FocusOut();

        Assert.AreEqual(0, focus);
        Assert.IsFalse(component.Find(".bit-ctp").ClassList.Contains("bit-ctp-foc"));
    }

    [TestMethod]
    public void BitCircularTimePickerShouldReportATypedTimeThroughOnChangeAndOnSelectTime()
    {
        TimeSpan? changed = null;
        TimeSpan? selected = null;

        var component = RenderComponent<BitCircularTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.OnChange, (TimeSpan? v) => changed = v);
            parameters.Add(p => p.OnSelectTime, (TimeSpan? v) => selected = v);
        });

        component.Find(".bit-ctp-inp").Input("07:45");

        Assert.AreEqual(new TimeSpan(7, 45, 0), changed);
        Assert.AreEqual(new TimeSpan(7, 45, 0), selected);

        // Clearing the text clears the value, and says so.
        component.Find(".bit-ctp-inp").Input(string.Empty);

        Assert.IsNull(component.Instance.Value);
        Assert.IsNull(changed);
        Assert.IsNull(selected);
    }

    /// <summary>
    /// The listeners of the dial are set up once the element exists and torn down with the picker, so a picker taken
    /// off the page leaves no listener behind.
    /// </summary>
    [TestMethod]
    public async Task BitCircularTimePickerShouldSetUpAndDisposeItsScript()
    {
        var component = RenderComponent<BitCircularTimePicker>();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.CircularTimePicker.setup"));
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.CircularTimePicker.dispose"));

        await component.Instance.DisposeAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.CircularTimePicker.dispose"));
    }

    /// <summary>
    /// The script is set up from the after-render pass, which a prerender never reaches, so the markup alone has to
    /// carry the field and the dial a visitor sees before the page is interactive.
    /// </summary>
    [TestMethod]
    public async Task BitCircularTimePickerShouldPrerenderWithoutJavaScript()
    {
        var html = await Prerenderer.RenderAsync<BitCircularTimePicker>(new Dictionary<string, object?>
        {
            [nameof(BitCircularTimePicker.Label)] = "Prerendered",
            [nameof(BitCircularTimePicker.Culture)] = CultureInfo.InvariantCulture,
            [nameof(BitCircularTimePicker.DefaultValue)] = new TimeSpan(10, 30, 0),
        });

        StringAssert.Contains(html, "bit-ctp");
        StringAssert.Contains(html, "Prerendered");
        StringAssert.Contains(html, "role=\"combobox\"");
        StringAssert.Contains(html, "value=\"10:30\"");
        StringAssert.Contains(html, "role=\"dialog\"");
        StringAssert.Contains(html, "role=\"listbox\"");
    }

    #endregion
}
