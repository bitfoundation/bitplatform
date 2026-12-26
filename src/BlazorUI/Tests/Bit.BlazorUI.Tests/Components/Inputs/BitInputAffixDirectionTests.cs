using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs;

/// <summary>
/// The prefix and the suffix of the inputs read in the direction of their own text (#15963).
/// </summary>
[TestClass]
public class BitInputAffixDirectionTests : BunitTestContext
{
    [TestMethod]
    public void BitTextFieldAffixesShouldReadInTheirOwnDirection() => AssertAffixes<BitTextField>("tfl");

    [TestMethod]
    public void BitDropdownAffixesShouldReadInTheirOwnDirection() => AssertAffixes<BitDropdown<BitDropdownItem<string>, string>>("drp");

    [TestMethod]
    public void BitNumberFieldAffixesShouldReadInTheirOwnDirection() => AssertAffixes<BitNumberField<int>>("nfl");

    [TestMethod]
    public void BitSearchBoxAffixesShouldReadInTheirOwnDirection() => AssertAffixes<BitSearchBox>("srb");

    [TestMethod]
    public void BitTagsInputAffixesShouldReadInTheirOwnDirection() => AssertAffixes<BitTagsInput>("tgi");

    [TestMethod]
    public void BitTimePickerAffixesShouldReadInTheirOwnDirection() => AssertAffixes<BitTimePicker>("tpc");

    private void AssertAffixes<TComponent>(string css) where TComponent : IComponent
    {
        AssertClasses("https://", $"bit-{css}-afx bit-{css}-afl");
        AssertClasses("تومان:", $"bit-{css}-afx bit-{css}-afr");

        // No letter in it: left to right.
        AssertClasses("+98", $"bit-{css}-afx bit-{css}-afl");

        // Letters of both directions, whichever comes first: the direction of the field.
        AssertClasses("GB باقی", $"bit-{css}-afx");
        AssertClasses("باقی GB", $"bit-{css}-afx");

        void AssertClasses(string text, string expected)
        {
            var component = Context.Render(builder =>
            {
                builder.OpenComponent<TComponent>(0);
                builder.AddAttribute(1, "Prefix", text);
                builder.AddAttribute(2, "Suffix", text);
                builder.CloseComponent();
            });

            foreach (var part in (string[])["pre", "suf"])
            {
                var affix = component.Find($".bit-{css}-{part} .bit-{css}-afx");

                Assert.AreEqual(text, affix.TextContent);
                Assert.AreEqual(expected, affix.ClassName, $"{part}: {text}");
            }
        }
    }
}
