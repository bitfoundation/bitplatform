namespace Bit.BlazorUI;

/// <summary>
/// A render boundary of the <see cref="BitFilterBuilder"/>: one group or one condition, drawn again only when it changed.
/// </summary>
/// <remarks>
/// A condition is three controls or more, two of them dropdowns, and every change of the filter renders the builder at
/// least once itself and once more through the page that binds it. Behind this gate a change draws again the condition it
/// was made in and the headers of the groups around it: a part is drawn again when it says so (<see cref="Version"/>),
/// when its place among the others does (<see cref="Label"/>) and when what the page gives the builder does
/// (<see cref="RenderKey"/>). It implements <see cref="IComponent"/> itself, so its parameters are assigned without the
/// reflection <see cref="ComponentBase"/> builds its setters with.
/// </remarks>
internal sealed class _BitFilterBuilderGate : IComponent, IBitRenderGate
{
    private RenderHandle _renderHandle;
    private readonly RenderFragment _render;

    private bool _rendered;
    private long _renderedKey;
    private long _renderedVersion;
    private string? _renderedLabel;
    private _BitFilterBuilderNode? _renderedNode;

    public _BitFilterBuilderGate()
    {
        _render = builder =>
        {
            _rendered = true;
            _renderedKey = RenderKey;
            _renderedVersion = Version;
            _renderedLabel = Label;
            _renderedNode = Node;

            if (Node is not null) builder.AddContent(0, Content, Node);
        };
    }

    /// <summary>What draws the part, asked for it only when the part renders.</summary>
    [Parameter] public RenderFragment<_BitFilterBuilderNode>? Content { get; set; }

    /// <summary>What the part is called for screen readers, which follows its place among the others.</summary>
    [Parameter] public string? Label { get; set; }

    [Parameter] public _BitFilterBuilderNode? Node { get; set; }

    /// <summary>The version of what the page gives the builder: its fields, words, classes, ...</summary>
    [Parameter] public long RenderKey { get; set; }

    /// <summary>The <see cref="_BitFilterBuilderNode.Version"/> of the part.</summary>
    [Parameter] public long Version { get; set; }

    public void Attach(RenderHandle renderHandle) => _renderHandle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(Content): Content = (RenderFragment<_BitFilterBuilderNode>?)parameter.Value; break;
                case nameof(Label): Label = (string?)parameter.Value; break;
                case nameof(Node): Node = (_BitFilterBuilderNode?)parameter.Value; break;
                case nameof(RenderKey): RenderKey = (long)parameter.Value; break;
                case nameof(Version): Version = (long)parameter.Value; break;
                // Only the builder renders the gate, with the parameters above; anything else is ignored rather than thrown on.
                default: break;
            }
        }

        if (ShouldRender()) _renderHandle.Render(_render);

        return Task.CompletedTask;
    }

    private bool ShouldRender() => _rendered is false
        || _renderHandle.IsRenderingOnMetadataUpdate
        || _renderedKey != RenderKey
        || _renderedVersion != Version
        || _renderedLabel != Label
        || ReferenceEquals(_renderedNode, Node) is false;
}
