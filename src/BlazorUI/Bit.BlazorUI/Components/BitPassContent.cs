namespace Bit.BlazorUI;

/// <summary>
/// The content a page gave a component, rendered again with the component's parameter passes only. A component that renders
/// on its own - a carousel moving to its next slide - would otherwise render the page's content with it, the slides and
/// all they hold: a fragment is a parameter Blazor always takes for a changed one.
/// </summary>
/// <remarks>
/// What the content shows of the page changes with a render of the page, which is a parameter pass of the component around
/// it. The fragment itself does not tell one from another: a delegate equals the one before whenever its method and target
/// do, whatever it reads.
/// </remarks>
internal sealed class BitPassContent : ComponentBase
{
    private int _renderedVersion;



    /// <summary>The content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The parameter pass the component is in, counted by it.</summary>
    [Parameter] public int Version { get; set; }



    /// <summary>Renders <paramref name="content"/> again only once <paramref name="version"/> has moved.</summary>
    internal static RenderFragment Create(RenderFragment? content, int version) => builder =>
    {
        builder.OpenComponent<BitPassContent>(0);
        builder.AddComponentParameter(1, nameof(ChildContent), content);
        builder.AddComponentParameter(2, nameof(Version), version);
        builder.CloseComponent();
    };



    // The first render takes place without ShouldRender being asked, so what it rendered with is noted here.
    protected override void OnInitialized()
    {
        _renderedVersion = Version;
    }

    protected override bool ShouldRender()
    {
        if (_renderedVersion == Version) return false;

        _renderedVersion = Version;

        return true;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, ChildContent);
}
