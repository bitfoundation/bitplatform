using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// Renders <see cref="Count"/> instances of one component side by side. <see cref="Variant"/> changes their Class and
/// Style, the two parameters every component resets its class and style builders for, so re-rendering the host with
/// the other variant makes every instance build both strings again.
/// </summary>
internal sealed class BenchHost : ComponentBase
{
    [Parameter] public int Count { get; set; }

    [Parameter] public Scenario Scenario { get; set; } = default!;

    [Parameter] public int Variant { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var even = Variant % 2 == 0;

        for (var i = 0; i < Count; i++)
        {
            builder.OpenComponent(0, Scenario.ComponentType);
            builder.AddComponentParameter(1, "Class", even ? "bench-a" : "bench-b");
            builder.AddComponentParameter(2, "Style", even ? "--bench:1" : "--bench:2");
            foreach (var (name, value) in Scenario.Parameters)
            {
                builder.AddComponentParameter(3, name, value);
            }
            builder.CloseComponent();
        }
    }
}
