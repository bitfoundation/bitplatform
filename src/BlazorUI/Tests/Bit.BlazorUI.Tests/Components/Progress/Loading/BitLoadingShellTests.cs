using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Progress.Loading;

/// <summary>
/// Covers <see cref="_BitLoading"/> itself: the internal shell every loader renders into, which is never a loader of
/// its own.
/// </summary>
[TestClass]
public class BitLoadingShellTests : BunitTestContext
{
    [TestMethod]
    public void BitLoadingShellShouldRenderNothingWithoutALoader()
    {
        // Written on its own it has no loader to draw, so it renders nothing instead of failing mid-render.
        var component = RenderComponent<_BitLoading>();

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    [TestMethod]
    public void BitLoadingShellShouldRenderNothingWithoutALoaderEvenWithContent()
    {
        var component = RenderComponent<_BitLoading>(parameters =>
        {
            parameters.AddChildContent("<span>content</span>");
        });

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }
}
