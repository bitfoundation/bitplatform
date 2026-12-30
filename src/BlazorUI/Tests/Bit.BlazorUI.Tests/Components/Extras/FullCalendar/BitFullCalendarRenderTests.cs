using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bit.BlazorUI.Tests.Performance;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FullCalendar;

/// <summary>
/// What the FullCalendar's grids cost to render: the slots of the week and day views hear the pointer enter only while a
/// range is being picked, and keep their handlers from one render to the next; the month view works its cells' events out
/// for every day at once - each day's list what the cell would have found for itself - leaves the events far from its
/// grid out of the layout, and follows a change of how many rows a cell shows.
/// </summary>
[TestClass]
public class BitFullCalendarRenderTests : BunitTestContext
{
    private static readonly CultureInfo EnUs = new("en-US");

    private IRenderedComponent<BitFullCalendar> Render(BitFullCalendarView view, BitFullCalendarSettings? settings = null, List<BitFullCalendarEvent>? events = null)
        => RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, events ?? []);
            parameters.Add(p => p.Settings, settings ?? new BitFullCalendarSettings { VisibleStartHour = 8, VisibleEndHour = 10 });
            parameters.Add(p => p.DefaultView, view);
        });

    private static IReadOnlyList<AngleSharp.Dom.IElement> Slots(IRenderedComponent<BitFullCalendar> component)
        => component.FindAll(".bit-bfc-hour-slot, .bit-bfc-hour-row-half");

    [TestMethod]
    [DataRow(BitFullCalendarView.Week)]
    [DataRow(BitFullCalendarView.Day)]
    public void ASlotShouldHearThePointerEnterOnlyWhileARangeIsPicked(BitFullCalendarView view)
    {
        var component = Render(view);
        var gridSelector = view == BitFullCalendarView.Week ? ".bit-bfc-timegrid-days" : ".bit-bfc-timegrid";
        Assert.IsTrue(Slots(component).All(s => s.HasAttribute("blazor:onmouseenter") is false), "A pass over the grid is heard nowhere.");
        Assert.IsFalse(component.Find(gridSelector).HasAttribute("blazor:onmouseleave"), "Nor is the pointer leaving it.");

        Slots(component)[0].MouseDown();
        Assert.IsTrue(Slots(component).All(s => s.HasAttribute("blazor:onmouseenter")), "A range being picked hears every slot.");

        Slots(component)[1].MouseEnter();
        Assert.AreEqual(2, component.FindAll(".bit-bfc-slot-selected").Count);

        component.Find(gridSelector).MouseLeave();
        Assert.IsTrue(Slots(component).All(s => s.HasAttribute("blazor:onmouseenter") is false));
        Assert.IsFalse(component.Find(gridSelector).HasAttribute("blazor:onmouseleave"));
        Assert.AreEqual(0, component.FindAll(".bit-bfc-slot-selected").Count);
    }

    [TestMethod]
    [DataRow(BitFullCalendarView.Week)]
    [DataRow(BitFullCalendarView.Day)]
    public void TheSlotsShouldKeepTheirHandlersFromOneRenderToTheNext(BitFullCalendarView view)
    {
        var component = Render(view);
        string Ids() => string.Join(",", Slots(component).Select(s =>
            $"{s.GetAttribute("blazor:onclick")}/{s.GetAttribute("blazor:onmousedown")}/{s.GetAttribute("blazor:onmouseup")}/{s.GetAttribute("blazor:onkeydown")}/{s.GetAttribute("blazor:ondrop")}/{s.GetAttribute("blazor:ondragenter")}"));
        var ids = Ids();

        // An arrow key moves the roving tab stop, which renders the view again.
        Slots(component)[0].KeyDown(Key.Down);

        Assert.AreEqual(ids, Ids());
    }

    [TestMethod]
    public void TheCellsEventsWorkedOutAtOnceShouldBeWhatEachCellFindsForItself()
    {
        var month = new DateTime(2026, 3, 15);
        BitFullCalendarEvent Ev(string id, DateTime start, DateTime end, bool allDay = false)
            => new() { Id = id, Title = id, StartDate = start, EndDate = end, IsAllDay = allDay };

        var events = new List<BitFullCalendarEvent>
        {
            Ev("span", new(2026, 2, 26, 9, 0, 0), new(2026, 3, 4, 17, 0, 0)),
            Ev("week", new(2026, 3, 9), new(2026, 3, 14), allDay: true),
            Ev("midnight", new(2026, 3, 10, 22, 0, 0), new(2026, 3, 11)),
            Ev("instant", new(2026, 3, 12), new(2026, 3, 12)),
            Ev("backwards", new(2026, 3, 20, 10, 0, 0), new(2026, 3, 18, 9, 0, 0)),
            Ev("next", new(2026, 3, 30, 8, 0, 0), new(2026, 4, 6, 8, 0, 0)),
            Ev("far", new(2024, 1, 1, 8, 0, 0), new(2024, 1, 1, 9, 0, 0)),
            Ev("far-span", new(2025, 1, 1), new(2025, 2, 1), allDay: true),
        };
        for (var i = 0; i < 6; i++) events.Add(Ev($"crowd{i}", new(2026, 3, 17, 8 + i, 0, 0), new(2026, 3, 17, 9 + i, 0, 0)));

        var multi = events.Where(e => e.IsAllDayOrMultiDay).ToList();
        var single = events.Where(e => e.IsAllDayOrMultiDay is false).ToList();
        var all = multi.Concat(single).ToList();
        var cells = BitFullCalendarHelpers.GetCalendarCells(month, EnUs, null, [], true);

        foreach (var max in new[] { 2, 3, 5 })
        {
            var positions = BitFullCalendarHelpers.CalculateMonthEventPositions(multi, single, month, EnUs, max);
            var byDay = BitFullCalendarHelpers.GetMonthCellEventsByDay(cells[0].Date, cells[^1].Date, all, positions, max);

            foreach (var cell in cells)
            {
                var expected = BitFullCalendarHelpers.GetMonthCellEvents(cell.Date, all, positions, max);
                var actual = byDay.TryGetValue(cell.Date.Date, out var list) ? list : [];
                CollectionAssert.AreEqual(expected.Select(e => $"{e.Event.Id}@{e.Position}/{e.IsMultiDay}").ToList(),
                                          actual.Select(e => $"{e.Event.Id}@{e.Position}/{e.IsMultiDay}").ToList(),
                                          $"{cell.Date:d}, {max} rows");
            }
        }
    }

    [TestMethod]
    public void EventsFarFromTheGridShouldTakeNoRowAndMoveNoOtherEvent()
    {
        var month = new DateTime(2026, 3, 15);
        var near = Enumerable.Range(0, 5).Select(i => new BitFullCalendarEvent
        {
            Id = $"n{i}", Title = "n", StartDate = new(2026, 3, 10 + i, 9, 0, 0), EndDate = new(2026, 3, 12 + i, 9, 0, 0)
        }).ToList();
        // One that starts long before the grid and ends inside it, which takes a row there all the same.
        near.Add(new BitFullCalendarEvent { Id = "long", Title = "long", StartDate = new(2026, 1, 5, 9, 0, 0), EndDate = new(2026, 3, 3, 9, 0, 0) });
        var far = Enumerable.Range(0, 50).Select(i => new BitFullCalendarEvent
        {
            Id = $"f{i}", Title = "f", StartDate = new(2027, 3, 1 + (i % 20), 9, 0, 0), EndDate = new(2027, 3, 5 + (i % 20), 9, 0, 0)
        }).ToList();

        var alone = BitFullCalendarHelpers.CalculateMonthEventPositions(near, [], month, EnUs, 3);
        var withFar = BitFullCalendarHelpers.CalculateMonthEventPositions([.. far, .. near], [], month, EnUs, 3);

        CollectionAssert.AreEquivalent(near.Select(e => e.Id).ToList(), alone.Keys.ToList(), "Every event on the grid has its row.");
        CollectionAssert.AreEquivalent(alone.ToList(), withFar.ToList());
    }

    [TestMethod]
    [DataRow(BitFullCalendarView.Day)]
    [DataRow(BitFullCalendarView.Week)]
    [DataRow(BitFullCalendarView.Month)]
    public void ATimelineCellShouldHearAPointerEnterOnlyWhileAnEventIsDragged(BitFullCalendarView view)
    {
        var day = new DateTime(2026, 3, 16);
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.Events, [new BitFullCalendarEvent { Id = "e", Title = "e", StartDate = day.AddHours(9), EndDate = day.AddHours(10), Resource = "r1" }]);
            parameters.Add(p => p.Resources, [new BitFullCalendarResource { Id = "r1", Title = "Room 1" }]);
            parameters.Add(p => p.CultureName, "en-US");
            parameters.Add(p => p.DefaultDate, day);
            parameters.Add(p => p.DefaultMode, BitFullCalendarMode.Timeline);
            parameters.Add(p => p.DefaultView, view);
        });
        List<AngleSharp.Dom.IElement> Targets() => [.. component.FindAll(".bit-bfc-tl-body-row *").Where(e => e.HasAttribute("blazor:ondrop"))];
        Assert.IsTrue(Targets().Count > 0);

        // Another app's drag, a file, crosses the timeline without a render per cell.
        Assert.IsTrue(Targets().All(c => c.HasAttribute("blazor:ondragenter") is false));

        component.Find("[data-bit-bfc-event='e']").DragStart();

        Assert.IsTrue(Targets().All(c => c.HasAttribute("blazor:ondragenter")));
    }

    [TestMethod]
    public void AMonthCellShouldBindNoHandlerToADragPassingOverIt()
    {
        // It only lets a drop land (the default prevented); a handler of its own was a round trip and a render of the cell
        // for every dragover, about every 50 ms of a drag, to do nothing.
        var component = Render(BitFullCalendarView.Month, new BitFullCalendarSettings());
        var cells = component.FindAll(".bit-bfc-month-cell.bit-bfc-droppable");

        Assert.IsTrue(cells.Count > 0);
        Assert.IsTrue(cells.All(c => c.HasAttribute("blazor:ondragover") is false));
        Assert.IsTrue(cells.All(c => c.HasAttribute("blazor:ondrop")));
    }

    [TestMethod]
    public void TheMonthShouldFollowAChangeOfHowManyRowsACellShows()
    {
        var today = DateTime.Today;
        var events = Enumerable.Range(0, 5).Select(i => new BitFullCalendarEvent
        {
            Id = $"e{i}", Title = $"Event {i}", StartDate = today.AddHours(9 + i), EndDate = today.AddHours(10 + i)
        }).ToList();
        var component = Render(BitFullCalendarView.Month, new BitFullCalendarSettings(), events);
        Assert.AreEqual(1, component.FindAll(".bit-bfc-month-more").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Events, events);
            parameters.Add(p => p.Settings, new BitFullCalendarSettings { MaxEventsPerDayCell = 5 });
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Month);
        });

        Assert.AreEqual(0, component.FindAll(".bit-bfc-month-more").Count);
        Assert.AreEqual(5, component.FindAll(".bit-bfc-month-event-slot").Count(s => s.ChildElementCount > 0));
    }

    [TestMethod]
    [DataRow(BitFullCalendarMode.Event, BitFullCalendarView.Month)]
    [DataRow(BitFullCalendarMode.Event, BitFullCalendarView.Week)]
    [DataRow(BitFullCalendarMode.Event, BitFullCalendarView.Day)]
    [DataRow(BitFullCalendarMode.Event, BitFullCalendarView.Year)]
    [DataRow(BitFullCalendarMode.Event, BitFullCalendarView.Agenda)]
    [DataRow(BitFullCalendarMode.Timeline, BitFullCalendarView.Month)]
    [DataRow(BitFullCalendarMode.Timeline, BitFullCalendarView.Week)]
    [DataRow(BitFullCalendarMode.Timeline, BitFullCalendarView.Day)]
    public void EveryPartShouldRenderOnceForOneChange(BitFullCalendarMode mode, BitFullCalendarView view)
    {
        var day = new DateTime(2026, 3, 16);
        var events = Enumerable.Range(0, 60).Select(i => new BitFullCalendarEvent
        {
            Id = $"e{i}", Title = $"Event {i}", Resource = $"r{i % 3}",
            StartDate = day.AddDays((i % 20) - 7).AddHours(8 + (i % 8)), EndDate = day.AddDays((i % 20) - 7 + (i % 9 == 0 ? 2 : 0)).AddHours(9 + (i % 8))
        }).ToList();
        var resources = Enumerable.Range(0, 3).Select(i => new BitFullCalendarResource { Id = $"r{i}", Title = $"Room {i}" }).ToList();
        void Parameters(ComponentParameterCollectionBuilder<BitFullCalendar> parameters)
        {
            parameters.Add(p => p.Events, events);
            parameters.Add(p => p.Resources, resources);
            parameters.Add(p => p.CultureName, "en-US");
            parameters.Add(p => p.DefaultDate, day);
            parameters.Add(p => p.DefaultMode, mode);
            parameters.Add(p => p.DefaultView, view);
        }
        var component = RenderComponent<BitFullCalendar>(Parameters);

        AssertOnce("a parameter pass", () => component.Render(Parameters));
        AssertOnce("a navigation", () => component.InvokeAsync(component.Instance.NavigateNext));
        AssertOnce("a filter", () => component.InvokeAsync(() => component.Instance.State.SetColorFilter("blue")));
        AssertOnce("a parameter pass after them", () => component.Render(Parameters));

        void AssertOnce(string change, Action act)
        {
            using var log = RenderLog.Start(Renderer, component);
            act();
            var parts = log.PerInstance(typeof(IComponent)).Where(p => p.Instance.GetType().Assembly == typeof(BitFullCalendar).Assembly).ToList();
            var often = parts.Where(p => p.Renders > 1).Select(p => $"{p.Instance.GetType().Name} {p.Renders}").Distinct().ToList();

            Assert.AreEqual(1, log.Root, $"The calendar renders for {change}.");
            Assert.AreEqual(1, parts.Single(p => p.Instance is _BitFcHeader).Renders, $"The toolbar renders for {change}.");
            Assert.AreEqual(1, parts.Single(p => p.Instance is _BitFcBody).Renders, $"The body renders for {change}.");
            Assert.AreEqual(0, often.Count, $"Rendered more than once for {change}: {string.Join(", ", often)}");
        }
    }

    [TestMethod]
    public void EveryParameterChangedLaterShouldReachTheParts()
    {
        // Only the state notifies the parts, so whatever else the calendar cascades has to be the new one when it does.
        var day = new DateTime(2026, 3, 16);
        var ev = new BitFullCalendarEvent { Id = "e", Title = "Event", Color = "team", StartDate = day.AddHours(9), EndDate = day.AddHours(10) };
        var events = new List<BitFullCalendarEvent> { ev };
        var clicked = new List<string>();
        var added = new List<string>();
        Action<ComponentParameterCollectionBuilder<BitFullCalendar>> Parameters(string text, string color, bool hide, string handler)
            => parameters =>
            {
                parameters.Add(p => p.Events, events);
                parameters.Add(p => p.CultureName, "en-US");
                parameters.Add(p => p.DefaultDate, day);
                parameters.Add(p => p.Settings, new BitFullCalendarSettings { BadgeVariant = BitFullCalendarBadgeVariant.Dot });
                parameters.Add(p => p.Strings, new BitFullCalendarStrings { AddEventButton = text });
                parameters.Add(p => p.EventColorOptions, [new BitFullCalendarColorOption { Id = "team", Title = "Team", Value = color }]);
                parameters.Add(p => p.Classes, new BitFullCalendarClassStyles { Body = $"body-{text}" });
                parameters.Add(p => p.HideFilters, hide);
                parameters.Add(p => p.HideSettings, hide);
                parameters.Add(p => p.OnEventClick, (BitFullCalendarEvent _) => clicked.Add(handler));
                parameters.Add(p => p.OnAddClick, (BitFullCalendarEvent? _) => added.Add(handler));
            };

        var component = RenderComponent(Parameters("First", "#111111", false, "one"));
        Assert.AreEqual(1, component.FindComponents<_BitFcFilterEvents>().Count);
        Assert.AreEqual(1, component.FindComponents<_BitFcSettings>().Count);

        component.Render(Parameters("Second", "#222222", true, "two"));

        StringAssert.Contains(component.Find(".bit-bfc-btn-primary").TextContent, "Second");
        Assert.IsNotNull(component.Find(".body-Second"));
        Assert.IsTrue(component.FindAll(".bit-bfc-bullet").Count > 0);
        Assert.IsTrue(component.FindAll(".bit-bfc-bullet").All(b => b.GetAttribute("style")!.Contains("#222222")), "The bullets are drawn in the new color.");
        Assert.AreEqual(0, component.FindComponents<_BitFcFilterEvents>().Count);
        Assert.AreEqual(0, component.FindComponents<_BitFcSettings>().Count);

        component.Find("[data-bit-bfc-event='e']").Click();
        component.Find(".bit-bfc-btn-primary").Click();
        CollectionAssert.AreEqual(new[] { "two" }, clicked);
        CollectionAssert.AreEqual(new[] { "two" }, added);
    }

    [TestMethod]
    public void AViewChangeShouldShowBeforeItsHandlerIsDone()
    {
        // A handler that fetches the events of the new view must not hold the view back.
        var fetch = new System.Threading.Tasks.TaskCompletionSource();
        var component = RenderComponent<BitFullCalendar>(parameters =>
        {
            parameters.Add(p => p.DefaultView, BitFullCalendarView.Month);
            parameters.Add(p => p.OnViewChange, (BitFullCalendarView _) => fetch.Task);
        });

        component.InvokeAsync(() => component.Instance.ChangeView(BitFullCalendarView.Week));

        Assert.AreEqual(1, component.FindComponents<_BitFcWeekView>().Count);
        Assert.AreEqual(0, component.FindComponents<_BitFcMonthView>().Count);

        component.InvokeAsync(fetch.SetResult);
        Assert.AreEqual(1, component.FindComponents<_BitFcWeekView>().Count);
    }
}
