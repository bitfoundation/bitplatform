using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.TransferList;

/// <summary>
/// Pins what the parts of a transfer list read from their public variables, which a bUnit render cannot see.
/// </summary>
[TestClass]
public class BitTransferListStylesheetTests
{
    [TestMethod,
        DataRow("\n.bit-tsl-lbl {", "color: var(--bit-TransferList-label-color, inherit);"),
        DataRow("\n.bit-tsl-lbl {", "font-size: var(--bit-TransferList-label-font-size, inherit);"),
        DataRow("\n.bit-tsl-bdy {", "gap: var(--bit-TransferList-gap, #{spacing(1.5)});"),
        DataRow("\n.bit-tsl-ttl {", "color: var(--bit-TransferList-title-color, inherit);"),
        DataRow("\n.bit-tsl-cnt {", "color: var(--bit-TransferList-count-color, #{$clr-fg-sec});"),
        DataRow("\n.bit-tsl-err {", "color: var(--bit-TransferList-error-color, #{$clr-err-fg});"),
        DataRow("\n.bit-tsl-lbx > .bit-lbx-lst {", "height: var(--bit-tsl-hgt, var(--bit-TransferList-list-height, #{spacing(36)}));")]
    public void TheLookOfThePartsShouldComeFromPublicVariables(string selector, string declaration)
    {
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI.Extras", "Components", "TransferList", "BitTransferList.scss");

        StringAssert.Contains(SourceFiles.GetScssBlock(stylesheet, selector), declaration);
    }
}
