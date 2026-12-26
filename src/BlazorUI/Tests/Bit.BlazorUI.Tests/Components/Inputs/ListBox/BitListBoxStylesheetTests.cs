using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.ListBox;

/// <summary>
/// Pins the public --bit-ListBox-* variables the parts around the list read, which a bUnit render cannot see.
/// </summary>
[TestClass]
public class BitListBoxStylesheetTests
{
    [TestMethod,
        DataRow("\n.bit-lbx-lbl {", "color: var(--bit-ListBox-label-color, inherit);"),
        DataRow("\n.bit-lbx-lbl {", "font-size: var(--bit-ListBox-label-font-size, inherit);"),
        DataRow("\n.bit-lbx-err {", "color: var(--bit-ListBox-error-color, #{$clr-err});")]
    public void BitListBoxShouldReadTheLookOfItsLabelAndErrorMessageFromPublicVariables(string selector, string declaration)
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Inputs", "ListBox", "BitListBox.scss");

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, selector), declaration);
    }
}
