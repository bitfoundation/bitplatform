using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>One component and the parameters each of its instances gets besides Class and Style.</summary>
internal sealed record Scenario(Type ComponentType, IReadOnlyList<(string Name, object? Value)> Parameters)
{
    /// <summary>The name it is listed, picked and reported by: the component's, unless the scenario names itself.</summary>
    public string Name => Label ?? ComponentType.Name;

    /// <summary>A name of its own, for a scenario of a generic component or one of several of the same component.</summary>
    public string? Label { get; init; }

    /// <summary>
    /// The group it belongs to (<c>core</c>, <c>items</c>, <c>extras</c>, <c>ai</c>): a grouped scenario is much heavier per instance than the
    /// leaf components, so it runs only when it, or its group, is named, and with <see cref="Instances"/> instances.
    /// </summary>
    public string? Group { get; init; }

    /// <summary>How many instances it renders when <c>--instances</c> is not given; null for the run's default.</summary>
    public int? Instances { get; init; }

    /// <summary>Whether it needs the services of Bit.BlazorUI.Extras.</summary>
    public bool Extras { get; init; }

    /// <summary>Whether it needs the services of Bit.BlazorUI.AI.</summary>
    public bool Ai { get; init; }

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

        .. CoreScenarios.All,
        .. ItemScenarios.All,
        .. ExtrasScenarios.All,
        .. AiScenarios.All,
    ];
}
