using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The session feature of <see cref="BitBsyncBlazor.UseBrowserPersistence"/>: reports the browser origin's storage estimate
/// in <see cref="BsyncStatus.Storage"/> and its eviction protection in <see cref="BsyncStatus.PersistentStorage"/> (E3),
/// whatever replica storage keeps the data in the browser. It only fills what the storage leaves unset: a storage that
/// reports its own estimate or handles persistence itself keeps doing so.
/// </summary>
public sealed class BsyncBrowserPersistenceFeature : IBsyncSessionFeature
{
    // Opening never waits for a person (Firefox prompts for persistence): an unanswered request is "unknown".
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(2);

    private BsyncBrowserPersistenceFeature(bool requestsOnOpen) => RequestsOnOpen = requestsOnOpen;

    /// <summary>
    /// Asks the browser for persistent storage when a replica opens, and again later after a refusal (at most every
    /// <see cref="BsyncSessionOptions{TDocument}.PersistenceRetryInterval"/>), because browsers grant it later, for example
    /// once the site is installed or used often.
    /// </summary>
    public static BsyncBrowserPersistenceFeature Instance { get; } = new(requestsOnOpen: true);

    /// <summary>
    /// Never asks: reports the estimate and whether the storage is already persistent, and leaves asking to the application
    /// (<see cref="BsyncBrowserStorage.RequestPersistenceAsync"/>), for example after the user chose to keep data offline.
    /// </summary>
    public static BsyncBrowserPersistenceFeature ReportOnly { get; } = new(requestsOnOpen: false);

    /// <summary>Whether this feature asks the browser for persistent storage (<see cref="Instance"/>) or only reports it (<see cref="ReportOnly"/>).</summary>
    public bool RequestsOnOpen { get; }

    /// <inheritdoc />
    public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        var js = services.GetRequiredService<IJSRuntime>();
        var open = options.OpenReplica;
        return options with
        {
            OpenReplica = async (account, cancellationToken) =>
            {
                var replica = await open(account, cancellationToken).ConfigureAwait(false);
                try
                {
                    return await CompleteAsync(js, replica, cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    if (replica.Store is IAsyncDisposable store)
                    {
                        await store.DisposeAsync().ConfigureAwait(false);
                    }

                    throw;
                }
            },
        };
    }

    private async Task<BsyncLocalReplica<TDocument>> CompleteAsync<TDocument>(IJSRuntime js, BsyncLocalReplica<TDocument> replica, CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        if (replica.EstimateStorage is null)
        {
            replica = replica with { EstimateStorage = ct => BsyncBrowserStorage.EstimateAsync(js, ct) };
        }

        if (replica.PersistentStorage is not null || replica.RequestPersistence is not null)
        {
            return replica;
        }

        bool? persistent;
        try
        {
            var answer = RequestsOnOpen
                ? BsyncBrowserStorage.RequestPersistenceAsync(js, cancellationToken)
                : BsyncBrowserStorage.IsPersistedAsync(js, cancellationToken);
            persistent = await answer.WaitAsync(Wait, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is TimeoutException or BsyncLocalStoreUnavailableException)
        {
            persistent = null;
        }

        return RequestsOnOpen
            ? replica with
            {
                PersistentStorage = persistent,
                RequestPersistence = async ct => await BsyncBrowserStorage.RequestPersistenceAsync(js, ct).WaitAsync(Wait, ct).ConfigureAwait(false),
            }
            : replica with { PersistentStorage = persistent };
    }
}
