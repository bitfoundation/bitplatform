using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bheadless;

/// <summary>
/// Turns on F6 / Shift+F6 navigation between the page's landmarks - header, navigation, main, complementary, footer,
/// search and named regions and forms - as React Aria's <c>useLandmark</c> and desktop applications do: keyboard users
/// jump between the areas of a page instead of tabbing through every link on the way. A landmark gets back the element
/// that last had the focus in it; one never visited is focused itself. Renders an empty, never shown
/// <c>&lt;template hidden data-bit-bh-landmarks&gt;</c>, which the JS runtime looks for; place it once (in the layout).
/// The marker takes a place among its siblings (<c>:first-child</c>, <c>+</c> / <c>~</c>), while the <c>hidden</c>
/// keeps it out of utilities that skip hidden children, such as Tailwind's <c>space-y-*</c> / <c>divide-*</c>.
///
/// <code>
/// &lt;BitBhLandmarkNavigation /&gt;
/// </code>
/// </summary>
public sealed class BitBhLandmarkNavigation : BitBhComponentBase
{
    protected override string DefaultTag => "template";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "template");
        builder.AddAttribute(1, "hidden", true);
        builder.AddAttribute(2, "data-bit-bh-landmarks", true);
        builder.CloseElement();
    }
}
