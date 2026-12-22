using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.TimePicker;

[TestClass]
public class BitTimePickerTests : BunitTestContext
{
    #region basics

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitTimePickerTest(bool isEnabled)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitTimePicker = component.Find(".bit-tpc");

        if (isEnabled)
        {
            Assert.IsFalse(bitTimePicker.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(bitTimePicker.ClassList.Contains("bit-dis"));
        }
    }

    [TestMethod,
        DataRow("<div>This is labelTemplate</div>")
    ]
    public void BitTimePickerShouldRenderLabelTemplate(string labelTemplate)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, builder =>
            {
                builder.AddMarkupContent(0, labelTemplate);
            });
        });

        var labelChild = component.Find(".bit-tpc > label").ChildNodes;
        labelChild.MarkupMatches(labelTemplate);
    }

    [TestMethod]
    public void BitTimePickerShouldReferenceTheLabelFromTheInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Label, "my label");
        });

        var input = component.Find(".bit-tpc-inp");
        var label = component.Find(".bit-tpc-lbl");

        Assert.AreEqual(label.GetAttribute("id"), input.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitTimePickerShouldReferenceTheLabelTemplateFromTheInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, builder => builder.AddMarkupContent(0, "<span>custom</span>"));
        });

        var input = component.Find(".bit-tpc-inp");
        var label = component.Find(".bit-tpc > label");

        Assert.AreEqual(label.GetAttribute("id"), input.GetAttribute("aria-labelledby"));
    }

    [TestMethod,
        DataRow("ClockAria")
    ]
    public void BitTimePickerShouldRespectCalloutAriaLabel(string calloutAriaLabel)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutAriaLabel, calloutAriaLabel);
        });

        var callout = component.Find(".bit-tpc-cac");
        var ariaLabel = callout.GetAttribute("aria-label");

        Assert.AreEqual(calloutAriaLabel, ariaLabel);
    }

    [TestMethod,
        DataRow(true, 1),
        DataRow(false, 0)
    ]
    public void BitTimePickerShouldHandleOnClickEvent(bool isEnabled, int count)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var clickedValue = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnClick, () => clickedValue++);
        });

        var bitTimePickerInput = component.Find(".bit-tpc-wrp");
        bitTimePickerInput.Click();

        Assert.AreEqual(count, clickedValue);
    }

    [TestMethod,
        DataRow("HourGlass")
    ]
    public void BitTimePickerShouldAcceptIcon(string iconName)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
        });

        var icon = component.Find(".bit-tpc-ico");

        Assert.IsTrue(icon.ClassList.Contains($"bit-icon--{iconName}"));
    }

    [TestMethod,
        DataRow("Select a time..."),
        DataRow(null)
    ]
    public void BitTimePickerShouldRespectPlaceholder(string placeholder)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Placeholder, placeholder);
        });

        var input = component.Find(".bit-tpc-inp");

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
    public void BitTimePickerShouldRenderStandaloneInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        var input = component.Find("input.bit-input-hidden");

        Assert.IsNotNull(input);
        Assert.AreEqual("-1", input.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitTimePickerShouldShowAmPmWhenTwelveHours()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
        });

        var ampm = component.FindAll(".bit-tpc-am-pm");
        Assert.AreEqual(1, ampm.Count);
    }

    [TestMethod]
    public void BitTimePickerCalloutHtmlAttributesTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var calloutHtmlAttributes = new Dictionary<string, object>
        {
            { "style", "color: blue" }
        };

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutHtmlAttributes, calloutHtmlAttributes);
        });

        var callout = component.Find(".bit-tpc-cac");
        var calloutStyle = callout.GetAttribute("style");

        Assert.AreEqual("color: blue", calloutStyle);
    }

    [TestMethod]
    public async Task BitTimePickerDisposeShouldNotThrow()
    {
        var component = RenderComponent<BitTimePicker>(p =>
        {
            p.Add(x => x.Value, TimeSpan.Zero);
        });

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public void BitTimePickerShouldRespectDefaultValue()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var defaultValue = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        Assert.AreEqual(defaultValue, component.Instance.Value);
    }

    #endregion



    #region formatting

    [TestMethod]
    public void BitTimePickerShouldFormatTheValueInTwentyFourHoursFormat()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 0));
        });

        Assert.AreEqual("13:45", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldFormatTheValueInTwelveHoursFormat()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 0));
        });

        Assert.AreEqual("01:45 PM", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldIncludeSecondsInTheFormatWhenShowSecondsIsSet()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 30));
        });

        Assert.AreEqual("13:45:30", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldRespectCustomValueFormat()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ValueFormat, "hh-mm.ss");
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 30));
        });

        Assert.AreEqual("01-45.30", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldTakeTheDefaultFormatFromTheCultureInTwentyFourHours()
    {
        // en-US writes times on a 12-hour clock ("h:mm tt"), so the 24-hour picker rewrites that pattern
        // rather than falling back to one of its own - and pads the hour it writes narrow, so the field
        // spells the time the same way the two-digit inputs of the callout do.
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, new TimeSpan(9, 5, 0));
        });

        Assert.AreEqual("09:05", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldTakeTheDefaultFormatFromTheCultureInTwelveHours()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 0));
        });

        // The separator before the designator is the one en-US itself writes, which is a plain space on
        // some ICU versions and a narrow no-break space on others (see TestStrings.NormalizeSpaces).
        Assert.AreEqual("01:45 PM", component.Find(".bit-tpc-inp").GetAttribute("value").NormalizeSpaces());
    }

    [TestMethod]
    public void BitTimePickerShouldTakeTheSecondsFormatFromTheCulture()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 30));
        });

        Assert.AreEqual("13:45:30", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheSeparatorsOfTheCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "H.mm";

        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("13.45");

        Assert.AreEqual(new TimeSpan(13, 45, 0), value);
        Assert.AreEqual("13.45", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldPadTheValueOfACultureThatWritesTheHourNarrow()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "H:mm"; // en-US and fa-IR write the hour like this

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.Value, new TimeSpan(9, 5, 0));
        });

        // The separators and the order come from the culture, but the parts are padded: the field would
        // otherwise spell the time differently from the two-digit inputs of the callout.
        Assert.AreEqual("09:05", component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.AreEqual("09", component.Find(".bit-tpc-tin").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldPadTheValueOfATwelveHourCultureThatWritesTheHourNarrow()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "h:mm tt";

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(9, 5, 0));
        });

        Assert.AreEqual("09:05 AM", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldReadATypedTimeWithoutTheLeadingZeros()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "H:mm";

        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The field is written padded, but the padded pattern would accept nothing but a padded value,
        // so the narrow one is read with as well - and the time is rewritten padded afterwards.
        component.Find(".bit-tpc-inp").Input("9:05");

        Assert.AreEqual(new TimeSpan(9, 5, 0), value);
        Assert.AreEqual("09:05", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldNotRewriteTheQuotedLiteralsOfThePatternOfTheCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.ShortTimePattern = "HH'h'mm";

        // The 'h' is a literal, not the hour specifier of a 12-hour culture, so the conversion to the
        // 12-hour clock has to leave it where it is.
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 0));
        });

        Assert.AreEqual("01h45 PM", component.Find(".bit-tpc-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldNormalizeAValueOutsideOfADay()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, TimeSpan.FromHours(25));
        });

        Assert.AreEqual("01:00", component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.AreEqual("01", component.FindAll(".bit-tpc-tin")[0].GetAttribute("value"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, TimeSpan.FromHours(-1));
        });

        Assert.AreEqual("23:00", component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.AreEqual("23", component.FindAll(".bit-tpc-tin")[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitTimePickerShouldUseTheCustomCultureToFormatAndRenderTheDesignators()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.AMDesignator = "aa";
        culture.DateTimeFormat.PMDesignator = "pp";

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(13, 45, 0));
        });

        Assert.AreEqual("01:45 pp", component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.AreEqual("aa", component.Find(".bit-tpc-bam").TextContent.Trim());
        Assert.AreEqual("pp", component.Find(".bit-tpc-bpm").TextContent.Trim());
    }

    #endregion



    #region text input

    [TestMethod]
    public void BitTimePickerShouldParseATypedTime()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("14:30");

        Assert.AreEqual(new TimeSpan(14, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotParseAnInvalidTypedTime()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("not a time");

        Assert.IsNull(value);
    }

    [TestMethod]
    public void BitTimePickerShouldParseATimeTypedInTheOtherClockFormat()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("02:30 PM");

        Assert.AreEqual(new TimeSpan(14, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldParseATypedTimeWithTheSecondsItDoesNotShow()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("14:30:45");

        Assert.AreEqual(new TimeSpan(14, 30, 45), value);
    }

    [TestMethod]
    public void BitTimePickerShouldOnlyParseTheCustomValueFormat()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ValueFormat, "hh-mm.ss");
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("13:45");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("01-45.30");
        Assert.AreEqual(new TimeSpan(1, 45, 30), value);
    }

    [TestMethod]
    public void BitTimePickerShouldIgnoreTypedTextWhenTextInputIsNotAllowed()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("14:30");

        Assert.IsNull(value);
        Assert.IsTrue(component.Find(".bit-tpc-inp").HasAttribute("readonly"));
    }

    #endregion



    #region spin buttons

    [TestMethod]
    public void BitTimePickerShouldIncreaseAndDecreaseTheHour()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(11, 30, 0), value);

        component.Find("button[title='Decrease hour']").Click(new MouseEventArgs());
        component.Find("button[title='Decrease hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(9, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldIncreaseAndDecreaseTheMinute()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 31, 0), value);

        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 29, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldIncreaseAndDecreaseTheSecond()
    {
        TimeSpan? value = new TimeSpan(10, 30, 30);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase second']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 30, 31), value);

        component.Find("button[title='Decrease second']").Click(new MouseEventArgs());
        component.Find("button[title='Decrease second']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 30, 29), value);
    }

    [TestMethod]
    public void BitTimePickerShouldWrapTheHourAndTheMinuteAround()
    {
        TimeSpan? value = new TimeSpan(23, 59, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(0, 59, 0), value);

        component.Find("button[title='Decrease hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(23, 59, 0), value);

        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(23, 0, 0), value);

        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(23, 59, 0), value);
    }

    [TestMethod,
        DataRow(2, 15, 30)
    ]
    public void BitTimePickerShouldRespectTheSteps(int hourStep, int minuteStep, int secondStep)
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.HourStep, hourStep);
            parameters.Add(p => p.MinuteStep, minuteStep);
            parameters.Add(p => p.SecondStep, secondStep);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(12, 30, 0), value);

        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(12, 45, 0), value);

        component.Find("button[title='Increase second']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(12, 45, 30), value);
    }

    [TestMethod]
    public void BitTimePickerShouldMoveAValueOffTheGridOntoIt()
    {
        TimeSpan? value = new TimeSpan(10, 7, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The step lays a grid over the hour rather than adding itself to whatever the minute happens to
        // be, so a bound value that sits between two grid points moves onto the next one, not 15 past it.
        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 15, 0), value);

        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldStayOnTheGridWhenTheStepDoesNotDivideTheRange()
    {
        TimeSpan? value = new TimeSpan(20, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 5);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The grid is 0, 5, 10, 15, 20 and the four hours above 20 are not on it, so the hour wraps to the
        // top of the grid rather than to the 25th hour of a 24-hour day.
        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(0, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldAnchorTheGridAtTheMinTime()
    {
        TimeSpan? value = new TimeSpan(9, 7, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinTime, new TimeSpan(9, 7, 0));
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The grid starts at the minute the range starts at, so the range's own first time is on it: a grid
        // pinned to the top of the hour would leave 09:07 unreachable in a picker that begins there.
        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(9, 22, 0), value);

        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(9, 7, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotHoldATypedTimeToTheGrid()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // A step is the granularity the controls move in, not a constraint on the value: a person who
        // types 09:07 into a quarter-hour picker means 09:07.
        component.Find(".bit-tpc-inp").Input("09:07");

        Assert.AreEqual(new TimeSpan(9, 7, 0), value);
    }

    [TestMethod,
        DataRow(0),
        DataRow(-5)
    ]
    public void BitTimePickerShouldTreatANonPositiveStepAsOne(int step)
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, step);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(11, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldProduceAValueFromAnEmptyStateOnStep()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(1, 0, 0), value);
    }

    [TestMethod]
    public async Task BitTimePickerShouldStepWithAPointerPressAndStopOnRelease()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            // Longer than anything the test waits for, so the number of steps the press makes is not a race
            // against the continuous spin: the press contributes the one step every press makes, and the
            // release has to cancel the spin that is waiting out this delay for the value to stay there.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var button = component.Find("button[title='Increase hour']");

        await button.TriggerEventAsync("onpointerdown", new PointerEventArgs());

        await button.TriggerEventAsync("onpointerup", new PointerEventArgs());

        Assert.AreEqual(new TimeSpan(11, 30, 0), value);
    }

    [TestMethod]
    public async Task BitTimePickerShouldNotStartTheContinuousSpinBeforeTheContinuousSpinDelay()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            // Longer than the press below, so the held button contributes the one step every press makes
            // and the continuous spin never starts.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").PointerDown();

        await Task.Delay(30);

        Assert.AreEqual(new TimeSpan(11, 30, 0), value);

        component.Find("button[title='Increase hour']").PointerUp();
    }

    [TestMethod]
    public async Task BitTimePickerShouldStepOnceForAClickReleasedWhileItsStepIsRendering()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);
        using var slowRender = new SpinButtonSlowRender();

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            // Far shorter than the render of the step, which is what a click on a slow page is up against.
            parameters.Add(p => p.ContinuousSpinDelay, 50);
            parameters.Add(p => p.LabelTemplate, slowRender.Content);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await slowRender.ClickAsync(component.Instance, component.Find("button[title='Increase hour']"), 50);

        Assert.AreEqual(new TimeSpan(11, 30, 0), value);
    }

    [TestMethod]
    public async Task BitTimePickerShouldStepOnceForAClickReleasedWhileItsStepIsPending()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);
        var selectTime = new TaskCompletionSource();

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ContinuousSpinDelay, 50);
            parameters.Add(p => p.ContinuousSpinInterval, 10);
            // A handler that awaits something leaves the step of the press pending, and the release is handled in
            // that gap - before the press has asked for its hold.
            parameters.Add(p => p.OnSelectTime, (TimeSpan? _) => selectTime.Task);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var button = component.Find("button[title='Increase hour']");

        var press = button.TriggerEventAsync("onpointerdown", new PointerEventArgs());

        await button.TriggerEventAsync("onpointerup", new PointerEventArgs());

        selectTime.SetResult();

        await press;

        // Long enough for a continuous spin that did start to have stepped a few times.
        await Task.Delay(300);

        Assert.AreEqual(new TimeSpan(11, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldRespectCustomSpinButtonTitles()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.IncreaseHourTitle, "more hours");
            parameters.Add(p => p.DecreaseMinuteTitle, "less minutes");
        });

        var increaseHour = component.Find("button[title='more hours']");
        Assert.AreEqual("more hours", increaseHour.GetAttribute("aria-label"));

        var decreaseMinute = component.Find("button[title='less minutes']");
        Assert.AreEqual("less minutes", decreaseMinute.GetAttribute("aria-label"));
    }

    #endregion



    #region time inputs

    [TestMethod]
    public void BitTimePickerShouldRenderTheSecondsInputOnlyWhenShowSecondsIsSet()
    {
        var component = RenderComponent<BitTimePicker>(parameters => parameters.Add(p => p.IsOpen, true));

        Assert.AreEqual(2, component.FindAll(".bit-tpc-tin").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.ShowSeconds, true);
        });

        Assert.AreEqual(3, component.FindAll(".bit-tpc-tin").Count);
    }

    [TestMethod]
    public void BitTimePickerShouldApplyATypedHourInTwentyFourHoursFormat()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("18");

        Assert.AreEqual(new TimeSpan(18, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldClampATypedOutOfRangeHour()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("99");

        Assert.AreEqual(new TimeSpan(23, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheMeridiemOfATypedHourInTwelveHoursFormat()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(17, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("6");

        Assert.AreEqual(new TimeSpan(18, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldReadATypedTwelveAsTheTopOfTheHalf()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(9, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("12");

        Assert.AreEqual(new TimeSpan(0, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldApplyATypedMinute()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[1].Input("55");

        Assert.AreEqual(new TimeSpan(10, 55, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldRespectCustomInputAriaLabels()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.HourInputAriaLabel, "the hour");
            parameters.Add(p => p.MinuteInputAriaLabel, "the minute");
            parameters.Add(p => p.SecondInputAriaLabel, "the second");
        });

        var inputs = component.FindAll(".bit-tpc-tin");

        Assert.AreEqual("the hour", inputs[0].GetAttribute("aria-label"));
        Assert.AreEqual("the minute", inputs[1].GetAttribute("aria-label"));
        Assert.AreEqual("the second", inputs[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheRangeOfEachTimeInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 2);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.SecondStep, 30);
            parameters.Add(p => p.ShowSeconds, true);
        });

        var inputs = component.FindAll(".bit-tpc-tin");

        Assert.AreEqual("0", inputs[0].GetAttribute("min"));
        Assert.AreEqual("23", inputs[0].GetAttribute("max"));
        Assert.AreEqual("0", inputs[1].GetAttribute("min"));
        Assert.AreEqual("59", inputs[1].GetAttribute("max"));
        Assert.AreEqual("0", inputs[2].GetAttribute("min"));
        Assert.AreEqual("59", inputs[2].GetAttribute("max"));

        // The step of the picker is not a step of the input: a value that does not sit on it - a bound time
        // of 10:37 in a picker that steps by 15 minutes - would make the input invalid, and a form holding a
        // closed (and therefore hidden) picker could not be submitted at all.
        Assert.IsFalse(inputs[0].HasAttribute("step"));
        Assert.IsFalse(inputs[1].HasAttribute("step"));
        Assert.IsFalse(inputs[2].HasAttribute("step"));
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheClockFaceRangeOfTheHourInputInTwelveHours()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
        });

        var hourInput = component.FindAll(".bit-tpc-tin")[0];

        Assert.AreEqual("1", hourInput.GetAttribute("min"));
        Assert.AreEqual("12", hourInput.GetAttribute("max"));
    }

    #endregion



    #region am/pm

    [TestMethod]
    public void BitTimePickerShouldMoveTheValueAcrossTheMeridiem()
    {
        TimeSpan? value = new TimeSpan(17, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-bam").Click();
        Assert.AreEqual(new TimeSpan(5, 30, 0), value);

        component.Find(".bit-tpc-bpm").Click();
        Assert.AreEqual(new TimeSpan(17, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldMoveNoonAndMidnightAcrossTheMeridiem()
    {
        TimeSpan? value = new TimeSpan(12, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-bam").Click();
        Assert.AreEqual(new TimeSpan(0, 0, 0), value);

        component.Find(".bit-tpc-bpm").Click();
        Assert.AreEqual(new TimeSpan(12, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheHourWhenClickingTheMeridiemItIsAlreadyIn()
    {
        TimeSpan? value = new TimeSpan(12, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-bpm").Click();
        Assert.AreEqual(new TimeSpan(12, 30, 0), value);

        component.Find(".bit-tpc-bam").Click();
        Assert.AreEqual(new TimeSpan(0, 30, 0), value);

        component.Find(".bit-tpc-bam").Click();
        Assert.AreEqual(new TimeSpan(0, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldIgnoreAMeridiemClickOnAnEmptyValue()
    {
        TimeSpan? value = null;
        var selectCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnSelectTime, (TimeSpan? _) => selectCount++);
        });

        component.Find(".bit-tpc-bpm").Click();
        component.Find(".bit-tpc-bam").Click();

        Assert.IsNull(value);
        Assert.AreEqual(0, selectCount);
    }

    [TestMethod]
    public void BitTimePickerShouldMarkTheCurrentMeridiem()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(17, 30, 0));
        });

        Assert.AreEqual("false", component.Find(".bit-tpc-bam").GetAttribute("aria-pressed"));
        Assert.AreEqual("true", component.Find(".bit-tpc-bpm").GetAttribute("aria-pressed"));
        Assert.IsTrue(component.Find(".bit-tpc-bpm").ClassList.Contains("bit-tpc-bns"));
        Assert.IsFalse(component.Find(".bit-tpc-bam").ClassList.Contains("bit-tpc-bns"));
    }

    #endregion



    #region min/max

    [TestMethod]
    public void BitTimePickerShouldStepTheHourOnlyToAnHourInsideTheBounds()
    {
        TimeSpan? value = new TimeSpan(10, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MaxTime, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.MinTime, new TimeSpan(9, 45, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // Only the hours 9 and 10 are inside the range, so the hour wraps between the two of them; the
        // minute follows because a bound that falls inside an hour leaves a different set of minutes
        // selectable in it - 09:00 is not a time this picker can hold at all.
        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(9, 45, 0), value);

        component.Find("button[title='Decrease hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotMoveTheMinuteWhenTheHourItStepsToLeavesItSelectable()
    {
        TimeSpan? value = new TimeSpan(9, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The hour button moves the hour and nothing else: 8 is out of the range so the hour wraps to 23,
        // where the minute it was on is still selectable and therefore left alone.
        component.Find("button[title='Decrease hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(23, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldRejectATypedTimeOutsideOfTheBounds()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("19:00");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("09:00");
        Assert.AreEqual(new TimeSpan(9, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldPullBoundsOutsideOfADayBackIntoIt()
    {
        TimeSpan? value = new TimeSpan(23, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MaxTime, new TimeSpan(25, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(0, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldTakeTheCurrentTimeAsABoundWhenThePastIsDisabled()
    {
        TimeSpan? value = null;

        // "Now" is pinned through the parameter rather than read off the clock, so the run does not depend on
        // the minute it happens in. The seconds are cut off: the minute that is running is still selectable.
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DisablePast, true);
            parameters.Add(p => p.Now, new TimeSpan(10, 30, 45));
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("10:29");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("10:30");
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        // Stepping cannot leave the bound behind either: a step down wraps to the far end of the range rather
        // than landing on a minute or an hour that is in the past.
        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 59, 0), value);

        component.Find("button[title='Decrease hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(23, 59, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldTakeTheCurrentTimeAsABoundWhenTheFutureIsDisabled()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DisableFuture, true);
            parameters.Add(p => p.Now, new TimeSpan(10, 30, 45));
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("10:31");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("10:30");
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        // The step past the bound wraps to the start of the day rather than into the future.
        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldTakeTheSecondsOfTheCurrentTimeAsABoundOnlyWhenItShowsThem()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.DisablePast, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.Now, new TimeSpan(10, 30, 45));
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // A picker that can pick seconds bounds them too: 10:30:44 is in the past.
        component.Find(".bit-tpc-inp").Input("10:30:44");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("10:30:45");
        Assert.AreEqual(new TimeSpan(10, 30, 45), value);
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheNarrowerOfTheBoundAndTheDisabledHalf()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.DisablePast, true);
            parameters.Add(p => p.MinTime, new TimeSpan(23, 59, 0));
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The later of the two bounds wins, and 23:59 is the latest minute of the day: nothing before it is
        // selectable whatever the time of the run is.
        component.Find(".bit-tpc-inp").Input("23:58");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("23:59");
        Assert.AreEqual(new TimeSpan(23, 59, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldSelectTheCurrentTimeWithTheNowButtonWhenThePastIsDisabled()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DisablePast, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.Now, new TimeSpan(10, 30, 45));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-abn").Click();

        // The current minute is the very first one the bound lets through, so the button lands exactly on it.
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldSkipDisallowedValuesWhenStepping()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedHours, h => h % 2 == 0);
            parameters.Add(p => p.AllowedMinutes, m => m % 15 == 0);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(12, 30, 0), value);

        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(12, 45, 0), value);

        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        component.Find("button[title='Decrease minute']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(12, 15, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotMoveWhenNoValueIsAllowed()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedHours, _ => false);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldSnapATypedValueToTheNearestAllowedOne()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedMinutes, m => m % 15 == 0);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[1].Input("20");

        Assert.AreEqual(new TimeSpan(10, 15, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldSnapATypedHourInsideItsHalfOfTheDay()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(14, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.AllowedHours, h => h % 2 == 0);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("5");

        Assert.AreEqual(new TimeSpan(16, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldCarryOnPastTheCurrentValueWhenSnapping()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // The arrow keys of a number input step by one, so with a sparser set of allowed values the value
        // they land on is refused - and the nearest allowed one is the value they just left. The snap has to
        // carry on in the direction of the change rather than leave the input stuck where it was.
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedHours, h => h % 2 == 0);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("11");
        Assert.AreEqual(new TimeSpan(12, 30, 0), value);

        component.FindAll(".bit-tpc-tin")[0].Input("11");
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldStillSnapATypedValueToTheNearestAllowedOne()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // A jump of more than one is a typed value rather than a step, so it lands on the nearest allowed
        // value even when that is on the way back to where it came from.
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedMinutes, m => m % 15 == 0);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[1].Input("32");

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldRejectATypedTimeOnADisallowedValue()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.AllowedMinutes, m => m % 15 == 0);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-inp").Input("10:20");
        Assert.IsNull(value);

        component.Find(".bit-tpc-inp").Input("10:30");
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    #endregion



    #region now & clear buttons

    [TestMethod]
    public void BitTimePickerShouldSelectTheCurrentTimeWithTheNowButton()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var before = DateTime.UtcNow;
        component.Find(".bit-tpc-abn").Click();
        var after = DateTime.UtcNow;

        Assert.IsNotNull(value);

        // The button reads the clock at some instant between the two reads, in the picker's time zone - the local
        // one, as it is given no other - and keeps the minute of it. So it lands on one of the minutes the two reads
        // span, each taken as a time of day in that zone the way the picker takes it. Bounding the value by the two
        // times of day instead fails when midnight falls between the reads, where the time of day starts over.
        var minutes = new List<TimeSpan>();
        for (var instant = before.AddTicks(-(before.Ticks % TimeSpan.TicksPerMinute)); instant <= after; instant = instant.AddMinutes(1))
        {
            var timeOfDay = TimeZoneInfo.ConvertTimeFromUtc(instant, TimeZoneInfo.Local).TimeOfDay;
            minutes.Add(new TimeSpan(timeOfDay.Hours, timeOfDay.Minutes, 0));
        }

        Assert.IsTrue(minutes.Contains(value.Value), $"{value} is none of the minutes the clock read between {before:O} and {after:O} (UTC).");
        Assert.AreEqual(0, value.Value.Seconds);
    }

    [TestMethod]
    public void BitTimePickerShouldClearTheValueWithTheClearButton()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var clearButton = component.Find(".bit-tpc-abn");
        Assert.IsFalse(clearButton.HasAttribute("disabled"));

        clearButton.Click();

        Assert.IsNull(value);
        Assert.IsTrue(component.Find(".bit-tpc-abn").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitTimePickerShouldSnapTheNowButtonToTheSteps()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.Now, new TimeSpan(10, 37, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-abn").Click();

        // The nearest point of the grid, which is what the picker itself could have been moved to.
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldSnapTheNowButtonToTheAllowedValues()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.AllowedMinutes, m => m % 30 == 0);
            parameters.Add(p => p.Now, new TimeSpan(10, 40, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-abn").Click();

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldRaiseOnClearWithTheClearButton()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);
        var clearCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-abn").Click();

        Assert.IsNull(value);
        Assert.AreEqual(1, clearCount);
    }

    [TestMethod]
    public void BitTimePickerShouldRespectCustomActionButtonTexts()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.NowButtonText, "current");
            parameters.Add(p => p.ClearButtonText, "reset");
        });

        var buttons = component.FindAll(".bit-tpc-abn");

        Assert.AreEqual(2, buttons.Count);
        Assert.AreEqual("current", buttons[0].TextContent.Trim());
        Assert.AreEqual("reset", buttons[1].TextContent.Trim());
    }

    [TestMethod]
    public void BitTimePickerShouldNotRenderTheActionsRowWithoutTheButtons()
    {
        var component = RenderComponent<BitTimePicker>();

        Assert.AreEqual(0, component.FindAll(".bit-tpc-act").Count);
    }

    #endregion



    #region readonly & disabled

    [TestMethod]
    public void BitTimePickerShouldDisableEveryChangePathWhenReadOnly()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        Assert.IsTrue(component.Find("button[title='Increase hour']").HasAttribute("disabled"));
        Assert.IsTrue(component.Find(".bit-tpc-bam").HasAttribute("disabled"));
        Assert.IsTrue(component.Find(".bit-tpc-abn").HasAttribute("disabled"));
        Assert.IsTrue(component.Find(".bit-tpc-inp").HasAttribute("readonly"));
        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-readonly"));

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotChangeTheValueOfATypedHourWhenReadOnly()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("18");

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    #endregion



    #region open/close

    [TestMethod]
    public void BitTimePickerShouldOpenOnClickAndReportIt()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;
        var openCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnOpen, () => openCount++);
        });

        Assert.AreEqual("false", component.Find(".bit-tpc-inp").GetAttribute("aria-expanded"));

        component.Find(".bit-tpc-wrp").Click();

        Assert.IsTrue(isOpen);
        Assert.AreEqual(1, openCount);
        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitTimePickerShouldCloseWithEscapeAndReportIt()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;
        var closeCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnClose, () => closeCount++);
        });

        component.Find(".bit-tpc-wrp").Click();
        Assert.IsTrue(isOpen);

        component.Find(".bit-tpc-inp").KeyDown("Escape");

        Assert.IsFalse(isOpen);
        Assert.AreEqual(1, closeCount);
    }

    [TestMethod]
    public void BitTimePickerShouldOpenWithTheArrowKeys()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-tpc-inp").KeyDown("ArrowDown");

        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitTimePickerShouldCloseWithAltArrowUp()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-tpc-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });
        Assert.IsTrue(isOpen);

        component.Find(".bit-tpc-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", AltKey = true });
        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitTimePickerTabOnTheInputShouldLeaveTheCalloutToWhereTheFocusLands()
    {
        var closed = 0;
        var isOpen = true;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // Whether a Tab dismisses the callout depends on where the focus lands - the clear button beside the
        // field keeps it open, a control elsewhere on the page does not - which only the JS side knows.
        component.Find(".bit-tpc-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        Assert.IsTrue(isOpen);
        Assert.AreEqual(0, closed);
    }

    [TestMethod]
    public async Task BitTimePickerShouldCloseWithoutTakingTheFocusBackWhenTheJsSideDismissesIt()
    {
        var closed = 0;
        var isOpen = true;

        var component = RenderComponent<BitTimePicker>(parameters =>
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
    public void BitTimePickerShouldRespectAnInitialIsOpen()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.IsOpenChanged, _ => { });
        });

        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitTimePickerShouldCloseWithEscapeFromInsideTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;
        var closeCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnClose, () => closeCount++);
        });

        component.Find(".bit-tpc-wrp").Click();
        Assert.IsTrue(isOpen);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("Escape");

        Assert.IsFalse(isOpen);
        Assert.AreEqual(1, closeCount);
    }

    [TestMethod]
    public void BitTimePickerShouldCloseWithTheCloseButton()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.CloseButtonTitle, "close it");
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-tpc-wrp").Click();
        Assert.IsTrue(isOpen);

        var closeButton = component.Find(".bit-tpc-cbn");
        Assert.AreEqual("close it", closeButton.GetAttribute("title"));
        Assert.AreEqual("close it", closeButton.GetAttribute("aria-label"));

        closeButton.Click();

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitTimePickerShouldMoveTheFocusIntoTheCalloutOnOpen()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>();

        component.Find(".bit-tpc-wrp").Click();

        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheFocusOnAnEditableFieldOnOpen()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
        });

        component.Find(".bit-tpc-wrp").Click();

        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
    }

    [TestMethod]
    public void BitTimePickerShouldNotOpenWhenDisabled()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-tpc-wrp").Click();

        Assert.IsFalse(isOpen);
    }

    #endregion



    #region events

    [TestMethod]
    public void BitTimePickerShouldRaiseOnSelectTimeOnEveryChange()
    {
        TimeSpan? value = new TimeSpan(10, 30, 0);
        TimeSpan? selected = null;
        var selectCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnSelectTime, (TimeSpan? t) => { selected = t; selectCount++; });
        });

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(1, selectCount);
        Assert.AreEqual(new TimeSpan(11, 30, 0), selected);
    }

    #endregion



    #region starting value

    [TestMethod]
    public void BitTimePickerShouldStepFromTheStartingValueWhenEmpty()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, new TimeSpan(9, 30, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // Empty until something is picked: the starting value is where the first change lands, not a value.
        Assert.IsNull(component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.IsNull(component.FindAll(".bit-tpc-tin")[0].GetAttribute("value"));

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotUseTheStartingValueOnAPickerWithAValue()
    {
        TimeSpan? value = new TimeSpan(1, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, new TimeSpan(9, 30, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(1, 1, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldTypeIntoAnEmptyPickerOverTheStartingValue()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, new TimeSpan(9, 30, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].Input("14");

        Assert.AreEqual(new TimeSpan(14, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNormalizeTheStartingValue()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, TimeSpan.FromHours(-2));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find("button[title='Increase minute']").Click(new MouseEventArgs());

        Assert.AreEqual(new TimeSpan(22, 1, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldMoveTheStartingValueAcrossTheMeridiem()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, new TimeSpan(9, 30, 0));
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-bpm").Click();

        Assert.AreEqual(new TimeSpan(21, 30, 0), value);
    }

    #endregion



    #region keyboard on the time inputs

    [TestMethod]
    public void BitTimePickerShouldJumpToTheEndsOfATimeInputWithHomeAndEnd()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[1].KeyDown("End");
        Assert.AreEqual(new TimeSpan(10, 59, 0), value);

        component.FindAll(".bit-tpc-tin")[1].KeyDown("Home");
        Assert.AreEqual(new TimeSpan(10, 0, 0), value);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("End");
        Assert.AreEqual(new TimeSpan(23, 0, 0), value);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("Home");
        Assert.AreEqual(new TimeSpan(0, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldKeepHomeAndEndInsideTheHalfOfTheDay()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(14, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].KeyDown("End");
        Assert.AreEqual(new TimeSpan(23, 30, 0), value);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("Home");
        Assert.AreEqual(new TimeSpan(12, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldSkipDisallowedValuesWithHomeAndEnd()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AllowedMinutes, m => m is >= 10 and <= 50);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[1].KeyDown("End");
        Assert.AreEqual(new TimeSpan(10, 50, 0), value);

        component.FindAll(".bit-tpc-tin")[1].KeyDown("Home");
        Assert.AreEqual(new TimeSpan(10, 10, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldStepATimeInputWithThePageKeys()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 2);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // Five steps at a time, wrapping around the clock face like every other move of the picker.
        component.FindAll(".bit-tpc-tin")[0].KeyDown("PageUp");
        Assert.AreEqual(new TimeSpan(20, 30, 0), value);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("PageDown");
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        component.FindAll(".bit-tpc-tin")[1].KeyDown("PageUp");
        Assert.AreEqual(new TimeSpan(10, 45, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldStepATimeInputWithTheArrowKeysByItsStep()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(22, 45, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[1].KeyDown("ArrowUp");
        Assert.AreEqual(new TimeSpan(22, 0, 0), value);

        component.FindAll(".bit-tpc-tin")[1].KeyDown("ArrowDown");
        Assert.AreEqual(new TimeSpan(22, 45, 0), value);

        // The spin buttons wrap around the end of the clock face, and so do the arrows.
        component.FindAll(".bit-tpc-tin")[0].KeyDown("ArrowUp");
        component.FindAll(".bit-tpc-tin")[0].KeyDown("ArrowUp");
        Assert.AreEqual(new TimeSpan(0, 45, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldCarryTheHourAcrossNoonWithTheArrowKeysInTwelveHourFormat()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(11, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // 11 AM is followed by noon, not by the midnight the 12 of the clock face would read as in the morning.
        component.FindAll(".bit-tpc-tin")[0].KeyDown("ArrowUp");
        Assert.AreEqual(new TimeSpan(12, 0, 0), value);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("ArrowDown");
        Assert.AreEqual(new TimeSpan(11, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldCloseWithAltArrowUpFromATimeInputWithoutStepping()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);
        var isOpen = false;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-wrp").Click();
        Assert.IsTrue(isOpen);

        component.FindAll(".bit-tpc-tin")[0].KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });
        Assert.IsTrue(isOpen);
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        component.FindAll(".bit-tpc-tin")[0].KeyDown(new KeyboardEventArgs { Key = "ArrowUp", AltKey = true });
        Assert.IsFalse(isOpen);
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotChangeATimeInputWithTheArrowKeysWhenReadOnly()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-tpc-tin")[0].KeyDown("ArrowUp");
        component.FindAll(".bit-tpc-tin")[1].KeyDown("ArrowDown");

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheSpinButtonsOutOfTheTabOrder()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
        });

        var spinButtons = component.FindAll(".bit-tpc-tbt:not(.bit-tpc-bam):not(.bit-tpc-bpm)");

        Assert.AreEqual(6, spinButtons.Count);
        Assert.IsTrue(spinButtons.All(b => b.GetAttribute("tabindex") == "-1"));

        // The AM/PM buttons are the only pointer-free way to see which half is picked, so they stay reachable.
        Assert.IsNull(component.Find(".bit-tpc-bam").GetAttribute("tabindex"));
        Assert.IsNull(component.Find(".bit-tpc-bpm").GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow("14:30", 14, 30),
        DataRow("2:30 PM", 14, 30),
        DataRow(" 09:05 ", 9, 5)
    ]
    public async Task BitTimePickerShouldTakeAPastedTime(string text, int hour, int minute)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await component.InvokeAsync(() => component.Instance._OnPaste(text));

        Assert.AreEqual(new TimeSpan(hour, minute, 0), value);
    }

    [TestMethod]
    public async Task BitTimePickerShouldSnapAPastedTimeOntoTheConstraints()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // Seconds a picker does not show are dropped, and the minute lands on the step like a typed one does.
        await component.InvokeAsync(() => component.Instance._OnPaste("10:14:59"));
        Assert.AreEqual(new TimeSpan(10, 15, 0), value);

        await component.InvokeAsync(() => component.Instance._OnPaste("19:00"));
        Assert.AreEqual(new TimeSpan(17, 0, 0), value);
    }

    [TestMethod]
    public async Task BitTimePickerShouldIgnoreAPasteThatIsNoTimeOrOnAReadOnlyPicker()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await component.InvokeAsync(() => component.Instance._OnPaste("tomorrow"));
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        await component.InvokeAsync(() => component.Instance._OnPaste("14:30"));
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldCloseWithEnterFromATimeInput()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;
        var closeCount = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnClose, () => closeCount++);
        });

        component.Find(".bit-tpc-wrp").Click();
        Assert.IsTrue(isOpen);

        component.FindAll(".bit-tpc-tin")[0].KeyDown("Enter");

        Assert.IsFalse(isOpen);
        Assert.AreEqual(1, closeCount);
    }

    [TestMethod]
    public void BitTimePickerShouldNotChangeATimeInputWithTheKeyboardWhenReadOnly()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);
        var isOpen = false;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-wrp").Click();
        Assert.IsTrue(isOpen);

        component.FindAll(".bit-tpc-tin")[1].KeyDown("End");
        component.FindAll(".bit-tpc-tin")[1].KeyDown("Home");
        component.FindAll(".bit-tpc-tin")[1].KeyDown("PageUp");

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        // A picker that only shows its value can still be closed from its inputs.
        component.FindAll(".bit-tpc-tin")[0].KeyDown("Enter");
        Assert.IsFalse(isOpen);
    }

    #endregion



    #region color, size & rtl

    [TestMethod,
        DataRow(BitColor.Primary, "bit-tpc-pri"),
        DataRow(BitColor.Secondary, "bit-tpc-sec"),
        DataRow(BitColor.Success, "bit-tpc-suc"),
        DataRow(BitColor.Error, "bit-tpc-err"),
        DataRow(BitColor.TertiaryBorder, "bit-tpc-tbr")
    ]
    public void BitTimePickerShouldApplyTheColorClassToTheRootAndTheCallout(BitColor color, string cssClass)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains(cssClass));
        Assert.IsTrue(component.Find(".bit-tpc-cal").ClassList.Contains(cssClass));
    }

    [TestMethod]
    public void BitTimePickerShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitTimePicker>();

        // An unset Color or Size publishes nothing - on the root or on the callout rendered outside it - so the public
        // --bit-TimePicker-* variables restyle the default (the primary, medium TimePicker) while an explicit value,
        // which does publish its class, wins over them.
        var published = new[]
        {
            "bit-tpc-pri", "bit-tpc-sec", "bit-tpc-ter", "bit-tpc-inf", "bit-tpc-suc", "bit-tpc-wrn", "bit-tpc-swr", "bit-tpc-err",
            "bit-tpc-pbg", "bit-tpc-sbg", "bit-tpc-tbg", "bit-tpc-pfg", "bit-tpc-sfg", "bit-tpc-tfg", "bit-tpc-pbr", "bit-tpc-sbr", "bit-tpc-tbr",
            "bit-tpc-sm", "bit-tpc-md", "bit-tpc-lg",
        };

        foreach (var element in new[] { component.Find(".bit-tpc"), component.Find(".bit-tpc-cal") })
        {
            foreach (var cssClass in published)
            {
                Assert.IsFalse(element.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
            }
        }

        // The callout's class list is joined from parts, so an unset one must leave no empty entry behind.
        Assert.IsFalse(component.Find(".bit-tpc-cal").GetAttribute("class")!.Contains("  "), "An unset parameter left a gap in the callout's class list.");
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-tpc-sm"),
        DataRow(BitSize.Medium, "bit-tpc-md"),
        DataRow(BitSize.Large, "bit-tpc-lg")
    ]
    public void BitTimePickerShouldApplyTheSizeClassToTheRootAndTheCallout(BitSize size, string cssClass)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains(cssClass));
        Assert.IsTrue(component.Find(".bit-tpc-cal").ClassList.Contains(cssClass));
    }

    [TestMethod]
    public void BitTimePickerShouldRenderNoSizeClassByDefault()
    {
        var component = RenderComponent<BitTimePicker>();

        var classes = component.Find(".bit-tpc").ClassList;

        Assert.IsFalse(classes.Contains("bit-tpc-sm"));
        Assert.IsFalse(classes.Contains("bit-tpc-md"));
        Assert.IsFalse(classes.Contains("bit-tpc-lg"));
    }

    [TestMethod]
    public void BitTimePickerShouldFollowTheDirectionOfTheCulture()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("fa-IR"));
        });

        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-rtl"));
        Assert.IsTrue(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-rtl"));
    }

    [TestMethod]
    public void BitTimePickerShouldNotFollowTheCultureOverAnExplicitDirection()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Ltr);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("fa-IR"));
        });

        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-rtl"));
        Assert.IsFalse(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-rtl"));
    }

    [TestMethod]
    public void BitTimePickerShouldNotTurnTheStandaloneCalloutIntoASheet()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Standalone, true);
        });

        Assert.IsFalse(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-res"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Standalone, false);
        });

        Assert.IsTrue(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-res"));
    }

    #endregion



    #region accessibility & templates

    [TestMethod]
    public void BitTimePickerShouldAnnounceTheCalloutAsAModalDialog()
    {
        var component = RenderComponent<BitTimePicker>();

        var callout = component.Find(".bit-tpc-cac");

        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual("true", callout.GetAttribute("aria-modal"));
    }

    [TestMethod]
    public void BitTimePickerShouldNotAnnounceAStandaloneCalloutAsADialog()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        var callout = component.Find(".bit-tpc-cac");

        // Standalone the picker is part of the page, where announcing a dialog would announce one the user
        // can never leave - but it is still a group of controls the label names.
        Assert.AreEqual("group", callout.GetAttribute("role"));
        Assert.IsFalse(callout.HasAttribute("aria-modal"));
    }

    [TestMethod]
    public void BitTimePickerShouldHandItsCalloutTheTabOrderAndTheFocusLeavingIt()
    {
        var component = RenderComponent<BitTimePicker>();

        component.Find(".bit-tpc-wrp").Click();

        // The callout is relocated to the end of the document while it is open, so the tab order of the page
        // does not run through it: the JS side holds the tab order inside it and dismisses it once the focus has
        // moved on from both the field and it - which only works if the toggle is asked to.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(true, toggle.Arguments[28]); // trapFocus
        Assert.AreEqual(true, toggle.Arguments[29]); // dismissOnFocusLeave
    }

    [TestMethod]
    public void BitTimePickerShouldNotTrapTheFocusInAStandaloneCallout()
    {
        RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        // Standalone there is no dialog and no overlay, so the focus is free to leave the way it leaves any
        // other part of the page: the callout is never toggled, and nothing is trapped.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Callouts.toggle"));
    }

    [TestMethod]
    public void BitTimePickerShouldPointTheLabelOfAStandalonePickerAtTheHourInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Label, "my label");
        });

        var label = component.Find(".bit-tpc-lbl");
        var hourInput = component.FindAll(".bit-tpc-tin")[0];

        Assert.AreEqual(hourInput.GetAttribute("id"), label.GetAttribute("for"));
    }

    [TestMethod]
    public void BitTimePickerShouldAnnounceTheSelectedTimeInALiveRegion()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
        });

        var live = component.Find("div.bit-tpc-vhd[aria-live]");

        Assert.AreEqual("polite", live.GetAttribute("aria-live"));
        Assert.AreEqual("10:30", live.TextContent.Trim());

        // It sits on the root, not inside the callout: a region that is hidden while the callout is
        // closed - and moved to the end of the document while it is open - announces nothing.
        Assert.AreEqual(0, component.FindAll(".bit-tpc-cal [aria-live]").Count);
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheCalloutHeaderAndFooterTemplates()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutHeaderTemplate, builder => builder.AddMarkupContent(0, "<span>the header</span>"));
            parameters.Add(p => p.CalloutFooterTemplate, builder => builder.AddMarkupContent(0, "<span>the footer</span>"));
        });

        Assert.AreEqual("the header", component.Find(".bit-tpc-chd").TextContent.Trim());
        Assert.AreEqual("the footer", component.Find(".bit-tpc-cft").TextContent.Trim());
    }

    [TestMethod]
    public void BitTimePickerShouldRenderNoCalloutHeaderOrFooterWithoutTheTemplates()
    {
        var component = RenderComponent<BitTimePicker>();

        Assert.AreEqual(0, component.FindAll(".bit-tpc-chd").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tpc-cft").Count);
    }

    #endregion



    #region description, error & public css variables

    [TestMethod]
    public void BitTimePickerShouldRenderTheDescriptionAndDescribeTheInputWithIt()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Description, "On the quarter hour.");
        });

        var description = component.Find(".bit-tpc-des");
        var input = component.Find(".bit-tpc-inp");

        Assert.AreEqual("On the quarter hour.", description.TextContent.Trim());
        Assert.AreEqual(description.Id, input.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheDescriptionTemplate()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.DescriptionTemplate, builder => builder.AddMarkupContent(0, "<b>hint</b>"));
        });

        component.Find(".bit-tpc-des").InnerHtml.MarkupMatches("<b>hint</b>");
    }

    [TestMethod]
    public void BitTimePickerShouldNotRenderADescriptionElementWithoutADescription()
    {
        var component = RenderComponent<BitTimePicker>();

        Assert.AreEqual(0, component.FindAll(".bit-tpc-des").Count);
        Assert.IsNull(component.Find(".bit-tpc-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTimePickerShouldMarkItselfInvalidForAnErrorMessage()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "That slot is taken.");
        });

        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
        Assert.AreEqual("That slot is taken.", component.Find(".bit-tpc-erm").TextContent.Trim());
        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheErrorMessageTemplate()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageTemplate, builder => builder.AddMarkupContent(0, "<b>nope</b>"));
        });

        component.Find(".bit-tpc-erm").InnerHtml.MarkupMatches("<b>nope</b>");
        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));

        // A template is free to render anything at all, so the region says the value was rejected rather than
        // falling back to the time, which would leave the picker sounding accepted.
        Assert.AreEqual("Invalid input", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-tpc-erm").Id, component.Find(".bit-tpc-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTimePickerErrorMessageAriaLabelShouldSpeakForTheTemplate()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.ErrorMessageAriaLabel, "این ساعت رزرو شده است");
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, builder => builder.AddMarkupContent(0, "<i class=\"warning-icon\"></i>"));
        });

        var label = component.Find($"#{component.Find(".bit-tpc-inp").GetAttribute("aria-describedby")}");

        Assert.AreEqual("این ساعت رزرو شده است", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
        Assert.AreEqual("این ساعت رزرو شده است", label.TextContent);
        Assert.IsTrue(label.ClassList.Contains("bit-tpc-vhd"));

        // Once the template goes, the plain text is on screen, and it is its own accessible text.
        component.Render(parameters => parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment?)null));

        Assert.AreEqual("the plain text", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-tpc-erm").Id, component.Find(".bit-tpc-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod, DataRow(""), DataRow("  ")]
    public void BitTimePickerBlankErrorMessageAriaLabelShouldFallBackToTheDefault(string label)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, label);
            parameters.Add(p => p.ErrorMessageTemplate, builder => builder.AddMarkupContent(0, "<b>nope</b>"));
        });

        Assert.AreEqual("Invalid input", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-tpc-erm").Id, component.Find(".bit-tpc-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTimePickerInvalidShouldOnlyBeAnnouncedWithAnErrorMessageAriaLabel()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.Invalid, true);
        });

        // The flag on its own has nothing to say, so the region keeps saying what the picker holds.
        Assert.AreEqual("10:30", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
        Assert.IsFalse(component.Find(".bit-tpc-inp").HasAttribute("aria-describedby"));

        component.Render(parameters => parameters.Add(p => p.ErrorMessageAriaLabel, "ساعت نامعتبر"));

        Assert.AreEqual("ساعت نامعتبر", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
        Assert.AreEqual("ساعت نامعتبر", component.Find($"#{component.Find(".bit-tpc-inp").GetAttribute("aria-describedby")}").TextContent);
    }

    [TestMethod]
    public void BitTimePickerShouldMarkItselfInvalidForTheInvalidParameter()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-invalid"));
        // Invalid on its own says the value is wrong without saying what is wrong with it.
        Assert.AreEqual(0, component.FindAll(".bit-tpc-erm").Count);
    }

    [TestMethod]
    public void BitTimePickerShouldNotMarkItselfInvalidByDefault()
    {
        var component = RenderComponent<BitTimePicker>();

        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
        Assert.IsNull(component.Find(".bit-tpc-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTimePickerShouldDescribeTheInputWithTheErrorTheDescriptionAndTheAriaDescription()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "wrong");
            parameters.Add(p => p.Description, "hint");
            parameters.Add(p => p.AriaDescription, "for a screen reader");
        });

        var describedBy = component.Find(".bit-tpc-inp").GetAttribute("aria-describedby");
        var errorId = component.Find(".bit-tpc-erm").Id;
        var descriptionId = component.Find(".bit-tpc-des").Id;
        var ariaDescriptionId = component.Find("span.bit-tpc-vhd").Id;

        // In reading order: what is wrong first, then the visible hint, then the invisible one.
        Assert.AreEqual($"{errorId} {descriptionId} {ariaDescriptionId}", describedBy);
        Assert.AreEqual("for a screen reader", component.Find("span.bit-tpc-vhd").TextContent);
    }

    [TestMethod]
    public void BitTimePickerShouldAnnounceTheErrorMessageInsteadOfTheTimeInTheLiveRegion()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
        });

        var live = component.Find("div.bit-tpc-vhd[aria-live]");

        Assert.AreEqual("10:30", live.TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "That slot is taken.");
        });

        // What is wrong with the value wins over what the value is.
        Assert.AreEqual("That slot is taken.", component.Find("div.bit-tpc-vhd[aria-live]").TextContent.Trim());
    }

    [TestMethod]
    public void BitTimePickerStandaloneShouldDescribeTheHourInputInsteadOfTheHiddenOne()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Description, "hint");
            parameters.Add(p => p.Invalid, true);
        });

        var hourInput = component.Find(".bit-tpc-tin");

        Assert.AreEqual(component.Find(".bit-tpc-des").Id, hourInput.GetAttribute("aria-describedby"));
        Assert.AreEqual("true", hourInput.GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTimePickerCalloutAndOverlayShouldCarryOnlyTheirOwnStyleWhileTheRootKeepsTheWholeStyle()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "margin:1rem;--bit-TimePicker-color:teal;");
            parameters.Add(p => p.Styles, new BitTimePickerClassStyles
            {
                Root = "--bit-TimePicker-radius:2rem;",
                Callout = "--bit-TimePicker-color:tomato;"
            });
        });

        // Nothing of the root's style is written onto the popup any more: Callouts.ts carries it into the chain
        // the callout and the overlay are relocated into, so they hold exactly what the component composes.
        Assert.AreEqual("--bit-TimePicker-color:tomato;", component.Find(".bit-tpc-cal").GetAttribute("style"));
        Assert.AreEqual("display:none;", component.Find(".bit-tpc-ovl").GetAttribute("style"));

        // ... and the root keeps everything it was given.
        var root = component.Find(".bit-tpc").GetAttribute("style");
        Assert.IsNotNull(root);
        StringAssert.Contains(root, "margin:1rem");
        StringAssert.Contains(root, "--bit-TimePicker-color:teal");
        StringAssert.Contains(root, "--bit-TimePicker-radius:2rem");
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheCalloutInsideItsRootAndNameNoRootWhenItTogglesIt()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "--bit-TimePicker-color:teal;");
        });

        component.Find(".bit-tpc-wrp").Click();

        // The callout and the overlay are rendered inside the root, so the root is one of the ancestors whose
        // copies Callouts.ts relocates them into, and the public variables of the instance reach them from there.
        // No root is named for a second copy of it.
        Assert.IsNotNull(component.Find(".bit-tpc").QuerySelector(".bit-tpc-cal"));
        Assert.IsNotNull(component.Find(".bit-tpc").QuerySelector(".bit-tpc-ovl"));

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(string.Empty, toggle.Arguments[^2]);
    }

    #endregion

    #region input clear button

    [TestMethod]
    public void BitTimePickerShouldNotRenderTheInputClearButtonWithoutAValue()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowInputClearButton, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-tpc-clr").Count);
    }

    [TestMethod]
    public void BitTimePickerShouldClearTheValueFromTheInputClearButton()
    {
        var cleared = false;
        TimeSpan? value = new TimeSpan(14, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowInputClearButton, true);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnClear, () => cleared = true);
        });

        component.Find(".bit-tpc-clr").Click();

        Assert.IsTrue(cleared);
        Assert.IsNull(value);
        Assert.AreEqual(0, component.FindAll(".bit-tpc-clr").Count);
    }

    [TestMethod,
        DataRow(true, false, true),
        DataRow(false, true, true),
        DataRow(false, false, false)
    ]
    public void BitTimePickerShouldNotRenderTheInputClearButtonWhenItCannotBeUsed(bool readOnly, bool standalone, bool isEnabled)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ShowInputClearButton, true);
            parameters.Add(p => p.Value, new TimeSpan(14, 30, 0));
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.Standalone, standalone);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        Assert.AreEqual(0, component.FindAll(".bit-tpc-clr").Count);
    }

    [TestMethod]
    public void BitTimePickerShouldKeepWhatIsTypedUntilTheValueMoves()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.NoValidate, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, new TimeSpan(9, 30, 0));
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        component.AssertBoundToTheBrowsersText(Renderer, "bit-tpc-inp");

        var firstText = component.Find(".bit-tpc-inp").GetAttribute("value");

        // NoValidate leaves the value alone on a text that does not parse, and the field goes on showing that text
        // rather than the value's: the input is bound, so the text of the value would be written over the keys typed.
        component.Find(".bit-tpc-inp").Input("not a time");

        Assert.AreEqual(new TimeSpan(9, 30, 0), component.Instance.Value);
        Assert.AreEqual("not a time", component.Find(".bit-tpc-inp").GetAttribute("value"));

        // A text that parses moves the value.
        component.Find(".bit-tpc-inp").Input("2:15 PM");

        Assert.AreEqual(new TimeSpan(14, 15, 0), component.Instance.Value);

        // A value set from outside takes the field back.
        component.Render(parameters => parameters.Add(p => p.Value, new TimeSpan(14, 45, 0)));

        var secondText = component.Find(".bit-tpc-inp").GetAttribute("value");
        Assert.AreNotEqual("not a time", secondText);
        Assert.AreNotEqual(firstText, secondText);
    }

    [TestMethod]
    public void BitTimePickerShouldClearTheTextItRefusedFromTheInputClearButton()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.ShowInputClearButton, true);
            parameters.Add(p => p.InvalidErrorMessage, "not a time");
        });

        component.Find(".bit-tpc-inp").Input("nonsense");

        // Text the picker refused produces no value, so the button has to go by the text on the field.
        Assert.IsNull(component.Instance.TestModel.Time);
        Assert.AreEqual("nonsense", component.Find(".bit-tpc-inp").GetAttribute("value"));

        component.Find(".bit-tpc-clr").Click();

        Assert.IsTrue(string.IsNullOrEmpty(component.Find(".bit-tpc-inp").GetAttribute("value")));
        Assert.AreEqual(0, component.FindAll(".bit-tpc-clr").Count);

        // The message the rejected text produced goes with it; the field is empty now, not unreadable.
        Assert.IsFalse(component.Find(".validation-message").TextContent.Contains("not a time"));
    }

    #endregion

    #region meridiem keys

    [TestMethod,
        DataRow("p", 14),
        DataRow("P", 14),
        DataRow("a", 2)
    ]
    public void BitTimePickerShouldSetTheHalfOfTheDayFromTheKeyboard(string key, int expectedHour)
    {
        TimeSpan? value = new TimeSpan(2, 15, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-tin").KeyDown(new KeyboardEventArgs { Key = key });

        Assert.AreEqual(new TimeSpan(expectedHour, 15, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldIgnoreTheMeridiemKeysInTheTwentyFourHourFormat()
    {
        TimeSpan? value = new TimeSpan(2, 15, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwentyFourHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-tin").KeyDown(new KeyboardEventArgs { Key = "p" });

        Assert.AreEqual(new TimeSpan(2, 15, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotSetTheHalfOfTheDayWhileReadOnly()
    {
        TimeSpan? value = new TimeSpan(2, 15, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-tin").KeyDown(new KeyboardEventArgs { Key = "p" });

        Assert.AreEqual(new TimeSpan(2, 15, 0), value);
    }

    #endregion

    #region validation

    [TestMethod]
    public void BitTimePickerValidationShouldFlagAMissingRequiredValue()
    {
        var component = RenderComponent<BitTimePickerValidationTest>();

        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));

        component.Find("form").Submit();

        Assert.AreEqual(0, component.Instance.ValidCount);
        Assert.AreEqual(1, component.Instance.InvalidCount);
        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTimePickerValidationShouldPassOnceAValueIsSet()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitTimePickerTestModel { Time = new TimeSpan(9, 0, 0) });
        });

        component.Find("form").Submit();

        Assert.AreEqual(1, component.Instance.ValidCount);
        Assert.AreEqual(0, component.Instance.InvalidCount);
        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void BitTimePickerShouldUseTheCustomInvalidErrorMessage()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.InvalidErrorMessage, "nope");
        });

        component.Find(".bit-tpc-inp").Input("not a time");

        StringAssert.Contains(component.Find(".validation-message").TextContent, "nope");
    }

    [TestMethod]
    public void BitTimePickerShouldUseTheOutOfRangeErrorMessage()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.InvalidErrorMessage, "not a time");
            parameters.Add(p => p.OutOfRangeErrorMessage, "too late");
        });

        component.Find(".bit-tpc-inp").Input("19:00");

        StringAssert.Contains(component.Find(".validation-message").TextContent, "too late");
    }

    [TestMethod]
    public void BitTimePickerShouldUseTheDisallowedTimeErrorMessage()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.AllowedMinutes, m => m % 15 == 0);
            parameters.Add(p => p.InvalidErrorMessage, "not a time");
            parameters.Add(p => p.DisallowedTimeErrorMessage, "quarter hours only");
        });

        component.Find(".bit-tpc-inp").Input("10:20");

        StringAssert.Contains(component.Find(".validation-message").TextContent, "quarter hours only");
    }

    [TestMethod]
    public void BitTimePickerShouldFallBackToTheDefaultErrorMessages()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
        });

        component.Find(".bit-tpc-inp").Input("19:00");

        StringAssert.Contains(component.Find(".validation-message").TextContent, "out of the allowed range");
    }

    [TestMethod]
    public void BitTimePickerShouldRejectAnOutOfRangeTypedTimeInsideAForm()
    {
        var component = RenderComponent<BitTimePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.MinTime, new TimeSpan(8, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Add(p => p.InvalidErrorMessage, "out of range");
        });

        component.Find(".bit-tpc-inp").Input("19:00");

        Assert.IsNull(component.Instance.TestModel.Time);
        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));

        component.Find(".bit-tpc-inp").Input("09:00");

        Assert.AreEqual(new TimeSpan(9, 0, 0), component.Instance.TestModel.Time);
        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
    }

    #endregion

    #region standalone naming

    [TestMethod]
    public void BitTimePickerShouldNameAStandaloneGroupByItsLabel()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Label, "Meeting time");
            parameters.Add(p => p.CalloutAriaLabel, "Clock");
        });

        var group = component.Find(".bit-tpc-cac");
        var labelId = component.Find(".bit-tpc-lbl").Id;

        // The hour input's own aria-label outranks the label pointing at it, so the group is where the
        // visible name of the field is announced from.
        Assert.AreEqual(labelId, group.GetAttribute("aria-labelledby"));
        Assert.IsFalse(group.HasAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTimePickerShouldFallBackToTheCalloutAriaLabelWithoutALabel()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.CalloutAriaLabel, "Clock");
        });

        var group = component.Find(".bit-tpc-cac");

        Assert.AreEqual("Clock", group.GetAttribute("aria-label"));
        Assert.IsFalse(group.HasAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitTimePickerStandaloneShouldKeepItsValueCarrierOutOfTheAccessibilityTree()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.AriaLabel, "Meeting time");
            parameters.Add(p => p.CalloutAriaLabel, "Clock");
        });

        var hidden = component.Find("input.bit-input-hidden");

        // The carrier is unreachable and the time inputs hold the value, so it is hidden from assistive technologies
        // rather than left there as an unnamed text box (axe: label); the AriaLabel names the group of the time
        // inputs instead, ahead of the CalloutAriaLabel.
        Assert.AreEqual("true", hidden.GetAttribute("aria-hidden"));
        Assert.IsFalse(hidden.HasAttribute("aria-label"));
        Assert.AreEqual("Meeting time", component.Find(".bit-tpc-cac").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheCalloutAriaLabelOnAFloatingDialog()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Label, "Meeting time");
            parameters.Add(p => p.CalloutAriaLabel, "Clock");
        });

        var dialog = component.Find(".bit-tpc-cac");

        Assert.AreEqual("Clock", dialog.GetAttribute("aria-label"));
        Assert.IsFalse(dialog.HasAttribute("aria-labelledby"));
    }

    #endregion

    #region prefix & suffix

    [TestMethod]
    public void BitTimePickerShouldRenderPrefixAndSuffixAndDescribeTheFieldWithThem()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Prefix, "Starts at");
            parameters.Add(p => p.Suffix, "UTC");
            parameters.Add(p => p.Styles, new() { Prefix = "color: red;" });
            parameters.Add(p => p.Classes, new() { SuffixContainer = "my-suffix" });
        });

        var prefix = component.Find(".bit-tpc-pre");
        var suffix = component.Find(".bit-tpc-suf");

        Assert.AreEqual("Starts at", prefix.TextContent.Trim());
        Assert.AreEqual("UTC", suffix.TextContent.Trim());
        Assert.AreEqual("color: red;", prefix.QuerySelector("span")!.GetAttribute("style"));
        Assert.IsTrue(suffix.ClassList.Contains("my-suffix"));

        // Both sit inside the framed part of the field, around the input.
        Assert.IsNotNull(component.Find(".bit-tpc-icn > .bit-tpc-pre"));
        Assert.IsNotNull(component.Find(".bit-tpc-icn > .bit-tpc-suf"));

        // A zone beside the time is context a sighted user reads along with it.
        var describedBy = component.Find(".bit-tpc-inp").GetAttribute("aria-describedby");
        Assert.AreEqual($"{prefix.Id} {suffix.Id}", describedBy);
    }

    [TestMethod]
    public void BitTimePickerShouldRenderPrefixAndSuffixTemplates()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Prefix, "ignored");
            parameters.Add(p => p.PrefixTemplate, b => b.AddMarkupContent(0, "<b class=\"pfx\">P</b>"));
            parameters.Add(p => p.SuffixTemplate, b => b.AddMarkupContent(0, "<b class=\"sfx\">S</b>"));
        });

        Assert.AreEqual(0, component.FindAll(".bit-tpc-pre").Count);
        Assert.IsNotNull(component.Find(".bit-tpc-icn > .pfx"));
        Assert.IsNotNull(component.Find(".bit-tpc-icn > .sfx"));

        // A template is arbitrary markup, left to its author to label.
        Assert.IsFalse(component.Find(".bit-tpc-inp").HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTimePickerShouldNotRenderPrefixAndSuffixWhenStandalone()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Prefix, "Starts at");
            parameters.Add(p => p.Suffix, "UTC");
        });

        Assert.AreEqual(0, component.FindAll(".bit-tpc-pre").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tpc-suf").Count);
        Assert.IsFalse(component.FindAll(".bit-tpc-tin")[0].HasAttribute("aria-describedby"));
    }

    #endregion

    #region now, time zone & auto close

    [TestMethod]
    public void BitTimePickerShouldTakeTheNowButtonTimeFromTheNowParameter()
    {
        TimeSpan? value = null;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.Now, new TimeSpan(10, 15, 42));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tpc-abn").Click();

        // The seconds are dropped on a picker that does not show them.
        Assert.AreEqual(new TimeSpan(10, 15, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldBoundTheFutureByTheNowParameter()
    {
        TimeSpan? value = new TimeSpan(7, 0, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DisableFuture, true);
            parameters.Add(p => p.Now, new TimeSpan(8, 30, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // A typed hour past now snaps back to the last one that is not in the future.
        component.FindAll(".bit-tpc-tin")[0].Input("10");

        Assert.AreEqual(new TimeSpan(8, 0, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldReadTheClockInItsTimeZone()
    {
        TimeSpan? value = null;

        var zone = TimeZoneInfo.CreateCustomTimeZone("bit-test-plus-7", TimeSpan.FromHours(7), "+7", "+7");

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.TimeZone, zone);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var expected = DateTime.UtcNow.AddHours(7).TimeOfDay;

        component.Find(".bit-tpc-abn").Click();

        Assert.IsNotNull(value);

        var difference = Math.Abs((value.Value - new TimeSpan(expected.Hours, expected.Minutes, 0)).TotalMinutes);
        Assert.IsTrue(difference <= 1 || difference >= 24 * 60 - 1, $"{value} is not the time of day in the zone ({expected}).");
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitTimePickerShouldCloseAfterTheNowButtonOnlyWithAutoClose(bool autoClose)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = true;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, autoClose);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.Now, new TimeSpan(10, 0, 0));
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-tpc-abn").Click();

        Assert.AreEqual(autoClose is false, isOpen);
    }

    [TestMethod]
    public void BitTimePickerShouldStayOpenWhileSpinningWithAutoClose()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = true;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoClose, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.FindAll(".bit-tpc-tbt")[0].Click(new MouseEventArgs { Detail = 0 });

        Assert.IsTrue(isOpen);
    }

    #endregion

    #region mouse wheel

    private static WheelEventArgs ShiftWheel(double deltaY) => new() { ShiftKey = true, DeltaY = deltaY };

    [TestMethod]
    public void BitTimePickerShouldSpinAFocusedTimeInputWithShiftWheel()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var minuteInput = component.FindAll(".bit-tpc-tin")[1];
        minuteInput.Focus();
        component.FindAll(".bit-tpc-tin")[0].AssertDoesNotHear("onwheel");
        component.FindAll(".bit-tpc-tin")[1].TriggerEvent("onwheel", ShiftWheel(-100));

        Assert.AreEqual(new TimeSpan(10, 45, 0), value);

        component.FindAll(".bit-tpc-tin")[1].TriggerEvent("onwheel", ShiftWheel(100));

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldIgnoreTheWheelWithoutShiftOrFocus()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var hourInput = component.FindAll(".bit-tpc-tin")[0];

        // Hovered only: scrolling the page past it must not change the time, nor reach .NET at all.
        hourInput.AssertDoesNotHear("onwheel");

        // Focused, but a plain wheel is the page's to scroll with.
        hourInput.Focus();
        component.FindAll(".bit-tpc-tin")[0].TriggerEvent("onwheel", new WheelEventArgs { DeltaY = -100 });
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);

        // Focus that has moved on takes the wheel with it.
        component.FindAll(".bit-tpc-tin")[0].Blur();
        component.FindAll(".bit-tpc-tin")[0].AssertDoesNotHear("onwheel");
        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldInvertTheWheel()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.InvertMouseWheel, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var hourInput = component.FindAll(".bit-tpc-tin")[0];
        hourInput.Focus();
        component.FindAll(".bit-tpc-tin")[0].TriggerEvent("onwheel", ShiftWheel(-100));

        Assert.AreEqual(new TimeSpan(9, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldNotSpinWithTheWheelWhenDisabledByNoMouseWheel()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        TimeSpan? value = new TimeSpan(10, 30, 0);

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.NoMouseWheel, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var hourInput = component.FindAll(".bit-tpc-tin")[0];

        // The script cancels the browser's own Shift+wheel scrolling only while the input takes the wheel.
        Assert.IsFalse(hourInput.HasAttribute("data-bit-wheel"));

        hourInput.Focus();
        component.FindAll(".bit-tpc-tin")[0].AssertDoesNotHear("onwheel");

        Assert.AreEqual(new TimeSpan(10, 30, 0), value);
    }

    [TestMethod]
    public void BitTimePickerShouldMarkTheTimeInputsThatTakeTheWheel()
    {
        var component = RenderComponent<BitTimePicker>();

        Assert.IsTrue(component.FindAll(".bit-tpc-tin").All(i => i.GetAttribute("data-bit-wheel") == "1"));

        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        Assert.IsTrue(component.FindAll(".bit-tpc-tin").All(i => i.HasAttribute("data-bit-wheel") is false));
    }

    #endregion

    #region auto advance

    private int FocusCalls() => Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

    private static void TypeDigit(IRenderedComponent<BitTimePicker> component, int index, string digit, string value)
    {
        component.FindAll(".bit-tpc-tin")[index].KeyDown(new KeyboardEventArgs { Key = digit });
        component.FindAll(".bit-tpc-tin")[index].Input(value);
    }

    [TestMethod]
    public void BitTimePickerShouldAdvanceAfterTheSecondTypedDigit()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoAdvance, true);
            parameters.Add(p => p.Standalone, true);
        });

        component.FindAll(".bit-tpc-tin")[0].Focus();
        var before = FocusCalls();

        TypeDigit(component, 0, "1", "1");
        Assert.AreEqual(before, FocusCalls(), "A 1 can still become 10 to 19, so the hour keeps the focus.");

        TypeDigit(component, 0, "5", "015");
        Assert.AreEqual(before + 1, FocusCalls());
        Assert.AreEqual(new TimeSpan(15, 0, 0), component.Instance.Value);
    }

    [TestMethod,
        DataRow(BitTimeFormat.TwentyFourHours, "3", true),
        DataRow(BitTimeFormat.TwentyFourHours, "2", false),
        DataRow(BitTimeFormat.TwelveHours, "2", true),
        DataRow(BitTimeFormat.TwelveHours, "1", false)
    ]
    public void BitTimePickerShouldAdvanceAfterAFirstDigitNoSecondCouldExtend(BitTimeFormat format, string digit, bool advances)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoAdvance, true);
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.TimeFormat, format);
        });

        component.FindAll(".bit-tpc-tin")[0].Focus();
        var before = FocusCalls();

        TypeDigit(component, 0, digit, digit);

        Assert.AreEqual(advances ? before + 1 : before, FocusCalls());
    }

    [TestMethod]
    public void BitTimePickerShouldNotAdvanceWithoutAutoAdvanceOrFromTheLastInput()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        component.FindAll(".bit-tpc-tin")[0].Focus();
        var before = FocusCalls();

        TypeDigit(component, 0, "9", "9");
        Assert.AreEqual(before, FocusCalls());

        component.Render(parameters => parameters.Add(p => p.AutoAdvance, true));

        // Without the seconds, the minute is the last input: there is nowhere to advance to.
        component.FindAll(".bit-tpc-tin")[1].Focus();
        before = FocusCalls();

        TypeDigit(component, 1, "7", "7");
        Assert.AreEqual(before, FocusCalls());
    }

    [TestMethod]
    public void BitTimePickerShouldNotAdvanceOnAChangeThatWasNotTyped()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoAdvance, true);
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
        });

        component.FindAll(".bit-tpc-tin")[0].Focus();
        var before = FocusCalls();

        // The arrow keys step a number input natively, which reaches the part as an input event of its own.
        component.FindAll(".bit-tpc-tin")[0].KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        component.FindAll(".bit-tpc-tin")[0].Input("11");

        Assert.AreEqual(before, FocusCalls());
    }

    [TestMethod]
    public void BitTimePickerShouldFocusTheInputBeforeAnInitialIsOpenPlacesTheCallout()
    {
        RenderComponent<BitTimePicker>(parameters =>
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

    #endregion

    #region disabled, read-only & one-way bound

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitTimePickerShouldPairDisabledWithAriaDisabledOnEveryNativeControl(bool disabled)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Disabled, disabled);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.ValueChanged, (TimeSpan? _) => { });
        });

        var controls = component.FindAll(".bit-tpc-inp, .bit-tpc-tin, .bit-tpc-tbt, .bit-tpc-abn");

        // the field input, the three time inputs, six spin buttons, AM/PM and the two actions
        Assert.AreEqual(14, controls.Count);

        foreach (var control in controls)
        {
            Assert.AreEqual(disabled, control.HasAttribute("disabled"), $"{control.ClassName} disabled");
            Assert.AreEqual(disabled ? "true" : null, control.GetAttribute("aria-disabled"), $"{control.ClassName} aria-disabled");
        }

        Assert.AreEqual(disabled, component.Find(".bit-tpc").ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    public void BitTimePickerShouldKeepTheAriaDisabledThePageSplattedWhileEnabled()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-disabled"] = "false", ["data-test"] = "x" });
        });

        var input = component.Find(".bit-tpc-inp");

        Assert.AreEqual("false", input.GetAttribute("aria-disabled"));
        Assert.AreEqual("x", input.GetAttribute("data-test"));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitTimePickerStandaloneShouldPairDisabledWithAriaDisabledOnTheHiddenInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Disabled, true);
        });

        var hidden = component.Find("input.bit-input-hidden");

        Assert.IsTrue(hidden.HasAttribute("disabled"));
        Assert.AreEqual("true", hidden.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitTimePickerShouldMarkAReadOnlyPickerOnTheRootAndTheCallout()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
        });

        // The buttons of the callout carry the disabled attribute to keep them from being pressed, and the class is
        // what takes the look of a switched off picker back off them - on the callout too, which leaves the root.
        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-tpc-rdl"));
        Assert.IsTrue(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-rdl"));
        Assert.IsTrue(component.FindAll(".bit-tpc-tin").All(i => i.HasAttribute("readonly") && i.GetAttribute("aria-readonly") == "true"));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        // A disabled picker is a switched off one, whatever ReadOnly says.
        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-tpc-rdl"));
        Assert.IsFalse(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-rdl"));
    }

    [TestMethod]
    public void BitTimePickerShouldRefuseEveryChangeOfAValueBoundOneWay()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var selectCount = 0;

        // A Value with neither a ValueChanged nor an OnChange dictates the time, so nothing can move it: the
        // controls say so, and the paths that reach the value without a button do nothing either.
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.OnSelectTime, (TimeSpan? _) => selectCount++);
        });

        Assert.IsTrue(component.FindAll(".bit-tpc-tbt, .bit-tpc-abn").All(b => b.HasAttribute("disabled") && b.GetAttribute("aria-disabled") == "true"));

        component.Find("button[title='Increase hour']").Click(new MouseEventArgs());
        component.FindAll(".bit-tpc-tin")[0].KeyDown("ArrowUp");
        component.FindAll(".bit-tpc-tin")[1].Input("45");

        Assert.AreEqual(new TimeSpan(10, 30, 0), component.Instance.Value);
        Assert.AreEqual(0, selectCount);
    }

    #endregion

    #region root attributes, styles & classes

    [TestMethod]
    public void BitTimePickerShouldCarryTheBaseAttributes()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Id, "the-picker");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Name, "meeting");
            parameters.Add(p => p.TabIndex, "3");
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-splat"] = "root" });
        });

        var root = component.Find(".bit-tpc");
        var input = component.Find(".bit-tpc-inp");

        Assert.AreEqual("the-picker", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
        Assert.AreEqual("root", root.GetAttribute("data-splat"));

        // An explicit direction reaches the callout, which is laid out apart from the root while it is open.
        Assert.IsTrue(component.Find(".bit-tpc-cal").ClassList.Contains("bit-tpc-rtl"));
        Assert.AreEqual("rtl", component.Find(".bit-tpc-cal").GetAttribute("dir"));

        Assert.AreEqual("meeting", input.GetAttribute("name"));
        Assert.AreEqual("3", input.GetAttribute("tabindex"));
        Assert.AreEqual(input.Id, component.Instance.InputId);
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitTimePickerVisibilityTest(BitVisibility visibility, string? expectedStyle)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-tpc").GetAttribute("style") ?? string.Empty;

        if (expectedStyle is null)
        {
            Assert.IsFalse(style.Contains("visibility") || style.Contains("display"));
        }
        else
        {
            StringAssert.Contains(style, expectedStyle);
        }
    }

    [TestMethod,
        DataRow(BitPlacement.Start, true),
        DataRow(BitPlacement.End, false),
        DataRow(BitPlacement.Top, false)
    ]
    public void BitTimePickerIconPlacementTest(BitPlacement placement, bool leading)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IconPlacement, placement);
        });

        // Only Start means anything; every other placement leaves the icon on the end side.
        Assert.AreEqual(leading, component.Find(".bit-tpc").ClassList.Contains("bit-tpc-lic"));
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(false, true),
        DataRow(true, true),
        DataRow(false, false)
    ]
    public void BitTimePickerUnderlinedAndHasBorderTest(bool underlined, bool hasBorder)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Underlined, underlined);
            parameters.Add(p => p.HasBorder, hasBorder);
        });

        var root = component.Find(".bit-tpc");

        Assert.AreEqual(underlined, root.ClassList.Contains("bit-tpc-und"));
        Assert.AreEqual(hasBorder is false, root.ClassList.Contains("bit-tpc-nbd"));
    }

    [TestMethod,
        DataRow(true, true),
        DataRow(true, false),
        DataRow(false, true),
        DataRow(false, false)
    ]
    public void BitTimePickerRequiredTest(bool required, bool isEnabled)
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Required, required);
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Label, "Meeting time");
        });

        Assert.AreEqual(required, component.Find(".bit-tpc-inp").HasAttribute("required"));

        // A disabled picker cannot be submitted at all, so the asterisk demanding a value from it is left off.
        Assert.AreEqual(required && isEnabled, component.Find(".bit-tpc").ClassList.Contains("bit-tpc-req"));
    }

    [TestMethod]
    public void BitTimePickerStandaloneShouldStateRequiredOnTheHourInputAndTheHiddenInput()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.ShowCloseButton, true);
        });

        // The required attribute sits on the hidden value carrier, so the part that is actually operated has to
        // state it for itself; a floating picker's hour input says nothing, the field carrying the state.
        Assert.IsTrue(component.Find("input.bit-input-hidden").HasAttribute("required"));
        Assert.AreEqual("true", component.Find(".bit-tpc-tin").GetAttribute("aria-required"));

        // Standalone there is no popup: no overlay to close it with, and no close button either.
        Assert.AreEqual(0, component.FindAll(".bit-tpc-ovl").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tpc-cbn").Count);
        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-tpc-sta"));

        component.Render(parameters => parameters.Add(p => p.Standalone, false));

        Assert.IsNull(component.Find(".bit-tpc-tin").GetAttribute("aria-required"));
        Assert.AreEqual(1, component.FindAll(".bit-tpc-ovl").Count);
        Assert.AreEqual(1, component.FindAll(".bit-tpc-cbn").Count);
    }

    [TestMethod]
    public void BitTimePickerIconTemplateAndExternalIconTest()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Css("my-clock"));
            parameters.Add(p => p.IconName, "AlarmClock");
        });

        var icon = component.Find(".bit-tpc-ico");

        // The external icon wins over the built-in name.
        Assert.IsTrue(icon.ClassList.Contains("my-clock"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--AlarmClock"));
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));

        component.Render(parameters => parameters.Add(p => p.IconTemplate, builder => builder.AddMarkupContent(0, "<b class=\"tpl-icon\">i</b>")));

        Assert.AreEqual(0, component.FindAll(".bit-tpc-ico").Count);
        Assert.IsNotNull(component.Find(".bit-tpc-icn > .tpl-icon"));
    }

    [TestMethod]
    public void BitTimePickerShouldRenderTheDefaultClockIcon()
    {
        var component = RenderComponent<BitTimePicker>();

        Assert.IsTrue(component.Find(".bit-tpc-ico").ClassList.Contains("bit-icon--Clock"));
    }

    [TestMethod]
    public void BitTimePickerStylesAndClassesTest()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Label, "Meeting time");
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.ShowInputClearButton, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Description, "hint");
            parameters.Add(p => p.ErrorMessage, "wrong");
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.ValueChanged, (TimeSpan? _) => { });
            parameters.Add(p => p.CalloutHeaderTemplate, builder => builder.AddContent(0, "header"));
            parameters.Add(p => p.CalloutFooterTemplate, builder => builder.AddContent(0, "footer"));
            parameters.Add(p => p.Styles, new BitTimePickerClassStyles
            {
                Root = "--s: root;",
                Label = "--s: label;",
                InputWrapper = "--s: wrapper;",
                InputContainer = "--s: container;",
                Input = "--s: input;",
                Icon = "--s: icon;",
                InputClearButton = "--s: input-clear;",
                InputClearButtonIcon = "--s: input-clear-icon;",
                ErrorMessageContainer = "--s: error-container;",
                ErrorMessage = "--s: error;",
                DescriptionContainer = "--s: description-container;",
                Description = "--s: description;",
                Overlay = "--s: overlay;",
                Callout = "--s: callout;",
                CalloutContainer = "--s: callout-container;",
                CalloutHeader = "--s: header;",
                CalloutFooter = "--s: footer;",
                TimeInputContainer = "--s: time-inputs;",
                HourInputContainer = "--s: hour-container;",
                IncreaseHourButton = "--s: hour-up;",
                IncreaseHourIcon = "--s: hour-up-icon;",
                HourInput = "--s: hour;",
                DecreaseHourButton = "--s: hour-down;",
                DecreaseHourIcon = "--s: hour-down-icon;",
                HourMinuteSeparator = "--s: hm-separator;",
                MinuteInputContainer = "--s: minute-container;",
                IncreaseMinuteButton = "--s: minute-up;",
                IncreaseMinuteIcon = "--s: minute-up-icon;",
                MinuteInput = "--s: minute;",
                DecreaseMinuteButton = "--s: minute-down;",
                DecreaseMinuteIcon = "--s: minute-down-icon;",
                MinuteSecondSeparator = "--s: ms-separator;",
                SecondInputContainer = "--s: second-container;",
                IncreaseSecondButton = "--s: second-up;",
                IncreaseSecondIcon = "--s: second-up-icon;",
                SecondInput = "--s: second;",
                DecreaseSecondButton = "--s: second-down;",
                DecreaseSecondIcon = "--s: second-down-icon;",
                AmPmContainer = "--s: ampm;",
                AmButton = "--s: am;",
                PmButton = "--s: pm;",
                Actions = "--s: actions;",
                NowButton = "--s: now;",
                ClearButton = "--s: clear;",
                CloseButton = "--s: close;",
                CloseButtonIcon = "--s: close-icon;",
            });
            parameters.Add(p => p.Classes, new BitTimePickerClassStyles
            {
                Root = "c-root",
                Label = "c-label",
                InputWrapper = "c-wrapper",
                InputContainer = "c-container",
                Input = "c-input",
                Icon = "c-icon",
                InputClearButton = "c-input-clear",
                InputClearButtonIcon = "c-input-clear-icon",
                ErrorMessageContainer = "c-error-container",
                ErrorMessage = "c-error",
                DescriptionContainer = "c-description-container",
                Description = "c-description",
                Overlay = "c-overlay",
                Callout = "c-callout",
                CalloutContainer = "c-callout-container",
                CalloutHeader = "c-header",
                CalloutFooter = "c-footer",
                TimeInputContainer = "c-time-inputs",
                HourInputContainer = "c-hour-container",
                IncreaseHourButton = "c-hour-up",
                IncreaseHourIcon = "c-hour-up-icon",
                HourInput = "c-hour",
                DecreaseHourButton = "c-hour-down",
                DecreaseHourIcon = "c-hour-down-icon",
                HourMinuteSeparator = "c-hm-separator",
                MinuteInputContainer = "c-minute-container",
                IncreaseMinuteButton = "c-minute-up",
                IncreaseMinuteIcon = "c-minute-up-icon",
                MinuteInput = "c-minute",
                DecreaseMinuteButton = "c-minute-down",
                DecreaseMinuteIcon = "c-minute-down-icon",
                MinuteSecondSeparator = "c-ms-separator",
                SecondInputContainer = "c-second-container",
                IncreaseSecondButton = "c-second-up",
                IncreaseSecondIcon = "c-second-up-icon",
                SecondInput = "c-second",
                DecreaseSecondButton = "c-second-down",
                DecreaseSecondIcon = "c-second-down-icon",
                AmPmContainer = "c-ampm",
                AmButton = "c-am",
                PmButton = "c-pm",
                Actions = "c-actions",
                NowButton = "c-now",
                ClearButton = "c-clear",
                CloseButton = "c-close",
                CloseButtonIcon = "c-close-icon",
            });
        });

        void AssertPart(string selector, string cssClass, string style)
        {
            var element = component.Find(selector);

            Assert.IsTrue(element.ClassList.Contains(cssClass), $"{selector} lacks {cssClass}");
            StringAssert.Contains(element.GetAttribute("style"), style, $"{selector} lacks {style}");
        }

        AssertPart(".bit-tpc", "c-root", "--s: root;");
        AssertPart(".bit-tpc-lbl", "c-label", "--s: label;");
        AssertPart(".bit-tpc-wrp", "c-wrapper", "--s: wrapper;");
        AssertPart(".bit-tpc-icn", "c-container", "--s: container;");
        AssertPart(".bit-tpc-inp", "c-input", "--s: input;");
        AssertPart(".bit-tpc-ico", "c-icon", "--s: icon;");
        AssertPart(".bit-tpc-clr", "c-input-clear", "--s: input-clear;");
        AssertPart(".bit-tpc-clr > i", "c-input-clear-icon", "--s: input-clear-icon;");
        AssertPart(".bit-tpc-erm", "c-error-container", "--s: error-container;");
        AssertPart(".bit-tpc-erm > span", "c-error", "--s: error;");
        AssertPart(".bit-tpc-des", "c-description-container", "--s: description-container;");
        AssertPart(".bit-tpc-des > span", "c-description", "--s: description;");
        AssertPart(".bit-tpc-ovl", "c-overlay", "--s: overlay;");
        AssertPart(".bit-tpc-cal", "c-callout", "--s: callout;");
        AssertPart(".bit-tpc-cac", "c-callout-container", "--s: callout-container;");
        AssertPart(".bit-tpc-chd", "c-header", "--s: header;");
        AssertPart(".bit-tpc-cft", "c-footer", "--s: footer;");
        AssertPart(".bit-tpc-tic", "c-time-inputs", "--s: time-inputs;");
        AssertPart(".bit-tpc-tic > .c-hour-container", "c-hour-container", "--s: hour-container;");
        AssertPart("button[title='Increase hour']", "c-hour-up", "--s: hour-up;");
        AssertPart("button[title='Increase hour'] > i", "c-hour-up-icon", "--s: hour-up-icon;");
        AssertPart(".c-hour-container > .bit-tpc-tin", "c-hour", "--s: hour;");
        AssertPart("button[title='Decrease hour']", "c-hour-down", "--s: hour-down;");
        AssertPart("button[title='Decrease hour'] > i", "c-hour-down-icon", "--s: hour-down-icon;");
        AssertPart(".bit-tpc-tic > .c-hm-separator", "c-hm-separator", "--s: hm-separator;");
        AssertPart(".bit-tpc-tic > .c-minute-container", "c-minute-container", "--s: minute-container;");
        AssertPart("button[title='Increase minute']", "c-minute-up", "--s: minute-up;");
        AssertPart("button[title='Increase minute'] > i", "c-minute-up-icon", "--s: minute-up-icon;");
        AssertPart(".c-minute-container > .bit-tpc-tin", "c-minute", "--s: minute;");
        AssertPart("button[title='Decrease minute']", "c-minute-down", "--s: minute-down;");
        AssertPart("button[title='Decrease minute'] > i", "c-minute-down-icon", "--s: minute-down-icon;");
        AssertPart(".bit-tpc-tic > .c-ms-separator", "c-ms-separator", "--s: ms-separator;");
        AssertPart(".bit-tpc-tic > .c-second-container", "c-second-container", "--s: second-container;");
        AssertPart("button[title='Increase second']", "c-second-up", "--s: second-up;");
        AssertPart("button[title='Increase second'] > i", "c-second-up-icon", "--s: second-up-icon;");
        AssertPart(".c-second-container > .bit-tpc-tin", "c-second", "--s: second;");
        AssertPart("button[title='Decrease second']", "c-second-down", "--s: second-down;");
        AssertPart("button[title='Decrease second'] > i", "c-second-down-icon", "--s: second-down-icon;");
        AssertPart(".bit-tpc-am-pm", "c-ampm", "--s: ampm;");
        AssertPart(".bit-tpc-bam", "c-am", "--s: am;");
        AssertPart(".bit-tpc-bpm", "c-pm", "--s: pm;");
        AssertPart(".bit-tpc-act", "c-actions", "--s: actions;");
        AssertPart(".bit-tpc-act > .c-now", "c-now", "--s: now;");
        AssertPart(".bit-tpc-act > .c-clear", "c-clear", "--s: clear;");
        AssertPart(".bit-tpc-cbn", "c-close", "--s: close;");
        AssertPart(".bit-tpc-cbn > i", "c-close-icon", "--s: close-icon;");
    }

    [TestMethod]
    public void BitTimePickerFocusedStylesAndClassesTest()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Styles, new BitTimePickerClassStyles { Root = "--s: root;", Focused = "--s: focused;" });
            parameters.Add(p => p.Classes, new BitTimePickerClassStyles { Focused = "c-focused" });
        });

        var root = component.Find(".bit-tpc");

        Assert.IsFalse(root.ClassList.Contains("bit-tpc-foc"));
        Assert.IsFalse(root.ClassList.Contains("c-focused"));
        Assert.IsFalse(root.HasAttribute("data-bit-popup-style"));

        component.Find(".bit-tpc-inp").FocusIn();

        root = component.Find(".bit-tpc");

        Assert.IsTrue(root.ClassList.Contains("bit-tpc-foc"));
        Assert.IsTrue(root.ClassList.Contains("c-focused"));
        StringAssert.Contains(root.GetAttribute("style"), "--s: focused;");

        // While the passing style is applied the root says what it would hold without it, which is what a popup
        // relocated to the body copies - so the popup never flips as the focus moves between the field and it.
        Assert.AreEqual("--s: root;", root.GetAttribute("data-bit-popup-style"));

        component.Find(".bit-tpc-inp").FocusOut();

        root = component.Find(".bit-tpc");

        Assert.IsFalse(root.ClassList.Contains("bit-tpc-foc"));
        Assert.IsFalse(root.HasAttribute("data-bit-popup-style"));
    }

    [TestMethod]
    public void BitTimePickerShouldRaiseTheFocusCallbacksOfTheField()
    {
        var log = new List<string>();

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.OnFocus, () => log.Add("focus"));
            parameters.Add(p => p.OnFocusIn, () => log.Add("focusin"));
            parameters.Add(p => p.OnFocusOut, () => log.Add("focusout"));
        });

        var input = component.Find(".bit-tpc-inp");
        input.Focus();
        input.FocusIn();
        input.FocusOut();

        CollectionAssert.AreEqual(new[] { "focus", "focusin", "focusout" }, log);

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        component.Find(".bit-tpc-inp").Focus();

        Assert.AreEqual(3, log.Count);
    }

    #endregion

    #region opening from code & the script side

    [TestMethod]
    public async Task BitTimePickerOpenCalloutAndDismissCalloutShouldDriveTheCallout()
    {
        var isOpen = false;
        var log = new List<string>();

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnOpen, () => log.Add("open"));
            parameters.Add(p => p.OnClose, () => log.Add("close"));
            parameters.Add(p => p.OnClick, () => log.Add("click"));
        });

        await component.InvokeAsync(() => component.Instance.OpenCallout());

        Assert.IsTrue(isOpen);

        // A call from code is followed by no render of its own, so the one the binding would bring about is asked for here.
        component.Render(parameters => parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v));

        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-expanded"));
        Assert.AreEqual(component.Find(".bit-tpc-cal").Id, component.Find(".bit-tpc-inp").GetAttribute("aria-controls"));
        Assert.AreEqual(component.Find(".bit-tpc-cal").Id, component.Find(".bit-tpc-wrp").GetAttribute("aria-owns"));
        StringAssert.Contains(component.Find(".bit-tpc-ovl").GetAttribute("style"), "display:block");

        // Opening again changes nothing and reports nothing a second time.
        await component.InvokeAsync(() => component.Instance.OpenCallout());

        var focusCalls = Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

        await component.InvokeAsync(() => component.Instance.DismissCallout());

        Assert.IsFalse(isOpen);

        component.Render(parameters => parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v));

        Assert.IsFalse(component.Find(".bit-tpc-inp").HasAttribute("aria-controls"));
        Assert.IsFalse(component.Find(".bit-tpc-wrp").HasAttribute("aria-owns"));
        StringAssert.Contains(component.Find(".bit-tpc-ovl").GetAttribute("style"), "display:none");

        // Opening from code is not a click on the field, and a close driven from code leaves the focus alone.
        CollectionAssert.AreEqual(new[] { "open", "close" }, log);
        Assert.AreEqual(focusCalls, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
    }

    [TestMethod]
    public async Task BitTimePickerOpenCalloutShouldDoNothingOnAStandaloneOrDisabledPicker()
    {
        var opened = 0;

        var standalone = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.OnOpen, () => opened++);
        });

        await standalone.InvokeAsync(() => standalone.Instance.OpenCallout());

        var disabled = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnOpen, () => opened++);
        });

        await disabled.InvokeAsync(() => disabled.Instance.OpenCallout());

        Assert.AreEqual(0, opened);
        Assert.AreEqual("false", disabled.Find(".bit-tpc-inp").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public async Task BitTimePickerOnCloseFromTheScriptSideShouldCloseAndReport()
    {
        var isOpen = true;
        var closed = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.OnClose, () => closed++);
        });

        // The swipe of the responsive sheet, among others, reaches the picker as this callback.
        await component.InvokeAsync(() => component.Instance._OnClose());

        Assert.IsFalse(isOpen);
        Assert.AreEqual(1, closed);
    }

    [TestMethod]
    public async Task BitTimePickerFocusAsyncShouldLandOnTheHourInputOfAStandalonePicker()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        var before = FocusCalls();

        // The hidden value carrier is nothing anyone can see, so the first part on the screen takes the focus.
        await component.InvokeAsync(() => component.Instance.FocusAsync().AsTask());
        await component.InvokeAsync(() => component.Instance.FocusAsync(true).AsTask());

        Assert.AreEqual(before + 2, FocusCalls());
    }

    [TestMethod,
        DataRow(true, true, false),
        DataRow(false, true, true),
        DataRow(true, false, false),
        DataRow(false, false, false)
    ]
    public void BitTimePickerShouldSetUpTheSwipeOnlyForAResponsivePopup(bool standalone, bool responsive, bool swipes)
    {
        RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, standalone);
            parameters.Add(p => p.Responsive, responsive);
        });

        // The swipe-to-dismiss belongs to the sheet the responsive mode turns the popup into, which a standalone
        // picker never becomes; the key listener is set up for every picker, with no field to pass along standalone.
        Assert.AreEqual(swipes ? 1 : 0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Swipes.setup"));

        var setup = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.TimePicker.setup");

        Assert.AreEqual(standalone, setup.Arguments[1] is null);
    }

    [TestMethod]
    public void BitTimePickerShouldHandTheHeaderAndFooterIdsToTheCallout()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutHeaderTemplate, builder => builder.AddContent(0, "header"));
            parameters.Add(p => p.CalloutFooterTemplate, builder => builder.AddContent(0, "footer"));
        });

        component.Find(".bit-tpc-wrp").Click();

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        // The parts above and below the scrolling content are measured by the script side, so it is told which they are.
        Assert.AreEqual(component.Find(".bit-tpc-chd").Id, toggle.Arguments[12]);
        Assert.AreEqual(component.Find(".bit-tpc-cft").Id, toggle.Arguments[13]);

        var plain = RenderComponent<BitTimePicker>();

        plain.Find(".bit-tpc-wrp").Click();

        toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(string.Empty, toggle.Arguments[12]);
        Assert.AreEqual(string.Empty, toggle.Arguments[13]);
    }

    [TestMethod]
    public async Task BitTimePickerShouldTearDownItsScriptsOnDispose()
    {
        RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
        });

        await Context.DisposeComponentsAsync();

        // The key listener, the callout and the swipe gesture are all taken away with the picker.
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.TimePicker.dispose"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.clear"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Swipes.dispose"));
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(false, true)
    ]
    public void BitTimePickerAutoFocusShouldFocusTheFirstVisiblePartUnlessDisabled(bool disabled, bool focused)
    {
        RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Disabled, disabled);
        });

        Assert.AreEqual(focused, FocusCalls() > 0);
    }

    [TestMethod]
    public void BitTimePickerCalloutClearButtonShouldPairDisabledWithAriaDisabledWhileThereIsNothingToClear()
    {
        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowClearButton, true);
        });

        var clearButton = component.Find(".bit-tpc-abn");

        Assert.IsTrue(clearButton.HasAttribute("disabled"));
        Assert.AreEqual("true", clearButton.GetAttribute("aria-disabled"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, new TimeSpan(10, 30, 0));
            parameters.Add(p => p.ValueChanged, (TimeSpan? _) => { });
        });

        clearButton = component.Find(".bit-tpc-abn");

        Assert.IsFalse(clearButton.HasAttribute("disabled"));
        Assert.IsNull(clearButton.GetAttribute("aria-disabled"));
    }

    #endregion
}
