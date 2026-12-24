using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Brouter.Tests;

/// <summary>
/// No parameter is required: a route or view missing the parameter it needs to be useful renders nothing,
/// never throws.
/// </summary>
[TestClass]
public class MissingParameterTests : BunitTestContext
{
    [TestMethod]
    public void A_root_route_without_a_path_matches_nothing_and_renders_nothing()
    {
        var (cut, brouter) = RenderAt<MissingParameterHost>("http://localhost/inner");

        Assert.AreEqual(0, cut.FindAll("[data-testid=pathless]").Count);
        Assert.AreEqual(0, cut.FindAll("[data-testid=inner]").Count);

        cut.InvokeAsync(() => brouter.Navigate("/dash/a"));

        // The rest of the router keeps working.
        cut.WaitForAssertion(() => Assert.IsNotNull(cut.Find("[data-testid=a-main]")));
        Assert.AreEqual(0, cut.FindAll("[data-testid=pathless]").Count);
    }

    [TestMethod]
    public void A_view_without_a_name_fills_no_outlet_and_vacates_the_one_it_filled()
    {
        var (cut, _) = RenderAt<MissingParameterHost>("http://localhost/dash/a");

        cut.WaitForAssertion(() => Assert.IsNotNull(cut.Find("[data-testid=a-main]")));
        Assert.AreEqual(0, cut.FindAll("[data-testid=a-side]").Count);

        cut.Render(p => p.Add(x => x.SideName, "sidebar"));
        cut.WaitForAssertion(() => Assert.IsNotNull(cut.Find("[data-testid=side-outlet] [data-testid=a-side]")));

        cut.Render(p => p.Add(x => x.SideName, string.Empty));
        cut.WaitForAssertion(() => Assert.AreEqual(0, cut.FindAll("[data-testid=a-side]").Count));
        Assert.IsNotNull(cut.Find("[data-testid=a-main]"));
    }
}
