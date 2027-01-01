namespace Bit.BlazorUI;

/// <summary>
/// The column definitions of a <see cref="BitDataGrid{TItem}"/>, which draw nothing: rendered again when the grid is
/// given its parameters, not with every render of the grid.
/// </summary>
internal sealed class _BitDataGridColumnsGate : IComponent
{
    private readonly RenderFragment _render;
    private RenderHandle _renderHandle;
    private int? _renderedVersion;

    public _BitDataGridColumnsGate()
    {
        _render = builder =>
        {
            _renderedVersion = Version;
            OnRendering?.Invoke();

            builder.AddContent(0, ChildContent);
            builder.AddContent(1, Columns);
        };
    }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter] public RenderFragment? Columns { get; set; }

    /// <summary>Told as the gate renders, ahead of the columns it holds.</summary>
    [Parameter] public Action? OnRendering { get; set; }

    /// <summary>The count of the parameters passes of the grid.</summary>
    [Parameter] public int Version { get; set; }

    public void Attach(RenderHandle renderHandle) => _renderHandle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(ChildContent): ChildContent = (RenderFragment?)parameter.Value; break;
                case nameof(Columns): Columns = (RenderFragment?)parameter.Value; break;
                case nameof(OnRendering): OnRendering = (Action?)parameter.Value; break;
                case nameof(Version): Version = (int)parameter.Value; break;
                default: throw new ArgumentException($"{nameof(_BitDataGridColumnsGate)} has no parameter named '{parameter.Name}'.");
            }
        }

        if (_renderedVersion != Version || _renderHandle.IsRenderingOnMetadataUpdate) _renderHandle.Render(_render);

        return Task.CompletedTask;
    }
}
