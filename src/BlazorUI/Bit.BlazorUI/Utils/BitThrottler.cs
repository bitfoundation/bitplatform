namespace Bit.BlazorUI;

public class BitThrottler
{
    private bool _throttlePause;
    // The source of the runs' tokens, made when a run first hands one out and again only after a Reset cancelled it.
    private CancellationTokenSource? _cts;

    /// <summary>
    /// Runs <paramref name="func"/> once <paramref name="milliseconds"/> have passed, dropping every call made in the
    /// meantime. The function runs on the context the call was made from (a component's renderer, where it can render),
    /// and what it throws, a cancellation aside, reaches the awaiter of the call that ran it - the throttle opens again
    /// either way.
    /// </summary>
    public async Task Do(int milliseconds, Func<Task> func)
    {
        if (_throttlePause) return;

        _throttlePause = true;

        var cts = _cts ??= new();
        var token = cts.Token;

        try
        {
            // A wait a Reset cancels ends without throwing, on the context the call was made from.
            await Task.Delay(milliseconds, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

            if (token.IsCancellationRequested) return;

            await func();
        }
        catch (OperationCanceledException) { }
        finally
        {
            // Only the run that closed the gate opens it again: a Reset in the meantime has already opened it, and
            // a newer run may have closed it since.
            if (ReferenceEquals(cts, _cts))
            {
                _throttlePause = false;
            }
        }
    }

    /// <summary>
    /// Cancels the currently pending (trailing) invocation, if any, and resets the throttle gate.
    /// </summary>
    public void Reset()
    {
        if (_cts is not null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }

        _throttlePause = false;
    }
}
