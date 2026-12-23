using System.Text.RegularExpressions;
using Microsoft.JSInterop;

namespace Bit.Bsync;

/// <summary>
/// The browser coordination module (<c>_content/Bit.Bsync.Blazor/bit-bsync-browser.js</c>): wake-ups, the peer channel,
/// the replication lease and the origin's storage estimate and persistence, independent of where replicas are stored.
/// </summary>
internal static partial class BsyncBrowserModule
{
    private const string ModulePath = "./_content/Bit.Bsync.Blazor/bit-bsync-browser.js";

    internal static async Task<IJSObjectReference> ImportAsync(IJSRuntime js, CancellationToken cancellationToken) =>
        await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(false);

    internal static async Task<T> Call<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (JSException error)
        {
            var match = BrowserError().Match(error.Message);
            throw match.Success
                ? new BsyncLocalStoreUnavailableException(match.Groups[1].Value, match.Groups[2].Value.Trim(), error)
                : new BsyncLocalStoreUnavailableException("error", error.Message, error);
        }
    }

    internal static Task<T> Call<T>(Func<ValueTask<T>> call) => Call(() => call().AsTask());

    [GeneratedRegex(@"Bsync:([a-z-]+):([^\r\n]*)")]
    private static partial Regex BrowserError();
}
