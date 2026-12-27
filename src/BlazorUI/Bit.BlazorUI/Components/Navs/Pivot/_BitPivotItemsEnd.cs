using System.ComponentModel;
using IComponent = Microsoft.AspNetCore.Components.IComponent;

namespace Bit.BlazorUI;

/// <summary>
/// Written right after the tabs of a <see cref="BitPivot"/>, rendering nothing. Blazor creates the components of one
/// render in the order they are written in, so once this one is created every tab written straight into the pivot has
/// registered, and a tab registering later sits inside another component, whose place among the others is not known.
/// </summary>
/// <remarks>Public only because the Razor compiler finds no internal component; it is not meant to be used on its own.</remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class _BitPivotItemsEnd : IComponent
{
    [Parameter] public BitPivot? Pivot { get; set; }

    void IComponent.Attach(RenderHandle renderHandle) { }

    Task IComponent.SetParametersAsync(ParameterView parameters)
    {
        Pivot = parameters.GetValueOrDefault<BitPivot>(nameof(Pivot));

        Pivot?.HandleItemsDeclared();

        return Task.CompletedTask;
    }
}
