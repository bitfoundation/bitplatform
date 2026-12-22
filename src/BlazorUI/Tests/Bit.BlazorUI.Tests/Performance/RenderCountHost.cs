using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// A page around the component a render-count scenario measures: it renders its <see cref="ChildContent"/>, and
/// <see cref="RerenderAsync"/> renders it again with nothing changed - what a page does on any change of its own
/// state, which hands every component in it a parameter pass with the same values.
/// </summary>
public sealed class RenderCountHost : ComponentBase
{
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Renders the host again, with the same content.</summary>
    public Task RerenderAsync() => InvokeAsync(StateHasChanged);

    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
}
