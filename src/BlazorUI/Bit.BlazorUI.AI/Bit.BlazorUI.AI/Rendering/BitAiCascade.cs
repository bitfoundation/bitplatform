namespace Bit.BlazorUI;

/// <summary>
/// Cascades a value to its content as a <see cref="CascadingValue{TValue}"/> does, and tells the components reading it of
/// a change only when another instance is handed in.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="CascadingValue{TValue}"/> that is not fixed tells every component reading the value of a change each time
/// it is handed its parameters - each time the component around it renders - unless the value is of a type the framework
/// knows to be immutable (a string, a number), which none of a class type is. So each render of a <see cref="BitAiChat"/>
/// - as a turn starts and as it ends - handed its options to every AI component in it, and each of them that draws on
/// every pass rendered: with 60 messages in the chat, some 30 part views, 30 message actions, 90 copy buttons and 190
/// buttons twice a turn, most of the two long tasks a turn started and ended with in a browser running .NET (130 and 75
/// ms as it started, 50-70 ms left; docs/plans/Performance/PROGRESS.md, "A turn's start and end").
/// </para>
/// <para>
/// The values cascaded through this are immutable (<see cref="BitAiUiOptions"/>, a record whose properties are set as
/// it is made; <see cref="BitAiServices"/>, the same) or stand for their identity (<see cref="BitAiReadAloud"/>), so the
/// same instance is the same value. The value is cascaded by a <see cref="CascadingValue{TValue}"/> that is handed its
/// parameters only when the value is another instance; the content is drawn by a component of its own inside it, which
/// this one draws again whenever it is handed its parameters with the same value, so the content renders as it would
/// have under a plain <see cref="CascadingValue{TValue}"/>.
/// </para>
/// </remarks>
internal sealed class BitAiCascade<TValue> : ComponentBase where TValue : class
{
    private readonly RenderFragment _content;
    private Content? _drawnContent;
    private TValue? _cascaded;
    private bool _drawn;



    public BitAiCascade()
    {
        // Held in a field, so the cascading value is handed the same fragment whenever it is handed its parameters.
        _content = builder =>
        {
            builder.OpenComponent<Content>(0);
            builder.AddComponentParameter(1, nameof(Content.Owner), this);
            builder.AddComponentReferenceCapture(2, content => _drawnContent = (Content)content);
            builder.CloseComponent();
        };
    }



    /// <summary>The content the value is cascaded to.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The value cascaded.</summary>
    [Parameter] public TValue? Value { get; set; }



    // The same value: the content is drawn on its own (OnParametersSet), and the cascading value is left as it was.
    protected override bool ShouldRender() => _drawn is false || ReferenceEquals(_cascaded, Value) is false;

    protected override void OnParametersSet()
    {
        if (_drawn && ReferenceEquals(_cascaded, Value)) _drawnContent?.Draw();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _drawn = true;
        _cascaded = Value;

        builder.OpenComponent<CascadingValue<TValue>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<TValue>.Value), Value);
        builder.AddComponentParameter(2, nameof(CascadingValue<TValue>.ChildContent), _content);
        builder.CloseComponent();
    }



    // The content of the cascade, drawn whenever the cascade is handed its parameters: by the cascading value, which hands
    // it its owner when the value changed, or by the owner itself (Draw) when it did not.
    private sealed class Content : ComponentBase
    {
        [Parameter] public BitAiCascade<TValue> Owner { get; set; } = default!;

        public void Draw() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Owner.ChildContent);
    }
}
