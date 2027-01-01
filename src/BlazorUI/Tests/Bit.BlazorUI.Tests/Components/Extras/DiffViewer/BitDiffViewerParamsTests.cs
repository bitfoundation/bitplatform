using System.Collections.Generic;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DiffViewer;

/// <summary>
/// The BitParams cascade of the diff viewer: the texts, their titles and language, and the buttons of the changes stay on each
/// viewer, while how the texts are compared and drawn is shared.
/// </summary>
[TestClass]
public class BitDiffViewerParamsTests : BitParamsTestsBase<BitDiffViewer, BitDiffViewerParams>
{
    protected override string[] NotCascaded =>
    [
        nameof(BitDiffViewer.Actions),
        nameof(BitDiffViewer.Language),
        nameof(BitDiffViewer.Modified),
        nameof(BitDiffViewer.ModifiedChanged),
        nameof(BitDiffViewer.ModifiedTitle),
        nameof(BitDiffViewer.OnChangesComputed),
        nameof(BitDiffViewer.Original),
        nameof(BitDiffViewer.OriginalChanged),
        nameof(BitDiffViewer.OriginalTitle),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitDiffViewer.Original)] = "one\ntwo\nTHREE\n",
        [nameof(BitDiffViewer.Modified)] = "one\n2\nthree\n",
    };

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitDiffViewerParams
        {
            IgnoreCase = true,
            ShowSummary = false,
            View = BitDiffView.Inline,
            Strings = new() { Comparison = "Changes" },
            Classes = new() { List = "cascaded" },
        });

        Assert.IsTrue(component.Find(".bit-dfv").ClassList.Contains("bit-dfv-inl"));
        Assert.AreEqual(0, component.FindAll(".bit-dfv-sum").Count);
        Assert.IsNotNull(component.Find(".cascaded[role=grid]"));
        // THREE and three are one line, so only the second line is removed and added.
        Assert.AreEqual(4, component.FindAll(".bit-dfv-row").Count);
    }

    [TestMethod]
    public void TheCascadedTextsShouldShowWhereThereIsNothingToCompare()
    {
        var cascaded = new BitDiffViewerParams { EmptyText = "Nothing to compare", NoChangesText = "The same" };

        var same = RenderCascaded(cascaded, new() { [nameof(BitDiffViewer.Original)] = "a", [nameof(BitDiffViewer.Modified)] = "a" });
        Assert.AreEqual("The same", same.Find(".bit-dfv-noc").TextContent);

        var empty = RenderCascaded(cascaded, new() { [nameof(BitDiffViewer.Original)] = "", [nameof(BitDiffViewer.Modified)] = "" });
        Assert.AreEqual("Nothing to compare", empty.Find(".bit-dfv-emp").TextContent.Trim());
    }
}
