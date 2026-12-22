using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// The one timer every component of a renderer asking for a render (<see cref="BitAiComponentBase.RequestRender"/>) waits
/// on: each tick draws all of them, in one render batch where it can.
/// </summary>
/// <remarks>
/// <para>
/// A component of its own scheduler drew on a timer of its own, so N components streaming at once - a reasoning part and
/// the text after it, tool calls whose arguments stream side by side, an agent run and its steps - were N timers and N
/// render batches every interval: on Blazor Server N messages down the circuit, and in the browser N patches of the page
/// and N passes of the scripts watching it (A7 of docs/plans/Performance/06-ai.md).
/// </para>
/// <para>
/// So one clock serves every component of a renderer that asks with the same interval: the first request in a quiet
/// interval starts its timer, every request before it fires joins it, and the tick draws them all on the renderer's
/// dispatcher, in the order they asked. A request during a tick, or before the tick's work has come back, waits for the
/// next one, so a component still draws at most once an interval and a slow renderer falls behind in renders, never in
/// memory.
/// </para>
/// <para>
/// One <c>InvokeAsync</c> is not one render batch: a render asked for outside a batch is drawn there and then, in a batch
/// of its own. A render asked for while a batch is being drawn joins it. So the tick asks the components one at a time,
/// and the first one that draws pulls the others into its batch as it does (<see cref="JoinBatch"/>, which a component
/// calls as it starts to render). A component that draws nothing (its <c>ShouldRender</c> says no) hands the turn to the
/// next.
/// </para>
/// <para>
/// A component reaches neither its renderer nor its dispatcher, so the clocks are kept per service scope - one per
/// circuit on Blazor Server and in a Hybrid web view, the app's in the browser, one per request when prerendered - which
/// is one renderer. Should two renderers ever share a scope, each component still draws on its own dispatcher (its own
/// <c>InvokeAsync</c>, which runs at once when it is already there), only in a batch of its own.
/// </para>
/// </remarks>
internal sealed class BitAiFrameClock
{
    private static readonly ConditionalWeakTable<IServiceProvider, Dictionary<TimeSpan, BitAiFrameClock>> _clocks = new();

    private readonly TimeSpan _interval;
    private readonly object _gate = new();
    private readonly List<BitAiComponentBase> _due = [];
    private readonly HashSet<BitAiComponentBase> _dueSet = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<BitAiComponentBase> _drawing = new();
    private bool _scheduled;
    private bool _ticking;

    private BitAiFrameClock(TimeSpan interval) => _interval = interval;

    /// <summary>The time the clock waits from the first request of a quiet interval to its tick.</summary>
    public TimeSpan Interval => _interval;

    /// <summary>The clock of a service scope for an interval.</summary>
    public static BitAiFrameClock For(IServiceProvider scope, TimeSpan interval)
    {
        var clocks = _clocks.GetValue(scope, _ => []);
        lock (clocks)
        {
            if (clocks.TryGetValue(interval, out var clock) is false)
            {
                clock = new BitAiFrameClock(interval);
                clocks[interval] = clock;
            }

            return clock;
        }
    }

    /// <summary>How many ticks the clock has drawn. For tests and diagnostics.</summary>
    public int TickCount { get; private set; }

    /// <summary>Asks for the component to be drawn at the next tick. Cheap and safe from any thread.</summary>
    public void Request(BitAiComponentBase component)
    {
        lock (_gate)
        {
            if (_dueSet.Add(component) is false) return;

            _due.Add(component);
            if (_scheduled) return;
            _scheduled = true;
        }

        _ = RunAsync();
    }

    /// <summary>Takes the component off the next tick: it is drawn now, or gone.</summary>
    public void Remove(BitAiComponentBase component)
    {
        lock (_gate)
        {
            if (_dueSet.Remove(component)) _due.Remove(component);
        }
    }

    /// <summary>
    /// Draws, in the render batch under way, the components the tick under way has not drawn yet. Called by a component
    /// as it starts to render; does nothing outside a tick.
    /// </summary>
    public void JoinBatch()
    {
        // Only the dispatcher's thread runs a tick, and a render of its renderer, so the flag and the queue are read on it
        // alone - a render on another thread (another renderer's) sees no tick of this clock under way only while none is.
        if (_ticking is false) return;

        while (_drawing.TryDequeue(out var component)) component.DrawForFrame();
    }

    // Runs unobserved, so nothing it throws reaches anyone: a render that cannot happen any more - a component disposed,
    // a circuit torn down - is the end of that component's part in the tick, not a failure to report.
    private async Task RunAsync()
    {
        await Task.Delay(_interval).ConfigureAwait(false);

        BitAiComponentBase[] due;
        lock (_gate)
        {
            due = [.. _due];
            _due.Clear();
            _dueSet.Clear();
        }

        try
        {
            if (due.Length > 0) await due[0].InvokeOnDispatcherAsync(() => Tick(due)).ConfigureAwait(false);
        }
        catch (Exception) { }

        // What was asked for while the tick was under way waits a whole interval from its end.
        lock (_gate)
        {
            if (_due.Count == 0)
            {
                _scheduled = false;
                return;
            }
        }

        _ = RunAsync();
    }

    // On the dispatcher. The first component that draws pulls the rest into its batch (JoinBatch); whatever is left after
    // it - none drew, or one did not join - is drawn here, each in a batch of its own.
    private void Tick(BitAiComponentBase[] due)
    {
        TickCount++;

        foreach (var component in due) _drawing.Enqueue(component);

        _ticking = true;
        try
        {
            while (_drawing.TryDequeue(out var component))
            {
                try
                {
                    component.DrawForFrame();
                }
                catch (Exception) { }
            }
        }
        finally
        {
            _ticking = false;
            _drawing.Clear();
        }
    }
}
