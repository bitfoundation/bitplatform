using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.Calendar;

/// <summary>
/// Covers what is the calendar's own of the rejection BitInputErrorContractTests holds every input to: the place of the
/// message, and the days grids - one per month - that carry the state and the description.
/// </summary>
[TestClass]
public class BitCalendarErrorMessageTests : BunitTestContext
{
    [TestMethod]
    public void BitCalendarErrorMessageShouldStandBetweenThePickersAndTheFooter()
    {
        var component = RenderComponent<BitCalendar>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "The office is closed.");
            parameters.Add(p => p.FooterTemplate, builder => builder.AddContent(0, "footer"));
        });

        Assert.HasCount(1, component.FindAll(".bit-cal > .bit-cal-cnt + .bit-cal-erm"));

        var error = component.Find(".bit-cal-erm");
        Assert.AreEqual("The office is closed.", error.TextContent.Trim());
        StringAssert.Contains(error.NextElementSibling!.TextContent, "footer");
    }

    [TestMethod]
    public void BitCalendarErrorMessageShouldBeHeardAheadOfTheRequiredHintInEveryMonth()
    {
        var component = RenderComponent<BitCalendar>(parameters =>
        {
            parameters.Add(p => p.MonthCount, 2);
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.ErrorMessage, "The office is closed.");
        });

        var grids = component.FindAll("[role=grid][aria-invalid=true]");
        Assert.HasCount(2, grids);

        foreach (var grid in grids)
        {
            var ids = grid.GetAttribute("aria-describedby")!.Split(' ');

            Assert.HasCount(2, ids);
            Assert.AreEqual(component.Find(".bit-cal-erm").Id, ids[0]);
            Assert.HasCount(1, component.FindAll($"[id='{ids[1]}']"));
        }
    }
}
