using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FullCalendar;

/// <summary>
/// Covers the calendar's clock (<see cref="BitFullCalendar.TimeProvider"/>), the background and blocking events, the
/// length of the draft the toolbar's add button hands out, and the toast's live regions.
/// </summary>
[TestClass]
public class BitFullCalendarBackgroundAndClockTests : BunitTestContext
{
    // A Wednesday, far enough from the real today that a test reading the system clock would fail.
    private static readonly DateTime Anchor = new(2031, 6, 18);

    private static List<BitFullCalendarEvent> Events() =>
    [
        new() { Id = "1", Title = "Standup", StartDate = Anchor.AddHours(9), EndDate = Anchor.AddHours(10) },
        new() { Id = "lunch", Title = "Lunch", StartDate = Anchor.AddHours(12), EndDate = Anchor.AddHours(13), IsBackground = true, IsBlocking = true },
        new() { Id = "holiday", Title = "Holiday", StartDate = Anchor.AddDays(1), EndDate = Anchor.AddDays(1), IsAllDay = true, IsBackground = true },
        new() { Id = "upkeep", Title = "Upkeep", StartDate = Anchor.AddHours(15), EndDate = Anchor.AddHours(16), Resource = "r1", IsBlocking = true },
    ];

    private IRenderedComponent<BitFullCalendar> RenderCalendar(Action<ComponentParameterCollectionBuilder<BitFullCalendar>>? configure = null)
    {
        return RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, Events());
            parameters.Add(p => p.CultureName, "en-US");
            parameters.Add(p => p.TimeProvider, new FixedTimeProvider(Anchor.AddHours(11)));
            configure?.Invoke(parameters);
        });
    }

    #region Clock

    [TestMethod]
    public void BitFullCalendarShouldOpenOnTheTodayOfItsTimeProvider()
    {
        var component = RenderCalendar();

        Assert.AreEqual(Anchor, component.Instance.State.SelectedDate);
        Assert.AreEqual(Anchor, component.Instance.State.Today);
    }

    [TestMethod]
    public void BitFullCalendarShouldMarkAndReturnToTheTodayOfItsTimeProvider()
    {
        var component = RenderCalendar(p => p.Add(x => x.DefaultDate, Anchor.AddMonths(-2)));

        component.Instance.GoToToday();
        Assert.AreEqual(Anchor, component.Instance.State.SelectedDate);

        component.WaitForAssertion(() =>
        {
            var today = component.Find(".bit-bfc-month-cell-day.today");
            Assert.AreEqual(Anchor.Day.ToString(), today.TextContent.Trim());
        });
    }

    [TestMethod]
    public void BitFullCalendarShouldKeepADefaultDateOverTheClock()
    {
        var component = RenderCalendar(p => p.Add(x => x.DefaultDate, Anchor.AddDays(-40)));

        Assert.AreEqual(Anchor.AddDays(-40), component.Instance.State.SelectedDate);
    }

    [TestMethod]
    public void BitFullCalendarShouldReportTheRangeAClockChangeMovesTo()
    {
        var ranges = new List<BitFullCalendarDateChangeEventArgs>();
        var component = RenderCalendar(p => p.Add(x => x.OnDateChange, (BitFullCalendarDateChangeEventArgs r) => ranges.Add(r)));
        ranges.Clear();

        component.Render(p => p.Add(x => x.TimeProvider, new FixedTimeProvider(Anchor.AddMonths(1).AddHours(11))));

        Assert.AreEqual(Anchor.AddMonths(1), component.Instance.State.SelectedDate);
        component.WaitForAssertion(() => Assert.IsTrue(ranges.Any(r => r.Start <= Anchor.AddMonths(1) && r.End >= Anchor.AddMonths(1))));
    }

    [TestMethod]
    public void BitFullCalendarShouldNotRecomputeForANewProviderReadingTheSameClock()
    {
        var component = RenderCalendar();
        var notified = 0;
        component.Instance.State.OnStateChanged += () => notified++;

        // A provider created inline is a new instance on every render, though it reads the same clock.
        component.Render(p => p.Add(x => x.TimeProvider, new FixedTimeProvider(Anchor.AddHours(11))));

        Assert.AreEqual(0, notified);
        Assert.AreEqual(Anchor, component.Instance.State.SelectedDate);
    }

    // The stylesheet hides the label of an hour the current time is drawn over by these distances, in hours below the
    // current-time line.
    [TestMethod]
    [DataRow(0, 10, 55, "en-US", "10:00 -0.9167|11:00 0.0833")]
    [DataRow(0, 11, 0, "en-US", "11:00 0.0000")]
    [DataRow(0, 11, 3, "en-US", "11:00 -0.0500|12:00 0.9500")]
    [DataRow(0, 11, 3, "fa-IR", "11:00 -0.0500|12:00 0.9500")]
    [DataRow(8, 10, 27, "en-US", "10:00 -0.4500|11:00 0.5500")]
    public void BitFullCalendarHourLabelsShouldTellHowFarFromTheCurrentTimeTheyAre(int startHour, int hour, int minute, string culture, string expected)
    {
        var component = RenderDayAt(new BitFullCalendarSettings { VisibleStartHour = startHour }, hour, minute, culture);

        var labels = component.FindAll(".bit-bfc-time-slot-label-near-now").Select(l =>
        {
            var gap = Regex.Match(l.GetAttribute("style")!, @"^--bit-bfc-now-hour-gap:calc\(var\(--bit-bfc-hour-height, 96px\) \* (-?[\d.]+)\);$");
            return $"{l.TextContent.Trim()} {gap.Groups[1].Value}";
        });

        Assert.AreEqual(expected, string.Join("|", labels));
        Assert.AreEqual(expected.Split('|').Length, component.FindAll(".bit-bfc-time-slot-label[style]").Count);
    }

    [TestMethod]
    public void BitFullCalendarHourLabelsShouldNotGiveWayToACurrentTimeThatIsNotDrawn()
    {
        var component = RenderDayAt(new BitFullCalendarSettings { ShowCurrentTimeIndicator = false }, 10, 55);

        Assert.AreEqual(0, component.FindAll(".bit-bfc-time-slot-label-near-now").Count);
    }

    // The week view draws the current time inside today's column, away from the hour labels.
    [TestMethod]
    public void BitFullCalendarHourLabelsOfTheWeekViewShouldNotGiveWayToTheCurrentTime()
    {
        var component = RenderDayAt(new BitFullCalendarSettings(), 10, 55, view: BitFullCalendarView.Week);

        Assert.AreEqual(1, component.FindAll(".bit-bfc-timeline").Count);
        Assert.AreEqual(0, component.FindAll(".bit-bfc-time-slot-label-near-now").Count);
    }

    [TestMethod]
    public void BitFullCalendarNowIndicatorShouldFollowAChangeOfTheVisibleHours()
    {
        var component = RenderDayAt(new BitFullCalendarSettings(), 10, 30);

        component.Render(p => p.Add(x => x.Settings, new BitFullCalendarSettings { VisibleStartHour = 8 }));

        component.WaitForAssertion(() => StringAssert.Contains(component.Find(".bit-bfc-timeline").GetAttribute("style"), "* 2.5000)"));
    }

    [TestMethod]
    [DataRow(0, 0, 60_000)]
    [DataRow(12, 250, 47_750)]
    [DataRow(59, 999, 1)]
    public void GetTimeToNextMinuteShouldEndAsTheClockShowsANewMinute(int second, int millisecond, int expected)
    {
        var now = Anchor.AddHours(10).AddSeconds(second).AddMilliseconds(millisecond);

        Assert.AreEqual(expected, BitFullCalendarHelpers.GetTimeToNextMinute(now).TotalMilliseconds);
    }

    private IRenderedComponent<BitFullCalendar> RenderDayAt(BitFullCalendarSettings settings, int hour, int minute, string culture = "en-US",
                                                            BitFullCalendarView view = BitFullCalendarView.Day)
        => RenderComponent<BitFullCalendar>(p =>
        {
            p.Add(x => x.CultureName, culture);
            p.Add(x => x.DefaultView, view);
            p.Add(x => x.Settings, settings);
            p.Add(x => x.TimeProvider, new FixedTimeProvider(Anchor.AddHours(hour).AddMinutes(minute)));
        });

    #endregion

    #region Background events

    [TestMethod]
    public void BitFullCalendarShouldKeepBackgroundEventsOutOfTheEventList()
    {
        var component = RenderCalendar();
        var state = component.Instance.State;

        CollectionAssert.AreEquivalent(new[] { "1", "upkeep" }, state.Events.Select(e => e.Id).ToArray());
        CollectionAssert.AreEquivalent(new[] { "lunch", "holiday" }, state.BackgroundEvents.Select(e => e.Id).ToArray());
    }

    [TestMethod]
    public void BitFullCalendarShouldDrawBackgroundEventsAsInertBandsInTheTimeGrid()
    {
        var component = RenderCalendar(p => p.Add(x => x.DefaultView, BitFullCalendarView.Week));

        var bands = component.FindAll(".bit-bfc-bg-event");
        var lunch = bands.Single(b => b.TextContent.Contains("Lunch"));
        Assert.IsNull(lunch.GetAttribute("role"));
        Assert.IsNull(lunch.GetAttribute("tabindex"));
        Assert.AreEqual("true", lunch.GetAttribute("aria-hidden"), "the slots speak the band while the grid is editable");
        Assert.IsTrue(lunch.ClassList.Contains("bit-bfc-bg-event-blocking"));

        // The all-day holiday fills the next day's whole column, and is named in that day's sticky header instead of at
        // 00:00, which the grid usually has scrolled away.
        var holidayBand = bands.Single(b => b.TextContent.Contains("Lunch") is false);
        Assert.AreEqual(string.Empty, holidayBand.TextContent.Trim(), "the holiday band carries no title of its own");
        var label = component.Find(".bit-bfc-week-header .bit-bfc-bg-event-label");
        Assert.AreEqual("Holiday", label.TextContent.Trim());

        // Neither is an event card the keyboard or the pointer could pick up.
        Assert.IsFalse(component.FindAll("[data-bit-bfc-event]").Any(e => e.GetAttribute("data-bit-bfc-event") is "lunch" or "holiday"));
    }

    [TestMethod]
    public void BitFullCalendarShouldSpeakABackgroundEventWithTheSlotsItCovers()
    {
        var component = RenderCalendar(p => p.Add(x => x.DefaultView, BitFullCalendarView.Day));

        var covered = component.FindAll("[role=button][aria-label]")
                               .Where(s => s.GetAttribute("aria-label")!.EndsWith(", Lunch", StringComparison.Ordinal))
                               .ToList();
        Assert.AreEqual(2, covered.Count, "12:00 and 12:30 lie under the lunch band");
    }

    [TestMethod]
    public void BitFullCalendarShouldTintOnlyTheWholeDaysABackgroundEventCovers()
    {
        var component = RenderCalendar();

        var tinted = component.FindAll(".bit-bfc-bg-event-day");
        Assert.AreEqual(1, tinted.Count, "the timed lunch break has no clock axis to be drawn on in the month grid");
        StringAssert.Contains(tinted[0].TextContent, "Holiday");
    }

    [TestMethod]
    public void BitFullCalendarShouldLeaveBackgroundTitlesReadableWhenReadOnly()
    {
        var component = RenderCalendar(p =>
        {
            p.Add(x => x.DefaultView, BitFullCalendarView.Week);
            p.Add(x => x.ReadOnly, true);
        });

        Assert.IsTrue(component.FindAll(".bit-bfc-bg-event").All(b => b.HasAttribute("aria-hidden") is false));
    }

    #endregion

    #region Blocking

    [TestMethod]
    public void BitFullCalendarShouldRefuseARangeOverlappingABlockingEvent()
    {
        var state = RenderCalendar().Instance.State;

        Assert.IsTrue(state.AllowEventOverlap, "blocking holds even while overlaps are allowed");
        Assert.AreEqual(BitFullCalendarChangeRefusal.Blocked, state.ValidateRange("1", Anchor.AddHours(12).AddMinutes(30), Anchor.AddHours(14), null));
        Assert.AreEqual(BitFullCalendarChangeRefusal.Blocked, state.ValidateRange("1", Anchor.AddHours(12), Anchor.AddHours(13), "r2"),
                        "a blocker without a resource blocks every resource");
        Assert.AreEqual(BitFullCalendarChangeRefusal.None, state.ValidateRange("1", Anchor.AddHours(13), Anchor.AddHours(14), null),
                        "the end is exclusive");
    }

    [TestMethod]
    public void BitFullCalendarShouldBlockOnlyTheResourceOfAResourceBlocker()
    {
        var state = RenderCalendar().Instance.State;

        Assert.AreEqual(BitFullCalendarChangeRefusal.Blocked, state.ValidateRange("1", Anchor.AddHours(15), Anchor.AddHours(16), "r1"));
        Assert.AreEqual(BitFullCalendarChangeRefusal.None, state.ValidateRange("1", Anchor.AddHours(15), Anchor.AddHours(16), "r2"));
        Assert.AreEqual(BitFullCalendarChangeRefusal.None, state.ValidateRange("upkeep", Anchor.AddHours(15), Anchor.AddHours(16), "r1"),
                        "an event never blocks itself");
    }

    [TestMethod]
    public void BitFullCalendarShouldNotCountANonBlockingBackgroundEventAsAnOverlap()
    {
        var state = RenderCalendar(p => p.Add(x => x.Settings, new BitFullCalendarSettings { AllowEventOverlap = false })).Instance.State;

        Assert.AreEqual(BitFullCalendarChangeRefusal.None, state.ValidateRange("1", Anchor.AddDays(1).AddHours(9), Anchor.AddDays(1).AddHours(10), null),
                        "the holiday is context, not a booking");
        Assert.AreEqual(BitFullCalendarChangeRefusal.Overlap, state.ValidateRange("new", Anchor.AddHours(9), Anchor.AddHours(10), null));
    }

    [TestMethod]
    public void BitFullCalendarShouldRefuseADropOntoABlockingEvent()
    {
        var state = RenderCalendar().Instance.State;

        var standup = state.Events.Single(e => e.Id == "1");
        state.StartDrag(standup);
        var refusal = state.HandleDrop(Anchor, 12, 0);

        Assert.AreEqual(BitFullCalendarChangeRefusal.Blocked, refusal);
        Assert.AreEqual(Anchor.AddHours(9), state.Events.Single(e => e.Id == "1").StartDate, "the event stays where it was");
    }

    [TestMethod]
    public void BitFullCalendarShouldRefuseARangeOnARecurringBlockerOutsideTheVisibleRange()
    {
        var state = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events,
            [
                new()
                {
                    Id = "break", Title = "Break", StartDate = Anchor.AddHours(12), EndDate = Anchor.AddHours(13), IsBlocking = true,
                    Recurrence = new() { Frequency = BitFullCalendarRecurrenceFrequency.Daily }
                },
                new()
                {
                    Id = "sync", Title = "Sync", StartDate = Anchor.AddHours(9), EndDate = Anchor.AddHours(10),
                    Recurrence = new() { Frequency = BitFullCalendarRecurrenceFrequency.Daily }
                },
            ]);
            parameters.Add(p => p.CultureName, "en-US");
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Day);
            parameters.Add(p => p.DefaultDate, Anchor);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { AllowEventOverlap = false });
        }).Instance.State;

        // Ten days ahead lies beyond the week of padding the day view expands its series over.
        var later = Anchor.AddDays(10);
        Assert.AreEqual(BitFullCalendarChangeRefusal.Blocked, state.ValidateRange("new", later.AddHours(12).AddMinutes(15), later.AddHours(12).AddMinutes(45), null));
        Assert.AreEqual(BitFullCalendarChangeRefusal.Overlap, state.ValidateRange("new", later.AddHours(9), later.AddHours(10), null));
        Assert.AreEqual(BitFullCalendarChangeRefusal.None, state.ValidateRange("new", later.AddHours(14), later.AddHours(15), null));
    }

    #endregion

    #region Drafts and notices

    [TestMethod]
    public void BitFullCalendarShouldHandOutAOneSlotDraftFromTheAddButton()
    {
        BitFullCalendarEvent? draft = null;
        var component = RenderCalendar(p =>
        {
            p.Add(x => x.Settings, new BitFullCalendarSettings { SlotDurationMinutes = 15 });
            p.Add(x => x.OnAddClick, (BitFullCalendarEvent? e) => draft = e);
        });

        component.Find(".bit-bfc-btn-primary").Click();

        Assert.IsNotNull(draft);
        Assert.AreEqual(TimeSpan.FromMinutes(15), draft.Duration);
    }

    [TestMethod]
    public void BitFullCalendarShouldRenderItsLiveRegionsBeforeAnyNotice()
    {
        var component = RenderCalendar();

        Assert.AreEqual(1, component.FindAll(".bit-bfc-toast-container [role=alert]").Count);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-toast-container [role=status]").Count);
    }

    #endregion

    private sealed class FixedTimeProvider(DateTime localNow) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(localNow, DateTimeKind.Utc));
    }
}
