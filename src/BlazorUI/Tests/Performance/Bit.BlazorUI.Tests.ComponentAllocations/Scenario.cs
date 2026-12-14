using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>One component and the parameters each of its instances gets besides Class and Style.</summary>
internal sealed record Scenario(Type ComponentType, IReadOnlyList<(string Name, object? Value)> Parameters)
{
    public string Name => ComponentType.Name;

    private static readonly RenderFragment Text = builder => builder.AddContent(0, "Bench");

    private static Scenario Of<T>(params (string Name, object? Value)[] parameters) where T : IComponent
        => new(typeof(T), parameters);

    /// <summary>
    /// Leaf components a page has many of, the layout ones that nest, and a few inputs. Each one is given the
    /// parameters that make it render what it usually does, and nothing that would call into a browser.
    /// </summary>
    public static IReadOnlyList<Scenario> All { get; } =
    [
        Of<BitButton>(("ChildContent", Text)),
        Of<BitActionButton>(("ChildContent", Text), ("IconName", "Add")),
        Of<BitToggleButton>(("Text", "Bench")),
        Of<BitIcon>(("IconName", "Add")),
        Of<BitText>(("ChildContent", Text)),
        Of<BitLink>(("Href", "#"), ("ChildContent", Text)),
        Of<BitLabel>(("ChildContent", Text)),
        Of<BitImage>(("Src", "bench.png")),
        Of<BitSeparator>(),
        Of<BitBadge>(("Content", "1"), ("ChildContent", Text)),
        Of<BitTag>(("Text", "Bench")),
        Of<BitPersona>(("Text", "Bench")),
        Of<BitStack>(("ChildContent", Text)),
        Of<BitGrid>(("ChildContent", Text)),
        Of<BitSpacer>(),
        Of<BitCard>(("ChildContent", Text)),
        Of<BitScrollablePane>(("ChildContent", Text)),
        Of<BitCircleLoading>(),
        Of<BitTextField>(("Label", "Bench")),
        Of<BitCheckbox>(("Label", "Bench")),
        Of<BitToggle>(("Label", "Bench")),
        Of<BitSearchBox>(("Placeholder", "Bench")),
    ];
}
