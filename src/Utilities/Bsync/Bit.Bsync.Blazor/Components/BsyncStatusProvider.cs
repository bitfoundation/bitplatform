using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Bit.Bsync;

/// <summary>
/// Cascades the collection's <see cref="BsyncStatus"/> to its children and re-renders them when it changes (D6), so any
/// component can take <c>[CascadingParameter] BsyncStatus Status</c> to show "offline", "3 changes waiting" or a
/// storage warning without subscribing itself.
/// </summary>
/// <typeparam name="TDocument">The synchronized entity type whose collection's status is shown.</typeparam>
public sealed class BsyncStatusProvider<TDocument> : ComponentBase, IDisposable
    where TDocument : class, IBsyncEntity
{
    private IDisposable? _subscription;

    [Inject]
    private IBsyncCollection<TDocument> Collection { get; set; } = default!;

    /// <summary>The children that receive the status.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() =>
        _subscription = Collection.Subscribe(() => _ = InvokeAsync(StateHasChanged));

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<BsyncStatus>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<BsyncStatus>.Value), Collection.Status);
        builder.AddComponentParameter(2, nameof(CascadingValue<BsyncStatus>.ChildContent), ChildContent);
        builder.CloseComponent();
    }

    /// <inheritdoc />
    public void Dispose() => _subscription?.Dispose();
}
