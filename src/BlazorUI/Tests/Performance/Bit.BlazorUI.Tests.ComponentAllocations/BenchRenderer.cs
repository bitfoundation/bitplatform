using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The smallest renderer that runs the whole component lifecycle: parameters, OnInitialized, the render tree, the diff
/// and OnAfterRender. It sends the batches nowhere, so what is measured is the components' own work and the
/// framework's, without the copies of every frame a test renderer such as bUnit's keeps.
/// </summary>
internal sealed class BenchRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
{
    public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

    public Task RenderAsync(int componentId, ParameterView parameters)
        => Dispatcher.InvokeAsync(() => RenderRootComponentAsync(componentId, parameters));

    public int Attach(IComponent component) => AssignRootComponentId(component);

    protected override void HandleException(Exception exception)
        => throw new InvalidOperationException("A component threw while it was benchmarked.", exception);

    protected override Task UpdateDisplayAsync(in RenderBatch renderBatch) => Task.CompletedTask;
}
