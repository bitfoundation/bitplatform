using Bunit;

namespace Bit.Blow.Tests;

/// <summary>
/// No parameter is required: a public component left without the one it draws from renders nothing instead of
/// failing the render.
/// </summary>
[TestClass]
public class MissingParameterTests : BunitContext
{
    public MissingParameterTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [TestMethod]
    public void TheDefaultNodeWithoutANodeRendersNothing()
        => Assert.AreEqual(string.Empty, Render<BlowDefaultNode>().Markup.Trim());

    [TestMethod]
    public void TheNodeRendererWithoutANodeRendersNothing()
        => Assert.AreEqual(string.Empty, Render<BlowNodeRenderer>().Markup.Trim());

    [TestMethod]
    public void TheEdgeRendererWithoutAnEdgeOrItsContextRendersNothing()
    {
        Assert.AreEqual(string.Empty, Render<BlowEdgeRenderer>().Markup.Trim());
        Assert.AreEqual(string.Empty, Render<BlowEdgeRenderer>(p => p.Add(c => c.Edge, new BlowEdge { Id = "e", Source = "a", Target = "b" })).Markup.Trim());
    }

    [TestMethod]
    public void ThePortalHostWithoutASlotRendersNothing()
        => Assert.AreEqual(string.Empty, Render<BlowPortalHost>().Markup.Trim());

    [TestMethod]
    public void ThePortalHostLetsGoOfItsSlotWhenItIsTakenAway()
    {
        var slot = new BlowPortalSlot { Content = b => b.AddContent(0, "portal") };
        var cut = Render<BlowPortalHost>(p => p.Add(c => c.Slot, slot));
        Assert.AreEqual("portal", cut.Markup.Trim());
        Assert.IsNotNull(slot.Changed);

        cut.Render(p => p.Add(c => c.Slot, (BlowPortalSlot?)null));

        Assert.AreEqual(string.Empty, cut.Markup.Trim());
        Assert.IsNull(slot.Changed);
    }
}
