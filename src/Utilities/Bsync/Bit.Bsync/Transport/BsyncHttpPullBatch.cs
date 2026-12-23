using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Channels;

namespace Bit.Bsync;

/// <summary>
/// Combines the pulls, and the pushes, of several collections of one account into one request each (task C3, features
/// <c>pull-batch</c> and <c>push-batch</c>, protocol §8.5). Share one instance between the
/// <see cref="BsyncHttpSyncTransport{TDocument}"/>s of an account's collections (<see cref="BsyncHttpSyncTransportOptions.PullBatch"/>):
/// pulls (or pushes) that start within <see cref="Window"/> of each other go in one request. A transport uses it only
/// after its server advertised the feature; until then, and against older servers, each collection sends on its own.
/// Pushes in one batch are decided per collection, as separate requests would be.
/// <para>
/// It also keeps the account's live page stream (task C2, feature <c>pull-stream</c>): while the transports of the
/// account's collections listen for changes, one connection (<c>POST {basePath}/stream</c>) carries the pages of all of
/// them, and a transport's next pull is answered from the page the stream delivered instead of a request.
/// </para>
/// </summary>
public sealed class BsyncHttpPullBatch
{
    private readonly HttpClient _http;
    private readonly string _schemaId;
    private readonly Lane _pulls;
    private readonly Lane _pushes;

    /// <summary>Creates the batcher for one server group.</summary>
    /// <param name="http">The account's client (credentials as for the collections).</param>
    /// <param name="schemaId">The application's schema id.</param>
    /// <param name="basePath">The group's prefix (<c>MapBitBsyncCollections</c>'s <c>prefix</c>). Default <c>sync</c>.</param>
    public BsyncHttpPullBatch(HttpClient http, string schemaId, string basePath = "sync")
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaId);
        ArgumentNullException.ThrowIfNull(basePath);
        _http = http;
        _schemaId = schemaId;
        _pulls = new Lane(this, $"{basePath.Trim('/')}/pull", "pull");
        _pushes = new Lane(this, $"{basePath.Trim('/')}/push", "push");
        _streamPath = $"{basePath.Trim('/')}/stream";
    }

    /// <summary>How long a pull waits for others to join its request. Default 10 ms.</summary>
    public TimeSpan Window { get; init; } = TimeSpan.FromMilliseconds(10);

    /// <summary>The timeout of one batch request. Default 60 seconds.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>The number of batch requests sent, pulls and pushes (diagnostics, tests).</summary>
    public int Requests => Volatile.Read(ref _requests);

    /// <summary>The number of push batch requests sent (diagnostics, tests).</summary>
    public int PushRequests => Volatile.Read(ref _pushRequests);

    /// <summary>The number of live page stream connections opened (C2; diagnostics, tests).</summary>
    public int StreamRequests => Volatile.Read(ref _streamRequests);

    /// <summary>The number of pulls answered from a page the live stream delivered (C2; diagnostics, tests).</summary>
    public int StreamedPages => Volatile.Read(ref _streamedPages);

    /// <summary>
    /// The account whose collections share this batcher, or <see langword="null"/>. Its requests carry it as
    /// <see cref="BsyncHttpSyncTransportOptions.AccountOption"/>, as the transports' own requests do (I24).
    /// </summary>
    public string? Account { get; init; }

    /// <summary>How long a delivered page may answer a pull. Default 30 seconds.</summary>
    public TimeSpan PageLifetime { get; init; } = TimeSpan.FromSeconds(30);

    private int _requests;
    private int _pushRequests;
    private int _streamRequests;
    private int _streamedPages;

    // C2: the live page stream. Guarded by _streamGate.
    private const int PagesKept = 8;
    private readonly string _streamPath;
    private readonly Lock _streamGate = new();
    private readonly List<StreamListener> _listeners = [];
    private readonly Dictionary<string, JsonObject> _next = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _nextHolds = new(StringComparer.Ordinal);
    private Dictionary<string, string>? _connectedHolds;
    private readonly Dictionary<string, List<StreamedPage>> _pages = new(StringComparer.Ordinal);
    private Task? _runner;
    private CancellationTokenSource? _connection;
    private HashSet<string>? _connected;
    private volatile bool _streamRefused;

    /// <summary>False once the server refused the live page stream; transports then keep their own hint streams.</summary>
    internal bool StreamOffered => !_streamRefused;

    /// <summary>Records where a collection's next pull starts, so the live stream continues from there (C2).</summary>
    internal void Remember(string collection, BsyncPullRequest next, JsonTypeInfo<BsyncPullRequest> requestType)
    {
        if (JsonSerializer.SerializeToNode(next, requestType) is JsonObject request)
        {
            // C1: the stream listens for the subscriptions each request holds; when they change, reconnect with the new
            // request so the server listens for the buckets the replica holds now.
            var holds = BsyncHintSubscriptionQuery.Write(BsyncHintSubscriptionQuery.HeldBy(next));
            lock (_streamGate)
            {
                _next[collection] = request;
                _nextHolds[collection] = holds;
                if (_connectedHolds is not null && _connectedHolds.TryGetValue(collection, out var connected) && connected != holds)
                {
                    _connection?.Cancel();
                }
            }
        }
    }

    /// <summary>The page the live stream delivered for exactly this request, if any (C2); taken once.</summary>
    internal JsonElement? TakePage(string collection, BsyncPullRequest request, JsonTypeInfo<BsyncPullRequest> requestType)
    {
        var key = JsonSerializer.SerializeToNode(request, requestType)?.ToJsonString();
        lock (_streamGate)
        {
            if (key is null || !_pages.TryGetValue(collection, out var pages))
            {
                return null;
            }

            pages.RemoveAll(p => System.Diagnostics.Stopwatch.GetElapsedTime(p.Delivered) > PageLifetime);
            var index = pages.FindIndex(p => p.Request == key);
            if (index < 0)
            {
                return null;
            }

            var page = pages[index];
            pages.RemoveAt(index);
            Interlocked.Increment(ref _streamedPages);
            return page.Result;
        }
    }

    /// <summary>
    /// Listens for changes of <paramref name="collection"/> on the account's live stream (C2): the reader yields once per
    /// delivered page or hint, and fails with the stream's error (<see cref="NotSupportedException"/> when the server has
    /// no live stream). Dispose the returned subscription to stop listening; the connection closes with the last one.
    /// </summary>
    internal (ChannelReader<bool> Changes, IDisposable Subscription) Listen(string collection)
    {
        var listener = new StreamListener(this, collection);
        lock (_streamGate)
        {
            _listeners.Add(listener);
            if (_runner is null)
            {
                _runner = Task.Run(RunStreamAsync);
            }
            else if (_connected is not null && !_connected.Contains(collection))
            {
                // Reconnect with the new collection: one connection for all of the account's collections.
                _connection?.Cancel();
            }
        }

        return (listener.Changes.Reader, listener);
    }

    private void Unlisten(StreamListener listener)
    {
        lock (_streamGate)
        {
            if (_listeners.Remove(listener) && _listeners.Count == 0)
            {
                _connection?.Cancel();
            }
        }
    }

    private async Task RunStreamAsync()
    {
        while (true)
        {
            await Task.Delay(Window).ConfigureAwait(false);
            JsonObject body;
            Dictionary<string, JsonObject?> sent;
            CancellationTokenSource connection;
            lock (_streamGate)
            {
                if (_listeners.Count == 0)
                {
                    _runner = null;
                    _connected = null;
                    _connectedHolds = null;
                    return;
                }

                sent = _listeners.Select(l => l.Collection).Distinct(StringComparer.Ordinal)
                    .ToDictionary(name => name, name => _next.TryGetValue(name, out var next) ? (JsonObject)next.DeepClone() : null, StringComparer.Ordinal);
                var collections = new JsonObject();
                foreach (var (name, request) in sent)
                {
                    collections[name] = request?.DeepClone();
                }

                body = new JsonObject { ["collections"] = collections };
                _connected = [.. sent.Keys];
                _connectedHolds = sent.Where(s => s.Value is not null && _nextHolds.ContainsKey(s.Key)).ToDictionary(s => s.Key, s => _nextHolds[s.Key], StringComparer.Ordinal);
                _connection = connection = new CancellationTokenSource();
            }

            // Monotonic: a wall clock change must not turn a quick close into a tight reconnect loop, or delay one.
            var opened = System.Diagnostics.Stopwatch.GetTimestamp();
            Exception? failure = null;
            try
            {
                await ReadStreamAsync(body, sent, connection.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (connection.IsCancellationRequested)
            {
                // A collection joined, or the last listener left.
            }
            catch (NotSupportedException error)
            {
                _streamRefused = true;
                failure = error;
            }
            catch (Exception error)
            {
                failure = error switch
                {
                    HttpRequestException or IOException => new BsyncTransportException(BsyncErrorCodes.Unavailable, "The live stream was interrupted.", isTransient: true, innerException: error),
                    JsonException or KeyNotFoundException or InvalidOperationException => new BsyncProtocolException("The server sent a malformed live stream.", error),
                    _ => error,
                };
            }
            finally
            {
                lock (_streamGate)
                {
                    _connection = null;
                    _connected = null;
                    _connectedHolds = null;
                }

                connection.Dispose();
            }

            if (failure is not null)
            {
                // Listeners see the failure and retry with their own backoff, listening again.
                lock (_streamGate)
                {
                    foreach (var listener in _listeners)
                    {
                        listener.Changes.Writer.TryComplete(failure);
                    }

                    _listeners.Clear();
                }
            }
            else if (System.Diagnostics.Stopwatch.GetElapsedTime(opened) < TimeSpan.FromSeconds(1))
            {
                // The server closed at once (its stream lifetime); do not reconnect in a tight loop.
                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            }
        }
    }

    private async Task ReadStreamAsync(JsonObject body, Dictionary<string, JsonObject?> sent, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _streamRequests);
        using var message = new HttpRequestMessage(HttpMethod.Post, _streamPath) { Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8) };
        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        BsyncHttpSyncTransportOptions.Stamp(message, Account);
        message.Headers.Add("Bsync-Protocol", BsyncHttpProblems.ProtocolVersion);
        message.Headers.Add("Bsync-Schema", _schemaId);
        message.Headers.Accept.ParseAdd("text/event-stream");
        message.Options.Set(new HttpRequestOptionsKey<bool>("WebAssemblyEnableStreamingResponse"), true);
        using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
        {
            throw new NotSupportedException("The server does not offer a live page stream.");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw await BsyncHttpProblems.ToExceptionAsync(response, CancellationToken.None).ConfigureAwait(false);
        }

        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false));
        var events = new BsyncServerSentEvents();
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (events.Read(line) is { } completed)
            {
                Deliver(completed.Event, completed.Data, sent);
            }
        }
    }

    private void Deliver(string kind, string data, Dictionary<string, JsonObject?> sent)
    {
        string collection;
        if (kind == "page")
        {
            using var page = JsonDocument.Parse(data);
            collection = page.RootElement.GetProperty("collection").GetString()!;
            if (sent.TryGetValue(collection, out var template) && template is not null)
            {
                // The request this page answers: the one sent, continued from the page's "since".
                var request = (JsonObject)template.DeepClone();
                request["checkpoint"] = JsonNode.Parse(page.RootElement.GetProperty("since").GetRawText());
                var key = request.ToJsonString();
                lock (_streamGate)
                {
                    if (!_pages.TryGetValue(collection, out var pages))
                    {
                        _pages[collection] = pages = [];
                    }

                    pages.RemoveAll(p => p.Request == key);
                    pages.Add(new StreamedPage(key, page.RootElement.GetProperty("result").Clone(), System.Diagnostics.Stopwatch.GetTimestamp()));
                    if (pages.Count > PagesKept)
                    {
                        pages.RemoveAt(0);
                    }
                }
            }
        }
        else if (kind == "hint")
        {
            collection = data;
        }
        else if (kind == "problem")
        {
            using var problem = JsonDocument.Parse(data);
            collection = problem.RootElement.GetProperty("collection").GetString()!;
        }
        else
        {
            return;
        }

        lock (_streamGate)
        {
            foreach (var listener in _listeners)
            {
                if (listener.Collection == collection)
                {
                    listener.Changes.Writer.TryWrite(true);
                }
            }
        }
    }

    private sealed class StreamListener(BsyncHttpPullBatch owner, string collection) : IDisposable
    {
        public string Collection { get; } = collection;

        public Channel<bool> Changes { get; } = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

        public void Dispose()
        {
            owner.Unlisten(this);
            Changes.Writer.TryComplete();
        }
    }

    // Delivered is a Stopwatch timestamp: a page's age must not depend on the wall clock.
    private sealed record StreamedPage(string Request, JsonElement Result, long Delivered);

    /// <summary>
    /// Queues one collection's pull and returns its part of the answer: the status and the JSON body (a pull result,
    /// or a problem). Throws <see cref="BsyncTransportException"/> when the batch request itself fails.
    /// </summary>
    internal Task<(int Status, JsonElement Body)> PullAsync(string collection, BsyncPullRequest request, JsonTypeInfo<BsyncPullRequest> requestType, CancellationToken cancellationToken)
    {
        var pending = new Pending(collection, JsonSerializer.SerializeToElement(request, requestType), cancellationToken);
        _pulls.Enqueue(pending);
        return WaitAsync(pending);
    }

    /// <summary>Queues one collection's push and returns its part of the answer (C3), as <see cref="PullAsync"/> does.</summary>
    internal Task<(int Status, JsonElement Body)> PushAsync<TDocument>(string collection, BsyncPushRequest<TDocument> request, JsonTypeInfo<BsyncPushRequest<TDocument>> requestType, CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        var pending = new Pending(collection, JsonSerializer.SerializeToElement(request, requestType), cancellationToken);
        _pushes.Enqueue(pending);
        return WaitAsync(pending);
    }

    // A caller that stops waiting withdraws its part while it is still queued, so it is never sent: once the session that
    // queued it has stopped, the request would carry whatever credentials the client attaches by then (cookies, or a
    // handler reading the current account's token). A part already sent stays sent (its outcome is decided anyway and the
    // same operation ids are resent later), but the caller returns only after the request is over: the batch aborts it
    // once every caller in it has stopped, so nothing a stopped session queued is still on the wire.
    private static async Task<(int Status, JsonElement Body)> WaitAsync(Pending pending)
    {
        try
        {
            return await pending.Done.Task.WaitAsync(pending.Caller).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (pending.Caller.IsCancellationRequested)
        {
            if (!pending.Withdraw())
            {
                await ((Task)pending.Done.Task).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            throw;
        }
    }

    /// <summary>One batched endpoint: its queue and its request path.</summary>
    private sealed class Lane(BsyncHttpPullBatch owner, string path, string kind)
    {
        private readonly Lock _gate = new();
        private List<Pending>? _queue;

        public void Enqueue(Pending pending)
        {
            bool first;
            lock (_gate)
            {
                first = _queue is null;
                _queue ??= [];
                _queue.Add(pending);
            }

            if (first)
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(owner.Window).ConfigureAwait(false);
                    List<Pending> batch;
                    lock (_gate)
                    {
                        batch = _queue!;
                        _queue = null;
                    }

                    await SendAsync(batch).ConfigureAwait(false);
                }, CancellationToken.None);
            }
        }

        private async Task SendAsync(List<Pending> batch)
        {
            // One part per collection name: a collection asking twice in one window gets its second pull in the next batch.
            // Parts withdrawn by their callers are left out, and a part is claimed for sending before it is written, so a
            // caller withdrawing at the same moment either keeps it out or waits for the request.
            var live = batch.Where(p => !p.IsWithdrawn).ToList();
            var parts = live.GroupBy(p => p.Collection, StringComparer.Ordinal).Select(g => g.First()).ToList();
            foreach (var later in live.Except(parts))
            {
                Enqueue(later);
            }

            parts.RemoveAll(p => !p.Claim());
            if (parts.Count > 0)
            {
                await DispatchAsync(parts).ConfigureAwait(false);
            }
        }

        private async Task DispatchAsync(List<Pending> parts)
        {
            Interlocked.Increment(ref owner._requests);
            if (kind == "push")
            {
                Interlocked.Increment(ref owner._pushRequests);
            }

            try
            {
                using var body = new MemoryStream();
                await using (var writer = new Utf8JsonWriter(body))
                {
                    writer.WriteStartObject();
                    writer.WriteStartObject("collections");
                    foreach (var part in parts)
                    {
                        writer.WritePropertyName(part.Collection);
                        part.Request.WriteTo(writer);
                    }

                    writer.WriteEndObject();
                    writer.WriteEndObject();
                }

                using var timeout = new CancellationTokenSource(owner.RequestTimeout);
                var callers = new List<CancellationTokenRegistration>(parts.Count);
                using var aborts = new CallbackDisposer(callers);
                foreach (var part in parts)
                {
                    // When every caller of the batch has stopped waiting, the request is aborted.
                    callers.Add(part.Caller.UnsafeRegister(static (state, _) =>
                    {
                        var (parts, timeout) = ((List<Pending>, CancellationTokenSource))state!;
                        if (parts.TrueForAll(p => p.Caller.IsCancellationRequested))
                        {
                            try
                            {
                                timeout.Cancel();
                            }
                            catch (ObjectDisposedException)
                            {
                                // The request has ended.
                            }
                        }
                    }, (parts, timeout)));
                }

                using var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(body.ToArray()) };
                message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                BsyncHttpSyncTransportOptions.Stamp(message, owner.Account);
                message.Headers.Add("Bsync-Protocol", BsyncHttpProblems.ProtocolVersion);
                message.Headers.Add("Bsync-Schema", owner._schemaId);
                using var response = await owner._http.SendAsync(message, timeout.Token).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge && parts.Count > 1)
                {
                    // Parts that fit one by one can be too large together: send each in a request of its own, where a part
                    // still too large fails alone and its collection splits it (nothing of a refused batch was applied).
                    response.Dispose();
                    await Task.WhenAll(parts.Select(part => DispatchAsync([part]))).ConfigureAwait(false);
                    return;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var failure = response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed
                        ? new NotSupportedException($"The server does not offer {kind} batches.")
                        : await BsyncHttpProblems.ToExceptionAsync(response, CancellationToken.None).ConfigureAwait(false);
                    foreach (var part in parts)
                    {
                        part.Done.TrySetException(failure);
                    }

                    return;
                }

                using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false), cancellationToken: timeout.Token).ConfigureAwait(false);
                var results = document.RootElement.GetProperty("results");
                foreach (var part in parts)
                {
                    if (results.TryGetProperty(part.Collection, out var answer)
                        && answer.TryGetProperty("status", out var status) && status.TryGetInt32(out var code)
                        && (answer.TryGetProperty("result", out var payload) || answer.TryGetProperty("problem", out payload)))
                    {
                        part.Done.TrySetResult((code, payload.Clone()));
                    }
                    else
                    {
                        part.Done.TrySetException(new BsyncProtocolException($"The {kind} batch has no valid answer for '{part.Collection}'."));
                    }
                }
            }
            catch (Exception error)
            {
                Exception failure = error switch
                {
                    HttpRequestException or IOException or OperationCanceledException => new BsyncTransportException(BsyncErrorCodes.Unavailable, "The server could not be reached.", isTransient: true, innerException: error),
                    JsonException or KeyNotFoundException or InvalidOperationException => new BsyncProtocolException($"The server returned a malformed {kind} batch.", error),
                    _ => error,
                };
                foreach (var part in parts)
                {
                    part.Done.TrySetException(failure);
                }
            }
        }

    }

    private sealed record Pending(string Collection, JsonElement Request, CancellationToken Caller)
    {
        private const int Queued = 0, Sent = 1, Withdrawn = 2;
        private int _state;

        public TaskCompletionSource<(int Status, JsonElement Body)> Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsWithdrawn => Volatile.Read(ref _state) == Withdrawn;

        /// <summary>Marks the part as sent; false when its caller withdrew it first.</summary>
        public bool Claim() => Interlocked.CompareExchange(ref _state, Sent, Queued) != Withdrawn;

        /// <summary>Keeps the part from being sent; false when it was sent already.</summary>
        public bool Withdraw() => Interlocked.CompareExchange(ref _state, Withdrawn, Queued) != Sent;
    }

    // Disposes the callers' registrations before the request's token source, so no callback runs on a disposed source.
    private readonly struct CallbackDisposer(List<CancellationTokenRegistration> registrations) : IDisposable
    {
        public void Dispose()
        {
            foreach (var registration in registrations)
            {
                registration.Dispose();
            }
        }
    }
}
