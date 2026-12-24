namespace Bit.BlazorUI;

/// <summary>
/// Whether the content of a component's popup - a picker's grids, a menu's items - is in the markup: while the popup is
/// open, and for a moment after it closes, but not while it stays closed, where a parent re-render would otherwise
/// rebuild and diff the whole of it for nothing. The popup element itself stays, with its id, so the scripts set up on
/// it and the aria references to it hold.
/// </summary>
/// <remarks>
/// <para>
/// The component asks <see cref="Draw"/> in its markup, around the content, and calls <see cref="AfterRender"/> from
/// <c>OnAfterRenderAsync</c>. Before the script that shows and places the popup is called, it awaits
/// <see cref="RenderAsync"/>: an opening from an event handler would otherwise reach the script ahead of the render that
/// adds the content, and the popup would be measured and placed around nothing. The wait is for the render to be in the
/// page, as <c>BitCallout</c>'s <c>LazyRender</c> waits for it, so on Server it takes the render's round trip.
/// </para>
/// <para>
/// A closed popup keeps its content for <see cref="GraceMilliseconds"/> from the first render that sees it closed: a
/// responsive panel slides out over its exit transition, and a parent render on the close (a two-way bound open state)
/// comes before the script has hidden a popup at all. The content goes with the first render after that, so a picker
/// closed and never rendered again keeps it - what costs is the renders, and the first one drops it.
/// </para>
/// </remarks>
internal sealed class BitPopupContent
{
    /// <summary>How long a closed popup keeps its content, from the first render that sees it closed.</summary>
    internal const long GraceMilliseconds = 1000;

    private long _keepUntil;
    private TaskCompletionSource? _render;

    /// <summary>Whether the content was in the markup of the last render.</summary>
    public bool Drawn { get; private set; }

    /// <summary>
    /// Whether the content goes into the markup of this render, given whether the popup is <paramref name="open"/> (or
    /// always shown, as a standalone picker's is). Called once per render, by the markup.
    /// </summary>
    public bool Draw(bool open)
    {
        if (open)
        {
            _keepUntil = 0;
            return Drawn = true;
        }

        if (Drawn is false) return false;

        var now = Environment.TickCount64;
        if (_keepUntil == 0)
        {
            _keepUntil = now + GraceMilliseconds;
        }

        return Drawn = now < _keepUntil;
    }

    /// <summary>
    /// Renders the content now if the last render left it out, and completes once that render is in the page; completes
    /// at once where the content is already there, unless it is to be rendered <paramref name="again"/> with more in it.
    /// </summary>
    public Task RenderAsync(Action stateHasChanged, bool again = false)
    {
        if (Drawn && again is false) return Task.CompletedTask;

        _render ??= new TaskCompletionSource();
        var task = _render.Task;

        stateHasChanged();

        return task;
    }

    /// <summary>Completes a <see cref="RenderAsync"/> waiting for a render; called from <c>OnAfterRenderAsync</c>.</summary>
    public void AfterRender()
    {
        if (_render is not { } render) return;

        _render = null;
        render.TrySetResult();
    }

    /// <summary>Lets a <see cref="RenderAsync"/> still waiting go, when the component is disposed before the render.</summary>
    public void Release() => AfterRender();
}
