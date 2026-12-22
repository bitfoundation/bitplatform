using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// The .NET side of <c>BitAiScrollStops.ts</c>, which gives the scrolling boxes of the AI components (data-bit-ai-scroll)
/// a tab stop while they have something to scroll.
/// </summary>
/// <remarks>
/// The script watches the page for those boxes only once one is on it, rather than every page of the app from the moment
/// it loads (A11.3 of docs/plans/Performance/06-ai.md). It starts the watch itself for a box already on the page as it
/// loads; a box rendered interactively is reported here by its component after the render that drew it, once per
/// <see cref="IJSRuntime"/> - once per WebAssembly app, Server circuit or WebView page - and every later box of that
/// runtime is found by the watch.
/// </remarks>
internal static class BitAiScrollStops
{
    private static readonly ConditionalWeakTable<IJSRuntime, Task> _starts = new();

    internal static async ValueTask StartAsync(IJSRuntime js)
    {
        if (js.IsRuntimeInvalid()) return;

        var start = _starts.GetValue(js, static js => js.InvokeVoid("BitBlazorUI.AiScrollStops.start").AsTask());

        try
        {
            await start;
        }
        catch (Exception e) when (e is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
            // Started again by the next box rather than left unstarted for the rest of the runtime. A box goes without its
            // tab stop until then, never without its render: thrown out of OnAfterRenderAsync, this would end a circuit.
            if (_starts.TryGetValue(js, out var stored) && stored == start)
            {
                _starts.Remove(js);
            }
        }
    }
}

/// <summary>
/// Whether a view has reported the scrolling box it draws (data-bit-ai-scroll) to <see cref="BitAiScrollStops"/>: it does
/// so after the first render that drew one, and asks nothing more from then on.
/// </summary>
/// <remarks>
/// A field of the views that draw such a box, never a member of <see cref="BitAiComponentBase"/>: the publish keeps the
/// script of a type the app's components reach (an interop identifier of its code), so a member of the base would keep
/// BitAiScrollStops.js in every app that renders any AI component - one that renders a copy button alone included.
/// </remarks>
internal struct BitAiScrollBoxReport
{
    private bool _reported;

    public ValueTask ReportAsync(IJSRuntime js)
    {
        if (_reported) return ValueTask.CompletedTask;

        _reported = true;

        return BitAiScrollStops.StartAsync(js);
    }
}
