using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// What a component keeps from one render to the next instead of working it out again follows everything it is made of
/// (C1 of docs/plans/Performance/04-core-components.md).
/// </summary>
[TestClass]
public class BitRenderCacheTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIServices();
    }

    private static readonly DateTimeOffset LateUtc = new(2026, 5, 15, 23, 30, 0, TimeSpan.Zero);

    private static readonly TimeZoneInfo Ahead = TimeZoneInfo.CreateCustomTimeZone("ahead", TimeSpan.FromHours(3), "ahead", "ahead");

    [TestMethod]
    public void TheDaysOfACalendarShouldFollowItsTimeZoneAndItsCulture()
    {
        var english = new CultureInfo("en-US");
        var component = RenderComponent<BitCalendar>(p => p.Add(c => c.Value, LateUtc).Add(c => c.TimeZone, TimeZoneInfo.Utc).Add(c => c.Culture, english));

        Assert.EndsWith("-day-2026-05-15", component.Find(".bit-cal-dbs").Id!);
        Assert.AreEqual("Friday, May 15, 2026", component.Find(".bit-cal-dbs").GetAttribute("aria-label"));

        component.Render(p => p.Add(c => c.TimeZone, Ahead));
        Assert.EndsWith("-day-2026-05-16", component.Find(".bit-cal-dbs").Id!);

        component.Render(p => p.Add(c => c.Culture, new CultureInfo("de-DE")));
        Assert.AreEqual("Samstag, 16. Mai 2026", component.Find(".bit-cal-dbs").GetAttribute("aria-label"));

        component.Render(p => p.Add(c => c.Id, "other"));
        Assert.AreEqual("other-day-2026-05-16", component.Find(".bit-cal-dbs").Id);
    }

    [TestMethod]
    public void TheDaysOfADatePickerShouldFollowItsTimeZoneAndItsCulture()
    {
        var component = RenderComponent<BitDatePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.Value, LateUtc)
                                                             .Add(c => c.TimeZone, TimeZoneInfo.Utc).Add(c => c.Culture, new CultureInfo("en-US")));

        Assert.AreEqual("Friday, May 15, 2026", component.Find(".bit-dtp-dbs").GetAttribute("aria-label"));

        component.Render(p => p.Add(c => c.TimeZone, Ahead).Add(c => c.Culture, new CultureInfo("de-DE")));
        Assert.AreEqual("Samstag, 16. Mai 2026", component.Find(".bit-dtp-dbs").GetAttribute("aria-label"));
        Assert.HasCount(1, component.FindAll(".bit-dtp-dbs"));
    }

    [TestMethod]
    public void TheDaysOfADateRangePickerShouldFollowItsBoundsPastWhatIsKept()
    {
        var component = RenderComponent<BitDateRangePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.TimeZone, TimeZoneInfo.Utc)
                                                                  .Add(c => c.Styles, new BitDateRangePickerClassStyles { StartDayButton = "color:red", DayButton = "margin:0" }));

        // More dates one after another than are kept, each compared with every day of the grid.
        for (var day = 10; day < 25; day++)
        {
            var start = new DateTimeOffset(2026, 5, day, 12, 0, 0, TimeSpan.Zero);
            component.Render(p => p.Add(c => c.Value, new BitDateRangePickerValue { StartDate = start, EndDate = start.AddDays(2) }).Add(c => c.MaxDate, start.AddDays(3)));

            Assert.EndsWith($"-day-2026-05-{day}", component.Find(".bit-dtrp-dss").Id!);
            Assert.EndsWith($"-day-2026-05-{day + 2}", component.Find(".bit-dtrp-dse").Id!);
            Assert.IsTrue(component.Find($"[id$='-day-2026-05-{day + 4}']").HasAttribute("disabled"));
        }

        Assert.AreEqual("color:red;margin:0", component.Find(".bit-dtrp-dss").GetAttribute("style"));
        Assert.AreEqual("margin:0", component.Find(".bit-dtrp-dse").GetAttribute("style"));
    }

    [TestMethod]
    public void AMultiSelectListBoxShouldFollowValuesChangedInPlace()
    {
        List<string?> values = ["b"];
        var component = RenderComponent<BitListBox<BitListBoxItem<string>, string>>(p => p.Add(c => c.MultiSelect, true).Add(c => c.Values, values)
            .Add(c => c.Items, [new() { Text = "A", Value = "a" }, new() { Text = "B", Value = "b" }, new() { Text = "None", Value = null }]));

        Assert.AreEqual("false,true,false", Selected());

        values[0] = "a";
        values.Add(null);
        component.Render(p => p.Add(c => c.AriaLabel, "again"));

        Assert.AreEqual("true,false,true", Selected());
        Assert.AreEqual("0", component.FindAll("[role=option]")[0].GetAttribute("tabindex"));

        string Selected() => string.Join(',', component.FindAll("[role=option]").Select(o => o.GetAttribute("aria-selected")));
    }

    [TestMethod]
    public void TheInputsOfAnOtpInputShouldFollowTheirFormatAndTheirCount()
    {
        var component = RenderComponent<BitOtpInput>(p => p.Add(c => c.Length, 3));
        Assert.AreEqual("2 of 3", Name(1));

        component.Render(p => p.Add(c => c.InputAriaLabelFormat, "{0}/{1}"));
        Assert.AreEqual("2/3", Name(1));

        component.Render(p => p.Add(c => c.Length, 5));
        Assert.AreEqual("5/5", Name(4));

        string? Name(int index) => component.FindAll("input")[index].GetAttribute("aria-label");
    }

    [TestMethod]
    [DataRow("resume", "Re\u0301sume\u0301 r\u00e9sum\u00e9", "r\u00e9sum\u00e9")]
    [DataRow("か", "xxが", "が")]
    [DataRow("strasse", "Straße \ud83d\ude00 Strässe", "Strässe")]
    public void ASearchThatIgnoresDiacriticsShouldCutTheTextWhereItMatched(string term, string item, string match)
    {
        var component = RenderComponent<BitSearchBox>(p => p.Add(c => c.SuggestItems, [item, "other"]).Add(c => c.SuggestIgnoreDiacritics, true)
                                                            .Add(c => c.HighlightSuggestItems, true).Add(c => c.Immediate, true).Add(c => c.MinSuggestTriggerChars, 1));

        component.Find("input").FocusIn();
        component.Find("input").Input(term);

        component.WaitForAssertion(() => Assert.AreEqual(match, component.Find("mark").TextContent));
        Assert.HasCount(1, component.FindAll("[role=option]"));
    }
}
