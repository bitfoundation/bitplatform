using System;
using System.Linq;
using Bunit;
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
