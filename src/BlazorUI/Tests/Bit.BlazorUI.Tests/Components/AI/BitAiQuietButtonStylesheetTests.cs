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
    [TestMethod]
    public void TheMixinShouldTakeOverEveryColorAFilledButtonReads()
    {
        var button = SourceFiles.GetScssBlock(SourceFiles.Read("Bit.BlazorUI", "Components", "Buttons", "Button", "BitButton.scss"), "\n.bit-btn-fil {");
        var mixin = Mixin().Match(SourceFiles.Read("Bit.BlazorUI", "Styles", "functions.scss").ReplaceLineEndings("\n")).Value;

        var read = ButtonVariable().Matches(button).Select(m => m.Value).Distinct().ToArray();
        Assert.HasCount(24, read);

        // The fill tier is written by a loop over the states and the parts, and the shared one a line each.
        StringAssert.Contains(mixin, "@each $state in '', 'hover-', 'active-', 'disabled-' {");
        StringAssert.Contains(mixin, "@each $part in color, background, border-color {");
        StringAssert.Contains(mixin, "--bit-Button-fill-#{$state}#{$part}: initial;");

        foreach (var name in read)
        {
            if (FillVariable().IsMatch(name)) continue;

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
        var block = SourceFiles.GetScssBlock(stylesheet, $"\n{selector} {{");

        StringAssert.Contains(block, "@include quiet-button-colors(");

        foreach (var part in new[] { "color", "background", "border-color", "hover-color", "hover-background", "active-background", "disabled-color", "disabled-background" })
        {
            // No fallback: an unset one is what hands the color over to the host-default class of the button.
            StringAssert.Contains(block, $"${part}: var({prefix}{part})");
        }
    }

    [GeneratedRegex(@"@mixin quiet-button-colors\(.*?\n\}", RegexOptions.Singleline)]
    private static partial Regex Mixin();

    [GeneratedRegex(@"--bit-Button-[a-z-]+")]
    private static partial Regex ButtonVariable();

    [GeneratedRegex(@"^--bit-Button-fill-(hover-|active-|disabled-)?(color|background|border-color)$")]
    private static partial Regex FillVariable();
}
