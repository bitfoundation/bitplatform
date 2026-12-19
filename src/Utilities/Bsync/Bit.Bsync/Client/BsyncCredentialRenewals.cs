using System.Collections.Concurrent;

namespace Bit.Bsync;

/// <summary>Helpers for <see cref="BsyncSessionOptions{TDocument}.RenewCredentials"/>.</summary>
public static class BsyncCredentialRenewals
{
    /// <summary>
    /// Wraps <paramref name="renew"/> so concurrent calls for the same account share one renewal: several collections (one
    /// session each) that hit <c>unauthorized</c> together renew once, not once per collection. Give the returned delegate
    /// to every session of the account.
    /// </summary>
    /// <remarks>
    /// The shared renewal runs under its own cancellation (B11): a caller that gives up stops waiting without cancelling it
    /// for the others, and it is cancelled only once every waiting caller gave up. A caller arriving after that starts a
    /// new renewal.
    /// </remarks>
    public static Func<string, CancellationToken, Task<BsyncCredentialRenewal>> Coalesce(Func<string, CancellationToken, Task<BsyncCredentialRenewal>> renew)
    {
        ArgumentNullException.ThrowIfNull(renew);
        var inFlight = new ConcurrentDictionary<string, Flight>(StringComparer.Ordinal);
        return (account, cancellationToken) =>
        {
            ArgumentNullException.ThrowIfNull(account);
            while (true)
            {
                var flight = inFlight.GetOrAdd(account, static (key, start) => new Flight(key, start), renew);
                if (flight.TryJoin())
                {
                    flight.Start(inFlight);
                    return flight.WaitAsync(cancellationToken);
                }

                // Every earlier caller gave up and the renewal is being cancelled: replace it.
                inFlight.TryRemove(new KeyValuePair<string, Flight>(account, flight));
            }
        };
    }

    private sealed class Flight(string account, Func<string, CancellationToken, Task<BsyncCredentialRenewal>> renew)
    {
        private readonly CancellationTokenSource _cancel = new();
        private readonly TaskCompletionSource<BsyncCredentialRenewal> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Lock _gate = new();
        private int _waiters;
        private bool _closed;
        private bool _started;

        /// <summary>Adds a waiter unless every waiter already gave up.</summary>
        public bool TryJoin()
        {
            lock (_gate)
            {
                if (_closed)
                {
                    return false;
                }

                _waiters++;
                return true;
            }
        }

        public void Start(ConcurrentDictionary<string, Flight> inFlight)
        {
            lock (_gate)
            {
                if (_started)
                {
                    return;
                }

                _started = true;
            }

            _ = RunAsync(inFlight);
        }

        public async Task<BsyncCredentialRenewal> WaitAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await _result.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                bool last;
                lock (_gate)
                {
                    last = --_waiters == 0 && !_result.Task.IsCompleted;
                    _closed |= last;
                }

                if (last)
                {
                    try
                    {
                        await _cancel.CancelAsync().ConfigureAwait(false);
                    }
                    catch (ObjectDisposedException)
                    {
                        // The renewal finished meanwhile.
                    }
                }

                throw;
            }
        }

        private async Task RunAsync(ConcurrentDictionary<string, Flight> inFlight)
        {
            try
            {
                _result.TrySetResult(await renew(account, _cancel.Token).ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (_cancel.IsCancellationRequested)
            {
                _result.TrySetCanceled(_cancel.Token);
            }
            catch (Exception error)
            {
                _result.TrySetException(error);
            }
            finally
            {
                lock (_gate)
                {
                    _closed = true;
                }

                inFlight.TryRemove(new KeyValuePair<string, Flight>(account, this));
                _cancel.Dispose();
            }
        }
    }
}
