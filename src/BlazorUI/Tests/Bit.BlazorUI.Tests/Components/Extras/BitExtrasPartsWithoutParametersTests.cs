using System;
using System.Linq;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras;

/// <summary>
/// The parts the Extras components render of their own behave like any component of the package (see "A component never
/// throws" in src/BlazorUI/CLAUDE.md): written on their own, without what they stand for, they render nothing rather than
/// throw a NullReferenceException out of their render.
/// </summary>
[TestClass]
public class BitExtrasPartsWithoutParametersTests : BunitTestContext
{
    [TestMethod,
        DataRow(typeof(_BitAccordionListItem<string>)),
        DataRow(typeof(BitChartSvgPrimitive)),
        DataRow(typeof(_BitErrorBoundaryThrower)),
        DataRow(typeof(_BitFcDayCell)),
        DataRow(typeof(_BitFcDraggableEvent)),
        DataRow(typeof(_BitFcEventBlock)),
        DataRow(typeof(_BitFcEventDetailsDialog)),
        DataRow(typeof(_BitFcMonthEventBadge)),
        DataRow(typeof(_BitFcTimelineEventBlock)),
        DataRow(typeof(_BitSortableItem<string>))]
    public void APartWithoutWhatItStandsForShouldRenderNothing(Type partType)
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent(0, partType);
            builder.CloseComponent();
        });

        Assert.AreEqual("", component.Markup.Trim());
    }

    [TestMethod,
        DataRow(typeof(_BitFcDayCell), nameof(_BitFcDayCell.Cell)),
        DataRow(typeof(_BitFcDraggableEvent), nameof(_BitFcDraggableEvent.Event)),
        DataRow(typeof(_BitFcEventBlock), nameof(_BitFcEventBlock.Event)),
        DataRow(typeof(_BitFcEventDetailsDialog), nameof(_BitFcEventDetailsDialog.Event)),
        DataRow(typeof(_BitFcMonthEventBadge), nameof(_BitFcMonthEventBadge.Event)),
        DataRow(typeof(_BitFcTimelineEventBlock), nameof(_BitFcTimelineEventBlock.Event))]
    public void AFullCalendarPartGivenItsItemButNoCascadesShouldRenderNothing(Type partType, string itemParameter)
    {
        // The item a part stands for is not all it needs: it also reads the calendar's state, strings, parts, colors and
        // notifier from the calendar's cascades. Given the item but written outside a calendar, it renders nothing
        // rather than throw a NullReferenceException on the first cascade it reads.
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var day = new DateTime(2026, 3, 18);
        object item = itemParameter == nameof(_BitFcDayCell.Cell)
            ? new BitFullCalendarCell { Day = day.Day, CurrentMonth = true, Date = day }
            : new BitFullCalendarEvent { Id = "standup", Title = "Standup", StartDate = day.AddHours(9), EndDate = day.AddHours(10) };

        var component = Context.Render(builder =>
        {
            builder.OpenComponent(0, partType);
            builder.AddAttribute(1, itemParameter, item);
            builder.CloseComponent();
        });

        Assert.AreEqual("", component.Markup.Trim());
    }

    [TestMethod]
    public void EveryFullCalendarPartWrittenOnItsOwnShouldRenderWithoutThrowing()
    {
        // The parts of BitFullCalendar read the calendar's state, strings, parts and notifier from its cascades. Written
        // without the calendar around them, none of those is there, and each part renders nothing (or what it can) rather
        // than throw out of its lifecycle or its render.
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var parts = typeof(BitFullCalendar).Assembly.GetTypes()
            .Where(t => t.Name.StartsWith("_BitFc", StringComparison.Ordinal) && typeof(Microsoft.AspNetCore.Components.IComponent).IsAssignableFrom(t))
            .Where(t => t.IsAbstract is false && t.IsGenericTypeDefinition is false)
            .OrderBy(t => t.Name)
            .ToList();

        Assert.IsNotEmpty(parts);

        var failures = parts
            .Select(partType =>
            {
                try
                {
                    Context.Render(builder =>
                    {
                        builder.OpenComponent(0, partType);
                        builder.CloseComponent();
                    });
                    return null;
                }
                catch (Exception exception)
                {
                    return $"{partType.Name}: {exception.GetType().Name} {exception.Message}";
                }
            })
            .Where(failure => failure is not null)
            .ToList();

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    [TestMethod]
    public void ATimelineLayoutWithoutRowContentShouldDrawItsRowsEmpty()
    {
        var state = new BitFullCalendarState();
        state.SyncResources([new BitFullCalendarResource { Id = "room", Title = "Room" }]);

        var component = RenderComponent<_BitFcTimelineLayout>(parameters => parameters
            .AddCascadingValue(state)
            .AddCascadingValue(new BitFullCalendarStrings())
            .AddCascadingValue(new BitFcParts(null, null, "calendar", false)));

        Assert.AreEqual("Room", component.Find(".bit-bfc-tl-resource-title").TextContent);
        Assert.IsEmpty(component.Find(".bit-bfc-tl-row").Children);
    }
}
