using System.Net;
using System.Runtime.CompilerServices;

namespace Bit.Bsync;

/// <summary>Client side of the multiplexed hint stream (feature <c>hints-multiplex</c>, task C3).</summary>
public static class BsyncHttpSyncHints
{
    /// <summary>
    /// For <see cref="Bit.Bsync.BsyncCoordinatorOptions.Hints"/>: one Server-Sent Events stream (<c>GET {basePath}/hints</c>) per
    /// account for all coordinated collections of a <c>MapBitBsyncCollections</c> group, yielding a collection's name whenever
    /// it changed (and every name once on connect). Throws <see cref="NotSupportedException"/> when the server has no such
    /// stream, so sessions fall back to one stream each.
    /// </summary>
    /// <param name="client">The HTTP client for an account (with its credentials and base address).</param>
    /// <param name="schemaId">The application schema id the server accepts (<c>Bsync-Schema</c>).</param>
    /// <param name="basePath">The group's path prefix. Default <c>sync</c>.</param>
    public static Func<string, IReadOnlyList<string>, CancellationToken, IAsyncEnumerable<string>> Multiplexed(
        Func<string, HttpClient> client,
        string schemaId,
        string basePath = "sync") =>
        Multiplexed(client, schemaId, basePath, subscriptions: null);

    /// <summary>
    /// As <see cref="Multiplexed(Func{string, HttpClient}, string, string)"/>, naming the sync-rule subscriptions of the
    /// collections with rules (C1, feature <c>hint-subscriptions</c>): the account's replica of each collection in
    /// <paramref name="subscriptions"/> names what it holds, so the server announces it only when a commit touched one of
    /// those buckets, and the stream reopens at once when the application changes them or a pull stores another set. Collections without an entry name
    /// none and hear every commit of the account's scope. Servers without the feature ignore the subscriptions.
    /// </summary>
    /// <param name="client">The HTTP client for an account (with its credentials and base address).</param>
    /// <param name="schemaId">The application schema id the server accepts (<c>Bsync-Schema</c>).</param>
    /// <param name="basePath">The group's path prefix (<c>sync</c> by default).</param>
    /// <param name="subscriptions">The injected <see cref="BsyncSubscriptions{TDocument}"/> of each collection with sync rules, by collection name.</param>
    public static Func<string, IReadOnlyList<string>, CancellationToken, IAsyncEnumerable<string>> Multiplexed(
        Func<string, HttpClient> client,
        string schemaId,
        string basePath,
        IReadOnlyDictionary<string, BsyncSubscriptions>? subscriptions)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrEmpty(schemaId);
        ArgumentNullException.ThrowIfNull(basePath);
        return (account, collections, cancellationToken) => StreamAsync(client(account), account, schemaId, basePath.Trim('/'), collections, subscriptions, cancellationToken);
    }

    private static async IAsyncEnumerable<string> StreamAsync(
        HttpClient http,
        string account,
        string schemaId,
        string basePath,
        IReadOnlyList<string> collections,
        IReadOnlyDictionary<string, BsyncSubscriptions>? subscriptions,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var query = string.Join(',', collections.Select(Uri.EscapeDataString));
        var subscribed = subscriptions is null ? [] : collections.Where(subscriptions.ContainsKey).Distinct(StringComparer.Ordinal).Select(c => (Name: c, Subscriptions: subscriptions[c])).ToList();

        // C1: what the open stream names, and a token cancelled when the application or a pull changes it. Reopening makes
        // the server announce every collection once, so every session resyncs: an event that leaves the named set as it
        // was (subscribing to what is held already, a pull storing the same set) must not reopen. Guarded by gate.
        var gate = new Lock();
        var changed = new CancellationTokenSource();
        string? open = null;
        string? Named() => subscribed.Count == 0
            ? null
            : BsyncHintSubscriptionQuery.PerCollectionQuery([.. subscribed.Select(c => KeyValuePair.Create(c.Name, c.Subscriptions.For(account)))]);
        void OnChanged()
        {
            CancellationTokenSource? reopen = null;
            lock (gate)
            {
                if (Named() != open)
                {
                    reopen = changed;
                    changed = new CancellationTokenSource();
                }
            }

            reopen?.Cancel();
        }

        foreach (var (_, source) in subscribed)
        {
            source.Changed += OnChanged;
            source.HeldChanged += OnChanged;
        }

        try
        {
            while (true)
            {
                // C1: take the token and the subscriptions together, so a change after them reopens the stream.
                CancellationToken reopenOn;
                string? named;
                lock (gate)
                {
                    reopenOn = changed.Token;
                    open = named = Named();
                }

                using var reopen = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, reopenOn);
                using var message = new HttpRequestMessage(HttpMethod.Get, named is null
                    ? $"{basePath}/hints?collections={query}"
                    : $"{basePath}/hints?collections={query}&{BsyncHintSubscriptionQuery.Parameter}={Uri.EscapeDataString(named)}");
                BsyncHttpSyncTransportOptions.Stamp(message, account);
                message.Headers.Add("Bsync-Protocol", "1");
                message.Headers.Add("Bsync-Schema", schemaId);
                message.Headers.Accept.ParseAdd("text/event-stream");
                message.Options.Set(new HttpRequestOptionsKey<bool>("WebAssemblyEnableStreamingResponse"), true);

                HttpResponseMessage response;
                try
                {
                    response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, reopen.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (reopenOn.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                {
                    continue;
                }
                catch (HttpRequestException error)
                {
                    throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "The server could not be reached.", isTransient: true, innerException: error);
                }

                using (response)
                {
                    if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
                    {
                        throw new NotSupportedException("The server does not offer a multiplexed hint stream.");
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new BsyncTransportException(
                            response.StatusCode == HttpStatusCode.Unauthorized ? BsyncErrorCodes.Unauthorized : BsyncErrorCodes.Unavailable,
                            $"The hint stream answered {(int)response.StatusCode}.",
                            isTransient: (int)response.StatusCode >= 500,
                            statusCode: (int)response.StatusCode);
                    }

                    using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false));
                    var events = new BsyncServerSentEvents();
                    while (true)
                    {
                        string? line;
                        try
                        {
                            line = await reader.ReadLineAsync(reopen.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (reopenOn.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                        {
                            // The subscriptions changed: the next connection announces every collection once on connect.
                            break;
                        }
                        catch (IOException error)
                        {
                            throw new BsyncTransportException(BsyncErrorCodes.Unavailable, "The hint stream was interrupted.", isTransient: true, innerException: error);
                        }

                        if (line is null)
                        {
                            yield break;
                        }

                        if (events.Read(line) is { } completed)
                        {
                            // Each event's data names one collection (event: hint).
                            yield return completed.Data.Trim();
                        }
                    }
                }
            }
        }
        finally
        {
            foreach (var (_, source) in subscribed)
            {
                source.Changed -= OnChanged;
                source.HeldChanged -= OnChanged;
            }
        }
    }
}
