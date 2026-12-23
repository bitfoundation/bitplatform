using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The session feature of <see cref="BitBsyncBlazor.UseBrowserLifecycle"/>: a sync as soon as the browser reports that the
/// network is back (<c>online</c>) or the tab is shown again, since browsers throttle or freeze the timers of hidden tabs,
/// and the page's visibility for handing the replication lease to a shown tab (E1). It works with every replica storage.
/// </summary>
public sealed class BsyncBrowserLifecycleFeature : IBsyncSessionFeature
{
    private BsyncBrowserLifecycleFeature()
    {
    }

    /// <summary>The one instance, which <see cref="BsyncClientBuilder.AddSessionFeature"/> adds once however often it is given.</summary>
    public static BsyncBrowserLifecycleFeature Instance { get; } = new();

    /// <inheritdoc />
    public BsyncSessionOptions<TDocument> Configure<TDocument>(IServiceProvider services, BsyncCollection<TDocument> collection, BsyncSessionOptions<TDocument> options)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        var js = services.GetRequiredService<IJSRuntime>();
        var previous = options.AttachLifecycle;
        return options with
        {
            // A lifecycle another feature or the storage attached keeps running next to this one.
            AttachLifecycle = async (session, account, cancellationToken) =>
            {
                var earlier = previous is null ? null : await previous(session, account, cancellationToken).ConfigureAwait(false);
                try
                {
                    var watcher = await BsyncBrowserLifecycleWatcher.StartAsync(js, session.RequestSync, session.ReportVisibility, cancellationToken).ConfigureAwait(false);
                    return earlier is null ? watcher : new Both(earlier, watcher);
                }
                catch
                {
                    if (earlier is not null)
                    {
                        await earlier.DisposeAsync().ConfigureAwait(false);
                    }

                    throw;
                }
            },
        };
    }

    private sealed class Both(IAsyncDisposable first, IAsyncDisposable second) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await second.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                await first.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
