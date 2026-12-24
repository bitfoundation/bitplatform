namespace Bit.BlazorUI;

public class BitDebouncer
{
    // The source of the pending run's token, made when a run hands one out: a Cancel with nothing pending makes none.
    private CancellationTokenSource? _cts;

    /// <summary>
    /// Runs <paramref name="func"/> once <paramref name="milliseconds"/> have passed without another call, cancelling the
    /// pending run of the previous call. The function runs on the context the call was made from (a component's
    /// renderer, where it can render), and what it throws, a cancellation aside, reaches the awaiter of the call that
    /// ran it.
    /// </summary>
    public Task Do(int milliseconds, Func<Task> func) => Do(milliseconds, func, static func => func());

    // The same with the state the function needs handed to it, so a caller running one per keystroke (BitInputRateLimiter)
    // passes a static lambda rather than allocating a closure each time.
    internal async Task Do<TState>(int milliseconds, TState state, Func<TState, Task> func)
    {
        Cancel();

        _cts = new();
        var token = _cts.Token;

        // A superseded wait ends without throwing: one exception per keystroke is what a debounced input paid, and on
        // the WebAssembly interpreter it is a costly one. The context is kept, so the function runs where the call was made.
        await Task.Delay(milliseconds, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        if (token.IsCancellationRequested) return;

        try
        {
            await func(state);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// Cancels the currently pending (delayed) invocation, if any.
    /// </summary>
    public void Cancel()
    {
        if (_cts is null) return;

        _cts.Cancel();
        _cts.Dispose();
        _cts = null;
    }
}
