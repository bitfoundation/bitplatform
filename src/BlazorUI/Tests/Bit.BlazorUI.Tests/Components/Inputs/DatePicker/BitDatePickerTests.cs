using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.DatePicker;

[TestClass]
public class BitDatePickerTests : BunitTestContext
{
    private CultureInfo _culture = default!;
    private CultureInfo _uiCulture = default!;

    // Every path that opens the callout - a click, OpenCallout and an initial IsOpen alike - fits it to the width of
    // the viewport first, and a viewport the script answers no width for is too narrow for anything but overlays. So
    // the picker is laid out on a desktop-wide viewport here, and a test of a narrow one sets the width it needs.
    // A picker left without a Culture lays itself out in the culture of the machine too, so the tests that pick a day
    // by its number or read a month's name would read another calendar's days on a machine set to a Persian or a Hijri
    // one (or another language's names): the thread is pinned to the invariant culture for every test, and put back
    // afterwards.
    [TestInitialize]
    public void SetupViewportWidth()
    {
        _culture = CultureInfo.CurrentCulture;
        _uiCulture = CultureInfo.CurrentUICulture;

        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        Context.JSInterop.Setup<decimal>("BitBlazorUI.Utils.getBodyWidth").SetResult(1920m);
    }

    [TestCleanup]
    public void RestoreCulture()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitDatePickerTest(bool isEnabled)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitDatePicker = component.Find(".bit-dtp");

        if (isEnabled)
        {
            Assert.IsFalse(bitDatePicker.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(bitDatePicker.ClassList.Contains("bit-dis"));
        }
    }

    [TestMethod, DataRow("<div>This is labelTemplate</div>")]
    public void BitDatePickerShouldRenderLabelTemplate(string labelTemplate)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, labelTemplate);
        });

        var bitDatePickerLabelChild = component.Find(".bit-dtp > label").ChildNodes;

        bitDatePickerLabelChild.MarkupMatches(labelTemplate);
    }

    [TestMethod, DataRow("go to today text")]
    public void BitDatePickerShouldGiveValueToGoToToday(string goToToday)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.GoToTodayTitle, goToToday);
            parameters.Add(p => p.IsOpen, true);
        });

        var goToTodayButton = component.Find(".bit-dtp-gtb");

        Assert.AreEqual(goToTodayButton.GetAttribute("title"), goToToday);
    }

    [TestMethod,
        DataRow(true, 1),
        DataRow(false, 0)
    ]
    public void BitDatePickerShouldHandleOnClickEvent(bool isEnabled, int count)
    {
        int clickedValue = 0;

        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnClick, () => clickedValue++);
        });

        var bitDatePickerInput = component.Find(".bit-dtp-wrp");

        bitDatePickerInput.Click();

        Assert.AreEqual(count, clickedValue);
    }

    [TestMethod,
        DataRow(true, 1),
        DataRow(false, 0)
    ]
    public void BitDatePickerCalendarItemsShouldRespectDisabled(bool isEnabled, int count)
    {
        var isOpen = true;
        var changedDateValue = 0;

        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnChange, () => changedDateValue++);
        });

        // A day of the displayed month rather than one picked at random, so a failure is the same failure every run.
        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20" && b.ClassList.Contains("bit-dtp-dbo") is false).Click();

        Assert.AreEqual(count, changedDateValue);
    }

    [TestMethod]
    public void BitDatePickerCalendarSelectTodayDate()
    {
        var isOpen = true;
        var today = GetLocalDate(2026, 1, 15);

        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Today, today);
        });

        Assert.IsNull(component.Instance.Value);

        component.Find(".bit-dtp-dtd").Click();

        // The picked day is today's date at the start of the day, in the offset of the component's time zone.
        Assert.IsNotNull(component.Instance.Value);
        Assert.AreEqual(today, component.Instance.Value);
    }

    [TestMethod]
    public void BitDatePickerValidationFormTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.TestModel, new BitDatePickerTestModel());
        });

        var form = component.Find("form");

        form.Submit();

        Assert.AreEqual(0, component.Instance.ValidCount);
        Assert.AreEqual(1, component.Instance.InvalidCount);

        //open date picker
        var datePicker = component.Find(".bit-dtp-wrp");

        datePicker.Click();

        //select today
        var today = component.Find(".bit-dtp-dtd");

        today.Click();

        form.Submit();

        Assert.AreEqual(1, component.Instance.ValidCount);
        Assert.AreEqual(1, component.Instance.InvalidCount);
    }

    [TestMethod]
    public void BitDatePickerValidationInvalidHtmlAttributeTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.TestModel, new BitDatePickerTestModel());
        });

        var inputDate = component.Find("input[type='text']");

        Assert.IsFalse(inputDate.HasAttribute("aria-invalid"));

        var form = component.Find("form");

        form.Submit();

        Assert.IsTrue(inputDate.HasAttribute("aria-invalid"));
        Assert.AreEqual("true", inputDate.GetAttribute("aria-invalid"));

        //open date picker
        var datePicker = component.Find(".bit-dtp-wrp");

        datePicker.Click();

        //select today
        var today = component.Find(".bit-dtp-dtd");

        today.Click();

        form.Submit();

        Assert.IsFalse(inputDate.HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitDatePickerValidationInvalidCssClassTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePickerValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.TestModel, new BitDatePickerTestModel());
        });

        var bitDatePicker = component.Find(".bit-dtp");

        Assert.IsFalse(bitDatePicker.ClassList.Contains("bit-inv"));

        var form = component.Find("form");

        form.Submit();

        Assert.IsTrue(bitDatePicker.ClassList.Contains("bit-inv"));

        //open date picker
        var datePicker = component.Find(".bit-dtp-wrp");

        datePicker.Click();

        //select today
        var today = component.Find(".bit-dtp-dtd");

        today.Click();

        Assert.IsFalse(bitDatePicker.ClassList.Contains("bit-inv"));
    }

    [TestMethod, DataRow("DatePicker")]
    public void BitDatePickerAriaLabelTest(string pickerAriaLabel)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutAriaLabel, pickerAriaLabel);
        });

        var bitDatePickerCallout = component.Find(".bit-dtp-cac");
        var calloutAriaLabel = bitDatePickerCallout.GetAttribute("aria-label");

        Assert.AreEqual(pickerAriaLabel, calloutAriaLabel);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDatePickerShowGoToTodayTest(bool showGoToToday)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowGoToToday, showGoToToday);
        });

        var goToTodayBtnElms = component.FindAll(".bit-dtp-gtb");

        if (showGoToToday)
        {
            Assert.HasCount(1, goToTodayBtnElms);
        }
        else
        {
            Assert.IsEmpty(goToTodayBtnElms);
        }
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDatePickerShowCloseButtonTest(bool showCloseButton)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, showCloseButton);
        });

        var closeBtnElms = component.FindAll("button[title='Close date picker']");

        if (showCloseButton)
        {
            Assert.HasCount(1, closeBtnElms);
        }
        else
        {
            Assert.IsEmpty(closeBtnElms);
        }
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDatePickerHighlightCurrentMonthTest(bool highlightCurrentMonth)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HighlightCurrentMonth, highlightCurrentMonth);
        });

        var currentMonthCells = component.FindAll(".bit-dtp-pcm");

        if (highlightCurrentMonth)
        {
            Assert.HasCount(1, currentMonthCells);
        }
        else
        {
            Assert.IsEmpty(currentMonthCells);
        }
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDatePickerHighlightSelectedMonthTest(bool highlightSelectedMonth)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HighlightSelectedMonth, highlightSelectedMonth);
        });


        var selectedMonthCells = component.FindAll(".bit-dtp-psm");

        if (highlightSelectedMonth)
        {
            Assert.HasCount(1, selectedMonthCells);
        }
        else
        {
            Assert.IsEmpty(selectedMonthCells);
        }
    }

    [TestMethod]
    public void BitDatePickerCalloutHtmlAttributesTest()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var calloutHtmlAttributes = new Dictionary<string, object>
        {
            {"style", "color: blue" }
        };

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.CalloutHtmlAttributes, calloutHtmlAttributes);
        });

        var bitDatePickerCallout = component.Find(".bit-dtp-cac");
        var calloutStyle = bitDatePickerCallout.GetAttribute("style");

        Assert.AreEqual("color: blue", calloutStyle);
    }

    [TestMethod,
        DataRow("ChevronLeft", "bit-icon--ChevronLeft"),
        DataRow(null, "bit-icon--Up")
    ]
    public void BitDatePickerPrevMonthNavIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.PrevMonthNavIconName, iconName);
            }
        });

        var icon = component.Find(".bit-dtp-pkh .bit-dtp-nbt:first-child i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on PrevMonthNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerPrevMonthNavIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.PrevMonthNavIcon, BitIconInfo.Css("fa-solid fa-chevron-left"));
        });

        var icon = component.Find(".bit-dtp-pkh .bit-dtp-nbt:first-child i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on PrevMonthNavIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-chevron-left"),
            $"Expected 'fa-chevron-left' on PrevMonthNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronRight", "bit-icon--ChevronRight"),
        DataRow(null, "bit-icon--Up")
    ]
    public void BitDatePickerNextMonthNavIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.NextMonthNavIconName, iconName);
            }
        });

        var icon = component.Find(".bit-dtp-pkh .bit-dtp-nbt:last-child i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on NextMonthNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerNextMonthNavIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.NextMonthNavIcon, BitIconInfo.Css("fa-solid fa-chevron-right"));
        });

        var icon = component.Find(".bit-dtp-pkh .bit-dtp-nbt:last-child i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on NextMonthNavIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-chevron-right"),
            $"Expected 'fa-chevron-right' on NextMonthNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("CalendarDay", "bit-icon--CalendarDay"),
        DataRow(null, "bit-icon--GotoToday")
    ]
    public void BitDatePickerGoToTodayIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowGoToToday, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { GoToTodayIcon = "gtt-icon" });

            if (iconName is not null)
            {
                parameters.Add(p => p.GoToTodayIconName, iconName);
            }
        });

        var icon = component.Find(".gtt-icon");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on GoToTodayIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerGoToTodayIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowGoToToday, true);
            parameters.Add(p => p.GoToTodayIcon, BitIconInfo.Css("fa-solid fa-calendar-day"));
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { GoToTodayIcon = "gtt-icon" });
        });

        var icon = component.Find(".gtt-icon");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on GoToTodayIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-calendar-day"),
            $"Expected 'fa-calendar-day' on GoToTodayIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("X", "bit-icon--X"),
        DataRow(null, "bit-icon--Cancel")
    ]
    public void BitDatePickerCloseButtonIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { CloseButtonIcon = "close-icon" });

            if (iconName is not null)
            {
                parameters.Add(p => p.CloseButtonIconName, iconName);
            }
        });

        var icon = component.Find(".close-icon");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on CloseButtonIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerCloseButtonIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.CloseButtonIcon, BitIconInfo.Css("fa-solid fa-xmark"));
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { CloseButtonIcon = "close-icon" });
        });

        var icon = component.Find(".close-icon");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on CloseButtonIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-xmark"),
            $"Expected 'fa-xmark' on CloseButtonIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("XmarkCircle", "bit-icon--XmarkCircle"),
        DataRow(null, "bit-icon--Cancel")
    ]
    public void BitDatePickerClearButtonIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Value, DateTimeOffset.Now);

            if (iconName is not null)
            {
                parameters.Add(p => p.ClearButtonIconName, iconName);
            }
        });

        var icon = component.Find(".bit-dtp-clr i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on ClearButtonIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerClearButtonIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Value, DateTimeOffset.Now);
            parameters.Add(p => p.ClearButtonIcon, BitIconInfo.Css("fa-solid fa-xmark"));
        });

        var icon = component.Find(".bit-dtp-clr i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on ClearButtonIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-xmark"),
            $"Expected 'fa-xmark' on ClearButtonIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ClockRegular", "bit-icon--ClockRegular"),
        DataRow(null, "bit-icon--Clock")
    ]
    public void BitDatePickerNowButtonIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowNowButton, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.NowButtonIconName, iconName);
            }
        });

        var icon = component.Find(".bit-dtp-gtn i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on NowButtonIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerNowButtonIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowNowButton, true);
            parameters.Add(p => p.NowButtonIcon, BitIconInfo.Css("fa-solid fa-clock"));
        });

        var icon = component.Find(".bit-dtp-gtn i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on NowButtonIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-clock"),
            $"Expected 'fa-clock' on NowButtonIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronUpSmall", "bit-icon--ChevronUpSmall"),
        DataRow(null, "bit-icon--ChevronDownSmall")
    ]
    public void BitDatePickerTimePickerIncreaseHourIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.TimePickerIncreaseHourIconName, iconName);
            }
        });

        var icon = component.Find(".bit-dtp-tbt:first-child i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on TimePickerIncreaseHourIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerTimePickerIncreaseHourIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimePickerIncreaseHourIcon, BitIconInfo.Css("fa-solid fa-chevron-up"));
        });

        var icon = component.Find(".bit-dtp-tbt:first-child i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on TimePickerIncreaseHourIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-chevron-up"),
            $"Expected 'fa-chevron-up' on TimePickerIncreaseHourIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronUpSmall", "bit-icon--ChevronUpSmall"),
        DataRow(null, "bit-icon--ChevronDownSmall")
    ]
    public void BitDatePickerTimePickerDecreaseHourIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.TimePickerDecreaseHourIconName, iconName);
            }
        });

        var tbtButtons = component.FindAll(".bit-dtp-tbt");
        var icon = tbtButtons[1].QuerySelector("i")!;

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on TimePickerDecreaseHourIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerTimePickerDecreaseHourIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimePickerDecreaseHourIcon, BitIconInfo.Css("fa-solid fa-chevron-down"));
        });

        var tbtButtons = component.FindAll(".bit-dtp-tbt");
        var icon = tbtButtons[1].QuerySelector("i")!;

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on TimePickerDecreaseHourIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-chevron-down"),
            $"Expected 'fa-chevron-down' on TimePickerDecreaseHourIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronUpSmall", "bit-icon--ChevronUpSmall"),
        DataRow(null, "bit-icon--ChevronDownSmall")
    ]
    public void BitDatePickerTimePickerIncreaseMinuteIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.TimePickerIncreaseMinuteIconName, iconName);
            }
        });

        var tbtButtons = component.FindAll(".bit-dtp-tbt");
        var icon = tbtButtons[2].QuerySelector("i")!;

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on TimePickerIncreaseMinuteIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerTimePickerIncreaseMinuteIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimePickerIncreaseMinuteIcon, BitIconInfo.Css("fa-solid fa-chevron-up"));
        });

        var tbtButtons = component.FindAll(".bit-dtp-tbt");
        var icon = tbtButtons[2].QuerySelector("i")!;

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on TimePickerIncreaseMinuteIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-chevron-up"),
            $"Expected 'fa-chevron-up' on TimePickerIncreaseMinuteIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronUpSmall", "bit-icon--ChevronUpSmall"),
        DataRow(null, "bit-icon--ChevronDownSmall")
    ]
    public void BitDatePickerTimePickerDecreaseMinuteIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.TimePickerDecreaseMinuteIconName, iconName);
            }
        });

        var tbtButtons = component.FindAll(".bit-dtp-tbt");
        var icon = tbtButtons[3].QuerySelector("i")!;

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on TimePickerDecreaseMinuteIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerTimePickerDecreaseMinuteIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimePickerDecreaseMinuteIcon, BitIconInfo.Css("fa-solid fa-chevron-down"));
        });

        var tbtButtons = component.FindAll(".bit-dtp-tbt");
        var icon = tbtButtons[3].QuerySelector("i")!;

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on TimePickerDecreaseMinuteIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-chevron-down"),
            $"Expected 'fa-chevron-down' on TimePickerDecreaseMinuteIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronLeft", "bit-icon--ChevronLeft"),
        DataRow(null, "bit-icon--Up")
    ]
    public void BitDatePickerPrevYearNavIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.PrevYearNavIconName, iconName);
            }
        });

        // PrevYearNavIcon is in the month-picker header (year-month-picker wrapper)
        var icon = component.Find(".bit-dtp-mwp .bit-dtp-pkh .bit-dtp-nbt:first-child i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on PrevYearNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerPrevYearNavIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.PrevYearNavIcon, BitIconInfo.Css("fa-solid fa-angles-left"));
        });

        var icon = component.Find(".bit-dtp-mwp .bit-dtp-pkh .bit-dtp-nbt:first-child i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on PrevYearNavIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-angles-left"),
            $"Expected 'fa-angles-left' on PrevYearNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronRight", "bit-icon--ChevronRight"),
        DataRow(null, "bit-icon--Up")
    ]
    public void BitDatePickerNextYearNavIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.NextYearNavIconName, iconName);
            }
        });

        var icon = component.Find(".bit-dtp-mwp .bit-dtp-pkh .bit-dtp-nbt:last-child i");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on NextYearNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerNextYearNavIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.NextYearNavIcon, BitIconInfo.Css("fa-solid fa-angles-right"));
        });

        var icon = component.Find(".bit-dtp-mwp .bit-dtp-pkh .bit-dtp-nbt:last-child i");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"),
            $"Expected 'fa-solid' on NextYearNavIcon but got: {string.Join(' ', icon.ClassList)}");
        Assert.IsTrue(icon.ClassList.Contains("fa-angles-right"),
            $"Expected 'fa-angles-right' on NextYearNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod,
        DataRow("ChevronLeft", "bit-icon--ChevronLeft"),
        DataRow(null, "bit-icon--Up")
    ]
    public void BitDatePickerPrevYearRangeNavIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { PrevYearRangeNavIcon = "prev-range-icon" });

            if (iconName is not null)
            {
                parameters.Add(p => p.PrevYearRangeNavIconName, iconName);
            }
        });

        // the year range picker is reached through the year toggle of the month picker header
        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        var icon = component.Find(".prev-range-icon");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on PrevYearRangeNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerPrevYearRangeNavIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.PrevYearRangeNavIcon, BitIconInfo.Css("fa-solid fa-backward"));
            parameters.Add(p => p.PrevYearRangeNavIconName, "ShouldNotRender");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { PrevYearRangeNavIcon = "prev-range-icon" });
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        var icon = component.Find(".prev-range-icon");

        Assert.IsTrue(icon.ClassList.Contains("fa-backward"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--ShouldNotRender"));
    }

    [TestMethod,
        DataRow("ChevronRight", "bit-icon--ChevronRight"),
        DataRow(null, "bit-icon--Up")
    ]
    public void BitDatePickerNextYearRangeNavIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { NextYearRangeNavIcon = "next-range-icon" });

            if (iconName is not null)
            {
                parameters.Add(p => p.NextYearRangeNavIconName, iconName);
            }
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        var icon = component.Find(".next-range-icon");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on NextYearRangeNavIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerNextYearRangeNavIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.NextYearRangeNavIcon, BitIconInfo.Css("fa-solid fa-forward"));
            parameters.Add(p => p.NextYearRangeNavIconName, "ShouldNotRender");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { NextYearRangeNavIcon = "next-range-icon" });
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        var icon = component.Find(".next-range-icon");

        Assert.IsTrue(icon.ClassList.Contains("fa-forward"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--ShouldNotRender"));
    }

    [TestMethod,
        DataRow("ClockRegular", "bit-icon--ClockRegular"),
        DataRow(null, "bit-icon--Clock")
    ]
    public void BitDatePickerShowTimePickerIconNameTest(string? iconName, string expectedClass)
    {
        // Standalone, so the overlay state comes from the parameters instead of the width of the window
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { ShowTimePickerIcon = "show-time-icon" });

            if (iconName is not null)
            {
                parameters.Add(p => p.ShowTimePickerIconName, iconName);
            }
        });

        var icon = component.Find(".show-time-icon");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on ShowTimePickerIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerShowTimePickerIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.ShowTimePickerIcon, BitIconInfo.Css("fa-solid fa-clock"));
            parameters.Add(p => p.ShowTimePickerIconName, "ShouldNotRender");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { ShowTimePickerIcon = "show-time-icon" });
        });

        var icon = component.Find(".show-time-icon");

        Assert.IsTrue(icon.ClassList.Contains("fa-clock"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--ShouldNotRender"));
    }

    [TestMethod,
        DataRow("Cancel", "bit-icon--Cancel"),
        DataRow(null, "bit-icon--CalendarMirrored")
    ]
    public void BitDatePickerHideTimePickerIconNameTest(string? iconName, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles
            {
                ShowTimePickerButton = "show-time-button",
                HideTimePickerIcon = "hide-time-icon"
            });

            if (iconName is not null)
            {
                parameters.Add(p => p.HideTimePickerIconName, iconName);
            }
        });

        // the hide button only exists once the time picker overlay is on top
        component.Find(".show-time-button").Click();

        var icon = component.Find(".hide-time-icon");

        Assert.IsTrue(icon.ClassList.Contains(expectedClass),
            $"Expected class '{expectedClass}' on HideTimePickerIcon but got: {string.Join(' ', icon.ClassList)}");
    }

    [TestMethod]
    public void BitDatePickerHideTimePickerIconTest()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.HideTimePickerIcon, BitIconInfo.Css("fa-solid fa-calendar"));
            parameters.Add(p => p.HideTimePickerIconName, "ShouldNotRender");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles
            {
                ShowTimePickerButton = "show-time-button",
                HideTimePickerIcon = "hide-time-icon"
            });
        });

        component.Find(".show-time-button").Click();

        var icon = component.Find(".hide-time-icon");

        Assert.IsTrue(icon.ClassList.Contains("fa-calendar"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--ShouldNotRender"));
    }

    [TestMethod]
    public void BitDatePickerShouldRespectDefaultValue()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var defaultValue = new DateTimeOffset(2020, 1, 15, 0, 0, 0, DateTimeOffset.Now.Offset);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        Assert.AreEqual(defaultValue, component.Instance.Value);
    }

    // ── Disabled dates ────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectDisabledDates()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisabledDates, [GetLocalDate(2026, 1, 15)]);
        });

        var disabledButtons = component.FindAll(".bit-dtp-dbt[disabled]");

        Assert.HasCount(1, disabledButtons);
        Assert.AreEqual("15", disabledButtons[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerShouldRespectDisabledDaysOfWeek()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-dbt[disabled]"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisabledDaysOfWeek, [DayOfWeek.Saturday, DayOfWeek.Sunday]);
        });

        // two disabled days per rendered week
        Assert.AreEqual(component.FindAll(".bit-dtp-dgr").Count * 2, component.FindAll(".bit-dtp-dbt[disabled]").Count);
    }

    [TestMethod]
    public void BitDatePickerShouldRespectIsDateDisabled()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.IsDateDisabled, d => d.Day % 2 == 1);
        });

        var disabledButtons = component.FindAll(".bit-dtp-dbt[disabled]");

        Assert.IsNotEmpty(disabledButtons);
        Assert.IsTrue(disabledButtons.All(b => int.Parse(b.TextContent.Trim()) % 2 == 1));
    }

    [TestMethod]
    public void BitDatePickerDisabledDayShouldReportAValidAriaDisabled()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisabledDates, [GetLocalDate(2026, 1, 15)]);
        });

        var disabled = component.Find(".bit-dtp-dbt[disabled]");
        var enabled = component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "16");

        // "true"/"false" are the only values aria-disabled accepts; an empty one is ignored by AT
        Assert.AreEqual("true", disabled.GetAttribute("aria-disabled"));
        Assert.IsFalse(enabled.HasAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitDatePickerShouldNotSelectDisabledDate()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisabledDates, [GetLocalDate(2026, 1, 15)]);
        });

        component.Find(".bit-dtp-dbt[disabled]").Click();

        Assert.IsNull(component.Instance.Value);
    }

    // ── Highlighted dates ─────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectHighlightedDates()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.HighlightedDates, [GetLocalDate(2026, 1, 15)]);
        });

        var highlightedButton = component.Find(".bit-dtp-dhl");

        Assert.AreEqual("15", highlightedButton.TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerShouldRespectGetDayClass()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.GetDayClass, d => d.Day == 15 ? "custom-day-class" : null);
        });

        var customButtons = component.FindAll(".custom-day-class");

        Assert.HasCount(1, customButtons);
        Assert.AreEqual("15", customButtons[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerShouldRespectHighlightedDayButtonClass()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.HighlightedDates, [GetLocalDate(2026, 1, 15)]);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { HighlightedDayButton = "custom-highlighted" });
        });

        Assert.HasCount(1, component.FindAll(".custom-highlighted"));
    }

    [TestMethod]
    public void BitDatePickerShouldRespectDaysGridClassAndStyle()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { DaysGrid = "custom-days-grid" });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { DaysGrid = "padding:2px" });
        });

        var daysGrid = component.Find(".bit-dtp-grd");

        StringAssert.Contains(daysGrid.ClassName, "custom-days-grid");
        StringAssert.Contains(daysGrid.GetAttribute("style"), "padding:2px");
    }

    [TestMethod]
    public void BitDatePickerShouldRespectDayNameHeaderClassAndStyle()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { DayNameHeader = "custom-day-name" });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { DayNameHeader = "color:red" });
        });

        var dayNameHeaders = component.FindAll(".bit-dtp-wlb");

        Assert.HasCount(7, dayNameHeaders);
        Assert.IsTrue(dayNameHeaders.All(h => h.ClassList.Contains("custom-day-name")));
        Assert.IsTrue(dayNameHeaders.All(h => h.GetAttribute("style")!.Contains("color:red")));
    }

    // ── Week configuration ────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectFirstDayOfWeek()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.FirstDayOfWeek, DayOfWeek.Monday);
        });

        var firstDayHeader = component.Find(".bit-dtp-dgh .bit-dtp-wlb");

        Assert.AreEqual(CultureInfo.CurrentUICulture.DateTimeFormat.GetShortestDayName(DayOfWeek.Monday), firstDayHeader.GetAttribute("title"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitDatePickerShouldRespectFixedWeeks(bool fixedWeeks)
    {
        // February 2026 fits in exactly 4 weeks when the week starts on Sunday
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 2, 15));
            parameters.Add(p => p.FirstDayOfWeek, DayOfWeek.Sunday);
            parameters.Add(p => p.FixedWeeks, fixedWeeks);
        });

        Assert.HasCount(fixedWeeks ? 6 : 4, component.FindAll(".bit-dtp-dgr"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitDatePickerShouldRespectShowOutsideDays(bool showOutsideDays)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.FirstDayOfWeek, DayOfWeek.Sunday);
            parameters.Add(p => p.ShowOutsideDays, showOutsideDays);
        });

        if (showOutsideDays)
        {
            Assert.IsNotEmpty(component.FindAll(".bit-dtp-dbo"));
            Assert.IsEmpty(component.FindAll(".bit-dtp-dbe"));
        }
        else
        {
            Assert.IsEmpty(component.FindAll(".bit-dtp-dbo"));
            Assert.IsNotEmpty(component.FindAll(".bit-dtp-dbe"));
        }
    }

    [TestMethod,
        DataRow(CalendarWeekRule.FirstDay),
        DataRow(CalendarWeekRule.FirstFullWeek),
        DataRow(CalendarWeekRule.FirstFourDayWeek)]
    public void BitDatePickerShouldRespectWeekNumberRule(CalendarWeekRule rule)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
            parameters.Add(p => p.ShowWeekNumbers, true);
            parameters.Add(p => p.FirstDayOfWeek, DayOfWeek.Monday);
            parameters.Add(p => p.WeekNumberRule, rule);
        });

        // The first rendered row of March 2026 with Monday as the first day of the week runs from
        // Monday, February 23rd to Sunday, March 1st (March 1st is a Sunday, so it closes that row).
        var calendar = CultureInfo.CurrentUICulture.Calendar;
        var expected = calendar.GetWeekOfYear(new DateTime(2026, 2, 23), rule, DayOfWeek.Monday);

        Assert.AreEqual(expected.ToString(), component.FindAll(".bit-dtp-wnm")[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerWeekNumbersShouldDefaultToTheFirstFullWeekRule()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
            parameters.Add(p => p.ShowWeekNumbers, true);
            parameters.Add(p => p.FirstDayOfWeek, DayOfWeek.Monday);
        });

        var calendar = CultureInfo.CurrentUICulture.Calendar;
        var expected = calendar.GetWeekOfYear(new DateTime(2026, 2, 23), CalendarWeekRule.FirstFullWeek, DayOfWeek.Monday);

        Assert.AreEqual(expected.ToString(), component.FindAll(".bit-dtp-wnm")[0].TextContent.Trim());
    }

    // ── Culture & TimeZone ────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRenderTheValueInTheGivenTimeZone()
    {
        // 2026-01-20 23:30 UTC is 2026-01-21 04:00 at UTC+04:30, so the input has to read the 21st, which
        // is the very day the calendar marks as selected.
        var timeZone = TimeZoneInfo.CreateCustomTimeZone("bit-test-tz", TimeSpan.FromMinutes(270), "bit-test-tz", "bit-test-tz");

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeZone, timeZone);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.DateFormat, "yyyy/MM/dd HH:mm");
            parameters.Add(p => p.Value, new DateTimeOffset(2026, 1, 20, 23, 30, 0, TimeSpan.Zero));
        });

        Assert.AreEqual("2026/01/21 04:00", component.Find(".bit-dtp-inp").GetAttribute("value"));
        Assert.AreEqual("21", component.Find(".bit-dtp-dbs").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerShouldRenderEveryMonthOfANonGregorianCalendar()
    {
        // A leap year of the Hebrew calendar has thirteen months, so a grid of twelve would leave one of
        // them out and the days of the last one out of reach altogether.
        var culture = CreateHebrewCulture();
        var calendar = culture.Calendar;

        // 2024-03-15 falls in the Hebrew year 5784, a leap year of thirteen months.
        var startingValue = GetLocalDate(2024, 3, 15);

        Assert.AreEqual(5784, calendar.GetYear(startingValue.DateTime));
        Assert.AreEqual(13, calendar.GetMonthsInYear(5784));

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.StartingValue, startingValue);
        });

        Assert.HasCount(13, component.FindAll(".bit-dtp-mwp .bit-dtp-pkb"));
    }

    // ── Today ─────────────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectToday()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Today, GetLocalDate(2021, 3, 15));
        });

        var todayButton = component.Find(".bit-dtp-dtd");

        Assert.AreEqual("15", todayButton.TextContent.Trim());
        Assert.AreEqual("date", todayButton.GetAttribute("aria-current"));
    }

    [TestMethod]
    public void BitDatePickerGoToTodayShouldUseTheTodayParameter()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Today, GetLocalDate(2021, 3, 15));
            parameters.Add(p => p.StartingValue, GetLocalDate(2024, 8, 10));
        });

        Assert.Contains("2024", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);

        component.Find(".bit-dtp-gtb").Click();

        Assert.Contains("2021", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);
    }

    // ── Color & Size ──────────────────────────────────────────────────────────

    [TestMethod,
        DataRow(BitColor.Primary, "bit-dtp-pri"),
        DataRow(BitColor.Secondary, "bit-dtp-sec"),
        DataRow(BitColor.Success, "bit-dtp-suc"),
        DataRow(BitColor.Error, "bit-dtp-err"),
        DataRow(BitColor.TertiaryBorder, "bit-dtp-tbr")]
    public void BitDatePickerShouldRespectColor(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains(expectedClass));
        // The callout is rendered outside of the root, so it carries the color class itself.
        Assert.IsTrue(component.Find(".bit-dtp-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-dtp-sm"),
        DataRow(BitSize.Medium, "bit-dtp-md"),
        DataRow(BitSize.Large, "bit-dtp-lg")]
    public void BitDatePickerShouldRespectSize(BitSize size, string expectedClass)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains(expectedClass));
        Assert.IsTrue(component.Find(".bit-dtp-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitDatePickerShouldNotRenderSizeClassByDefault()
    {
        var component = RenderComponent<BitDatePicker>();

        var classList = component.Find(".bit-dtp").ClassList;

        Assert.IsFalse(classList.Contains("bit-dtp-sm"));
        Assert.IsFalse(classList.Contains("bit-dtp-md"));
        Assert.IsFalse(classList.Contains("bit-dtp-lg"));
    }

    [TestMethod]
    public void BitDatePickerShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitDatePicker>();

        // An unset Color or Size publishes nothing - on the root or on the callout rendered outside it - so the public
        // --bit-DatePicker-* variables restyle the default while an explicit value, which does publish its class, wins
        // over them.
        var published = new[]
        {
            "bit-dtp-pri", "bit-dtp-sec", "bit-dtp-ter", "bit-dtp-inf", "bit-dtp-suc", "bit-dtp-wrn", "bit-dtp-swr", "bit-dtp-err",
            "bit-dtp-pbg", "bit-dtp-sbg", "bit-dtp-tbg", "bit-dtp-pfg", "bit-dtp-sfg", "bit-dtp-tfg", "bit-dtp-pbr", "bit-dtp-sbr", "bit-dtp-tbr",
            "bit-dtp-sm", "bit-dtp-md", "bit-dtp-lg",
        };

        foreach (var element in new[] { component.Find(".bit-dtp"), component.Find(".bit-dtp-cal") })
        {
            foreach (var cssClass in published)
            {
                Assert.IsFalse(element.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
            }
        }
    }

    // ── MonthPicker visibility ────────────────────────────────────────────────

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitDatePickerShouldRespectShowMonthPicker(bool isMonthPickerVisible)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowMonthPicker, isMonthPickerVisible);
        });

        Assert.HasCount(isMonthPickerVisible ? 1 : 0, component.FindAll(".bit-dtp-mwp"));
        // The day picker stays visible either way.
        Assert.HasCount(1, component.FindAll(".bit-dtp-dwp"));
    }

    [TestMethod]
    public void BitDatePickerHiddenMonthPickerShouldNotTakeOverAsOverlay()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.ShowMonthPickerAsOverlay, true);
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-mwp"));
        Assert.HasCount(1, component.FindAll(".bit-dtp-dwp"));
    }

    [TestMethod]
    public void BitDatePickerHiddenMonthPickerShouldKeepTheGoToTodayButton()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowMonthPicker, false);
        });

        Assert.HasCount(1, component.FindAll(".bit-dtp-gtb"));
    }

    [TestMethod]
    public void BitDatePickerHiddenMonthPickerShouldKeepTheTimePickerReachable()
    {
        // Standalone, so the overlay state is resolved from the parameters instead of from the width of
        // the window the callout would be measured against.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { ShowTimePickerButton = "show-time-picker" });
        });

        var toggle = component.Find(".show-time-picker");

        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));

        toggle.Click();

        Assert.HasCount(1, component.FindAll(".bit-dtp-twp"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitDatePickerTimePickerOverlayShouldTakeTheFocusAsItOpensAndHandItToADayAsItCloses(bool showMonthPicker)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // With the month picker shown, the clock takes its place and the day grid stays on screen beside it.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.ShowMonthPicker, showMonthPicker);
            parameters.Add(p => p.ShowTimePickerTitle, "Open the clock");
            parameters.Add(p => p.HideTimePickerTitle, "Close the clock");
        });

        component.Find("button[aria-label='Open the clock']").Click();

        Assert.AreEqual(showMonthPicker, component.FindAll(".bit-dtp-dwp").Count > 0);
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Calendars.focusCell"));

        component.Find("button[aria-label='Close the clock']").Click();

        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Calendars.focusCell"));
    }

    [TestMethod]
    public void BitDatePickerHiddenMonthPickerShouldNotRenderTheMonthTitleAsAToggle()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        // the day picker stays on screen instead of toggling to a month picker that is turned off
        Assert.IsEmpty(component.FindAll(".bit-dtp-dwp .bit-dtp-ptb"));
        Assert.HasCount(1, component.FindAll(".bit-dtp-dwp"));
    }

    [TestMethod]
    public void BitDatePickerMonthPickerModeShouldIgnoreShowMonthPicker()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.MonthPicker);
            parameters.Add(p => p.ShowMonthPicker, false);
        });

        Assert.HasCount(1, component.FindAll(".bit-dtp-mwp"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-dwp"));
    }

    [TestMethod]
    public void BitDatePickerYearPickerModeShouldRenderTheYearGridAlone()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.YearPicker);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 6, 15));
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-dwp"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));
        Assert.HasCount(12, component.FindAll(".bit-dtp-pkb"));
        Assert.AreEqual("2025", component.FindAll(".bit-dtp-pkb")[0].TextContent.Trim());

        // The title of the year range has no month grid to toggle to, so it is not a button.
        var title = component.Find(".bit-dtp-mwp .bit-dtp-pkh > :first-child");
        Assert.AreEqual("DIV", title.TagName);
        Assert.IsTrue(title.ClassList.Contains("bit-dtp-pkt"));
    }

    [TestMethod]
    public void BitDatePickerYearPickerModeShouldSelectTheFirstDayOfTheYear()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.YearPicker);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 6, 15));
        });

        component.FindAll(".bit-dtp-pkb").First(b => b.TextContent.Trim() == "2030").Click();

        Assert.AreEqual(new DateTime(2030, 1, 1), component.Instance.Value!.Value.Date);
        Assert.AreEqual("2030", component.Find(".bit-dtp-inp").GetAttribute("value"));

        var selected = component.FindAll(".bit-dtp-pkb").Single(b => b.GetAttribute("aria-selected") == "true");
        Assert.AreEqual("2030", selected.TextContent.Trim());
        Assert.IsTrue(selected.ClassList.Contains("bit-dtp-psm"));
    }

    [TestMethod]
    public void BitDatePickerYearPickerModeShouldNotReportAnUnselectedYearAsSelected()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Mode, BitDatePickerMode.YearPicker);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 6, 15));
        });

        Assert.IsTrue(component.FindAll(".bit-dtp-pkb").All(b => b.GetAttribute("aria-selected") == "false"));
    }

    [TestMethod]
    public void BitDatePickerYearPickerModeShouldLandOnTheFirstDayTheRangeAndTheDayRulesAllow()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.YearPicker);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.StartingValue, GetLocalDate(2027, 6, 15));
            parameters.Add(p => p.MinDate, GetLocalDate(2027, 3, 20));
            // January 1st, 2028 is a Saturday.
            parameters.Add(p => p.DisabledDaysOfWeek, new[] { DayOfWeek.Saturday, DayOfWeek.Sunday });
        });

        component.FindAll(".bit-dtp-pkb").First(b => b.TextContent.Trim() == "2027").Click();
        Assert.AreEqual(new DateTime(2027, 3, 22), component.Instance.Value!.Value.Date);

        component.FindAll(".bit-dtp-pkb").First(b => b.TextContent.Trim() == "2028").Click();
        Assert.AreEqual(new DateTime(2028, 1, 3), component.Instance.Value!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerYearPickerModeShouldDisableAYearWithoutAnAllowedDay()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.YearPicker);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 6, 15));
            parameters.Add(p => p.IsDateDisabled, (Func<DateTimeOffset, bool>)(d => d.Year == 2030));
        });

        var year2030 = component.FindAll(".bit-dtp-pkb").First(b => b.TextContent.Trim() == "2030");
        Assert.IsTrue(year2030.HasAttribute("disabled"));

        year2030.Click();
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDatePickerShouldKeepWhatIsTypedUntilTheValueMoves()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.NoValidate, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        component.AssertBoundToTheBrowsersText(Renderer, "bit-dtp-inp");

        var firstText = component.Find(".bit-dtp-inp").GetAttribute("value");

        // NoValidate leaves the value alone on a text that does not parse, and the field goes on showing that text
        // rather than the value's: the input is bound, so the text of the value would be written over the keys typed.
        component.Find(".bit-dtp-inp").Input("not a date");

        Assert.AreEqual(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero), component.Instance.Value);
        Assert.AreEqual("not a date", component.Find(".bit-dtp-inp").GetAttribute("value"));

        // A text that parses moves the value.
        component.Find(".bit-dtp-inp").Input("3/4/2024");

        Assert.AreEqual(new DateTime(2024, 3, 4), component.Instance.Value?.Date);

        // A value set from outside takes the field back.
        component.Render(parameters => parameters.Add(p => p.Value, new DateTimeOffset(2025, 2, 3, 0, 0, 0, TimeSpan.Zero)));

        var secondText = component.Find(".bit-dtp-inp").GetAttribute("value");
        Assert.AreNotEqual("not a date", secondText);
        Assert.AreNotEqual(firstText, secondText);
    }

    [TestMethod]
    public void BitDatePickerYearPickerModeShouldParseATypedYear()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Mode, BitDatePickerMode.YearPicker);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.AllowTextInput, true);
        });

        component.Find(".bit-dtp-inp").Input("2031");

        Assert.AreEqual(new DateTime(2031, 1, 1), component.Instance.Value!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerMonthPickerModeShouldSkipAFirstDayTheDayRulesDisable()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.MonthPicker);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.StartingValue, GetLocalDate(2028, 6, 15));
            // January 1st, 2028 is a Saturday.
            parameters.Add(p => p.DisabledDaysOfWeek, new[] { DayOfWeek.Saturday, DayOfWeek.Sunday });
            parameters.Add(p => p.IsDateDisabled, (Func<DateTimeOffset, bool>)(d => d.Month == 2));
        });

        component.FindAll(".bit-dtp-pkb").First().Click();
        Assert.AreEqual(new DateTime(2028, 1, 3), component.Instance.Value!.Value.Date);

        // A month without a single allowed day cannot be picked at all.
        Assert.IsTrue(component.FindAll(".bit-dtp-pkb")[1].HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitDatePickerMonthPickerModeShouldNotRenderTheTimePicker()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Mode, BitDatePickerMode.MonthPicker);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-tin"));
    }

    // ── Events ────────────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectOnSelectDate()
    {
        DateTimeOffset? selectedDate = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.OnSelectDate, (DateTimeOffset? date) => selectedDate = date);
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.IsNotNull(selectedDate);
        Assert.AreEqual(new DateTime(2026, 1, 20), selectedDate!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerShouldRespectOnMonthChange()
    {
        DateTimeOffset? changedMonth = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.OnMonthChange, (DateTimeOffset month) => changedMonth = month);
        });

        // the day picker's nav buttons: previous month, go to today, next month
        component.FindAll(".bit-dtp-dwp .bit-dtp-nbt").Last().Click();

        Assert.IsNotNull(changedMonth);
        Assert.AreEqual(new DateTime(2026, 2, 1), changedMonth!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerShouldNotFireOnMonthChangeWhenTheMonthStays()
    {
        var count = 0;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.OnMonthChange, (DateTimeOffset _) => count++);
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.AreEqual(0, count);
    }

    // ── Selection ─────────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerSelectingADayOfTheNextYearShouldKeepTheCalendarInSync()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2025, 12, 15));
        });

        // the trailing days of the December 2025 grid belong to January 2026
        var januaryDay = component.FindAll(".bit-dtp-dbt.bit-dtp-dbo").Last();

        januaryDay.Click();

        Assert.IsNotNull(component.Instance.Value);
        Assert.AreEqual(2026, component.Instance.Value!.Value.Year);
        Assert.Contains("January 2026", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);
    }

    [TestMethod]
    public void BitDatePickerMonthPickerModeShouldClampTheSelectionToMinDate()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Mode, BitDatePickerMode.MonthPicker);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.MinDate, GetLocalDate(2026, 1, 10));
        });

        component.FindAll(".bit-dtp-pkb").First().Click();

        Assert.IsNotNull(component.Instance.Value);
        Assert.AreEqual(new DateTime(2026, 1, 10), component.Instance.Value!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerReadOnlyShouldNotAllowSelectingADay()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldSelectEvenWithAOneWayBoundIsOpen()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.IsOpen, false);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.IsNotNull(component.Instance.Value);
        Assert.AreEqual(new DateTime(2026, 1, 20), component.Instance.Value!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerReadOnlyShouldReportTheDaysAsAriaDisabled()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        var day = component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20");

        Assert.AreEqual("true", day.GetAttribute("aria-disabled"));
        // still focusable, since a read-only picker can be browsed
        Assert.IsFalse(day.HasAttribute("disabled"));

        Assert.AreEqual("true", component.Find(".bit-dtp-gtn").GetAttribute("aria-disabled"));
        Assert.IsTrue(component.FindAll(".bit-dtp-tbt").All(b => b.GetAttribute("aria-disabled") == "true"));
    }

    [TestMethod]
    public void BitDatePickerTypingADateOfAnotherYearShouldMoveTheYearRange()
    {
        DateTimeOffset? value = null;
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("20/01/2030");

        // the year picker toggle of the month picker header shows the year of the typed date
        Assert.Contains("2030", component.Find(".bit-dtp-mwp .bit-dtp-ptb").TextContent);
    }

    // ── Accessibility ─────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerDayGridShouldFollowTheAriaGridPattern()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.ShowWeekNumbers, true);
        });

        Assert.IsNotNull(component.Find(".bit-dtp-grd[role='grid']"));
        Assert.IsNotNull(component.Find(".bit-dtp-dgh[role='row']"));
        Assert.IsNotEmpty(component.FindAll(".bit-dtp-dgr[role='row']"));
        Assert.IsNotEmpty(component.FindAll(".bit-dtp-wlb[role='columnheader']"));
        Assert.IsNotEmpty(component.FindAll(".bit-dtp-wnm[role='rowheader']"));
    }

    [TestMethod]
    public void BitDatePickerDayButtonsShouldHaveAnAccessibleName()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        var day = component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "15");
        var expected = new DateTime(2026, 1, 15).ToString(CultureInfo.InvariantCulture.DateTimeFormat.LongDatePattern, CultureInfo.InvariantCulture);

        Assert.AreEqual(expected, day.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerCalloutShouldBeAModalDialogOnlyWhenItFloats()
    {
        var component = RenderComponent<BitDatePicker>();

        var callout = component.Find(".bit-dtp-cac");

        Assert.AreEqual("dialog", callout.GetAttribute("role"));
        Assert.AreEqual("true", callout.GetAttribute("aria-modal"));

        component.Render(parameters => parameters.Add(p => p.Standalone, true));

        callout = component.Find(".bit-dtp-cac");

        // Standalone the calendar is part of the page, where announcing a dialog would announce one the user
        // can never leave - but it is still a group of controls the label names.
        Assert.AreEqual("group", callout.GetAttribute("role"));
        Assert.IsFalse(callout.HasAttribute("aria-modal"));
    }

    [TestMethod]
    public void BitDatePickerClearButtonShouldBeAccessible()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Value, DateTimeOffset.Now);
            parameters.Add(p => p.ClearButtonTitle, "Remove the date");
        });

        var clearButton = component.Find(".bit-dtp-clr");

        Assert.IsFalse(clearButton.HasAttribute("aria-hidden"));
        Assert.AreEqual("Remove the date", clearButton.GetAttribute("aria-label"));
        Assert.AreEqual("Remove the date", clearButton.GetAttribute("title"));
    }

    [TestMethod]
    public void BitDatePickerClearButtonShouldClearTheValueAndFireOnClear()
    {
        var onClearCount = 0;
        DateTimeOffset? value = DateTimeOffset.Now;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, v => value = v);
            parameters.Add(p => p.OnClear, () => onClearCount++);
        });

        component.Find(".bit-dtp-clr").Click();

        Assert.IsNull(value);
        Assert.AreEqual(1, onClearCount);
    }

    [TestMethod]
    public void BitDatePickerTimePickerInputsShouldHaveAccessibleNames()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimePickerHourTitle, "Saat");
            parameters.Add(p => p.TimePickerMinuteTitle, "Daghighe");
        });

        var inputs = component.FindAll(".bit-dtp-tin");

        Assert.AreEqual("Saat", inputs[0].GetAttribute("aria-label"));
        Assert.AreEqual("Daghighe", inputs[1].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerLiveRegionShouldBeEmptyWithoutAValue()
    {
        var component = RenderComponent<BitDatePicker>();

        Assert.AreEqual(string.Empty, component.Find(".bit-dtp-sdt").TextContent.Trim());
    }

    // ── Keyboard navigation ───────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldMakeExactlyOneDayFocusable()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        Assert.HasCount(1, component.FindAll(".bit-dtp-dbt[tabindex='0']"));
    }

    [TestMethod]
    public void BitDatePickerKeyboardNavigationShouldMoveFocusToNextDay()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        var focusedButton = component.Find(".bit-dtp-dbt[tabindex='0']");

        Assert.AreEqual("15", focusedButton.TextContent.Trim());

        focusedButton.KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.AreEqual("16", component.Find(".bit-dtp-dbt[tabindex='0']").TextContent.Trim());
    }

    [TestMethod,
        DataRow("ArrowLeft", "14"),
        DataRow("ArrowUp", "8"),
        DataRow("ArrowDown", "22"),
        DataRow("Home", "11"),
        DataRow("End", "17")]
    public void BitDatePickerKeyboardNavigationShouldMoveFocusWithinMonth(string key, string expectedDay)
    {
        // January 15, 2026 is a Thursday; the week starts on Sunday, January 11 and ends on Saturday, January 17
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.FirstDayOfWeek, DayOfWeek.Sunday);
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = key });

        Assert.AreEqual(expectedDay, component.Find(".bit-dtp-dbt[tabindex='0']").TextContent.Trim());
    }

    // A Dir that names no direction, under a culture that does not imply one, leaves it to the page (unset) or to the
    // content (Auto), which is read off the picker for the horizontal arrows alone.
    [TestMethod,
        DataRow(null),
        DataRow(BitDir.Auto)
    ]
    public void BitDatePickerKeyboardNavigationShouldFollowAResolvedRtl(BitDir? dir)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.AreEqual("14", component.Find(".bit-dtp-dbt[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerKeyboardNavigationShouldSkipDisabledDays()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisabledDates, [GetLocalDate(2026, 1, 16)]);
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.AreEqual("17", component.Find(".bit-dtp-dbt[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerKeyboardNavigationShouldChangeMonthOnPageDown()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "PageDown" });

        Assert.Contains("February", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);
        Assert.AreEqual("15", component.Find(".bit-dtp-dbt[tabindex='0']").TextContent.Trim());
    }

    [TestMethod,
        DataRow("PageUp", "January 2025"),
        DataRow("PageDown", "January 2027")]
    public void BitDatePickerKeyboardNavigationShouldChangeYearOnShiftPage(string key, string expectedTitle)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = key, ShiftKey = true });

        Assert.Contains(expectedTitle, component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);
        Assert.AreEqual("15", component.Find(".bit-dtp-dbt[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerKeyboardNavigationShouldReportTheMonthChange()
    {
        DateTimeOffset? changedMonth = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.OnMonthChange, (DateTimeOffset month) => changedMonth = month);
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "PageDown" });

        Assert.IsNotNull(changedMonth);
        Assert.AreEqual(new DateTime(2026, 2, 1), changedMonth!.Value.Date);
    }

    // ── Keyboard navigation of the month and year grids ───────────────────────

    [TestMethod]
    public void BitDatePickerShouldMakeExactlyOneMonthFocusable()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
        });

        var focusableMonths = component.FindAll(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']");

        Assert.HasCount(1, focusableMonths);
        Assert.AreEqual("Mar", focusableMonths[0].TextContent.Trim());
    }

    [TestMethod,
        DataRow(3, "ArrowRight", "Apr"),
        DataRow(3, "ArrowLeft", "Feb"),
        DataRow(3, "ArrowDown", "Jul"),
        DataRow(7, "ArrowUp", "Mar"),
        DataRow(3, "Home", "Jan"),
        DataRow(3, "End", "Dec")]
    public void BitDatePickerKeyboardNavigationShouldMoveFocusWithinTheMonthGrid(int startingMonth, string key, string expectedMonth)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, startingMonth, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = key });

        Assert.AreEqual(expectedMonth, component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerKeyboardNavigationShouldNotLeaveTheMonthGrid()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" });

        Assert.AreEqual("Jan", component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerKeyboardNavigationShouldSkipDisabledMonths()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
            parameters.Add(p => p.MaxDate, GetLocalDate(2026, 5, 31));
        });

        // April is next, May is the last month the range allows, and June onwards is disabled.
        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "End" });

        Assert.AreEqual("May", component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerPageKeysInTheMonthGridShouldChangeTheYear()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "PageDown" });

        Assert.Contains("2027", component.Find(".bit-dtp-mwp .bit-dtp-ptb").TextContent);

        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "PageUp" });

        Assert.Contains("2026", component.Find(".bit-dtp-mwp .bit-dtp-ptb").TextContent);
    }

    [TestMethod]
    public void BitDatePickerShouldMakeExactlyOneYearFocusable()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        var focusableYears = component.FindAll(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']");

        Assert.HasCount(1, focusableYears);
        Assert.AreEqual("2026", focusableYears[0].TextContent.Trim());
    }

    [TestMethod,
        DataRow("ArrowRight", "2027"),
        DataRow("ArrowLeft", "2025"),
        DataRow("ArrowDown", "2030"),
        DataRow("Home", "2025"),
        DataRow("End", "2036")]
    public void BitDatePickerKeyboardNavigationShouldMoveFocusWithinTheYearGrid(string key, string expectedYear)
    {
        // The year picker opens on the range that starts one year before the displayed one: 2025 - 2036.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = key });

        Assert.AreEqual(expectedYear, component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerPageKeysInTheYearGridShouldChangeTheYearRange()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "PageDown" });

        Assert.Contains("2037", component.Find(".bit-dtp-mwp .bit-dtp-ptb").TextContent);
        Assert.AreEqual("2037", component.Find(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerYearGridShouldStayReachableOutsideTheDisplayedYear()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 3, 15));
        });

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        // The next range holds no displayed year at all, so the fallback of the roving tabindex is what
        // keeps the grid in the tab sequence.
        component.FindAll(".bit-dtp-mwp .bit-dtp-nbt").Last().Click();

        Assert.HasCount(1, component.FindAll(".bit-dtp-mwp .bit-dtp-pkb[tabindex='0']"));
    }

    [TestMethod]
    public void BitDatePickerArrowKeysOnTheInputShouldOpenTheCallout()
    {
        var isOpen = false;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.IsTrue(isOpen);
    }

    [TestMethod,
        DataRow("Enter", false, false, true),
        DataRow(" ", false, false, true),
        DataRow("Enter", true, true, true),
        DataRow("Enter", true, false, false),
        DataRow(" ", true, false, false),
        DataRow("a", false, false, false),
    ]
    public void BitDatePickerEnterAndSpaceShouldOpenOnlyASelectOnlyField(string key, bool allowTextInput, bool readOnly, bool opens)
    {
        var isOpen = false;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, allowTextInput);
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = key });

        Assert.AreEqual(opens, isOpen);
    }

    [TestMethod]
    public void BitDatePickerEscapeOnTheInputShouldCloseTheCallout()
    {
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitDatePickerTabOnTheInputShouldLeaveTheCalloutToWhereTheFocusLands()
    {
        var closed = 0;
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // Whether a Tab dismisses the callout depends on where the focus lands - the clear button beside the
        // field keeps it open, a control elsewhere on the page does not - which only the JS side knows.
        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        Assert.IsTrue(isOpen);
        Assert.AreEqual(0, closed);
    }

    [TestMethod]
    public async Task BitDatePickerShouldCloseWithoutTakingTheFocusBackWhenTheJsSideDismissesIt()
    {
        var closed = 0;
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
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
    public void BitDatePickerShouldHandItsCalloutTheTabOrderAndTheFocusLeavingIt()
    {
        var component = RenderComponent<BitDatePicker>();

        component.Find(".bit-dtp-wrp").Click();

        // The callout is relocated to the end of the document while it is open, so the tab order of the page
        // does not run through it: the JS side holds the tab order inside it and dismisses it once the focus has
        // moved on from both the field and it - which only works if the toggle is asked to.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(true, toggle.Arguments[28]); // trapFocus
        Assert.AreEqual(true, toggle.Arguments[29]); // dismissOnFocusLeave
    }

    [TestMethod]
    public void BitDatePickerShouldNotTrapTheFocusInAStandaloneCallout()
    {
        RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
        });

        // Standalone there is no dialog and no overlay, so the focus is free to leave the way it leaves any
        // other part of the page: the callout is never toggled, and nothing is trapped.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Callouts.toggle"));
    }

    [TestMethod]
    public void BitDatePickerEscapeInTheCalloutShouldCloseIt()
    {
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-cal").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitDatePickerDisabledArrowKeysShouldNotOpenTheCallout()
    {
        var isOpen = false;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitDatePickerShouldMarkTheInputAsOpenedWhileTheCalloutIsOpen()
    {
        var isOpen = false;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        Assert.IsFalse(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-opn"));

        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-opn"));

        component.Find(".bit-dtp-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsFalse(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-opn"));
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldNotBeMarkedAsOpened()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.IsFalse(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-opn"));
    }

    [TestMethod]
    public void BitDatePickerPointerOpenedCalloutShouldTakeTheFocusWithIt()
    {
        var isOpen = false;

        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-wrp").Click();

        Assert.IsTrue(isOpen);
        Assert.ContainsSingle(Context.JSInterop.Invocations["BitBlazorUI.Calendars.focusCell"]);
    }

    [TestMethod]
    public void BitDatePickerPointerOpenedCalloutShouldLeaveTheFocusOnAnInputAcceptingText()
    {
        var isOpen = false;

        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-wrp").Click();

        Assert.IsTrue(isOpen);
        Assert.IsEmpty(Context.JSInterop.Invocations["BitBlazorUI.Calendars.focusCell"]);
    }

    // ── Direction ─────────────────────────────────────────────────────────────

    [TestMethod,
        DataRow(BitDir.Rtl, "rtl"),
        DataRow(BitDir.Ltr, "ltr")
    ]
    public void BitDatePickerCalloutShouldCarryTheExplicitDir(BitDir dir, string expectedDir)
    {
        // The callout is rendered outside of the root and reparented to the body, so it inherits none
        // of the direction the root declares and has to spell it out itself.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.AreEqual(expectedDir, component.Find(".bit-dtp-cal").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitDatePickerCalloutShouldCarryACultureImpliedRtl()
    {
        // A direction only the culture implies leaves no dir attribute behind to inherit, so the
        // callout carries it on the class the stylesheet turns into direction: rtl.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("fa-IR"));
            parameters.Add(p => p.IsOpen, true);
        });

        var callout = component.Find(".bit-dtp-cal");

        Assert.IsNull(callout.GetAttribute("dir"));
        Assert.IsTrue(callout.ClassList.Contains("bit-dtp-rtl"));
    }

    [TestMethod]
    public void BitDatePickerCalloutShouldRenderTheDayPickerBeforeTheMonthPicker()
    {
        // The two panels swap places in RTL through the direction of the callout alone, which only
        // works while the day picker stays the first of the two in the DOM.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.IsOpen, true);
        });

        var panels = component.FindAll(".bit-dtp-grp > div:not(.bit-dtp-sdt)");

        Assert.IsTrue(panels[0].ClassList.Contains("bit-dtp-dwp"));
        Assert.IsTrue(panels[1].ClassList.Contains("bit-dtp-dvd"));
        Assert.IsTrue(panels[2].ClassList.Contains("bit-dtp-mwp"));
    }

    // ── AutoClose ─────────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerAutoCloseShouldCloseTheCalloutOnSelection()
    {
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.IsFalse(isOpen);
    }

    [TestMethod]
    public void BitDatePickerAutoCloseShouldKeepTheCalloutOpenWithTheTimePicker()
    {
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.IsTrue(isOpen);
        Assert.IsNotNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDatePickerWithoutAutoCloseShouldKeepTheCalloutOpen()
    {
        var isOpen = true;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.AutoClose, false);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.IsTrue(isOpen);
    }

    // ── Time picker ───────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerTwelveHourClockShouldRenderTheHourOfTheMeridiem()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15, 15, 30));
        });

        var hourInput = component.FindAll(".bit-dtp-tin")[0];

        Assert.AreEqual("3", hourInput.GetAttribute("value"));
        Assert.AreEqual("1", hourInput.GetAttribute("min"));
        Assert.AreEqual("12", hourInput.GetAttribute("max"));
    }

    [TestMethod,
        DataRow(15, 30, "5", 17),
        DataRow(15, 30, "12", 12),
        DataRow(9, 30, "5", 5),
        DataRow(9, 30, "12", 0)]
    public void BitDatePickerTwelveHourClockShouldKeepTheMeridiemOfTheTypedHour(int hour, int minute, string typed, int expectedHour)
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15, hour, minute);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-dtp-tin")[0].Input(typed);

        Assert.IsNotNull(value);
        Assert.AreEqual(expectedHour, value!.Value.Hour);
        Assert.AreEqual(minute, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerTwentyFourHourClockShouldTakeTheTypedHourAsItIs()
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 15, 30);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var hourInput = component.FindAll(".bit-dtp-tin")[0];

        Assert.AreEqual("0", hourInput.GetAttribute("min"));
        Assert.AreEqual("23", hourInput.GetAttribute("max"));

        hourInput.Input("5");

        Assert.AreEqual(5, value!.Value.Hour);
    }

    [TestMethod,
        DataRow(9, 21),   // 9:30 am + pm => 9:30 pm
        DataRow(12, 12),  // 12:30 pm + pm => 12:30 pm (already pm, must not wrap to 12:30 am)
        DataRow(21, 21)]  // 9:30 pm + pm => 9:30 pm
    public void BitDatePickerPmClickShouldMoveTheTimeToThePm(int hour, int expectedHour)
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15, hour, 30);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-bpm").Click();

        Assert.IsNotNull(value);
        Assert.AreEqual(expectedHour, value!.Value.Hour);
        Assert.AreEqual(30, value!.Value.Minute);
    }

    [TestMethod,
        DataRow(21, 9),   // 9:30 pm + am => 9:30 am
        DataRow(12, 0),   // 12:30 pm + am => 12:30 am
        DataRow(0, 0)]    // 12:30 am + am => 12:30 am
    public void BitDatePickerAmClickShouldMoveTheTimeToTheAm(int hour, int expectedHour)
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15, hour, 30);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-bam").Click();

        Assert.IsNotNull(value);
        Assert.AreEqual(expectedHour, value!.Value.Hour);
        Assert.AreEqual(30, value!.Value.Minute);
    }

    // ── Text input ────────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldParseTheTypedDate()
    {
        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("20/01/2026");

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 20), value!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerShouldRejectATypedDateOutOfRange()
    {
        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Add(p => p.MinDate, GetLocalDate(2026, 1, 10));
            parameters.Add(p => p.MaxDate, GetLocalDate(2026, 1, 20));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("25/01/2026");

        Assert.IsNull(value);
    }

    [TestMethod]
    public void BitDatePickerMonthPickerModeShouldClampTheTypedMonthToMinDate()
    {
        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Mode, BitDatePickerMode.MonthPicker);
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "MM/yyyy");
            parameters.Add(p => p.MinDate, GetLocalDate(2026, 1, 10));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // January is selectable in the calendar even though its first day is before MinDate, so typing
        // it has to be clamped the same way a click on it is rather than rejected as out of range.
        component.Find(".bit-dtp-inp").Input("01/2026");

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 10), value!.Value.Date);
    }

    [TestMethod]
    public void BitDatePickerReadOnlyShouldIgnoreTheTypedDate()
    {
        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("20/01/2026");

        Assert.IsNull(value);
    }

    // ── Calendar supported range ──────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRenderTheFirstSupportedMonth()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, new CultureInfo("en-US"));
            parameters.Add(p => p.ShowWeekNumbers, true);
            parameters.Add(p => p.Value, GetLocalDate(1, 1, 15, 12));
        });

        // The days before the first supported day of the calendar cannot be represented, so the cells
        // of the week around them stay empty instead of crashing the whole render.
        Assert.IsNotNull(component.FindAll(".bit-dtp-dbt").FirstOrDefault(b => b.TextContent.Trim() == "1"));

        var prevMonthButton = component.Find("button[title='Go to previous month']");
        Assert.IsTrue(prevMonthButton.HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitDatePickerShouldRenderTheLastSupportedMonth()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, new CultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(9999, 12, 15, 12));
        });

        // The days after the last supported day of the calendar cannot be represented either.
        Assert.IsNotNull(component.FindAll(".bit-dtp-dbt").FirstOrDefault(b => b.TextContent.Trim() == "31"));

        var nextMonthButton = component.Find("button[title='Go to next month']");
        Assert.IsTrue(nextMonthButton.HasAttribute("disabled"));

        var nextYearButton = component.Find("button[title='Go to next year 10000']");
        Assert.IsTrue(nextYearButton.HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitDatePickerShouldRenderTheFirstSupportedMonthOfTheHebrewCalendar()
    {
        // The supported range of the Hebrew calendar starts in the middle of a month, so even the first
        // day of its first supported month cannot be represented as a DateTime.
        var culture = CreateHebrewCulture();
        var calendar = culture.Calendar;

        var value = calendar.MinSupportedDateTime.AddDays(10);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, culture);
            parameters.Add(p => p.ShowWeekNumbers, true);
            parameters.Add(p => p.MonthCellTemplate, month => builder => builder.AddContent(0, calendar.GetMonth(month.DateTime)));
            parameters.Add(p => p.Value, new DateTimeOffset(value, TimeZoneInfo.Local.GetUtcOffset(value)));
        });

        // The unrepresentable days at the start of the month become empty cells instead of exceptions.
        Assert.IsNotEmpty(component.FindAll(".bit-dtp-dbt"));

        var prevMonthButton = component.Find("button[title='Go to previous month']");
        Assert.IsTrue(prevMonthButton.HasAttribute("disabled"));

        // Home aims at the start of the week, which can fall before the first supported day of the
        // calendar; those days are skipped instead of throwing on the way to them.
        component.FindAll(".bit-dtp-dbt")[0].KeyDown("Home");
    }

    [TestMethod]
    public void BitDatePickerTypingADateAtTheEdgeOfTheCalendarShouldNotCrash()
    {
        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, new CultureInfo("en-US"));
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("31/12/9999");

        Assert.IsNotNull(value);
        Assert.AreEqual(9999, value!.Value.Year);
    }

    [TestMethod]
    public async Task BitDatePickerDisposeShouldNotThrow()
    {
        RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Value, DateTimeOffset.Now);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        // Disposal goes through bUnit so the component is disposed once, by the framework that owns it.
        await Context.DisposeComponentsAsync();
    }

    // ── DisablePast & DisableFuture ───────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectDisablePast()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisablePast, true);
        });

        var dayButtons = component.FindAll(".bit-dtp-dbt").Where(b => b.ClassList.Contains("bit-dtp-dbo") is false).ToList();

        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) < 15).All(b => b.HasAttribute("disabled")));
        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) >= 15).All(b => b.HasAttribute("disabled") is false));

        // The calendar opens on today's month, and the navigation cannot go into the fully disabled past.
        Assert.IsTrue(component.Find("button[title='Go to previous month']").HasAttribute("disabled"));
        Assert.IsFalse(component.Find("button[title='Go to next month']").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitDatePickerShouldRespectDisableFuture()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisableFuture, true);
        });

        var dayButtons = component.FindAll(".bit-dtp-dbt").Where(b => b.ClassList.Contains("bit-dtp-dbo") is false).ToList();

        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) > 15).All(b => b.HasAttribute("disabled")));
        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) <= 15).All(b => b.HasAttribute("disabled") is false));

        Assert.IsFalse(component.Find("button[title='Go to previous month']").HasAttribute("disabled"));
        Assert.IsTrue(component.Find("button[title='Go to next month']").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitDatePickerDisablePastShouldCombineWithMinDate()
    {
        // The later of the two bounds wins: a MinDate ahead of today is the effective bound.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.MinDate, GetLocalDate(2026, 1, 20));
            parameters.Add(p => p.DisablePast, true);
        });

        var dayButtons = component.FindAll(".bit-dtp-dbt").Where(b => b.ClassList.Contains("bit-dtp-dbo") is false).ToList();

        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) < 20).All(b => b.HasAttribute("disabled")));
        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) >= 20).All(b => b.HasAttribute("disabled") is false));
    }

    [TestMethod]
    public void BitDatePickerDisableFutureShouldCombineWithMaxDate()
    {
        // The earlier of the two bounds wins: a MaxDate before today is the effective bound.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.MaxDate, GetLocalDate(2026, 1, 10));
            parameters.Add(p => p.DisableFuture, true);
        });

        var dayButtons = component.FindAll(".bit-dtp-dbt").Where(b => b.ClassList.Contains("bit-dtp-dbo") is false).ToList();

        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) > 10).All(b => b.HasAttribute("disabled")));
        Assert.IsTrue(dayButtons.Where(b => int.Parse(b.TextContent.Trim()) <= 10).All(b => b.HasAttribute("disabled") is false));
    }

    [TestMethod]
    public void BitDatePickerDisableFutureShouldRejectATypedFutureDate()
    {
        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Culture, new CultureInfo("en-US"));
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DisableFuture, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("16/01/2026");

        Assert.IsNull(value);

        component.Find(".bit-dtp-inp").Input("15/01/2026");

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 15), value!.Value.Date);
    }

    // ── HighlightToday ────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectHighlightToday()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Today, GetLocalDate(2021, 3, 15));
            parameters.Add(p => p.HighlightToday, false);
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-dtd"));

        // Only the visual accent turns off; the day still reports itself as the current date.
        var todayButton = component.FindAll(".bit-dtp-dbt").Single(b => b.GetAttribute("aria-current") == "date");
        Assert.AreEqual("15", todayButton.TextContent.Trim());
    }

    // ── AllowDeselect ─────────────────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectAllowDeselect()
    {
        var selectCount = 0;
        DateTimeOffset? selectedDateArg = null;
        DateTimeOffset? value = GetLocalDate(2026, 1, 15);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.AllowDeselect, true);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnSelectDate, (DateTimeOffset? date) => { selectedDateArg = date; selectCount++; });
        });

        component.Find(".bit-dtp-dbs").Click();

        Assert.IsNull(value);
        Assert.AreEqual(1, selectCount);
        Assert.IsNull(selectedDateArg);

        // A deselection empties the value, so no day is marked as selected anymore.
        Assert.IsEmpty(component.FindAll(".bit-dtp-dbs"));
    }

    [TestMethod]
    public void BitDatePickerDeselectingShouldKeepTheDisplayedMonth()
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.AllowDeselect, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-dbs").Click();

        Assert.IsNull(value);

        // Clearing the value must not fling the calendar back onto today's month: the user is still
        // looking at the month of the day they just deselected.
        Assert.Contains("January 2026", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);
    }

    [TestMethod]
    public void BitDatePickerWithoutAllowDeselectReselectingShouldKeepTheValue()
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-dbs").Click();

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 15), value!.Value.Date);
    }

    // ── Callout header & footer templates ─────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRenderCalloutHeaderAndFooterTemplates()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.CalloutHeaderTemplate, "<div class=\"my-header\">header</div>");
            parameters.Add(p => p.CalloutFooterTemplate, "<div class=\"my-footer\">footer</div>");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { CalloutHeader = "header-cls", CalloutFooter = "footer-cls" });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { CalloutHeader = "color: red", CalloutFooter = "color: blue" });
        });

        var header = component.Find(".header-cls");
        var footer = component.Find(".footer-cls");

        Assert.IsNotNull(header.QuerySelector(".my-header"));
        Assert.IsNotNull(footer.QuerySelector(".my-footer"));

        Assert.AreEqual("color: red", header.GetAttribute("style"));
        Assert.AreEqual("color: blue", footer.GetAttribute("style"));

        // The header sits above the pickers of the callout, and the footer below them.
        Assert.IsTrue(header.NextElementSibling!.ClassList.Contains("bit-dtp-grp"));
        Assert.IsTrue(footer.PreviousElementSibling!.ClassList.Contains("bit-dtp-grp"));
    }

    [TestMethod]
    public void BitDatePickerShouldReportOpeningAndClosingTheCallout()
    {
        var opened = 0;
        var closed = 0;
        var isOpen = false;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.OnOpen, () => opened++);
            parameters.Add(p => p.OnClose, () => closed++);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        component.Find(".bit-dtp-wrp").Click();
        Assert.AreEqual(1, opened);
        Assert.AreEqual(0, closed);

        component.Find(".bit-dtp-ovl").Click();
        Assert.AreEqual(1, opened);
        Assert.AreEqual(1, closed);
    }

    [TestMethod]
    public async Task BitDatePickerShouldShowTheCalloutWhenIsOpenIsSetFromOutside()
    {
        var component = RenderComponent<BitDatePicker>();

        var before = Context.JSInterop.Invocations
                            .Count(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));

        // The hook does its toggling on the renderer's dispatcher rather than inline, so the queue is
        // drained before the invocations are counted.
        await component.InvokeAsync(() => Task.CompletedTask);

        var after = Context.JSInterop.Invocations
                           .Count(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        // The callout is shown and positioned from the JS side, so an IsOpen pushed in through the
        // parameter has to reach it too - otherwise the picker reports itself open while nothing appears.
        Assert.IsTrue(after > before);
    }

    [TestMethod]
    public async Task BitDatePickerShouldOpenOnTheValueMonthWhenIsOpenIsSetFromOutside()
    {
        var day = new DateTime(2026, 1, 15);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Value, new DateTimeOffset(day, TimeZoneInfo.Local.GetUtcOffset(day)));
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
        });

        // Opened by hand, walked a month past the value and closed again.
        component.Find(".bit-dtp-wrp").Click();
        component.Find(".bit-dtp-pkh .bit-dtp-nbt:last-child").Click();
        Assert.Contains("February", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);

        component.Find(".bit-dtp-ovl").Click();

        component.Render(parameters => parameters.Add(p => p.IsOpen, true));

        // The hook does its work on the renderer's dispatcher rather than inline, so the queue is
        // drained before the callout is read.
        await component.InvokeAsync(() => Task.CompletedTask);

        // An open pushed in from the outside prepares the callout exactly as a click on the field does, so
        // it comes back on the month holding the value instead of the month the last visit was left on.
        Assert.Contains("January", component.Find(".bit-dtp-pkt, .bit-dtp-ptb").TextContent);
    }

    [TestMethod]
    public void BitDatePickerHourStepShouldLayAGridOverTheDay()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 3);
            parameters.Add(p => p.ShowTimePicker, true);
            // A long delay keeps the press-and-hold spin out of the picture, so the press contributes exactly one
            // step however long a slow machine takes between the pointerdown and the pointerup.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The step lays a grid over the day - 0, 3, 6 ... 21 - rather than adding itself to whatever the hour
        // happens to be, so an hour that sits between two grid points moves onto the next one, not three past
        // itself.
        var increaseHour = component.FindAll(".bit-dtp-tbt")[0];
        increaseHour.PointerDown();
        increaseHour.PointerUp();

        Assert.AreEqual(12, value!.Value.Hour);
    }

    [TestMethod]
    public async Task BitDatePickerShouldNotStartTheContinuousSpinBeforeTheContinuousSpinDelay()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            // Longer than the press below, so the held button contributes the one step every press makes
            // and the continuous spin never starts.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-dtp-tbt")[0].PointerDown();

        // Long enough for a spin that had started to have stepped again, short enough not to hold the suite up.
        await Task.Delay(50);

        Assert.AreEqual(11, value!.Value.Hour);

        component.FindAll(".bit-dtp-tbt")[0].PointerUp();
    }

    [TestMethod]
    public async Task BitDatePickerShouldStepOnceForAClickReleasedWhileItsStepIsRendering()
    {
        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);
        using var slowRender = new SpinButtonSlowRender();

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            // Far shorter than the render of the step, which is what a click on a slow page is up against.
            parameters.Add(p => p.ContinuousSpinDelay, 50);
            parameters.Add(p => p.LabelTemplate, slowRender.Content);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await slowRender.ClickAsync(component.Instance, component.FindAll(".bit-dtp-tbt")[0], 50);

        Assert.AreEqual(11, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerMinuteStepShouldLayAGridOverTheHour()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 7);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinuteStep, 15);
            parameters.Add(p => p.ShowTimePicker, true);
            // A long delay keeps the press-and-hold spin out of the picture, so the press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var decreaseMinute = component.FindAll(".bit-dtp-tbt")[3];
        decreaseMinute.PointerDown();
        decreaseMinute.PointerUp();

        Assert.AreEqual(0, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerTimePickerButtonsShouldCarryAccessibleNames()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimePickerIncreaseHourTitle, "Up an hour");
            parameters.Add(p => p.TimePickerDecreaseHourTitle, "Down an hour");
            parameters.Add(p => p.TimePickerIncreaseMinuteTitle, "Up a minute");
            parameters.Add(p => p.TimePickerDecreaseMinuteTitle, "Down a minute");
        });

        var buttons = component.FindAll(".bit-dtp-tbt");

        Assert.AreEqual("Up an hour", buttons[0].GetAttribute("aria-label"));
        Assert.AreEqual("Up an hour", buttons[0].GetAttribute("title"));
        Assert.AreEqual("Down an hour", buttons[1].GetAttribute("aria-label"));
        Assert.AreEqual("Up a minute", buttons[2].GetAttribute("aria-label"));
        Assert.AreEqual("Down a minute", buttons[3].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerTimePickerButtonsShouldCarryDefaultAccessibleNames()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        var buttons = component.FindAll(".bit-dtp-tbt");

        Assert.AreEqual("Increase hour", buttons[0].GetAttribute("aria-label"));
        Assert.AreEqual("Decrease hour", buttons[1].GetAttribute("aria-label"));
        Assert.AreEqual("Increase minute", buttons[2].GetAttribute("aria-label"));
        Assert.AreEqual("Decrease minute", buttons[3].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerAmPmButtonsShouldReportWhichHalfOfTheDayIsSelected()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 14, 30);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        Assert.AreEqual("false", component.Find(".bit-dtp-bam").GetAttribute("aria-pressed"));
        Assert.AreEqual("true", component.Find(".bit-dtp-bpm").GetAttribute("aria-pressed"));

        component.Find(".bit-dtp-bam").Click();

        Assert.AreEqual("true", component.Find(".bit-dtp-bam").GetAttribute("aria-pressed"));
        Assert.AreEqual("false", component.Find(".bit-dtp-bpm").GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public void BitDatePickerWeekNumbersColumnHeaderShouldBeNamed()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowWeekNumbers, true);
            parameters.Add(p => p.WeekNumbersHeaderTitle, "Wk");
        });

        var header = component.Find(".bit-dtp-dgh .bit-dtp-wlb");

        Assert.AreEqual("Wk", header.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerMaxDateShouldBoundTheTimeOfTheDayItFallsOn()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var maxDate = GetLocalDate(2026, 1, 15, 9, 30);
        DateTimeOffset? value = GetLocalDate(2026, 1, 10, 18, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.MaxDate, maxDate);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "15").Click();

        Assert.AreEqual(9, value!.Value.Hour);
        Assert.AreEqual(30, value!.Value.Minute);

        var increaseHour = component.FindAll(".bit-dtp-tbt")[0];
        increaseHour.PointerDown();
        increaseHour.PointerUp();

        Assert.IsTrue(value!.Value <= maxDate, $"The time picker moved past MaxDate: {value}.");
    }

    [TestMethod]
    public void BitDatePickerMinDateShouldBoundTheTimeOfTheDayItFallsOn()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var minDate = GetLocalDate(2026, 1, 15, 9, 30);
        DateTimeOffset? value = GetLocalDate(2026, 1, 20, 6, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.MinDate, minDate);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "15").Click();

        Assert.AreEqual(9, value!.Value.Hour);
        Assert.AreEqual(30, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerNowButtonShouldStayInsideTheBounds()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // Now is pinned to the afternoon of the day MaxDate ends an hour into, rather than read off the clock: run in
        // the first hour of a day, the real now would already be inside the bound and leave the clamp untested.
        var maxDate = GetLocalDate(2026, 1, 15, 1, 0);
        DateTimeOffset? value = GetLocalDate(2026, 1, 15);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.MaxDate, maxDate);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15, 14, 30));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-gtn").Click();

        Assert.IsTrue(value!.Value <= maxDate, $"The now button moved past MaxDate: {value}.");
    }

    [TestMethod]
    public void BitDatePickerTypedHourShouldSnapToTheStepGridOnCommit()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 0, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 3);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var hourInput = component.FindAll(".bit-dtp-tin")[0];

        // The value is taken as typed while the field is being edited...
        hourInput.Input("7");
        Assert.AreEqual(7, value!.Value.Hour);

        // ...and brought onto the grid the step lays over the day once the field is committed.
        hourInput.Change("7");
        Assert.AreEqual(6, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerTypedHourShouldBeCommittedByTheBlurWhereNoChangeEventComes()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeZone, TimeZoneInfo.Utc);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.MaxDate, new DateTimeOffset(2026, 1, 15, 10, 30, 0, TimeSpan.Zero));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // WebKit fires no change event for a field the render has rewritten since it was typed in.
        component.FindAll(".bit-dtp-tin")[0].Input("25");
        Assert.AreEqual(new TimeSpan(23, 0, 0), value!.Value.TimeOfDay);

        component.FindAll(".bit-dtp-tin")[0].Blur();
        Assert.AreEqual(new TimeSpan(10, 30, 0), value!.Value.TimeOfDay);
    }

    [TestMethod]
    public void BitDatePickerBlurShouldLeaveATimeTypedBackOrAlreadyCommittedAlone()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var changes = 0;
        DateTimeOffset? value = new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 3);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.TimeZone, TimeZoneInfo.Utc);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Bind(p => p.Value, value, v => { value = v; changes++; });
        });

        // Ten is off the grid of the step, and is left there: what was typed back is no edit to commit.
        component.FindAll(".bit-dtp-tin")[0].Input("1");
        component.FindAll(".bit-dtp-tin")[0].Input("10");
        component.FindAll(".bit-dtp-tin")[0].Blur();
        Assert.AreEqual(10, value!.Value.Hour);

        component.FindAll(".bit-dtp-tin")[0].Input("7");
        component.FindAll(".bit-dtp-tin")[0].Change("7");
        Assert.AreEqual(6, value!.Value.Hour);

        var committed = changes;
        component.FindAll(".bit-dtp-tin")[0].Blur();
        Assert.AreEqual(6, value!.Value.Hour);
        Assert.AreEqual(committed, changes);
    }

    [TestMethod,
        DataRow("PageUp", 12),
        DataRow("PageDown", 8)
    ]
    public void BitDatePickerTimeInputShouldAnswerPageUpAndPageDown(string key, int expectedHour)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.HourStep, 2);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-dtp-tin")[0].KeyDown(new KeyboardEventArgs { Key = key });

        Assert.AreEqual(expectedHour, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerReadOnlyShouldRefuseATypedTime()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.FindAll(".bit-dtp-tin")[0].Input("7");

        Assert.AreEqual(10, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerParamsShouldHaveCorrectParamName()
    {
        Assert.AreEqual($"{nameof(BitParams)}.{nameof(BitDatePicker)}", BitDatePickerParams.ParamName);
    }

    [TestMethod]
    public void BitDatePickerParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitDatePickerParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitDatePickerParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitDatePickerShouldApplyCascadingParametersFromBitParams()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDatePickerParams
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                Underlined = true,
                Placeholder = "Cascaded placeholder",
                AriaLabel = "Cascaded label"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-dtp");
        var input = component.Find(".bit-dtp-inp");

        Assert.IsTrue(root.ClassList.Contains("bit-dtp-suc"));
        Assert.IsTrue(root.ClassList.Contains("bit-dtp-lg"));
        Assert.IsTrue(root.ClassList.Contains("bit-dtp-und"));
        Assert.AreEqual("Cascaded placeholder", input.GetAttribute("placeholder"));
        Assert.AreEqual("Cascaded label", input.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerCascadingParametersShouldNotResetTheViewOnEveryRender()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDatePickerParams
            {
                FixedWeeks = true,
                Standalone = true,
                ShowMonthPicker = false,
                Culture = CultureInfo.GetCultureInfo("en-US")
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, nameof(BitDatePicker.Value), (DateTimeOffset?)GetLocalDate(2026, 1, 15));
                builder.CloseComponent();
            });
        });

        component.FindAll(".bit-dtp-nbt")[1].Click();

        Assert.AreEqual("February 2026", GridName(component.Find(".bit-dtp-grd")));

        // The ancestor holding the BitParams rerenders and cascades exactly what it cascaded before, which
        // must leave the calendar on the month it was navigated to.
        component.Render();

        Assert.AreEqual("February 2026", GridName(component.Find(".bit-dtp-grd")));
    }

    [TestMethod]
    public void BitDatePickerDirectParametersShouldOverrideCascadingParameters()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDatePickerParams
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                ShowWeekNumbers = true
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, nameof(BitDatePicker.Color), BitColor.Error);
                builder.AddAttribute(2, nameof(BitDatePicker.Size), BitSize.Small);
                builder.AddAttribute(3, nameof(BitDatePicker.Standalone), true);
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-dtp");

        Assert.IsTrue(root.ClassList.Contains("bit-dtp-err"));
        Assert.IsTrue(root.ClassList.Contains("bit-dtp-sm"));

        // What the picker left unset is still filled in from the cascade.
        Assert.IsTrue(component.FindAll(".bit-dtp-wnm").Count > 0);
    }

    [TestMethod]
    public void BitDatePickerParamsUpdateParametersShouldSetAllProperties()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var maxDate = DateTimeOffset.Now.AddMonths(1);
        var minDate = DateTimeOffset.Now.AddMonths(-1);
        var today = new DateTimeOffset(2021, 3, 15, 0, 0, 0, TimeSpan.Zero);
        var startingValue = new DateTimeOffset(2021, 3, 10, 9, 30, 0, TimeSpan.Zero);

        var @params = new BitDatePickerParams
        {
            AllowDeselect = true,
            AllowTextInput = true,
            AutoClose = false,
            CalloutAriaLabel = "Cascaded callout",
            ClearButtonTitle = "Cascaded clear",
            Color = BitColor.Warning,
            ContinuousSpinDelay = 500,
            ContinuousSpinInterval = 90,
            Culture = CultureInfo.InvariantCulture,
            DateFormat = "yyyy/MM/dd",
            DisableFuture = true,
            DropDirection = BitDropDirection.All,
            ErrorMessageAriaLabel = "Cascaded error",
            FirstDayOfWeek = DayOfWeek.Monday,
            FixedWeeks = true,
            GoToTodayTitle = "Cascaded today",
            HasBorder = false,
            HighlightCurrentMonth = true,
            HighlightSelectedMonth = true,
            HighlightToday = false,
            HourStep = 2,
            IconPlacement = BitPlacement.Start,
            AllowedHours = h => h != 13,
            AllowedMinutes = m => m % 5 == 0,
            AllowedSeconds = sec => sec % 10 == 0,
            DateFormatAriaDescription = "Cascaded format {0}",
            DisallowedTimeErrorMessage = "Cascaded time",
            MaxTime = new TimeSpan(17, 30, 0),
            MinTime = new TimeSpan(9, 0, 0),
            SecondStep = 10,
            ShowSeconds = true,
            TimePickerSecondTitle = "Cascaded second",
            InvalidErrorMessage = "Cascaded invalid",
            ShowMonthPicker = false,
            Label = "Cascaded label text",
            MaxDate = maxDate,
            MinDate = minDate,
            MinuteStep = 5,
            Mode = BitDatePickerMode.MonthPicker,
            MonthPickerToggleTitle = "Cascaded month toggle",
            OutOfRangeErrorMessage = "Cascaded range",
            Placeholder = "Cascaded placeholder",
            Responsive = true,
            ShowClearButton = true,
            ShowCloseButton = true,
            ShowGoToToday = false,
            ShowNowButton = false,
            ShowOutsideDays = false,
            ShowTimePicker = true,
            ShowValidationMessage = true,
            ShowWeekNumbers = true,
            Size = BitSize.Small,
            StartingValue = startingValue,
            TimeFormat = BitTimeFormat.TwelveHours,
            TimePickerHourTitle = "Cascaded hour",
            TimePickerIncreaseHourTitle = "Cascaded increase hour",
            TimeZone = TimeZoneInfo.Utc,
            Today = today,
            Underlined = true,
            WeekNumberRule = CalendarWeekRule.FirstFourDayWeek,
            WeekNumbersHeaderTitle = "Cascaded week",
            AriaLabel = "Cascaded Label",
            Disabled = true,
            TabIndex = "5"
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.CloseComponent();
            });
        });

        var instance = component.FindComponent<BitDatePicker>().Instance;

        Assert.IsTrue(instance.AllowDeselect);
        Assert.IsTrue(instance.AllowTextInput);
        Assert.IsFalse(instance.AutoClose);
        Assert.AreEqual("Cascaded callout", instance.CalloutAriaLabel);
        Assert.AreEqual("Cascaded clear", instance.ClearButtonTitle);
        Assert.AreEqual(BitColor.Warning, instance.Color);
        Assert.AreEqual(500, instance.ContinuousSpinDelay);
        Assert.AreEqual(90, instance.ContinuousSpinInterval);
        Assert.AreEqual(CultureInfo.InvariantCulture, instance.Culture);
        Assert.AreEqual("yyyy/MM/dd", instance.DateFormat);
        Assert.IsTrue(instance.DisableFuture);
        Assert.AreEqual(BitDropDirection.All, instance.DropDirection);
        Assert.AreEqual("Cascaded error", instance.ErrorMessageAriaLabel);
        Assert.AreEqual(DayOfWeek.Monday, instance.FirstDayOfWeek);
        Assert.IsTrue(instance.FixedWeeks);
        Assert.AreEqual("Cascaded today", instance.GoToTodayTitle);
        Assert.IsFalse(instance.HasBorder);
        Assert.IsTrue(instance.HighlightCurrentMonth);
        Assert.IsTrue(instance.HighlightSelectedMonth);
        Assert.IsFalse(instance.HighlightToday);
        Assert.AreEqual(2, instance.HourStep);
        Assert.AreEqual(BitPlacement.Start, instance.IconPlacement);
        Assert.IsNotNull(instance.AllowedHours);
        Assert.IsNotNull(instance.AllowedMinutes);
        Assert.IsNotNull(instance.AllowedSeconds);
        Assert.AreEqual("Cascaded format {0}", instance.DateFormatAriaDescription);
        Assert.AreEqual("Cascaded time", instance.DisallowedTimeErrorMessage);
        Assert.AreEqual(new TimeSpan(17, 30, 0), instance.MaxTime);
        Assert.AreEqual(new TimeSpan(9, 0, 0), instance.MinTime);
        Assert.AreEqual(10, instance.SecondStep);
        Assert.IsTrue(instance.ShowSeconds);
        Assert.AreEqual("Cascaded second", instance.TimePickerSecondTitle);
        Assert.AreEqual("Cascaded invalid", instance.InvalidErrorMessage);
        Assert.IsFalse(instance.ShowMonthPicker);
        Assert.AreEqual("Cascaded label text", instance.Label);
        Assert.AreEqual(maxDate, instance.MaxDate);
        Assert.AreEqual(minDate, instance.MinDate);
        Assert.AreEqual(5, instance.MinuteStep);
        Assert.AreEqual(BitDatePickerMode.MonthPicker, instance.Mode);
        Assert.AreEqual("Cascaded month toggle", instance.MonthPickerToggleTitle);
        Assert.AreEqual("Cascaded range", instance.OutOfRangeErrorMessage);
        Assert.AreEqual("Cascaded placeholder", instance.Placeholder);
        Assert.IsTrue(instance.Responsive);
        Assert.IsTrue(instance.ShowClearButton);
        Assert.IsTrue(instance.ShowCloseButton);
        Assert.IsFalse(instance.ShowGoToToday);
        Assert.IsFalse(instance.ShowNowButton);
        Assert.IsFalse(instance.ShowOutsideDays);
        Assert.IsTrue(instance.ShowTimePicker);
        Assert.IsTrue(instance.ShowValidationMessage);
        Assert.IsTrue(instance.ShowWeekNumbers);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual(startingValue, instance.StartingValue);
        Assert.AreEqual(BitTimeFormat.TwelveHours, instance.TimeFormat);
        Assert.AreEqual("Cascaded hour", instance.TimePickerHourTitle);
        Assert.AreEqual("Cascaded increase hour", instance.TimePickerIncreaseHourTitle);
        Assert.AreEqual(TimeZoneInfo.Utc, instance.TimeZone);
        Assert.AreEqual(today, instance.Today);
        Assert.IsTrue(instance.Underlined);
        Assert.AreEqual(CalendarWeekRule.FirstFourDayWeek, instance.WeekNumberRule);
        Assert.AreEqual("Cascaded week", instance.WeekNumbersHeaderTitle);
        Assert.AreEqual("Cascaded Label", instance.AriaLabel);
        Assert.IsTrue(instance.Disabled);
        Assert.AreEqual("5", instance.TabIndex);
    }

    [TestMethod]
    public void BitDatePickerParamsUpdateParametersShouldNotOverwriteExistingValues()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var @params = new BitDatePickerParams
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            GoToTodayTitle = "Params Title"
        };

        var component = RenderComponent<BitDatePicker>(p =>
        {
            p.Add(x => x.Color, BitColor.Error);
            p.Add(x => x.Size, BitSize.Small);
            p.Add(x => x.GoToTodayTitle, "Existing Title");
        });

        var instance = component.Instance;

        @params.UpdateParameters(instance);

        Assert.AreEqual(BitColor.Error, instance.Color);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual("Existing Title", instance.GoToTodayTitle);
    }

    [TestMethod]
    public void BitDatePickerParamsShouldApplyClassesAndStyles()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDatePickerParams
            {
                Classes = new BitDatePickerClassStyles { Root = "cascaded-root" },
                Styles = new BitDatePickerClassStyles { Root = "color: red;" }
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-dtp");

        Assert.IsTrue(root.ClassList.Contains("cascaded-root"));
        Assert.Contains("color: red;", root.GetAttribute("style"));
    }

    [TestMethod,
        DataRow(1, 1),
        DataRow(2, 2),
        DataRow(3, 3),
        DataRow(0, 1),
        DataRow(9, 3)
    ]
    public void BitDatePickerMonthCountShouldRenderThatManyMonths(int monthCount, int expected)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, monthCount);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        Assert.HasCount(expected, component.FindAll(".bit-dtp-dwp"));
    }

    [TestMethod]
    public void BitDatePickerMonthCountShouldRenderConsecutiveMonths()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 3);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 11, 15));
        });

        var grids = component.FindAll(".bit-dtp-grd");

        Assert.HasCount(3, grids);
        Assert.AreEqual("November 2026", GridName(grids[0]));
        Assert.AreEqual("December 2026", GridName(grids[1]));
        Assert.AreEqual("January 2027", GridName(grids[2]));
    }

    [TestMethod]
    public void BitDatePickerMultipleMonthsShouldDropTheOutsideDays()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 2);
            parameters.Add(p => p.ShowOutsideDays, true);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        // Every rendered day belongs to the pane it is in, so no day - and no day id - appears twice.
        Assert.IsEmpty(component.FindAll(".bit-dtp-dbt.bit-dtp-dbo"));

        var ids = component.FindAll(".bit-dtp-dbt").Select(b => b.Id).ToList();
        Assert.AreEqual(ids.Count, ids.Distinct().Count());
    }

    [TestMethod]
    public void BitDatePickerMultipleMonthsShouldCarryASingleTabStop()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 3);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        Assert.HasCount(1, component.FindAll(".bit-dtp-dbt[tabindex='0']"));
    }

    [TestMethod]
    public void BitDatePickerMultipleMonthsShouldCarryOneNavigationBar()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 3);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        // One previous arrow on the first pane, one next arrow on the last.
        Assert.HasCount(2, component.FindAll(".bit-dtp-nbt"));
    }

    [TestMethod,
        DataRow(false, "February 2026"),
        DataRow(true, "April 2026")
    ]
    public void BitDatePickerPagedNavigationShouldMoveAWholeStrip(bool paged, string expectedFirstMonth)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 3);
            parameters.Add(p => p.PagedNavigation, paged);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-nbt")[1].Click();

        Assert.AreEqual(expectedFirstMonth, GridName(component.FindAll(".bit-dtp-grd")[0]));
    }

    [TestMethod]
    public void BitDatePickerPagedNavigationShouldStopOnTheMonthMaxDateFallsIn()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 2);
            parameters.Add(p => p.PagedNavigation, true);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.MaxDate, GetLocalDate(2026, 3, 15));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
        });

        component.FindAll(".bit-dtp-nbt")[1].Click();

        // A whole strip of two would land on March + April, so the move stops one month short: March is the
        // last month the bound allows, and it has to stay on screen rather than be stepped over.
        Assert.AreEqual("February 2026", GridName(component.FindAll(".bit-dtp-grd")[0]));
        Assert.AreEqual("March 2026", GridName(component.FindAll(".bit-dtp-grd")[1]));

        // And with the month of the bound on screen the strip cannot move any further forward.
        Assert.IsTrue(component.FindAll(".bit-dtp-nbt")[1].HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitDatePickerMultipleMonthsShouldStayPutWhenASecondMonthIsDeselected()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 2, 10);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 2);
            parameters.Add(p => p.AllowDeselect, true);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // The strip opens on the month of the value, so it is walked back onto January first.
        component.FindAll(".bit-dtp-nbt")[0].Click();

        Assert.AreEqual("January 2026", GridName(component.FindAll(".bit-dtp-grd")[0]));

        component.Find(".bit-dtp-dbs").Click();

        Assert.IsNull(value);

        // The deselected day is in the second pane, which the strip already shows - so the strip stays where
        // it is rather than sliding its start onto February.
        Assert.AreEqual("January 2026", GridName(component.FindAll(".bit-dtp-grd")[0]));
    }

    [TestMethod]
    public void BitDatePickerMultipleMonthsShouldStayPutWhenASecondMonthIsPickedFrom()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 2);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var februaryGrid = component.FindAll(".bit-dtp-grd")[1];
        februaryGrid.QuerySelectorAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "10").Click();

        Assert.AreEqual(new DateTime(2026, 2, 10), value!.Value.DateTime.Date);
        Assert.AreEqual("January 2026", GridName(component.FindAll(".bit-dtp-grd")[0]));
    }

    [TestMethod]
    public void BitDatePickerMultipleMonthsShouldMoveTheFocusAcrossThePanes()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.MonthCount, 2);
            parameters.Add(p => p.ShowMonthPicker, false);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 31));
        });

        component.Find(".bit-dtp-dbt[tabindex='0']").KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });

        // The first of February lives in the second pane, and the strip does not scroll to reach it.
        var focused = component.Find(".bit-dtp-dbt[tabindex='0']");
        Assert.AreEqual("1", focused.TextContent.Trim());
        Assert.AreEqual("January 2026", GridName(component.FindAll(".bit-dtp-grd")[0]));
    }

    [TestMethod]
    public void BitDatePickerShowSecondsShouldRenderTheSecondField()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.HasCount(3, component.FindAll(".bit-dtp-tin"));
        Assert.HasCount(6, component.FindAll(".bit-dtp-tbt"));

        // The colons between the fields are punctuation, not content a screen reader has to read out.
        Assert.IsTrue(component.FindAll(".bit-dtp-tdv").All(d => d.GetAttribute("aria-hidden") == "true"));
    }

    [TestMethod]
    public void BitDatePickerWithoutShowSecondsShouldNotRenderTheSecondField()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.HasCount(2, component.FindAll(".bit-dtp-tin"));
    }

    [TestMethod]
    public void BitDatePickerShowSecondsShouldPutTheSecondInTheValueAndInTheDefaultFormat()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 20, 30);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            // A long delay keeps the press-and-hold spin out of the picture, so the press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        Assert.AreEqual("30", component.FindAll(".bit-dtp-tin")[2].GetAttribute("value"));
        StringAssert.Contains(component.Find(".bit-dtp-inp").GetAttribute("value"), "10:20:30");

        var increaseSecond = component.FindAll(".bit-dtp-tbt")[4];
        increaseSecond.PointerDown();
        increaseSecond.PointerUp();

        Assert.AreEqual(31, value!.Value.Second);
    }

    [TestMethod]
    public void BitDatePickerSecondStepShouldLayAGridOverTheMinute()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 20, 7);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.SecondStep, 15);
            parameters.Add(p => p.ShowSeconds, true);
            parameters.Add(p => p.ShowTimePicker, true);
            // A long delay keeps the press-and-hold spin out of the picture, so the press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var increaseSecond = component.FindAll(".bit-dtp-tbt")[4];
        increaseSecond.PointerDown();
        increaseSecond.PointerUp();

        Assert.AreEqual(15, value!.Value.Second);
    }

    [TestMethod]
    public void BitDatePickerMinTimeAndMaxTimeShouldBoundTheHoursOfEveryDay()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 3, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AutoClose, false);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 30, 0));
            // A long delay keeps the press-and-hold spin out of the picture, so each press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // A day picked while the time is below the bound arrives inside what the bound allows.
        component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "20").Click();

        Assert.AreEqual(9, value!.Value.Hour);
        Assert.AreEqual(0, value!.Value.Minute);

        // And the spin buttons reach the other end of the range and no hour past it: like every other part of
        // a time of day, the hour wraps around to the start of what is allowed rather than running off it.
        for (var i = 0; i < 8; i++)
        {
            var increaseHour = component.FindAll(".bit-dtp-tbt")[0];
            increaseHour.PointerDown();
            increaseHour.PointerUp();
        }

        Assert.AreEqual(17, value!.Value.Hour);

        component.FindAll(".bit-dtp-tbt")[0].PointerDown();
        component.FindAll(".bit-dtp-tbt")[0].PointerUp();

        Assert.AreEqual(9, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerAllowedHoursShouldBeSkippedByTheSpinButtons()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 12, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.AllowedHours, h => h != 13);
            // A long delay keeps the press-and-hold spin out of the picture, so the press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var increaseHour = component.FindAll(".bit-dtp-tbt")[0];
        increaseHour.PointerDown();
        increaseHour.PointerUp();

        Assert.AreEqual(14, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerAllowedMinutesShouldBeSkippedByTheSpinButtons()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.AllowedMinutes, m => m % 20 == 0);
            // A long delay keeps the press-and-hold spin out of the picture, so the press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var increaseMinute = component.FindAll(".bit-dtp-tbt")[2];
        increaseMinute.PointerDown();
        increaseMinute.PointerUp();

        Assert.AreEqual(20, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerSpinButtonsShouldAnswerTheKeyboard()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // Enter and the space bar fire a click of no detail at all, and no pointer event: without the click
        // handler the buttons would be reachable by keyboard and do nothing.
        component.FindAll(".bit-dtp-tbt")[0].Click(new MouseEventArgs { Detail = 0 });

        Assert.AreEqual(11, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerSpinButtonsShouldNotStepTwiceForOnePointerPress()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            // A long delay keeps the press-and-hold spin out of the picture, so the press itself is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var increaseHour = component.FindAll(".bit-dtp-tbt")[0];
        increaseHour.PointerDown();
        increaseHour.PointerUp();
        increaseHour.Click(new MouseEventArgs { Detail = 1 });

        Assert.AreEqual(11, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerNowButtonShouldLandOnATimeThePickerOffers()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, 10, 0);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MinuteStep, 30);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15, 14, 40));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-gtn").Click();

        Assert.AreEqual(14, value!.Value.Hour);
        Assert.AreEqual(30, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerShouldRejectATypedTimeItDoesNotOffer()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.DateFormat, "yyyy/MM/dd HH:mm");
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("2026/01/15 08:00");
        Assert.IsNull(value);

        component.Find(".bit-dtp-inp").Input("2026/01/15 10:00");
        Assert.IsNotNull(value);
        Assert.AreEqual(10, value!.Value.Hour);
    }

    [TestMethod]
    public void BitDatePickerTypedFieldShouldDescribeTheFormatItExpects()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
        });

        var describedBy = component.Find(".bit-dtp-inp").GetAttribute("aria-describedby");
        Assert.IsNotNull(describedBy);
        Assert.AreEqual("Expected format: dd/MM/yyyy", component.Find($"#{describedBy}").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerWithoutTextInputShouldNotDescribeAFormat()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>();

        Assert.IsNull(component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod,
        DataRow("1/15/2026", 0, 0),
        DataRow("01/15/2026", 0, 0),
        DataRow("1/15/2026 14:05", 14, 5),
        DataRow("1/15/2026 14:05:30", 14, 5),
        DataRow("1/15/2026 2:05 PM", 14, 5)
    ]
    public void BitDatePickerShouldReadTheSpellingsOfTheSameInstant(string typed, int hour, int minute)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input(typed);

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 15), value!.Value.DateTime.Date);
        Assert.AreEqual(hour, value!.Value.Hour);
        Assert.AreEqual(minute, value!.Value.Minute);
    }

    [TestMethod,
        DataRow("1/15/2026 2:05 PM"),
        DataRow("1/15/2026 2:05 PM"),
        DataRow("1/15/2026 2:05:30 PM")
    ]
    public void BitDatePickerShouldReadAPlainSpaceWhereTheCultureWritesANarrowNoBreakSpace(string typed)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // The patterns ICU (Linux, the browser) gives en-US: the designator follows a U+202F, not a space.
        var culture = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
        culture.DateTimeFormat.ShortTimePattern = "h:mm tt";
        culture.DateTimeFormat.LongTimePattern = "h:mm:ss tt";

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Culture, culture);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input(typed);

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 15), value!.Value.DateTime.Date);
        Assert.AreEqual(14, value!.Value.Hour);
        Assert.AreEqual(5, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerWithACustomDateFormatShouldReadThatOneAlone()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("1/15/2026");
        Assert.IsNull(value);

        component.Find(".bit-dtp-inp").Input("15/01/2026");
        Assert.AreEqual(new DateTime(2026, 1, 15), value!.Value.DateTime.Date);
    }

    [TestMethod]
    public void BitDatePickerNowButtonShouldPickTodayOnAPickerWithNoValue()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15, 14, 40));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-gtn").Click();

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 1, 15), value!.Value.DateTime.Date);
        Assert.AreEqual(14, value!.Value.Hour);
        Assert.AreEqual(40, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerWithNoValueShouldShowATimeItOffers()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
        });

        // The top of the day is not a time a nine-to-five picker has, so the empty fields do not offer it.
        Assert.AreEqual("9", component.FindAll(".bit-dtp-tin")[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitDatePickerShouldKeepAnAriaDescribedbyGivenToTheInput()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-describedby"] = "app-hint" });
        });

        Assert.AreEqual("app-hint", component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));

        component.Render(parameters => parameters.Add(p => p.AllowTextInput, true));

        Assert.AreEqual("app-hint", component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDatePickerShouldReadADayTypedWithoutATimeInsideTheBounds()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.MinTime, new TimeSpan(9, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // A day with no time in it is not a day at midnight, which MinTime would refuse.
        component.Find(".bit-dtp-inp").Input("9/24/2026");

        Assert.IsNotNull(value);
        Assert.AreEqual(new DateTime(2026, 9, 24), value!.Value.DateTime.Date);
        Assert.AreEqual(9, value!.Value.Hour);
        Assert.AreEqual(0, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerWithoutSecondsShouldDropTypedSeconds()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = null;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 0, 0));
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-dtp-inp").Input("9/24/2026 17:00:45");

        Assert.IsNotNull(value);
        Assert.AreEqual(17, value!.Value.Hour);
        Assert.AreEqual(0, value!.Value.Minute);
        Assert.AreEqual(0, value!.Value.Second);
    }

    [TestMethod,
        DataRow(10, 10, false, 9, 30),
        DataRow(16, 50, true, 17, 15)
    ]
    public void BitDatePickerHourStepIntoTheHourOfABoundShouldLandOnTheBound(int hour, int minute, bool increase, int expectedHour, int expectedMinute)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        DateTimeOffset? value = GetLocalDate(2026, 1, 15, hour, minute);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.AutoClose, false);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.MinTime, new TimeSpan(9, 30, 0));
            parameters.Add(p => p.MaxTime, new TimeSpan(17, 15, 0));
            // A long delay keeps the press-and-hold spin out of the picture, so the press is exactly one step.
            parameters.Add(p => p.ContinuousSpinDelay, 60_000);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var button = component.FindAll(".bit-dtp-tbt")[increase ? 0 : 1];
        button.PointerDown();
        button.PointerUp();

        Assert.AreEqual(expectedHour, value!.Value.Hour);
        Assert.AreEqual(expectedMinute, value!.Value.Minute);
    }

    [TestMethod]
    public void BitDatePickerHighlightedDayShouldBeNamedAsOne()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.HighlightedDates, [GetLocalDate(2026, 1, 20)]);
        });

        var highlighted = component.Find(".bit-dtp-dbt.bit-dtp-dhl");

        // The mark is a background alone, so it is said in the name of the day as well.
        StringAssert.EndsWith(highlighted.GetAttribute("aria-label"), ", highlighted");
        Assert.IsTrue(component.FindAll(".bit-dtp-dbt:not(.bit-dtp-dhl)")
                               .All(b => b.GetAttribute("aria-label")!.EndsWith(", highlighted") is false));
    }

    [TestMethod]
    public void BitDatePickerHighlightedDateAriaLabelShouldBeOptional()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.HighlightedDateAriaLabel, string.Empty);
            parameters.Add(p => p.Culture, CultureInfo.GetCultureInfo("en-US"));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.HighlightedDates, [GetLocalDate(2026, 1, 20)]);
        });

        var highlighted = component.Find(".bit-dtp-dbt.bit-dtp-dhl");

        Assert.AreEqual("Tuesday, January 20, 2026", highlighted.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerInputShouldControlTheDialogItOpens()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
        });

        var controls = component.Find(".bit-dtp-inp").GetAttribute("aria-controls");

        Assert.IsNotNull(controls);
        Assert.AreEqual("dialog", component.Find($"#{controls}").GetAttribute("role"));
    }

    [TestMethod]
    public void BitDatePickerShouldDescribeTheInputWithItsMessagesInReadingOrder()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.AllowTextInput, true);
            parameters.Add(p => p.DateFormat, "dd/MM/yyyy");
            parameters.Add(p => p.Description, "Pick a weekday.");
            parameters.Add(p => p.AriaDescription, "Stored in UTC.");
            parameters.Add(p => p.ErrorMessage, "Closed on weekends.");
        });

        var ids = component.Find(".bit-dtp-inp").GetAttribute("aria-describedby")!.Split(' ');

        CollectionAssert.AreEqual(new[] { "Closed on weekends.", "Pick a weekday.", "Stored in UTC.", "Expected format: dd/MM/yyyy" },
                                  ids.Select(id => component.Find($"#{id}").TextContent.Trim()).ToArray());
    }

    [TestMethod]
    public void BitDatePickerDescriptionShouldRenderBelowTheFieldWithoutMarkingItInvalid()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Description, "Pick a weekday.");
        });

        var root = component.Find(".bit-dtp");
        var input = component.Find(".bit-dtp-inp");

        Assert.AreEqual("Pick a weekday.", component.Find(".bit-dtp-des .bit-dtp-dtx").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-dtp-des").Id, input.GetAttribute("aria-describedby"));
        Assert.IsFalse(root.ClassList.Contains("bit-inv"));
        Assert.IsNull(input.GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitDatePickerDescriptionTemplateShouldReplaceTheDescription()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Description, "Plain");
            parameters.Add(p => p.DescriptionTemplate, "<em class=\"custom-desc\">Rich</em>");
        });

        Assert.AreEqual("Rich", component.Find(".bit-dtp-des .custom-desc").TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dtx").Count);
    }

    [TestMethod]
    public void BitDatePickerErrorMessageShouldMarkItInvalidAndBeAnnounced()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>();

        var liveRegion = component.Find(".bit-dtp > [role=status]");
        Assert.AreEqual("polite", liveRegion.GetAttribute("aria-live"));
        Assert.AreEqual(string.Empty, liveRegion.TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, "Closed on weekends."));

        var root = component.Find(".bit-dtp");
        var input = component.Find(".bit-dtp-inp");

        Assert.IsTrue(root.ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        Assert.AreEqual("Closed on weekends.", component.Find(".bit-dtp-erm").TextContent.Trim());
        Assert.AreEqual("Closed on weekends.", component.Find(".bit-dtp > [role=status]").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, (string?)null));

        Assert.IsFalse(component.Find(".bit-dtp").ClassList.Contains("bit-inv"));
        Assert.IsNull(component.Find(".bit-dtp-inp").GetAttribute("aria-invalid"));
        Assert.AreEqual(0, component.FindAll(".bit-dtp-erm").Count);
    }

    [TestMethod]
    public void BitDatePickerErrorMessageTemplateShouldMarkItInvalid()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageTemplate, "<b class=\"custom-error\">Taken</b>");
        });

        Assert.AreEqual("Taken", component.Find(".bit-dtp-erm .custom-error").TextContent);
        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-dtp-inp").GetAttribute("aria-invalid"));

        // A template is free to render anything at all, so the region says the value was rejected rather than
        // staying silent and leaving the field sounding accepted.
        Assert.AreEqual("Invalid input", component.Find(".bit-dtp > [role=status]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-dtp-erm").Id, component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDatePickerErrorMessageAriaLabelShouldSpeakForTheTemplate()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, "این روز تعطیل است");
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, "<i class=\"warning-icon\"></i>");
        });

        var label = component.Find($"#{component.Find(".bit-dtp-inp").GetAttribute("aria-describedby")}");

        Assert.AreEqual("این روز تعطیل است", component.Find(".bit-dtp > [role=status]").TextContent.Trim());
        Assert.AreEqual("این روز تعطیل است", label.TextContent);
        Assert.IsTrue(label.ClassList.Contains("bit-dtp-sdt"));

        // Once the template goes, the plain text is on screen, and it is its own accessible text.
        component.Render(parameters => parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment?)null));

        Assert.AreEqual("the plain text", component.Find(".bit-dtp > [role=status]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-dtp-erm").Id, component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod, DataRow(""), DataRow("  ")]
    public void BitDatePickerBlankErrorMessageAriaLabelShouldFallBackToTheDefault(string label)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, label);
            parameters.Add(p => p.ErrorMessageTemplate, "<i class=\"warning-icon\"></i>");
        });

        Assert.AreEqual("Invalid input", component.Find(".bit-dtp > [role=status]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-dtp-erm").Id, component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDatePickerInvalidShouldOnlyBeAnnouncedWithAnErrorMessageAriaLabel()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Invalid, true);
        });

        Assert.AreEqual(string.Empty, component.Find(".bit-dtp > [role=status]").TextContent.Trim());
        Assert.IsFalse(component.Find(".bit-dtp-inp").HasAttribute("aria-describedby"));

        component.Render(parameters => parameters.Add(p => p.ErrorMessageAriaLabel, "تاریخ نامعتبر"));

        Assert.AreEqual("تاریخ نامعتبر", component.Find(".bit-dtp > [role=status]").TextContent.Trim());
        Assert.AreEqual("تاریخ نامعتبر", component.Find($"#{component.Find(".bit-dtp-inp").GetAttribute("aria-describedby")}").TextContent);
    }

    [TestMethod]
    public void BitDatePickerInvalidShouldMarkItInvalidWithoutAMessage()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-dtp-inp").GetAttribute("aria-invalid"));
        Assert.AreEqual(0, component.FindAll(".bit-dtp-erm").Count);
        Assert.IsNull(component.Find(".bit-dtp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldDescribeTheCalendarAndRenderMessagesBelowIt()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Description, "Pick a weekday.");
            parameters.Add(p => p.ErrorMessage, "Closed on weekends.");
        });

        var group = component.Find(".bit-dtp-cac");
        var ids = group.GetAttribute("aria-describedby")!.Split(' ');

        Assert.AreEqual(2, ids.Length);
        Assert.AreEqual("Closed on weekends.", component.Find($"#{ids[0]}").TextContent.Trim());
        Assert.AreEqual("Pick a weekday.", component.Find($"#{ids[1]}").TextContent.Trim());

        // The messages follow the calendar instead of sitting between its label and it.
        Assert.AreEqual(0, component.FindAll(".bit-dtp .bit-dtp-des").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-cal ~ .bit-dtp-des").Count);
    }

    [TestMethod]
    public void BitDatePickerShouldApplyTheStylesAndClassesOfItsMessages()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Description, "Pick a weekday.");
            parameters.Add(p => p.ErrorMessage, "Closed on weekends.");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles
            {
                ErrorMessageContainer = "erm-container",
                ErrorMessage = "erm-text",
                DescriptionContainer = "des-container",
                Description = "des-text"
            });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles
            {
                ErrorMessageContainer = "margin: 1px;",
                Description = "color: red;"
            });
        });

        Assert.IsTrue(component.Find(".bit-dtp-erm").ClassList.Contains("erm-container"));
        Assert.AreEqual("margin: 1px;", component.Find(".bit-dtp-erm").GetAttribute("style"));
        Assert.AreEqual(1, component.FindAll(".bit-dtp-erm .erm-text").Count);
        Assert.IsTrue(component.Find(".bit-dtp-des").ClassList.Contains("des-container"));
        Assert.IsTrue(component.Find(".bit-dtp-dtx").ClassList.Contains("des-text"));
        Assert.AreEqual("color: red;", component.Find(".bit-dtp-dtx").GetAttribute("style"));
    }

    [TestMethod]
    public void BitDatePickerShouldCascadeItsDescriptionsFromBitParams()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDatePickerParams { Description = "Cascaded", AriaDescription = "Cascaded for readers" }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, nameof(BitDatePicker.Description), "Own");
                builder.CloseComponent();
            });
        });

        Assert.AreEqual("Own", component.Find(".bit-dtp-dtx").TextContent.Trim());

        var ids = component.Find(".bit-dtp-inp").GetAttribute("aria-describedby")!.Split(' ');
        Assert.AreEqual("Cascaded for readers", component.Find($"#{ids[1]}").TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerCalloutAndOverlayShouldCarryOnlyTheirOwnStyleWhileTheRootKeepsTheWholeStyle()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "margin:1rem;--bit-DatePicker-day-radius:0; --bit-DatePicker-today-background:red");
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles
            {
                Root = "--bit-DatePicker-callout-radius:1rem",
                Callout = "--bit-DatePicker-day-radius:2px",
                Overlay = "opacity:.5"
            });
        });

        // Nothing of the root's style is written onto the popup any more: Callouts.ts carries it into the chain
        // the callout and the overlay are relocated into, so they hold exactly what the component composes.
        Assert.AreEqual("--bit-DatePicker-day-radius:2px", component.Find(".bit-dtp-cal").GetAttribute("style"));
        Assert.AreEqual("display:none;opacity:.5", component.Find(".bit-dtp-ovl").GetAttribute("style"));

        // ... and the root keeps everything it was given.
        var root = component.Find(".bit-dtp").GetAttribute("style");
        Assert.IsNotNull(root);
        StringAssert.Contains(root, "margin:1rem");
        StringAssert.Contains(root, "--bit-DatePicker-day-radius:0");
        StringAssert.Contains(root, "--bit-DatePicker-today-background:red");
        StringAssert.Contains(root, "--bit-DatePicker-callout-radius:1rem");
    }

    [TestMethod]
    public void BitDatePickerShouldKeepItsFocusedStyleOutOfThePopupStyle()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "--bit-DatePicker-today-background:red");
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles
            {
                Root = "--bit-DatePicker-callout-radius:1rem",
                Focused = "--bit-DatePicker-border-color:green"
            });
        });

        // Without a passing state applied, the root's style is all there is, and Callouts.ts reads it from there.
        Assert.IsFalse(component.Find(".bit-dtp").HasAttribute("data-bit-popup-style"));

        component.Find(".bit-dtp-wrp input").FocusIn();

        // Focused comes and goes as the focus moves between the field and the calendar, so the root names the
        // style it has without it for the chain the calendar is relocated into to copy instead.
        var root = component.Find(".bit-dtp");
        StringAssert.Contains(root.GetAttribute("style"), "--bit-DatePicker-border-color:green");
        Assert.AreEqual("--bit-DatePicker-callout-radius:1rem;--bit-DatePicker-today-background:red", root.GetAttribute("data-bit-popup-style"));

        component.Find(".bit-dtp-wrp input").FocusOut();

        Assert.IsFalse(component.Find(".bit-dtp").HasAttribute("data-bit-popup-style"));
    }

    [TestMethod]
    public void BitDatePickerShouldNameItsRootWhenItTogglesTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "--bit-DatePicker-today-background:red");
        });

        component.Find(".bit-dtp-wrp").Click();

        // The root is what Callouts.ts copies into the chain it relocates the callout and the overlay into,
        // which is how the public variables of the instance still reach them once they sit under the body.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        var rootId = component.Find(".bit-dtp").Id;

        Assert.IsFalse(string.IsNullOrEmpty(rootId));
        Assert.AreEqual(rootId, toggle.Arguments[^2]);
    }

    [TestMethod]
    public void BitDatePickerCalloutShouldCarryOnlyItsOwnStyleWithoutPublicCssVariables()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "margin:1rem");
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { Callout = "z-index:9" });
        });

        Assert.AreEqual("z-index:9", component.Find(".bit-dtp-cal").GetAttribute("style"));
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldCarryThePublicCssVariablesOfTheStyleOntoTheCalendarAndTheMessages()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Description, "Pick a weekday.");
            parameters.Add(p => p.Style, "margin:1rem;--bit-DatePicker-description-color:red");
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { Root = "--bit-DatePicker-accent-color:blue", Callout = "padding:2px", DescriptionContainer = "padding:1px" });
        });

        // A standalone calendar is never relocated, so the chain Callouts.ts carries the root's declarations through
        // is never built for it: the public variables of Style and Styles.Root are copied onto it, and onto the
        // messages that follow it, ahead of the part's own style - and nothing else of the Style travels.
        Assert.AreEqual("--bit-DatePicker-description-color:red;--bit-DatePicker-accent-color:blue;padding:2px", component.Find(".bit-dtp-cal").GetAttribute("style"));
        Assert.AreEqual("--bit-DatePicker-description-color:red;--bit-DatePicker-accent-color:blue;padding:1px", component.Find(".bit-dtp-des").GetAttribute("style"));
    }

    [TestMethod]
    public void BitDatePickerShouldCopyNothingOntoTheCalendarUnlessItIsStandalone()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Style, "--bit-DatePicker-accent-color:blue");
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { Callout = "padding:2px" });
        });

        Assert.AreEqual("padding:2px", component.Find(".bit-dtp-cal").GetAttribute("style"));
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldKeepASemicolonInsideAValueWhenItCopiesTheVariables()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Style, "--bit-DatePicker-today-background:url(data:image/png;base64,AAA);color:blue;--bit-DatePicker-accent-color:'a;b'");
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { Callout = "padding:2px" });
        });

        // A semicolon inside brackets or quotes is part of the value: cut there, the copy would leave an unclosed url(
        // or quote that swallows everything written after it on the calendar, its own style included.
        Assert.AreEqual("--bit-DatePicker-today-background:url(data:image/png;base64,AAA);--bit-DatePicker-accent-color:'a;b';padding:2px",
                        component.Find(".bit-dtp-cal").GetAttribute("style"));
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldFollowAChangeOfItsStyle()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Style, "--bit-DatePicker-accent-color:red");
        });

        Assert.AreEqual("--bit-DatePicker-accent-color:red;", component.Find(".bit-dtp-cal").GetAttribute("style"));

        // What was picked out of the Style is remembered between renders, so a new Style has to replace it.
        component.Render(parameters => parameters.Add(p => p.Style, "--bit-DatePicker-accent-color:blue"));

        Assert.AreEqual("--bit-DatePicker-accent-color:blue;", component.Find(".bit-dtp-cal").GetAttribute("style"));
    }

    // The component counts months with CultureInfo.Calendar, which has no public setter and is not
    // touched by DateTimeFormat.Calendar, so the private backing field is the only way in.
    private static CultureInfo CreateHebrewCulture()
    {
        var culture = CultureInfo.CreateSpecificCulture("he-IL");

        var calendarField = culture.GetType().GetField("_calendar", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.IsNotNull(calendarField, "CultureInfo._calendar is a runtime implementation detail; " +
                                        "update this test if the field is renamed or removed.");
        calendarField.SetValue(culture, new HebrewCalendar());

        return culture;
    }

    private static DateTimeOffset GetLocalDate(int year, int month, int day, int hour = 0, int minute = 0, int second = 0)
    {
        var dateTime = new DateTime(year, month, day, hour, minute, second);

        return new DateTimeOffset(dateTime, TimeZoneInfo.Local.GetUtcOffset(dateTime));
    }

    [TestMethod]
    public void BitDatePickerShouldFocusTheInputBeforeAnInitialIsOpenPlacesTheCallout()
    {
        RenderComponent<BitDatePicker>(parameters =>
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

    // ── The field and its chrome ──────────────────────────────────────────────

    [TestMethod]
    public void BitDatePickerShouldRespectUnderlinedHasBorderAndIconPlacement()
    {
        var component = RenderComponent<BitDatePicker>();

        var root = component.Find(".bit-dtp");

        Assert.IsFalse(root.ClassList.Contains("bit-dtp-und"));
        Assert.IsFalse(root.ClassList.Contains("bit-dtp-nbd"));
        Assert.IsFalse(root.ClassList.Contains("bit-dtp-lic"));
        Assert.IsFalse(root.ClassList.Contains("bit-dtp-sta"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Underlined, true);
            parameters.Add(p => p.HasBorder, false);
            parameters.Add(p => p.IconPlacement, BitPlacement.Start);
        });

        root = component.Find(".bit-dtp");

        Assert.IsTrue(root.ClassList.Contains("bit-dtp-und"));
        Assert.IsTrue(root.ClassList.Contains("bit-dtp-nbd"));
        Assert.IsTrue(root.ClassList.Contains("bit-dtp-lic"));
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldCarryTheValueInAHiddenInput()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.Name, "birthday");
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.DateFormat, "yyyy-MM-dd");
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["data-test"] = "carrier" });
        });

        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-sta"));
        // No field to click, no overlay to click away: the calendar below is the picker.
        Assert.IsEmpty(component.FindAll(".bit-dtp-wrp"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-ovl"));

        var carrier = component.Find("input.bit-input-hidden");

        Assert.AreEqual("2026-01-15", carrier.GetAttribute("value"));
        Assert.AreEqual("birthday", carrier.GetAttribute("name"));
        Assert.AreEqual("-1", carrier.GetAttribute("tabindex"));
        Assert.AreEqual("carrier", carrier.GetAttribute("data-test"));
        Assert.IsTrue(carrier.HasAttribute("readonly"));
    }

    [TestMethod,
        DataRow(false, true),
        DataRow(true, false)
    ]
    public void BitDatePickerShouldMarkARequiredPickerOnlyWhileEnabled(bool disabled, bool expected)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.Disabled, disabled);
        });

        // The class is what draws the asterisk after the label, which a disabled picker asks nothing for.
        Assert.AreEqual(expected, component.Find(".bit-dtp").ClassList.Contains("bit-dtp-req"));
        Assert.IsTrue(component.Find(".bit-dtp-inp").HasAttribute("required"));
    }

    [TestMethod]
    public void BitDatePickerShouldFollowTheFocusOfItsField()
    {
        var focus = 0;
        var focusIn = 0;
        var focusOut = 0;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.OnFocus, () => focus++);
            parameters.Add(p => p.OnFocusIn, () => focusIn++);
            parameters.Add(p => p.OnFocusOut, () => focusOut++);
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { Focused = "custom-focused" });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { Focused = "outline: 1px;" });
        });

        Assert.IsFalse(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-foc"));

        component.Find(".bit-dtp-inp").FocusIn();

        var root = component.Find(".bit-dtp");

        Assert.IsTrue(root.ClassList.Contains("bit-dtp-foc"));
        Assert.IsTrue(root.ClassList.Contains("custom-focused"));
        StringAssert.Contains(root.GetAttribute("style"), "outline: 1px;");
        Assert.AreEqual(1, focusIn);

        component.Find(".bit-dtp-inp").Focus();

        Assert.AreEqual(1, focus);

        component.Find(".bit-dtp-inp").FocusOut();

        root = component.Find(".bit-dtp");

        Assert.AreEqual(1, focusOut);
        Assert.IsFalse(root.ClassList.Contains("bit-dtp-foc"));
        Assert.IsFalse(root.ClassList.Contains("custom-focused"));
        Assert.IsFalse((root.GetAttribute("style") ?? string.Empty).Contains("outline: 1px;"));
    }

    [TestMethod]
    public void BitDatePickerDisabledShouldReportNoFocus()
    {
        var focusIn = 0;

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnFocusIn, () => focusIn++);
        });

        component.Find(".bit-dtp-inp").FocusIn();

        Assert.AreEqual(0, focusIn);
        Assert.IsFalse(component.Find(".bit-dtp").ClassList.Contains("bit-dtp-foc"));
    }

    [TestMethod]
    public void BitDatePickerShouldRenderItsLabelAndPlaceholder()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Label, "Birthday");
            parameters.Add(p => p.Placeholder, "Pick a day");
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { Label = "custom-label" });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { Label = "color: red;" });
        });

        var label = component.Find("label.bit-dtp-lbl");
        var input = component.Find(".bit-dtp-inp");

        Assert.AreEqual("Birthday", label.TextContent.Trim());
        Assert.AreEqual(input.Id, label.GetAttribute("for"));
        Assert.AreEqual(label.Id, input.GetAttribute("aria-labelledby"));
        Assert.IsTrue(label.ClassList.Contains("custom-label"));
        Assert.AreEqual("color: red;", label.GetAttribute("style"));
        Assert.AreEqual("Pick a day", input.GetAttribute("placeholder"));
    }

    [TestMethod]
    public void BitDatePickerWithoutALabelShouldNotLabelItsInput()
    {
        var component = RenderComponent<BitDatePicker>();

        Assert.IsEmpty(component.FindAll("label"));
        Assert.IsNull(component.Find(".bit-dtp-inp").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitDatePickerShouldRespectTheFieldIcon()
    {
        var component = RenderComponent<BitDatePicker>();

        Assert.IsTrue(component.Find(".bit-dtp-ico").ClassList.Contains("bit-icon--CalendarMirrored"));

        component.Render(parameters => parameters.Add(p => p.IconName, "Calendar"));

        Assert.IsTrue(component.Find(".bit-dtp-ico").ClassList.Contains("bit-icon--Calendar"));

        // The BitIconInfo wins when both are set, which is how an external icon library is used.
        component.Render(parameters =>
        {
            parameters.Add(p => p.IconName, "Calendar");
            parameters.Add(p => p.Icon, BitIconInfo.Css("fa-solid fa-calendar-days"));
        });

        Assert.IsTrue(component.Find(".bit-dtp-ico").ClassList.Contains("fa-calendar-days"));
        Assert.IsFalse(component.Find(".bit-dtp-ico").ClassList.Contains("bit-icon--Calendar"));
    }

    [TestMethod]
    public void BitDatePickerShouldRenderTheIconTemplateInPlaceOfTheIcon()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<b class=\"custom-icon\">x</b>");
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-ico"));
        Assert.IsNotNull(component.Find(".bit-dtp-icn .custom-icon"));
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitDatePickerShouldRespectVisibility(BitVisibility visibility, string? expectedStyle)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-dtp").GetAttribute("style") ?? string.Empty;

        if (expectedStyle is null)
        {
            Assert.IsFalse(style.Contains("visibility:hidden", StringComparison.Ordinal));
            Assert.IsFalse(style.Contains("display:none", StringComparison.Ordinal));
        }
        else
        {
            StringAssert.Contains(style, expectedStyle);
        }
    }

    [TestMethod]
    public void BitDatePickerShouldRespectClassStyleAndId()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Id, "birthday-picker");
        });

        var root = component.Find(".bit-dtp");

        Assert.AreEqual("birthday-picker", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
    }

    [TestMethod,
        DataRow(BitDir.Rtl, "rtl", true),
        DataRow(BitDir.Ltr, "ltr", false)
    ]
    public void BitDatePickerShouldRenderTheExplicitDirOnItsRoot(BitDir dir, string expected, bool rtl)
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        var root = component.Find(".bit-dtp");

        Assert.AreEqual(expected, root.GetAttribute("dir"));
        Assert.AreEqual(rtl, root.ClassList.Contains("bit-rtl"));
    }

    [TestMethod]
    public void BitDatePickerShouldWriteTabIndexAriaLabelAndNameOnItsInput()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.TabIndex, "3");
            parameters.Add(p => p.AriaLabel, "Birthday");
            parameters.Add(p => p.Name, "birthday");
        });

        var input = component.Find(".bit-dtp-inp");

        Assert.AreEqual("3", input.GetAttribute("tabindex"));
        Assert.AreEqual("Birthday", input.GetAttribute("aria-label"));
        Assert.AreEqual("birthday", input.GetAttribute("name"));
        // The root is nothing to land on or to name: the field is.
        Assert.IsFalse(component.Find(".bit-dtp").HasAttribute("tabindex"));
        Assert.IsFalse(component.Find(".bit-dtp").HasAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerShouldSplatTheInputHtmlAttributesOnTheInputAndTheHtmlAttributesOnTheRoot()
    {
        // Arbitrary HTML attributes are captured by BitComponentBase from unmatched parameters, so they are
        // supplied as raw component attributes, as real markup would.
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitDatePicker>(0);
            builder.AddAttribute(1, "data-root", "yes");
            builder.AddAttribute(2, nameof(BitDatePicker.InputHtmlAttributes), new Dictionary<string, object> { ["data-input"] = "yes" });
            builder.CloseComponent();
        });

        var root = component.Find(".bit-dtp");
        var input = component.Find(".bit-dtp-inp");

        Assert.AreEqual("yes", root.GetAttribute("data-root"));
        Assert.IsFalse(root.HasAttribute("data-input"));
        Assert.AreEqual("yes", input.GetAttribute("data-input"));
        Assert.IsFalse(input.HasAttribute("data-root"));
    }

    [TestMethod,
        DataRow(true, false, 1),
        DataRow(false, false, 0),
        DataRow(true, true, 0)
    ]
    public void BitDatePickerShouldSetUpTheSwipeOnlyWhenResponsiveAndNotStandalone(bool responsive, bool standalone, int expected)
    {
        RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Responsive, responsive);
            parameters.Add(p => p.Standalone, standalone);
        });

        // The swipe dismisses the callout, and standalone there is no callout to dismiss.
        Assert.AreEqual(expected, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Swipes.setup"));
    }

    [TestMethod]
    public void BitDatePickerShouldNotTurnTheStandaloneCalloutIntoAPanel()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Standalone, true);
        });

        // The responsive class hides a closed panel, and a standalone calendar is never opened to be shown.
        Assert.IsFalse(component.Find(".bit-dtp-cal").ClassList.Contains("bit-dtp-res"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Standalone, false);
        });

        Assert.IsTrue(component.Find(".bit-dtp-cal").ClassList.Contains("bit-dtp-res"));
    }

    [TestMethod]
    public void BitDatePickerShouldHandItsCalloutTheDropDirectionAndTheResponsiveMode()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.DropDirection, BitDropDirection.All);
            parameters.Add(p => p.Responsive, true);
        });

        component.Find(".bit-dtp-wrp").Click();

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual((int)BitResponsiveMode.Top, toggle.Arguments[7]); // responsiveMode
        Assert.AreEqual((int)BitDropDirection.All, toggle.Arguments[8]); // dropDirection
    }

    [TestMethod]
    public void BitDatePickerShouldRenderTheDayMonthAndYearCellTemplates()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            // Today, so the calendar opens on January 2026 and today is the day in the tab sequence.
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.DayCellTemplate, d => $"<span class=\"day-cell\">{d.Day}</span>");
            parameters.Add(p => p.MonthCellTemplate, m => $"<span class=\"month-cell\">{m.Month}</span>");
            parameters.Add(p => p.YearCellTemplate, y => $"<span class=\"year-cell\">{y}</span>");
        });

        Assert.AreEqual(component.FindAll(".bit-dtp-dbt").Count, component.FindAll(".bit-dtp-dbt .day-cell").Count);
        Assert.AreEqual("15", component.Find(".bit-dtp-dbt[tabindex='0'] .day-cell").TextContent);
        Assert.HasCount(12, component.FindAll(".bit-dtp-mwp .month-cell"));
        Assert.AreEqual("1", component.FindAll(".bit-dtp-mwp .month-cell")[0].TextContent);

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        Assert.HasCount(12, component.FindAll(".bit-dtp-mwp .year-cell"));
        Assert.AreEqual("2025", component.FindAll(".bit-dtp-mwp .year-cell")[0].TextContent);
    }

    [TestMethod]
    public void BitDatePickerShouldNameItsNavigationButtonsWithTheGivenTitles()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.GoToPrevMonthTitle, "Back a month");
            parameters.Add(p => p.GoToNextMonthTitle, "On a month");
            parameters.Add(p => p.GoToPrevYearTitle, "Back to {0}");
            parameters.Add(p => p.GoToNextYearTitle, "On to {0}");
            parameters.Add(p => p.YearPickerToggleTitle, "Pick a year of {0}");
            parameters.Add(p => p.YearRangePickerToggleTitle, "Pick a month of {0} to {1}");
            parameters.Add(p => p.GoToPrevYearRangeTitle, "Back to {0}-{1}");
            parameters.Add(p => p.GoToNextYearRangeTitle, "On to {0}-{1}");
        });

        foreach (var title in new[] { "Back a month", "On a month", "Back to 2025", "On to 2027", "Pick a year of 2026" })
        {
            Assert.AreEqual(title, component.Find($"button[title='{title}']").GetAttribute("aria-label"));
        }

        component.Find(".bit-dtp-mwp .bit-dtp-ptb").Click();

        // The year picker opens on the range that starts one year before the displayed one: 2025 - 2036.
        foreach (var title in new[] { "Pick a month of 2025 to 2036", "Back to 2013-2024", "On to 2037-2048" })
        {
            Assert.AreEqual(title, component.Find($"button[title='{title}']").GetAttribute("aria-label"));
        }
    }

    [TestMethod]
    public void BitDatePickerShouldShowTheMonthPickerAsAnOverlayWhenAsked()
    {
        // Standalone, so the overlay state comes from the parameters instead of the width of the window.
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowMonthPickerAsOverlay, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.StartingValue, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.MonthPickerToggleTitle, "Months of {0}");
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-mwp"));

        // The month title is the way into the overlay, and says so.
        var toggle = component.Find(".bit-dtp-dwp .bit-dtp-ptb");

        Assert.AreEqual("Months of January 2026", toggle.GetAttribute("title"));
        Assert.AreEqual("Months of January 2026", toggle.GetAttribute("aria-label"));

        toggle.Click();

        // The overlay takes the day picker's place rather than sitting beside it.
        Assert.HasCount(1, component.FindAll(".bit-dtp-mwp"));
        Assert.IsEmpty(component.FindAll(".bit-dtp-dwp"));
    }

    [TestMethod]
    public void BitDatePickerShouldNameTheCloseButtonWithItsTitle()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowCloseButton, true);
            parameters.Add(p => p.CloseButtonTitle, "Shut the calendar");
        });

        var close = component.Find("button[title='Shut the calendar']");

        Assert.AreEqual("Shut the calendar", close.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitDatePickerShouldNameTheTimePickerToggleWithItsTitles()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowTimePickerAsOverlay, true);
            parameters.Add(p => p.ShowTimePickerTitle, "Show the clock");
            parameters.Add(p => p.HideTimePickerTitle, "Hide the clock");
        });

        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));

        var show = component.Find("button[aria-label='Show the clock']");

        Assert.AreEqual("Show the clock", show.GetAttribute("title"));

        show.Click();

        Assert.HasCount(1, component.FindAll(".bit-dtp-twp"));

        var hide = component.Find("button[aria-label='Hide the clock']");

        Assert.AreEqual("Hide the clock", hide.GetAttribute("title"));

        hide.Click();

        Assert.IsEmpty(component.FindAll(".bit-dtp-twp"));
    }

    [TestMethod]
    public void BitDatePickerShouldApplyTheClassesAndStylesOfTodayAndTheSelectedDay()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Today, GetLocalDate(2026, 1, 15));
            parameters.Add(p => p.Value, GetLocalDate(2026, 1, 20));
            parameters.Add(p => p.Classes, new BitDatePickerClassStyles { TodayDayButton = "custom-today", SelectedDayButton = "custom-selected", DayButton = "custom-day" });
            parameters.Add(p => p.Styles, new BitDatePickerClassStyles { TodayDayButton = "color: red;", SelectedDayButton = "color: blue;", DayButton = "padding: 1px;" });
        });

        var today = component.Find(".bit-dtp-dtd");
        var selected = component.Find(".bit-dtp-dbs");
        var other = component.FindAll(".bit-dtp-dbt").First(b => b.TextContent.Trim() == "10");

        Assert.IsTrue(today.ClassList.Contains("custom-today"));
        Assert.IsTrue(today.ClassList.Contains("custom-day"));
        Assert.IsFalse(today.ClassList.Contains("custom-selected"));
        StringAssert.Contains(today.GetAttribute("style"), "color: red;");
        StringAssert.Contains(today.GetAttribute("style"), "padding: 1px;");

        Assert.IsTrue(selected.ClassList.Contains("custom-selected"));
        Assert.IsFalse(selected.ClassList.Contains("custom-today"));
        StringAssert.Contains(selected.GetAttribute("style"), "color: blue;");

        Assert.IsTrue(other.ClassList.Contains("custom-day"));
        Assert.IsFalse(other.ClassList.Contains("custom-today"));
        Assert.IsFalse(other.ClassList.Contains("custom-selected"));
        Assert.AreEqual("padding: 1px;", other.GetAttribute("style"));
    }

    // The messages a typed text is refused with name the field - by its DisplayName ahead of the name of the bound
    // property - and tell an unreadable text from a day the picker itself refuses.
    [TestMethod]
    public void BitDatePickerShouldNameTheFieldInItsParsingMessages()
    {
        var model = new BitDatePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderComponent<CascadingValue<EditContext>>(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, nameof(BitDatePicker.AllowTextInput), true);
                builder.AddAttribute(2, nameof(BitDatePicker.DateFormat), "dd/MM/yyyy");
                builder.AddAttribute(3, nameof(BitDatePicker.DisplayName), "Birthday");
                builder.AddAttribute(4, nameof(BitDatePicker.DisabledDaysOfWeek), new[] { DayOfWeek.Saturday });
                builder.AddAttribute(5, nameof(BitDatePicker.Value), model.Value);
                builder.AddAttribute(6, nameof(BitDatePicker.ValueChanged), EventCallback.Factory.Create<DateTimeOffset?>(this, v => model.Value = v));
                builder.AddAttribute(7, nameof(BitDatePicker.ValueExpression), (Expression<Func<DateTimeOffset?>>)(() => model.Value));
                builder.CloseComponent();
            }));
        });

        component.Find(".bit-dtp-inp").Input("nonsense");

        CollectionAssert.AreEqual(new[] { "The Birthday field is not valid." }, editContext.GetValidationMessages().ToArray());
        Assert.IsNull(model.Value);

        // 17 January 2026 is a Saturday: readable, but a day the calendar disables.
        component.Find(".bit-dtp-inp").Input("17/01/2026");

        CollectionAssert.AreEqual(new[] { "The Birthday field is not an allowed date." }, editContext.GetValidationMessages().ToArray());
        Assert.IsNull(model.Value);

        component.Find(".bit-dtp-inp").Input("16/01/2026");

        Assert.IsEmpty(editContext.GetValidationMessages());
        Assert.AreEqual(new DateTime(2026, 1, 16), model.Value!.Value.Date);
    }

    [TestMethod]
    public async Task BitDatePickerDisposeShouldReleaseItsJsResources()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
        });

        var calloutId = component.Find(".bit-dtp-cal").Id;

        // Disposal goes through bUnit so the component is disposed once, by the framework that owns it.
        await Context.DisposeComponentsAsync();

        // The keys, the swipe and the relocated callout are all registered under the callout's id, and released by it.
        foreach (var identifier in new[] { "BitBlazorUI.Callouts.clear", "BitBlazorUI.Swipes.dispose", "BitBlazorUI.Calendars.dispose" })
        {
            var call = Context.JSInterop.Invocations.Single(i => i.Identifier == identifier);

            Assert.AreEqual(calloutId, call.Arguments[0]);
        }
    }

    // ── The BitParams cascade ─────────────────────────────────────────────────

    // Whether one picker's callout is open, and the rejection the app asserted on it, are the state of that picker.
    private static readonly string[] _notCascaded =
    [
        nameof(BitDatePicker.CascadingParameters),
        nameof(BitDatePicker.ErrorMessage),
        nameof(BitDatePicker.ErrorMessageTemplate),
        nameof(BitDatePicker.Invalid),
        nameof(BitDatePicker.IsOpen),
    ];

    [TestMethod]
    public void BitDatePickerParamsShouldCarryEveryParameterThatIsNotPerPicker()
    {
        // The parameters of the input base and of the component base are carried by the base params classes.
        var baseParameters = typeof(BitInputBase<DateTimeOffset?>).GetProperties().Select(p => p.Name).ToHashSet();

        var parameters = typeof(BitDatePicker).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                              .Where(p => p.GetCustomAttribute<ParameterAttribute>() is not null)
                                              // An event is wired per picker, never cascaded.
                                              .Where(p => IsEventCallback(p.PropertyType) is false)
                                              .Select(p => p.Name)
                                              .Where(n => baseParameters.Contains(n) is false && _notCascaded.Contains(n) is false);

        foreach (var name in parameters)
        {
            Assert.IsNotNull(typeof(BitDatePickerParams).GetProperty(name), $"BitDatePickerParams has no {name}.");
        }
    }

    [TestMethod]
    public void BitDatePickerParamsUpdateParametersShouldIgnoreANullPicker()
    {
        var @params = new BitDatePickerParams { Color = BitColor.Success };

        @params.UpdateParameters(null!);
    }

    [TestMethod]
    public void BitDatePickerShouldTakeTheCalloutHtmlAttributesFromTheCascadeUnlessItWroteItsOwn()
    {
        var cascaded = new List<IBitComponentParams>
        {
            new BitDatePickerParams { CalloutHtmlAttributes = new Dictionary<string, object> { ["data-cascaded"] = "yes" } }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, cascaded);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.CloseComponent();
            });
        });

        Assert.AreEqual("yes", component.Find(".bit-dtp-cac").GetAttribute("data-cascaded"));

        // A dictionary the picker wrote for itself is its choice, which the cascade leaves alone.
        var own = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, cascaded);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, nameof(BitDatePicker.CalloutHtmlAttributes), new Dictionary<string, object> { ["data-own"] = "yes" });
                builder.CloseComponent();
            });
        });

        Assert.AreEqual("yes", own.Find(".bit-dtp-cac").GetAttribute("data-own"));
        Assert.IsFalse(own.Find(".bit-dtp-cac").HasAttribute("data-cascaded"));
    }

    [TestMethod]
    public void BitDatePickerParamsShouldMergeTheHtmlAttributes()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitDatePickerParams
            {
                HtmlAttributes = new Dictionary<string, object> { ["data-cascaded"] = "yes", ["data-both"] = "from-cascade" }
            }]);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, "data-both", "from-instance");
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-dtp");

        Assert.AreEqual("yes", root.GetAttribute("data-cascaded"));
        // What the instance wrote for itself is never replaced by the cascade.
        Assert.AreEqual("from-instance", root.GetAttribute("data-both"));
    }

    private static bool IsEventCallback(Type type)
    {
        return type == typeof(EventCallback) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EventCallback<>));
    }

    [TestMethod]
    public void BitDatePickerStartingOpenShouldShowTheDayPickerBesideTheTimePicker()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        // An initial IsOpen opens onto the state a click opens onto: the day grid with the time picker beside it,
        // rather than the time picker alone.
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);
        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.getBodyWidth"));
    }

    [TestMethod]
    public void BitDatePickerStartingOpenShouldFitTheMonthsToTheViewport()
    {
        Context.JSInterop.Setup<decimal>("BitBlazorUI.Utils.getBodyWidth").SetResult(320m);

        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MonthCount, 2);
        });

        // The extra months are dropped instead of being laid out side by side past the edge of the viewport.
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
    }

    [TestMethod]
    public void BitDatePickerShouldLeaveSelectingTheTimeInputsToTheScript()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowSeconds, true);
        });

        var inputs = component.FindAll(".bit-dtp-tin");
        Assert.AreEqual(3, inputs.Count);

        foreach (var input in inputs)
        {
            input.Focus();
        }

        // The script selects the text as the focus lands (see Calendars.ts): a select() from .NET a round trip later
        // would pull the focus back onto an input a quick Tab has already left.
        Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.selectText"));
    }

    [TestMethod]
    public void BitDatePickerShouldOpenOnTheMonthOfACascadedToday()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitDatePickerParams
                {
                    Culture = CultureInfo.InvariantCulture,
                    TimeZone = TimeZoneInfo.Utc,
                    Today = new DateTimeOffset(2024, 3, 15, 10, 0, 0, TimeSpan.Zero),
                }
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.AddAttribute(1, nameof(BitDatePicker.IsOpen), true);
                builder.CloseComponent();
            });
        });

        // The view is built while initializing, so the cascaded Today has to be in by then - one applied after it would
        // highlight its day on a calendar showing the month of the real clock.
        Assert.AreEqual("date", component.Find("[id$='-day-2024-03-15']").GetAttribute("aria-current"));
        Assert.AreEqual("March 2024", component.FindAll(".bit-dtp-dwp .bit-dtp-pkt, .bit-dtp-dwp .bit-dtp-ptb")[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDatePickerParamsShouldCarryTheInputStatesOfAForm()
    {
        var @params = new BitDatePickerParams { ReadOnly = true, Required = true };

        // The params of the picker derive from the ones every input's params do, so a form-wide BitParams reaches it
        // the way it reaches a BitTextField.
        Assert.IsInstanceOfType<BitInputBaseParams<DateTimeOffset?>>(@params);

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDatePicker>(0);
                builder.CloseComponent();
            });
        });

        var picker = component.FindComponent<BitDatePicker>().Instance;

        Assert.IsTrue(picker.ReadOnly);
        Assert.IsTrue(picker.Required);
    }

    // A title that is only text names the days grid of its month, and the grid says the picker is disabled: the
    // dimmed title is then read as a part of the unavailable control rather than as text failing its contrast.
    [TestMethod]
    public void BitDatePickerDaysGridShouldBeNamedByTheTitleOfItsMonth()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Culture, CultureInfo.InvariantCulture);
            parameters.Add(p => p.Disabled, true);
        });

        var title = component.Find(".bit-dtp-pkt");
        var grid = component.Find(".bit-dtp-grd");
        Assert.IsFalse(string.IsNullOrEmpty(title.GetAttribute("id")));
        Assert.AreEqual(title.GetAttribute("id"), grid.GetAttribute("aria-labelledby"));
        Assert.IsNull(grid.GetAttribute("aria-label"));
        Assert.AreEqual("true", grid.GetAttribute("aria-disabled"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        Assert.IsNull(component.Find(".bit-dtp-grd").GetAttribute("aria-disabled"));
    }

    // The name of a days grid: its month title where that title is only text (aria-labelledby), else its aria-label.
    private static string? GridName(AngleSharp.Dom.IElement grid)
    {
        var labelledBy = grid.GetAttribute("aria-labelledby");
        if (string.IsNullOrEmpty(labelledBy)) return grid.GetAttribute("aria-label");

        AngleSharp.Dom.INode root = grid;
        while (root.Parent is not null) root = root.Parent;
        return ((AngleSharp.Dom.IParentNode)root).QuerySelector($"[id='{labelledBy}']")?.TextContent.Trim();
    }

    [TestMethod]
    public async Task BitDatePickerStandaloneShouldFoldTheMonthPickerWhileItsContainerIsTooNarrow()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Calendars.watchWidth", _ => true).SetResult(true);

        var component = RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true));

        // The month picker opens over the days from their title, as in a callout on a narrow viewport.
        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-dtp-mwp").Count));
        component.Find(".bit-dtp-dwp .bit-dtp-ptb").Click();
        Assert.AreEqual(1, component.FindAll(".bit-dtp-mwp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dwp").Count);

        // A render of the parent, or a new value, does not lay it out beside the days again.
        component.Render(parameters => parameters.Add(p => p.StartingValue, new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.AreEqual(0, component.FindAll(".bit-dtp-mwp").Count);

        // The container has grown.
        await component.InvokeAsync(() => component.Instance._OnWidthChange(false, false));
        Assert.AreEqual(1, component.FindAll(".bit-dtp-mwp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
    }

    [TestMethod]
    public async Task BitDatePickerStandaloneShouldFoldTheTimePickerWhileItsContainerIsTooNarrow()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);

        await component.InvokeAsync(() => component.Instance._OnWidthChange(true, false));

        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-twp").Count);

        component.Find(".bit-dtp-nbt[title='Show time picker']").Click();
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldShowTheMonthsWhenItsModeChangesWhileFolded()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Calendars.watchWidth", i => (bool)i.Arguments[2]!).SetResult(true);
        Context.JSInterop.Setup<bool>("BitBlazorUI.Calendars.watchWidth", i => (bool)i.Arguments[2]! is false).SetResult(false);

        var component = RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true));
        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-dtp-mwp").Count));

        // The watch ends, as a picker of months has a single pane, and the end of it does not send that pane away.
        component.Render(parameters => parameters.Add(p => p.Mode, BitDatePickerMode.MonthPicker));

        Assert.AreEqual(1, component.FindAll(".bit-dtp-mwp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dwp").Count);
    }

    [TestMethod]
    public void BitDatePickerShouldWatchTheWidthOnlyWhereThereIsAPaneToFold()
    {
        int Watches() => Context.JSInterop.Invocations["BitBlazorUI.Calendars.watchWidth"].Count;

        // A callout is fitted to the viewport as it opens, and a picker whose month picker is an overlay already, or is not
        // there, has one pane.
        RenderComponent<BitDatePicker>();
        RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true).Add(p => p.ShowMonthPickerAsOverlay, true));
        RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true).Add(p => p.ShowMonthPicker, false));
        Assert.AreEqual(0, Watches());

        var component = RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true));
        Assert.AreEqual(1, Watches());

        // A render that lays the panes out as before asks for nothing; whatever makes them wider or narrower has them
        // measured again.
        component.Render();
        Assert.AreEqual(1, Watches());

        component.Render(parameters => parameters.Add(p => p.Size, BitSize.Large));
        Assert.AreEqual(2, Watches());

        component.Render(parameters => parameters.Add(p => p.ShowWeekNumbers, true));
        Assert.AreEqual(3, Watches());

        component.Render(parameters => parameters.Add(p => p.MonthCount, 2));
        Assert.AreEqual(4, Watches());
        Assert.AreEqual(true, Context.JSInterop.Invocations["BitBlazorUI.Calendars.watchWidth"].Last().Arguments[2]);

        // The watch ends once there is nothing left to fold.
        component.Render(parameters => parameters.Add(p => p.ShowMonthPickerAsOverlay, true));
        Assert.AreEqual(false, Context.JSInterop.Invocations["BitBlazorUI.Calendars.watchWidth"].Last().Arguments[2]);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitDatePickerStandaloneShouldWatchTheWidthAgainAfterTheCallIsLost(bool isDisconnected)
    {
        int Watches() => Context.JSInterop.Invocations["BitBlazorUI.Calendars.watchWidth"].Count;

        // The connection is down, or the call is not answered in time.
        Exception lost = isDisconnected ? new JSDisconnectedException("offline") : new TaskCanceledException();
        Context.JSInterop.Setup<bool>("BitBlazorUI.Calendars.watchWidth", _ => true).SetException(lost);

        var component = RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true));
        Assert.AreEqual(1, Watches());
        Assert.AreEqual(1, component.FindAll(".bit-dtp-mwp").Count);

        // The connection is back, and the layout is still the one the lost call was made for.
        Context.JSInterop.Setup<bool>("BitBlazorUI.Calendars.watchWidth", _ => true).SetResult(true);
        component.Render();
        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-dtp-mwp").Count));
        Assert.AreEqual(2, Watches());

        // The call that got through is not made again.
        component.Render();
        Assert.AreEqual(2, Watches());
    }

    [TestMethod]
    public void BitDatePickerStandaloneShouldMeasureItsPanesSideBySideWhenTheirLayoutChangesWhileFolded()
    {
        // What was on screen as each watch began: the script can only measure panes that are there.
        var isMonthPickerShown = new List<bool>();
        IRenderedComponent<BitDatePicker>? component = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Calendars.watchWidth", _ =>
        {
            if (component is not null) isMonthPickerShown.Add(component.FindAll(".bit-dtp-mwp").Count == 1);
            return true;
        }).SetResult(true);

        component = RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true));
        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-dtp-mwp").Count));

        component.Render(parameters => parameters.Add(p => p.Size, BitSize.Large));

        component.WaitForAssertion(() => Assert.AreEqual(0, component.FindAll(".bit-dtp-mwp").Count));
        Assert.IsTrue(isMonthPickerShown.Count > 0 && isMonthPickerShown.All(shown => shown), "The panes of a folded picker were measured.");
    }

    [TestMethod]
    public async Task BitDatePickerStandaloneShouldKeepItsFoldedTimePickerOpenWhileTheTimeIsSet()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.Value, new DateTimeOffset(2024, 3, 1, 9, 0, 0, TimeSpan.Zero));
        });

        await component.InvokeAsync(() => component.Instance._OnWidthChange(true, false));
        component.Find(".bit-dtp-nbt[title='Show time picker']").Click();

        // A new value is what every step of the time makes.
        component.Render(parameters => parameters.Add(p => p.Value, new DateTimeOffset(2024, 3, 1, 10, 0, 0, TimeSpan.Zero)));
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dwp").Count);

        // It goes back beside the days with the room for it, and is folded away again without it.
        await component.InvokeAsync(() => component.Instance._OnWidthChange(false, false));
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);

        await component.InvokeAsync(() => component.Instance._OnWidthChange(true, false));
        Assert.AreEqual(0, component.FindAll(".bit-dtp-twp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
    }

    [TestMethod]
    public async Task BitDatePickerStandaloneWithoutAMonthPickerShouldShowTheFoldedTimePickerInPlaceOfTheDays()
    {
        var component = RenderComponent<BitDatePicker>(parameters =>
        {
            parameters.Add(p => p.Standalone, true);
            parameters.Add(p => p.ShowTimePicker, true);
            parameters.Add(p => p.ShowMonthPicker, false);
        });

        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dvd").Count);

        await component.InvokeAsync(() => component.Instance._OnWidthChange(true, false));
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-twp").Count);

        // Alone, it has nothing to be divided from.
        component.Find(".bit-dtp-nbt[title='Show time picker']").Click();
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtp-twp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-dvd").Count);

        component.Find(".bit-dtp-nbt[title='Hide time picker']").Click();
        Assert.AreEqual(1, component.FindAll(".bit-dtp-dwp").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtp-twp").Count);
    }

    [TestMethod]
    public async Task BitDatePickerStandaloneShouldHandTheFocusOverOnlyWhenFoldingTakesItAway()
    {
        int Focuses() => Context.JSInterop.Invocations["BitBlazorUI.Calendars.focusCell"].Count;

        var component = RenderComponent<BitDatePicker>(parameters => parameters.Add(p => p.Standalone, true));

        // The focus is elsewhere on the page, or in the days.
        await component.InvokeAsync(() => component.Instance._OnWidthChange(true, false));
        await component.InvokeAsync(() => component.Instance._OnWidthChange(false, true));
        Assert.AreEqual(0, Focuses());

        // It is in the month picker, which goes away.
        await component.InvokeAsync(() => component.Instance._OnWidthChange(true, true));
        component.WaitForAssertion(() => Assert.AreEqual(1, Focuses()));
        StringAssert.Contains((string)Context.JSInterop.Invocations["BitBlazorUI.Calendars.focusCell"].Last().Arguments[0]!, "-day-");
    }
}
