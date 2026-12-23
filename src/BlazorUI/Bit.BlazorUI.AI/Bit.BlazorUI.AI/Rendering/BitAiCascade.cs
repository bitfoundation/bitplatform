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
/// ms as it started, 50-70 ms left).
/// </para>
/// <para>
/// The values cascaded through this are immutable (<see cref="BitAiUiOptions"/>, a record whose properties are set as
/// it is made; <see cref="BitAiServices"/>, the same) or stand for their identity (<see cref="BitAiReadAloud"/>), so the
/// same instance is the same value. It is a <see cref="CascadingValue{TValue}"/> itself, so it costs the one component
/// that is, and takes its parameters ahead of it: with another value it hands them on, and with the same one it draws the
/// content on its own, as the <see cref="CascadingValue{TValue}"/> would have, and tells no component of a change.
/// </para>
/// </remarks>
internal sealed class BitAiCascade<TValue> : CascadingValue<TValue>, IComponent where TValue : class
{
    // What a CascadingValue draws, in the same place of its tree, so either's render is a diff of the other's.
    private RenderFragment? _render;
    private RenderHandle _renderHandle;
    private bool _cascaded;



    void IComponent.Attach(RenderHandle renderHandle)
    {
        _renderHandle = renderHandle;

        Attach(renderHandle);
    }

    Task IComponent.SetParametersAsync(ParameterView parameters)
    {
        if (_cascaded && ReferenceEquals(parameters.GetValueOrDefault<TValue>(nameof(Value)), Value))
        {
            ChildContent = parameters.GetValueOrDefault<RenderFragment>(nameof(ChildContent))!;
            _renderHandle.Render(_render ??= builder => builder.AddContent(0, ChildContent));

            return Task.CompletedTask;
        }

        _cascaded = true;

        return SetParametersAsync(parameters);
    }
}
