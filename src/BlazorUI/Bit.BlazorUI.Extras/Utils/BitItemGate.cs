namespace Bit.BlazorUI;

/// <summary>
/// Opens a <see cref="_BitItemGate{TState}"/> from C#: the Razor compiler takes an internal component for an HTML element.
/// </summary>
internal static class BitItemGate
{
    internal static void Open<TState>(RenderTreeBuilder builder, object? key, TState state, RenderFragment<TState> content)
        where TState : IEquatable<TState>
    {
        builder.OpenComponent<_BitItemGate<TState>>(0);
        builder.SetKey(key);
        builder.AddComponentParameter(1, nameof(_BitItemGate<TState>.State), state);
        builder.AddComponentParameter(2, nameof(_BitItemGate<TState>.Content), content);
        builder.CloseComponent();
    }

    internal static RenderFragment Render<TState>(TState state, RenderFragment<TState> content) where TState : IEquatable<TState>
        => builder => Open(builder, null, state, content);
}
