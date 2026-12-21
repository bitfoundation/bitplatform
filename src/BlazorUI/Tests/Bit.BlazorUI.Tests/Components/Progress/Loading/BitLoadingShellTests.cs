using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Progress.Loading;

/// <summary>
/// Covers <see cref="BitLoading"/> itself: the shell every loader renders into, which is public only because the
/// loaders write it in their markup, and is never a loader of its own.
/// </summary>
[TestClass]
public class BitLoadingShellTests : BunitTestContext
{
    [TestMethod]
    public void BitLoadingShouldRefuseToRenderWithoutALoader()
    {
        // Written on its own it has no loader to draw, so it names the components to use instead of failing on the
        // missing one mid-render with a NullReferenceException.
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => RenderComponent<BitLoading>());

        StringAssert.Contains(error.Message, nameof(BitRingLoading));
    }

    [TestMethod]
    public void BitLoadingShouldRefuseToRenderWithoutALoaderEvenWithContent()
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => RenderComponent<BitLoading>(parameters =>
        {
            parameters.AddChildContent("<span>content</span>");
        }));

        StringAssert.Contains(error.Message, nameof(BitLoading));
    }
}
