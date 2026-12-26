using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs;

/// <summary>
/// Pins the label of the inputs a form puts side by side to one height. Without a line height of its own a label is as
/// tall as the font that draws it, which another script makes taller, and the boxes under the labels start at different
/// heights.
/// </summary>
[TestClass]
public class BitFieldLabelStylesheetTests
{
    [TestMethod,
        DataRow("Bit.BlazorUI/Components/Inputs/TextField/BitTextField.scss", ".bit-tfl-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/NumberField/BitNumberField.scss", ".bit-nfl-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/SearchBox/BitSearchBox.scss", ".bit-srb-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/TagsInput/BitTagsInput.scss", ".bit-tgi-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/Dropdown/BitDropdown.scss", ".bit-drp-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/DatePicker/BitDatePicker.scss", ".bit-dtp-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/DateRangePicker/BitDateRangePicker.scss", ".bit-dtrp-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/TimePicker/BitTimePicker.scss", ".bit-tpc-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/CircularTimePicker/BitCircularTimePicker.scss", ".bit-ctp-lbl"),
        DataRow("Bit.BlazorUI/Components/Inputs/OtpInput/BitOtpInput.scss", ".bit-otp-lbl"),
        DataRow("Bit.BlazorUI.Extras/Components/PhoneInput/BitPhoneInput.scss", ".bit-phi-lbl"),
        DataRow("Bit.BlazorUI.Extras/Components/CountryPicker/BitCountryPicker.scss", ".bit-cnp-lbl"),
        DataRow("Bit.BlazorUI.Extras/Components/TimeZonePicker/BitTimeZonePicker.scss", ".bit-tzp-lbl")]
    public void TheLabelOfAFieldShouldBeAsTallAsTheOneOfATextField(string file, string selector)
    {
        var stylesheet = SourceFiles.StripScssComments(SourceFiles.ReadStylesheet(file.Split('/')));
        var label = SourceFiles.GetScssDeclarations(stylesheet, $"\n{selector} {{");

        StringAssert.Contains(label, "\n    padding: spacing(0.625) 0;");
        StringAssert.Contains(label, "\n    line-height: field-label-line-height();");
    }

    [TestMethod]
    public void TheStackedLabelOfAnUnderlinedTextFieldShouldBeAsTallAsTheOthers()
    {
        // An explicit LabelPlacement hands the metrics of the usual label back to the underlined variant.
        var stylesheet = SourceFiles.StripScssComments(SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Inputs", "TextField", "BitTextField.scss"));
        var rule = SourceFiles.GetScssBlock(stylesheet, "\n.bit-tfl-und.bit-tfl-ltp,");

        StringAssert.Contains(rule, "line-height: field-label-line-height();");
    }

    [TestMethod]
    public void TheLineHeightOfALabelShouldGrowWithALargerFont()
    {
        // A fixed height draws the lines of a wrapped label over each other once its font outgrows it.
        var stylesheet = SourceFiles.StripScssComments(SourceFiles.ReadStylesheet("Bit.BlazorUI", "Styles", "functions.scss"));
        var function = SourceFiles.GetScssBlock(stylesheet, "@function field-label-line-height()");

        StringAssert.Contains(function, "@return max(#{spacing(2.5)}, 1.25em);");
    }
}
