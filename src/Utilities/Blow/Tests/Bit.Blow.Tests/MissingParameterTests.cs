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
    public void TheNodeRendererDrawsANodeThatComesBackUnchanged()
    {
        var node = new BlowNode { Id = "a" };
        var cut = Render<BlowNodeRenderer>(p => p.Add(c => c.Node, node));
        Assert.AreEqual(1, cut.FindAll(".bit-blow-node").Count);

        cut.Render(p => p.Add(c => c.Node, (BlowNode?)null));
        Assert.AreEqual(string.Empty, cut.Markup.Trim());

        cut.Render(p => p.Add(c => c.Node, node));
        Assert.AreEqual(1, cut.FindAll(".bit-blow-node").Count);
    }

    [TestMethod]
    public void TheEdgeRendererDrawsAnEdgeThatComesBackUnchanged()
    {
        var edge = new BlowEdge { Id = "e", Source = "a", Target = "b" };
        var context = new BlowEdgeContext { Edge = edge, Geometry = new BlowPathResult("M0,0 L10,10", 5, 5) };
        var cut = Render<BlowEdgeRenderer>(p => p.Add(c => c.Edge, edge).Add(c => c.Context, context));
        Assert.AreEqual(1, cut.FindAll("g.bit-blow-edge").Count);

        cut.Render(p => p.Add(c => c.Edge, (BlowEdge?)null));
        Assert.AreEqual(string.Empty, cut.Markup.Trim());

        cut.Render(p => p.Add(c => c.Edge, edge));
        Assert.AreEqual(1, cut.FindAll("g.bit-blow-edge").Count);

        cut.Render(p => p.Add(c => c.Context, (BlowEdgeContext?)null));
        Assert.AreEqual(string.Empty, cut.Markup.Trim());

        cut.Render(p => p.Add(c => c.Context, context));
        Assert.AreEqual(1, cut.FindAll("g.bit-blow-edge").Count);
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
