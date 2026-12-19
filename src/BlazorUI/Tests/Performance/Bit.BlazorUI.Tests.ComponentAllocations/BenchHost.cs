using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// Renders <see cref="Count"/> instances of one component side by side. <see cref="Variant"/> changes their Class and
/// Style, the two parameters every component resets its class and style builders for, so re-rendering the host with
/// the other variant makes every instance build both strings again. Given <see cref="Params"/>, the instances are
/// rendered inside a <see cref="BitParams"/> holding them, the way an app's global one holds the params of every
/// component it uses.
/// </summary>
internal sealed class BenchHost : ComponentBase
{
    private readonly RenderFragment _instances;

    public BenchHost() => _instances = RenderInstances;



    [Parameter] public int Count { get; set; }

    [Parameter] public IReadOnlyList<IBitComponentParams>? Params { get; set; }

    [Parameter] public Scenario Scenario { get; set; } = default!;

    [Parameter] public int Variant { get; set; }



    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Params is null)
        {
            RenderInstances(builder);
            return;
        }

        // The content is the very same fragment on every render, so a render of the host that only changes the params
        // objects reaches the instances through what the BitParams cascades, and not through their parent.
        builder.OpenComponent<BitParams>(0);
        builder.AddComponentParameter(1, nameof(BitParams.Parameters), Params);
        builder.AddComponentParameter(2, nameof(BitParams.ChildContent), _instances);
        builder.CloseComponent();
    }



    private void RenderInstances(RenderTreeBuilder builder)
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
