namespace Bit.BlazorUI;

/// <summary>
/// Draws what one renderer of the app's own drew for a <see cref="BitAiMarkdownView"/> (a formula, a code block, a
/// citation chip, in its <see cref="BitAiRendererBoundary"/>), adding no element of its own, and draws it again only
/// when what the renderer is handed changed.
/// </summary>
/// <remarks>
/// The block still being written is parsed again on every frame, into new nodes, so without a gate every formula and
/// chip of it is handed to its renderer again per frame - an app's KaTeX or Mermaid component re-rendering, and usually
/// calling into JS, for a value it has already drawn. The contexts the renderers are handed are records, so an
/// unchanged formula is an equal context. The content is the view's own fragment, a new one on every render, so it is
/// never compared; what it draws from is handed beside it - the renderer, its context, and the token the view replaces
/// whenever anything else it draws from changed (its options and strings, the renderer registry, its base parameters;
/// see BitAiMarkdownView.NoteRenderInputs). Content that failed is tried again whenever the gate draws it, which is
/// whenever what its renderer is handed changes.
/// </remarks>
internal sealed class BitAiRendererGate : ComponentBase
{
    private Drawn _drawn;



    /// <summary>The view's fragment that draws the renderer's content in its boundary.</summary>
    [Parameter] public RenderFragment? Content { get; set; }

    /// <summary>What the renderer is handed: a record, compared by value.</summary>
    [Parameter] public object? Context { get; set; }

    /// <summary>The renderer.</summary>
    [Parameter] public Delegate? Renderer { get; set; }

    /// <summary>What stands for everything else of the view the content reads: another instance once any of it changed.</summary>
    [Parameter] public object? Version { get; set; }



    protected override bool ShouldRender() => Current().Equals(_drawn) is false;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _drawn = Current();

        builder.AddContent(0, Content);
    }

    private Drawn Current() => new(Renderer, Context, Version);

    // The renderer compares as a reference, the context by value (the contexts are records).
    private readonly struct Drawn(Delegate? renderer, object? context, object? version) : IEquatable<Drawn>
    {
        private readonly Delegate? _renderer = renderer;
        private readonly object? _context = context;
        private readonly object? _version = version;

        public bool Equals(Drawn other) =>
            ReferenceEquals(_renderer, other._renderer) && Equals(_context, other._context) && ReferenceEquals(_version, other._version);

        public override bool Equals(object? obj) => obj is Drawn other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_context, _version);
    }
}
