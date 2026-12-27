using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI;

/// <summary>
/// Pins the quiet filled buttons of the AI components to colors of their own: an app that sets the --bit-Button-* colors
/// of its primary buttons must not turn a suggestion into one of them.
/// </summary>
[TestClass]
public partial class BitAiQuietButtonStylesheetTests
{
    // An app may cascade another variant to the buttons (BitButtonParams), which reads a tier of its own.
    [TestMethod]
    [DataRow("fil")]
    [DataRow("otl")]
    [DataRow("txt")]
    public void TheMixinShouldTakeOverEveryColorAButtonReads(string variant)
    {
        // A FixedColor button, which an app may cascade as well, paints from a rule of its own.
        var stylesheet = SourceFiles.Read("Bit.BlazorUI", "Components", "Buttons", "Button", "BitButton.scss");
        var button = SourceFiles.GetScssBlock(stylesheet, $"\n.bit-btn-{variant} {{") +
                     SourceFiles.GetScssBlock(stylesheet, $"\n.bit-btn-{variant}.bit-btn-fxc:not(.bit-dis) {{");
        var mixin = Mixin().Match(SourceFiles.Read("Bit.BlazorUI", "Styles", "functions.scss").ReplaceLineEndings("\n")).Value;

        var read = ButtonVariable().Matches(button).Select(m => m.Value).Distinct().ToArray();
        Assert.HasCount(26, read);

        // The tiers of the variants are written by a loop over the states and the parts, and the shared one a line each.
        StringAssert.Contains(mixin, "@each $variant in fill, outline, text {");
        StringAssert.Contains(mixin, "@each $state in '', 'hover-', 'active-', 'disabled-' {");
        StringAssert.Contains(mixin, "@each $part in color, background, border-color {");
        StringAssert.Contains(mixin, "--bit-Button-#{$variant}-#{$state}#{$part}: initial;");
        StringAssert.Contains(mixin, "--bit-Button-#{$variant}-fixed-color: initial;");

        foreach (var name in read)
        {
            if (VariantVariable().IsMatch(name)) continue;

            StringAssert.Contains(mixin, $"    {name}: ", $"{name} of the app still reaches the quiet buttons.");
        }
    }

    [TestMethod]
    [DataRow("EmptyState", "BitAiEmptyState", ".bit-aiems-sgn", "--bit-AiEmptyState-suggestion-")]
    [DataRow("ChatMessage", "BitAiChatMessage", ".bit-aicms-fub", "--bit-AiChatMessage-follow-up-")]
    [DataRow("ScrollToLatest", "BitAiScrollToLatest", ".bit-aistl-btn", "--bit-AiScrollToLatest-")]
    public void AQuietButtonShouldReadItsColorsFromItsComponent(string folder, string component, string selector, string prefix)
    {
        var stylesheet = SourceFiles.Read("Bit.BlazorUI.AI", "Components", folder, $"{component}.scss").ReplaceLineEndings("\n");
        var block = SourceFiles.GetScssBlock(stylesheet, $"\n:where({selector}) {{");

        StringAssert.Contains(block, "@include quiet-button-colors(");

        // No fallback: an unset one is what hands the color over to the host-default class of the button.
        foreach (var part in new[] { "color", "background", "border-color", "disabled-color", "disabled-background" })
        {
            StringAssert.Contains(block, $"${part}: var({prefix}{part})");
        }

        // The states fall back to the resting pair alone, so an app that sets only that pair keeps its text readable.
        StringAssert.Contains(block, $"$hover-color: var({prefix}hover-color, var({prefix}color))");
        StringAssert.Contains(block, $"$hover-background: var({prefix}hover-background, var({prefix}background))");
        StringAssert.Contains(block, $"$active-background: var({prefix}active-background, var({prefix}hover-background, var({prefix}background)))");
    }

    [GeneratedRegex(@"@mixin quiet-button-colors\(.*?\n\}", RegexOptions.Singleline)]
    private static partial Regex Mixin();

    [GeneratedRegex(@"--bit-Button-[a-z-]+")]
    private static partial Regex ButtonVariable();

    [GeneratedRegex(@"^--bit-Button-(fill|outline|text)-((hover-|active-|disabled-)?(color|background|border-color)|fixed-color)$")]
    private static partial Regex VariantVariable();
}
