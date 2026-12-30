namespace Bit.BlazorUI;

/// <summary>
/// The content of one item (or of a whole list) in a component of its own, which renders it again only when its
/// <see cref="State"/> - everything the content reads that can change - is another one, not with every render of the
/// component it is in: the item is a reference, which Blazor always takes for a changed one. A state holds the count of
/// the parameters passes of that component, so what a page changes, an item edited in place included, is always drawn.
/// </summary>
internal sealed class _BitItemGate<TState> : IComponent where TState : IEquatable<TState>
{
    private readonly RenderFragment _render;
    private RenderHandle _renderHandle;
    private bool _rendered;
    private TState _renderedState = default!;

    public _BitItemGate()
    {
        _render = builder =>
        {
            _rendered = true;
            _renderedState = State;

            builder.AddContent(0, Content, State);
        };
    }

    [Parameter] public RenderFragment<TState>? Content { get; set; }

    [Parameter] public TState State { get; set; } = default!;

    public void Attach(RenderHandle renderHandle) => _renderHandle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(Content): Content = (RenderFragment<TState>?)parameter.Value; break;
                case nameof(State): State = (TState)parameter.Value; break;
                default: throw new ArgumentException($"{nameof(_BitItemGate<TState>)} has no parameter named '{parameter.Name}'.");
            }
        }

        if (_rendered is false || _renderedState.Equals(State) is false || _renderHandle.IsRenderingOnMetadataUpdate)
        {
            _renderHandle.Render(_render);
        }

        return Task.CompletedTask;
    }
}
