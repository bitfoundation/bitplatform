namespace Bit.BlazorUI;

/// <summary>
/// A render boundary of the <see cref="BitDashboard"/>: a part of one widget - its header, its content, or the
/// dashboard's own buttons in its header - rendered again only when what it shows may have changed.
/// </summary>
/// <remarks>
/// A change on a dashboard renders it several times over - the layout's callback, the page's own callbacks, the
/// layout's announcement - and a render of the dashboard otherwise runs every widget's header (its buttons) and content
/// (the kind's template) again, which at fifty widgets is most of the time a key takes in WebAssembly. Behind this gate a
/// part renders again when the dashboard says it may have changed (<see cref="RenderKey"/>), when the widget's own fields
/// change (a resize, a layout restored), when its <see cref="Title"/> does and when customizing starts or ends; a render
/// that changed none of them leaves it as it is. The header and the content are given a key bumped by every pass of the
/// page's parameters, since the app's templates may read anything of the page; the dashboard's own buttons a key bumped
/// only when the words, classes or styles they are drawn with change. It implements <see cref="IComponent"/> itself, so
/// its parameters are assigned without the reflection <see cref="ComponentBase"/> builds its setters with.
/// </remarks>
internal sealed class _BitDashboardWidgetGate : IComponent, IBitRenderGate
{
    private RenderHandle _renderHandle;
    private readonly RenderFragment _render;

    private bool _rendered;
    private long _renderedKey;
    private bool _renderedEditing;
    private string? _renderedTitle;
    private BitDashboardWidget? _renderedWidget;
    private string? _renderedId;
    private string? _renderedKind;
    private string? _renderedWidgetTitle;
    private int? _renderedColumns;
    private int? _renderedRows;

    public _BitDashboardWidgetGate()
    {
        _render = builder =>
        {
            _rendered = true;
            _renderedKey = RenderKey;
            _renderedEditing = Editing;
            _renderedTitle = Title;
            _renderedWidget = Widget;
            _renderedId = Widget?.Id;
            _renderedKind = Widget?.Kind;
            _renderedWidgetTitle = Widget?.Title;
            _renderedColumns = Widget?.Columns;
            _renderedRows = Widget?.Rows;

            if (Widget is not null)
            {
                builder.AddContent(0, Content, Widget);
            }
        };
    }

    /// <summary>What draws the part, asked for it only when the part renders.</summary>
    [Parameter] public RenderFragment<BitDashboardWidget>? Content { get; set; }

    /// <summary>Whether the dashboard is being customized, which its header's buttons and its content follow.</summary>
    [Parameter] public bool Editing { get; set; }

    /// <summary>The version of what the dashboard renders the part with; the part renders again when it differs.</summary>
    [Parameter] public long RenderKey { get; set; }

    /// <summary>The title the part names the widget by (its own, its kind's, ...).</summary>
    [Parameter] public string? Title { get; set; }

    [Parameter] public BitDashboardWidget? Widget { get; set; }

    public void Attach(RenderHandle renderHandle) => _renderHandle = renderHandle;

    public Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            switch (parameter.Name)
            {
                case nameof(Content): Content = (RenderFragment<BitDashboardWidget>?)parameter.Value; break;
                case nameof(Editing): Editing = parameter.Value is true; break;
                case nameof(RenderKey): RenderKey = (long)parameter.Value; break;
                case nameof(Title): Title = (string?)parameter.Value; break;
                case nameof(Widget): Widget = (BitDashboardWidget?)parameter.Value; break;
                // Only the dashboard renders the gate, with the parameters above; anything else is ignored rather than thrown
                // on (see "A component never throws" in src/BlazorUI/CLAUDE.md).
                default: break;
            }
        }

        if (ShouldRender()) _renderHandle.Render(_render);

        return Task.CompletedTask;
    }

    private bool ShouldRender() => _rendered is false
        || _renderHandle.IsRenderingOnMetadataUpdate
        || _renderedKey != RenderKey
        || _renderedEditing != Editing
        || _renderedTitle != Title
        || ReferenceEquals(_renderedWidget, Widget) is false
        || _renderedId != Widget?.Id
        || _renderedKind != Widget?.Kind
        || _renderedWidgetTitle != Widget?.Title
        || _renderedColumns != Widget?.Columns
        || _renderedRows != Widget?.Rows;
}