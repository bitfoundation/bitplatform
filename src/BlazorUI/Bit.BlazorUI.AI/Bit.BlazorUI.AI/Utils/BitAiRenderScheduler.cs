namespace Bit.BlazorUI;

/// <summary>
/// Coalesces high-frequency change notifications into a bounded number of renders.
/// </summary>
/// <remarks>
/// <para>
/// A fast model emits hundreds of deltas a second. Rendering each one is wasted work in WebAssembly
/// and, on Blazor Server, a flood of diffs down the circuit that makes the UI feel worse rather than
/// faster. This scheduler collapses any number of requests inside an interval into one render, so
/// throughput stops mattering and only the frame rate does.
/// </para>
/// <para>
/// It also applies backpressure: while a flush is in flight, further requests set a dirty flag
/// rather than queueing, and one more flush runs when the first completes. A slow renderer
/// therefore falls behind in render count, never in memory.
/// </para>
/// </remarks>
public sealed class BitAiRenderScheduler : IAsyncDisposable
{
    private readonly Func<Task> _flush;
    private readonly Func<TimeSpan> _interval;
    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private bool _scheduled;
    private bool _flushing;
    private bool _dirty;
    private bool _disposed;

    /// <summary>Creates a scheduler.</summary>
    /// <param name="flush">
    /// Invoked when a render is due. For Blazor components this should call
    /// <c>InvokeAsync(StateHasChanged)</c>.
    /// </param>
    /// <param name="interval">
    /// The minimum time between renders. Defaults to <see cref="DefaultInterval"/>.
    /// </param>
    public BitAiRenderScheduler(Func<Task> flush, TimeSpan? interval = null)
        : this(flush, Fixed(interval ?? DefaultInterval))
    {
    }

    // The interval is read again for every render it spaces, so a component's scheduler follows a change of
    // BitAiUiOptions.RenderInterval rather than keeping the one in force when it was created.
    internal BitAiRenderScheduler(Func<Task> flush, Func<TimeSpan> interval)
    {
        ArgumentNullException.ThrowIfNull(flush);
        ArgumentNullException.ThrowIfNull(interval);
        _flush = flush;
        _interval = interval;
    }

    /// <summary>
    /// One render every 50 milliseconds, or twenty a second.
    /// </summary>
    /// <remarks>
    /// Fast enough to read as continuous and slow enough to stay comfortable over a Blazor Server
    /// circuit on a poor connection.
    /// </remarks>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>How many renders the scheduler has performed. Useful in tests and diagnostics.</summary>
    public int RenderCount { get; private set; }

    /// <summary>How many requests have been coalesced away.</summary>
    public int CoalescedCount { get; private set; }

    /// <summary>
    /// Asks for a render. Cheap and safe to call from any thread, on every token.
    /// </summary>
    public void Request()
    {
        CancellationToken token;
        lock (_gate)
        {
            if (_disposed) return;

            if (_scheduled || _flushing)
            {
                _dirty = true;
                CoalescedCount++;
                return;
            }

            // Read under the lock: once it is released, a concurrent dispose may null the source.
            token = ScheduleLocked();
        }

        _ = RunAsync(token);
    }

    /// <summary>
    /// Renders immediately, bypassing the interval. Use at the end of a stream so the final state is
    /// never left waiting behind a timer.
    /// </summary>
    /// <returns>A task that completes when the render has been requested.</returns>
    public async Task FlushAsync()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _cts?.Cancel();
            _scheduled = false;
        }

        await InvokeFlushAsync().ConfigureAwait(false);
    }

    private static Func<TimeSpan> Fixed(TimeSpan interval) => () => interval;

    // Under the lock. The source of the last timer is done with by now - its delay elapsed, or FlushAsync cancelled it -
    // so it is released here rather than left behind, one per coalescing cycle.
    private CancellationToken ScheduleLocked()
    {
        _scheduled = true;
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        return _cts.Token;
    }

    // Runs unobserved (Request fires it and moves on), so nothing it throws reaches anyone: a render that cannot happen
    // any more - the component disposed, the circuit torn down while a stream was still asking - is the end of the
    // scheduler's work, not a failure to report through the unobserved-task exception. A delay a flush or a dispose
    // cancelled ends it without an exception, which was thrown and caught once per stream end per component.
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(_interval(), cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        lock (_gate)
        {
            // A flush that started after the delay elapsed supersedes this timer, and may already
            // have scheduled the next one.
            if (_disposed || cancellationToken.IsCancellationRequested) return;
            _scheduled = false;
        }

        try
        {
            await InvokeFlushAsync().ConfigureAwait(false);
        }
        catch (Exception) { }
    }

    private async Task InvokeFlushAsync()
    {
        lock (_gate)
        {
            if (_disposed) return;

            if (_flushing)
            {
                // The running flush may already have read the state this request is about, so one
                // more pass follows it rather than the request being dropped.
                _dirty = true;
                return;
            }

            _flushing = true;
            _dirty = false;
        }

        try
        {
            RenderCount++;
            await _flush().ConfigureAwait(false);
        }
        finally
        {
            CancellationToken? next = null;
            lock (_gate)
            {
                _flushing = false;
                if (_dirty && !_scheduled && !_disposed)
                {
                    _dirty = false;
                    next = ScheduleLocked();
                }
            }

            if (next is { } token) _ = RunAsync(token);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }
}
