using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.JsonView;

[TestClass]
public class BitAiJsonViewStylesheetTests
{
    // #15967: JSON is written left to right, so the tree is laid out that way in every page, a key and a string each
    // isolated from the punctuation around them, and its chevrons are never mirrored.
    [TestMethod]
    public void TheTreeIsLaidOutLeftToRightWhateverThePageReads()
    {
        var rules = SourceFiles.GetScssRules(Read());

        var root = rules.Single(rule => rule.Ancestors.Count == 0 && rule.Header == ".bit-aijsv");
        CollectionAssert.Contains(root.Declarations.ToArray(), "direction: ltr");
        CollectionAssert.Contains(root.Declarations.ToArray(), "unicode-bidi: isolate");

        foreach (var part in new[] { ".bit-aijsv-key", ".bit-aijsv-str" })
        {
            Assert.IsTrue(rules.Any(rule => Selectors(rule).Contains(part) && rule.Declarations.Contains("unicode-bidi: isolate")), part);
        }

        Assert.IsFalse(rules.SelectMany(Selectors).Any(s => s.Contains(":dir(") || s.Contains(".bit-rtl")));
    }

    [TestMethod]
    public void TheChevronTransitionsItsTurn()
    {
        var rules = SourceFiles.GetScssRules(Read());

        var chevron = rules.Single(rule => rule.Ancestors.Count == 0 && rule.Header == ".bit-aijsv-tic");
        CollectionAssert.Contains(chevron.Declarations.ToArray(), "transition: transform $mot-duration-short $mot-easing");

        var open = rules.Single(rule => rule.Ancestors.Count == 0 && rule.Header == ".bit-aijsv-top");
        CollectionAssert.AreEqual(new[] { "transform: rotate(90deg)" }, open.Declarations.ToArray());
    }

    private static string Read() => SourceFiles.Read("Bit.BlazorUI.AI", "Components", "JsonView", "BitAiJsonView.scss");

    private static List<string> Selectors(SourceFiles.ScssRule rule) =>
        SourceFiles.ResolveScssSelectors(rule.Ancestors.Where(a => a.StartsWith('@') is false).Append(rule.Header)).ToList();
}
