using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Bsync;

/// <summary>Maps the Bsync HTTP binding (docs/protocol.md §8).</summary>
/// <remarks>
/// <para>
/// Endpoints: <c>POST {prefix}/collections/{collection}/pull</c> and <c>…/push</c>. Every request must carry
/// <c>Bsync-Protocol: 1</c>, a supported <c>Bsync-Schema</c> and <c>Content-Type:
/// application/json</c>. Errors are RFC 9457 problem details with a <c>code</c> member.
/// </para>
/// <para>
/// Anonymous callers are refused with <c>401 unauthorized</c> unless <see cref="BsyncEndpointOptions.AllowAnonymous"/>
/// is set, and every caller's scope comes from the required <see cref="BsyncEndpointOptions.ResolveScope"/>. Further
/// authorization policies are applied by the caller on the returned route group (<c>.RequireAuthorization(...)</c>). With cookie authentication, the required custom header and JSON
/// content type make every call a CORS-preflighted request, so cross-site form posts cannot reach the
/// endpoints; do not relax CORS for untrusted origins. Request and response bodies are never logged.
/// </para>
/// <para>
/// Refused requests are logged (category <c>Bsync.Server</c>) with their code, status, collection and
/// endpoint, and every request is counted in the <see cref="MeterName"/> meter (docs/guide.md#observability).
/// An unexpected exception from the authority is logged as an error and answered with <c>503 unavailable</c>,
/// which clients retry with backoff.
/// </para>
/// </remarks>
public static class BsyncEndpoints
{
    /// <summary>The protocol version this server speaks.</summary>
    public const string ProtocolVersion = "1";

    /// <summary>The name of the server-side <see cref="System.Diagnostics.Metrics.Meter"/>.</summary>
    public const string MeterName = "Bsync.Server";

    private const string Ok = "ok";

    internal static readonly Meter ServerMeter = new(MeterName, typeof(BsyncEndpoints).Assembly.GetName().Version?.ToString());

    private static readonly Counter<long> Requests = ServerMeter.CreateCounter<long>(
        "bsync.server.requests", "{request}", "Protocol requests, by collection, endpoint and result (ok or a problem code).");

    private static readonly Counter<long> Operations = ServerMeter.CreateCounter<long>(
        "bsync.server.push.operations", "{operation}", "Push operations decided, by collection and outcome.");

    /// <summary>The name of the server-side <see cref="ActivitySource"/>: one activity per pull, push and pull-batch part (O1).</summary>
    public const string ActivitySourceName = "Bsync.Server";

    internal static readonly ActivitySource Activities = new(ActivitySourceName, typeof(BsyncEndpoints).Assembly.GetName().Version?.ToString());

    private static readonly Histogram<double> Duration = ServerMeter.CreateHistogram(
        "bsync.server.request.duration", "s", "Pull, push and pull-batch durations, by collection, endpoint and result (O1).",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30] });

    private static readonly UpDownCounter<long> HintSubscribers = ServerMeter.CreateUpDownCounter<long>(
        "bsync.server.hints.subscribers", "{subscriber}", "Open hint streams, by collection (* for a group's multiplexed stream) (O1).");

    /// <summary>The result one observed request reported through <see cref="Site.Count"/>.</summary>
    private sealed class Observation
    {
        public string? Result;
    }

    private static readonly AsyncLocal<Observation?> CurrentObservation = new();

    /// <summary>
    /// Runs one request (or one part of a pull batch) under an activity and records its duration with the result it counted.
    /// The observation is scoped to this call's async flow, so parts started by a batch report their own results.
    /// </summary>
    private static async Task<T> ObserveAsync<T>(Site site, Func<Task<T>> handler)
    {
        var observation = new Observation();
        CurrentObservation.Value = observation;
        using var activity = Activities.StartActivity("bsync " + site.Endpoint, ActivityKind.Internal);
        activity?.SetTag("bsync.collection", site.Collection);
        activity?.SetTag("bsync.endpoint", site.Endpoint);
        var started = Stopwatch.GetTimestamp();
        try
        {
            return await handler().ConfigureAwait(false);
        }
        finally
        {
            var result = observation.Result ?? "canceled";
            if (activity is not null)
            {
                activity.SetTag("bsync.result", result);
                if (result != Ok)
                {
                    activity.SetStatus(ActivityStatusCode.Error, result);
                }
            }

            if (Duration.Enabled)
            {
                Duration.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, new TagList
                {
                    { "bsync.collection", site.Collection },
                    { "bsync.endpoint", site.Endpoint },
                    { "bsync.result", result },
                });
            }
        }
    }

    private static Task ObserveAsync(Site site, Func<Task> handler) =>
        ObserveAsync<bool>(site, async () =>
        {
            await handler().ConfigureAwait(false);
            return true;
        });

    /// <summary>Maps pull and push endpoints for <paramref name="collection"/> backed by <paramref name="authority"/>.</summary>
    /// <returns>The route group, for adding authorization, CORS or rate limiting.</returns>
    internal static RouteGroupBuilder MapBitBsyncCollection<TDocument>(
        IEndpointRouteBuilder endpoints,
        string collection,
        IBsyncAuthority<TDocument> authority,
        BsyncJsonTypes<TDocument> json,
        BsyncEndpointOptions options,
        string prefix = "sync")
        where TDocument : class, IBsyncEntity =>
        MapCollection(endpoints, collection, authority, json, options, prefix, multiplexedHints: false);

    internal static RouteGroupBuilder MapCollection<TDocument>(
        IEndpointRouteBuilder endpoints,
        string collection,
        IBsyncAuthority<TDocument> authority,
        BsyncJsonTypes<TDocument> json,
        BsyncEndpointOptions options,
        string prefix,
        bool multiplexedHints,
        Dictionary<string, BatchPull>? batch = null,
        Dictionary<string, BatchPull>? pushBatch = null)
        where TDocument : class, IBsyncEntity
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(options);
        if (!BsyncIds.IsValid(collection) || collection.Contains('/', StringComparison.Ordinal))
        {
            throw new ArgumentException("The collection name must be a valid identifier without '/'.", nameof(collection));
        }

        var logger = endpoints.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("Bsync.Server") ?? NullLogger.Instance;
        if (!multiplexedHints)
        {
            // A group warns once for all its collections (MapBitBsyncCollections).
            options.WarnIfShared(logger, $"{prefix.Trim('/')}/collections/{collection}");
        }

        // C1: hint streams of a collection with sync rules listen for the subscriptions they name. A pull that advertises
        // rules advertises that too when the authority resolves subscriptions for hints (an authority without rules answers
        // null; asking with no subscriptions calls no application code).
        var rulesNotifier = options.Hints ? authority as IBsyncCommitNotifier : null;
        string[] grouped = [.. multiplexedHints ? GroupFeatures(options) : []];
        Func<BsyncCallContext, BsyncPullRequest, CancellationToken, Task<BsyncPullResult<TDocument>>> pull = grouped.Length > 0 || rulesNotifier is not null
            ? async (context, request, cancellationToken) =>
            {
                var result = await authority.PullAsync(context, request, cancellationToken).ConfigureAwait(false);
                var hintSubscriptions = rulesNotifier is not null && result.Features?.Contains(BsyncFeatures.Rules, StringComparer.Ordinal) == true
                    && rulesNotifier.HintPrincipals(context, []) is not null;
                return grouped.Length == 0 && !hintSubscriptions
                    ? result
                    : result with { Features = [.. result.Features ?? [], .. grouped, .. hintSubscriptions ? [BsyncFeatures.HintSubscriptions] : Array.Empty<string>()] };
            }
        : authority.PullAsync;
        if (options.ReplicaAudit is { } audit)
        {
            var unaudited = pull;
            pull = async (context, request, cancellationToken) =>
            {
                var result = await unaudited(context, request, cancellationToken).ConfigureAwait(false);
                if (!result.HasMore && request.Replica is { Length: > 0 and <= 256 } replica)
                {
                    try
                    {
                        await audit.RecordAsync(
                            new BsyncReplicaAcknowledgement(replica, context.Principal.Identity?.Name, collection, context.Scope, result.Checkpoint.Value ?? string.Empty, options.TimeProvider.GetUtcNow()),
                            cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        logger.LogWarning(error, "Recording a replica acknowledgement for {Collection} failed.", collection);
                    }
                }

                return result;
            };
        }

        Func<BsyncCallContext, BsyncPushRequest<TDocument>, CancellationToken, Task<BsyncPushResult<TDocument>>> push = authority.PushAsync;
        Func<BsyncPullRequest, string?> validatePull = static request => request.BatchSize < 1 ? "The pull limit must be at least 1." : null;
        Func<BsyncPushRequest<TDocument>, string?> validatePush = request => request.Operations is null
            ? "The push request has no operations."
            : request.Operations.Count > authority.Limits.MaxOperationsPerPush ? TooMany : null;
        Action<BsyncPushResult<TDocument>> countOutcomes = result =>
        {
            if (!Operations.Enabled)
            {
                return;
            }

            foreach (var outcome in result.Outcomes)
            {
                Operations.Add(1, new TagList
                {
                    { "bsync.collection", collection },
                    { "bsync.outcome", outcome.Kind.ToString() },
                    { "bsync.duplicate", outcome.IsDuplicate },
                });
            }
        };

        var group = endpoints.MapGroup($"{prefix.Trim('/')}/collections/{collection}");
        var pullSite = new Site(collection, "pull", logger);
        var pushSite = new Site(collection, "push", logger);

        // C5: older schemas see documents in their shape; pushed documents are brought up to the stored shape, keeping the
        // stored members the older client does not know.
        var documentType = json.PullResult.Options.GetTypeInfo(typeof(TDocument));
        var reader = authority as IBsyncDocumentReader<TDocument>;
        var pullProjection = new Projection(
            static (_, _, _, _, _) => Task.CompletedTask,
            static (history, schema, node) => ProjectDocuments(node, "changes", document => history.Down(schema, document)));
        var pushProjection = new Projection(
            async (context, history, schema, node, cancellationToken) =>
            {
                // An oversized push is left as it is for validation to refuse, before any stored document is read for it.
                if (node is not System.Text.Json.Nodes.JsonObject root || root["operations"] is not System.Text.Json.Nodes.JsonArray operations
                    || operations.Count > authority.Limits.MaxOperationsPerPush)
                {
                    return;
                }

                foreach (var item in operations)
                {
                    if (item is not System.Text.Json.Nodes.JsonObject operation || operation["document"] is not System.Text.Json.Nodes.JsonObject document)
                    {
                        continue;
                    }

                    System.Text.Json.Nodes.JsonObject? stored = null;
                    if (reader is not null && operation["documentId"] is System.Text.Json.Nodes.JsonValue idValue && idValue.TryGetValue<string>(out var id) && BsyncIds.IsValid(id)
                        && await reader.GetAsync(context, id, cancellationToken).ConfigureAwait(false) is { } current)
                    {
                        stored = JsonSerializer.SerializeToNode(current.Document, documentType) as System.Text.Json.Nodes.JsonObject;
                    }

                    operation["document"] = history.Up(schema, document, stored);
                }
            },
            static (history, schema, node) => ProjectDocuments(node, "outcomes", document => history.Down(schema, document)));
        group.MapPost("pull", (RequestDelegate)(context => ObserveAsync(pullSite, () => HandleAsync(context, pullSite, options, json.PullRequest, json.PullResult, pull, validatePull, null, projection: pullProjection))));
        if (batch is not null)
        {
            // The same pull, as one part of a group's batch: same validation, same features and audit, same error codes.
            batch[collection] = (context, element, cancellationToken) => ObserveAsync(pullSite, async () =>
            {
                BsyncPullRequest request;
                try
                {
                    request = element.Deserialize(json.PullRequest);
                }
                catch (JsonException)
                {
                    return BatchPart.Problem(pullSite, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "Not a valid pull request.");
                }

                if (validatePull(request) is { } invalid)
                {
                    return BatchPart.Problem(pullSite, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, invalid);
                }

                try
                {
                    var result = await pull(context, request, cancellationToken).ConfigureAwait(false);
                    pullSite.Count(Ok);
                    return new BatchPart(StatusCodes.Status200OK, writer => JsonSerializer.Serialize(writer, result, json.PullResult));
                }
                catch (BsyncResetRequiredException error)
                {
                    return BatchPart.Problem(pullSite, StatusCodes.Status409Conflict, BsyncErrorCodes.ResetRequired, "The checkpoint cannot be served; reset and resnapshot.", error.Reason);
                }
                catch (BsyncProtocolException error)
                {
                    return BatchPart.Problem(pullSite, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, error.Message);
                }
                catch (BsyncTransportException error)
                {
                    LogCause(pullSite, error);
                    return BatchPart.Problem(pullSite, StatusFor(error.ErrorCode), error.ErrorCode, error.Message);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    BsyncServerLog.AuthorityFailed(pullSite.Logger, collection, "pull", error);
                    return BatchPart.Problem(pullSite, StatusCodes.Status503ServiceUnavailable, BsyncErrorCodes.Unavailable, "The server could not process the request; try again later.");
                }
            });
        }

        group.MapPost("push", (RequestDelegate)(context => ObserveAsync(pushSite, () => HandleAsync(context, pushSite, options, json.PushRequest, json.PushResult, push, validatePush, countOutcomes, BsyncRepeatedFailures.KeyOf, pushProjection, BsyncOperationFingerprint.WithReceivedDocuments))));
        if (pushBatch is not null)
        {
            // C3: the same push, as one part of a group's batch: same validation, outcome counts and error codes.
            pushBatch[collection] = (context, element, cancellationToken) => ObserveAsync(pushSite, async () =>
            {
                BsyncPushRequest<TDocument>? request;
                try
                {
                    request = element.Deserialize(json.PushRequest);
                }
                catch (JsonException)
                {
                    return BatchPart.Problem(pushSite, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "Not a valid push request.");
                }

                if (request is null || validatePush(request) is { } invalid)
                {
                    return request is not null && validatePush(request) == TooMany
                        ? BatchPart.Problem(pushSite, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The push carries more operations than this server accepts.")
                        : BatchPart.Problem(pushSite, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, request is null ? "The push request is empty." : validatePush(request)!);
                }

                // Canonicalized once validated, as on the collection's own route.
                request = BsyncOperationFingerprint.WithReceivedDocuments(element, request);

                try
                {
                    var result = await push(context, request, cancellationToken).ConfigureAwait(false);
                    BsyncRepeatedFailures.Succeeded(BsyncRepeatedFailures.KeyOf(request));
                    countOutcomes(result);
                    pushSite.Count(Ok);
                    return new BatchPart(StatusCodes.Status200OK, writer => JsonSerializer.Serialize(writer, result, json.PushResult));
                }
                catch (BsyncProtocolException error)
                {
                    return BatchPart.Problem(pushSite, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, error.Message);
                }
                catch (BsyncTransportException error)
                {
                    LogCause(pushSite, error);
                    if (error.ErrorCode == BsyncErrorCodes.Unavailable)
                    {
                        BsyncRepeatedFailures.Failed(pushSite, BsyncRepeatedFailures.KeyOf(request));
                    }

                    return BatchPart.Problem(pushSite, StatusFor(error.ErrorCode), error.ErrorCode, error.Message);
                }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    BsyncServerLog.AuthorityFailed(pushSite.Logger, collection, "push", error);
                    BsyncRepeatedFailures.Failed(pushSite, BsyncRepeatedFailures.KeyOf(request));
                    return BatchPart.Problem(pushSite, StatusCodes.Status503ServiceUnavailable, BsyncErrorCodes.Unavailable, "The server could not process the request; try again later.");
                }
            });
        }

        if (options.Hints && authority is IBsyncCommitNotifier notifier)
        {
            // P3: CanRead cannot be applied per stream, so hints reveal write timing to the whole scope.
            BsyncHintSubscriptions.Warn(notifier, caller: null, options, logger, collection);

            var hintsSite = new Site(collection, "hints", logger);
            group.MapGet("hints", (RequestDelegate)(context => HintsAsync(context, hintsSite, options, notifier)));
        }

        return group;
    }

    /// <summary>
    /// Maps several collections that share <paramref name="options"/> (scope resolver, schemas, limits), for example
    /// <c>app.MapBitBsyncCollections(options, group => group.Add&lt;Order&gt;("orders").Add&lt;Customer&gt;("customers"))</c>.
    /// </summary>
    /// <returns>The route group of all the collections, for one authorization policy, CORS or rate limiting.</returns>
    internal static RouteGroupBuilder MapBitBsyncCollections(
        IEndpointRouteBuilder endpoints,
        BsyncEndpointOptions options,
        Action<BsyncCollectionGroupBuilder> collections,
        string prefix = "sync")
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(collections);
        ArgumentNullException.ThrowIfNull(prefix);
        var group = endpoints.MapGroup(prefix.Trim('/'));
        var builder = new BsyncCollectionGroupBuilder(group, options);
        collections(builder);
        var logger = endpoints.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger("Bsync.Server") ?? NullLogger.Instance;
        options.WarnIfShared(logger, prefix.Trim('/'));
        var notifiers = builder.Notifiers;
        var pulls = builder.Pulls;
        if (options.Hints)
        {
            var site = new Site("*", "hints", logger);
            group.MapGet("hints", (RequestDelegate)(context => MultiplexedHintsAsync(context, site, options, notifiers)));
        }

        if (options.PullBatches)
        {
            var batchSite = new Site("*", "pull-batch", logger);
            group.MapPost("pull", (RequestDelegate)(context => ObserveAsync(batchSite, () => PullBatchAsync(context, batchSite, options, pulls, "pull", default))));
        }

        if (options.PushBatches)
        {
            var pushBatchSite = new Site("*", "push-batch", logger);
            var pushes = builder.Pushes;
            var pushDocumentOptions = builder.PushDocumentOptions;
            group.MapPost("push", (RequestDelegate)(context => ObserveAsync(pushBatchSite, () => PullBatchAsync(context, pushBatchSite, options, pushes, "push", pushDocumentOptions))));
        }

        if (options.PullStream && options.Hints)
        {
            var streamSite = new Site("*", "stream", logger);
            group.MapPost("stream", (RequestDelegate)(context => PageStreamAsync(context, streamSite, options, pulls, notifiers)));
        }

        return group;
    }

    /// <summary>The group routes a pull advertises (protocol §8): only those mapped, so clients use them or fall back.</summary>
    private static IEnumerable<string> GroupFeatures(BsyncEndpointOptions options)
    {
        if (options.Hints)
        {
            yield return BsyncFeatures.HintsMultiplex;
        }

        if (options.PullBatches)
        {
            yield return BsyncFeatures.PullBatch;
        }

        if (options.PushBatches)
        {
            yield return BsyncFeatures.PushBatch;
        }

        if (options.PullStream && options.Hints)
        {
            yield return BsyncFeatures.PullStream;
        }
    }

    /// <summary>Where a request arrived, for logs and metrics.</summary>
    internal sealed record Site(string Collection, string Endpoint, ILogger Logger)
    {
        public void Count(string result)
        {
            if (CurrentObservation.Value is { } observation)
            {
                observation.Result = result;
            }

            if (Requests.Enabled)
            {
                Requests.Add(1, new TagList
                {
                    { "bsync.collection", Collection },
                    { "bsync.endpoint", Endpoint },
                    { "bsync.result", result },
                });
            }
        }
    }

    /// <summary>
    /// Server-Sent Events: <c>event: resync</c> once on connect (so nothing committed between the client's last pull
    /// and the subscription is missed) and after every commit in the caller's scope. Carries no document ids. With sync
    /// rules, <c>?subscriptions=[...]</c> names the replica's subscriptions (feature <c>hint-subscriptions</c>): only commits
    /// that touched a bucket the caller may hold of those wake the stream.
    /// </summary>
    private static async Task HintsAsync(HttpContext http, Site site, BsyncEndpointOptions options, IBsyncCommitNotifier notifier)
    {
        var scope = await AuthorizeAsync(http, site, options, requireJson: false);
        if (scope is null)
        {
            return;
        }

        var named = BsyncHintSubscriptions.FromQuery(QueryValue(http, BsyncHintSubscriptions.Parameter), out var problem);
        if (problem is not null)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, problem);
            return;
        }

        if (await OpenStreamAsync(http, site, options, scope) is not { } caller)
        {
            return;
        }

        // From here on the slot is given back however the stream ends, also when the application's code (the
        // authority's principals or subscriptions) throws while the stream is set up.
        IDisposable? subscription = null;
        var counted = false;
        var holding = true;
        var recheck = new BsyncStreamRecheck(options.TimeProvider);
        try
        {
            var signal = System.Threading.Channels.Channel.CreateBounded<bool>(
                new System.Threading.Channels.BoundedChannelOptions(1) { FullMode = System.Threading.Channels.BoundedChannelFullMode.DropWrite });

            // P3: only commits of this caller's scope reach this stream, and with read membership or sync rules only those
            // that touched the caller's principal or the buckets of its subscriptions.
            var context = new BsyncCallContext(http.User, scope);
            IReadOnlyCollection<string>? listening;
            try
            {
                listening = BsyncHintSubscriptions.Listen(notifier, context, named, options, site.Logger, site.Collection);
                subscription = BsyncHintHub.For(notifier).Subscribe(scope, listening, () => signal.Writer.TryWrite(true));
            }
            catch (Exception error) when (!http.RequestAborted.IsCancellationRequested)
            {
                // Before the answer goes out: the client may open the stream again as soon as it sees it.
                options.CloseStream(caller);
                holding = false;
                await StreamSetupFailedAsync(http, site, error);
                return;
            }

            site.Count(Ok);
            HintSubscribers.Add(1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
            counted = true;
            using var lifetime = StreamLifetime(http, options);
            http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            http.Response.StatusCode = StatusCodes.Status200OK;
            http.Response.ContentType = "text/event-stream";
            http.Response.Headers.CacheControl = "no-store";
            signal.Writer.TryWrite(true);

            var aborted = lifetime.Token;
            while (!aborted.IsCancellationRequested)
            {
                using var keepAlive = CancellationTokenSource.CreateLinkedTokenSource(aborted);
                keepAlive.CancelAfter(options.HintKeepAlive);
                string message;
                try
                {
                    await signal.Reader.ReadAsync(keepAlive.Token);
                    if (!await recheck.StillListensAsync(() => StillAuthorized(http, options, scope) && BsyncHintSubscriptions.Unchanged(notifier, context, named, listening), aborted))
                    {
                        break;
                    }

                    message = "event: resync\ndata: {}\n\n";
                }
                catch (OperationCanceledException) when (!aborted.IsCancellationRequested)
                {
                    message = ": keep-alive\n\n";
                }

                await http.Response.WriteAsync(message, aborted);
                await http.Response.Body.FlushAsync(aborted);
            }
        }
        catch (OperationCanceledException)
        {
            // The client disconnected, or the stream reached its lifetime and the client reconnects.
        }
        finally
        {
            subscription?.Dispose();
            if (holding)
            {
                options.CloseStream(caller);
            }

            if (counted)
            {
                HintSubscribers.Add(-1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
            }
        }
    }

    /// <summary>
    /// Logs what an authority reported as <c>unavailable</c> (a database outage or time limit, which it wraps), as an
    /// authority failure that arrives unwrapped is: the client is told only that the server is unavailable.
    /// </summary>
    private static void LogCause(Site site, BsyncTransportException error)
    {
        if (error is { ErrorCode: BsyncErrorCodes.Unavailable, InnerException: { } cause })
        {
            BsyncServerLog.AuthorityFailed(site.Logger, site.Collection, site.Endpoint, cause);
        }
    }

    /// <summary>
    /// Answers a stream whose setup failed in the application's code (the authority's principals or subscriptions, its
    /// commit event) as the authority's own failures are answered: logged, and a retryable <c>503 unavailable</c>.
    /// </summary>
    private static Task StreamSetupFailedAsync(HttpContext http, Site site, Exception error)
    {
        BsyncServerLog.AuthorityFailed(site.Logger, site.Collection, site.Endpoint, error);
        return ProblemAsync(http, site, StatusCodes.Status503ServiceUnavailable, BsyncErrorCodes.Unavailable, "The server could not open the stream; try again later.");
    }

    /// <summary>The single value of query parameter <paramref name="name"/>, or null when absent; several values read as malformed.</summary>
    private static string? QueryValue(HttpContext http, string name) =>
        http.Request.Query.TryGetValue(name, out var values) ? (values.Count == 1 ? values[0] : string.Empty) : null;

    /// <summary>
    /// Ends with the request, when the stream reached <see cref="BsyncEndpointOptions.MaxHintStreamLifetime"/> (P3), or when
    /// the caller's authentication ticket expires, so no stream outlives the credentials it was opened with.
    /// </summary>
    private static CancellationTokenSource StreamLifetime(HttpContext http, BsyncEndpointOptions options)
    {
        var lifetime = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        var limit = options.MaxHintStreamLifetime;
        if (TicketExpiry(http) is { } expires)
        {
            var left = expires - options.TimeProvider.GetUtcNow();
            left = left < TimeSpan.Zero ? TimeSpan.Zero : left;
            limit = limit == Timeout.InfiniteTimeSpan || left < limit ? left : limit;
        }

        // A timer cannot wait longer than about 49 days; a stream that may live longer is ended by its client or host.
        if (limit != Timeout.InfiniteTimeSpan && limit.TotalMilliseconds <= MaxTimer)
        {
            lifetime.CancelAfter(limit);
        }

        return lifetime;
    }

    /// <summary>The longest delay <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/> accepts, in milliseconds.</summary>
    private const double MaxTimer = uint.MaxValue - 1d;

    /// <summary>
    /// When the caller's credentials expire: the authentication ticket's <c>ExpiresUtc</c> (cookie and JWT bearer
    /// authentication set it), else a numeric <c>exp</c> claim (seconds since 1970), else unknown.
    /// </summary>
    private static DateTimeOffset? TicketExpiry(HttpContext http)
    {
        if (http.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties?.ExpiresUtc is { } expires)
        {
            return expires;
        }

        return http.User.FindFirst("exp")?.Value is { } exp
            && long.TryParse(exp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
                ? DateTimeOffset.FromUnixTimeSeconds(seconds)
                : null;
    }

    /// <summary>
    /// Whether the caller still resolves to the scope its stream was opened in. Asked at each commit before anything is
    /// sent, so a resolver that reads current state (a membership table, a revocation list) ends the stream of a caller it
    /// no longer admits; a resolver that fails ends it too.
    /// </summary>
    private static bool StillAuthorized(HttpContext http, BsyncEndpointOptions options, string scope)
    {
        try
        {
            return options.Admits(http) && string.Equals(options.ResolveScope(http), scope, StringComparison.Ordinal);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>How long a caller refused for holding too many streams waits before it tries again.</summary>
    private static readonly TimeSpan StreamRetryAfter = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Takes one of the caller's <see cref="BsyncEndpointOptions.MaxStreamsPerCaller"/> stream slots and returns its key, or
    /// answers <c>429 rate-limited</c> and returns null. The caller is the scope and the user (see <see cref="CallerKey"/>).
    /// </summary>
    private static async Task<string?> OpenStreamAsync(HttpContext http, Site site, BsyncEndpointOptions options, string scope)
    {
        var caller = scope + "\n" + CallerKey(http);
        if (options.TryOpenStream(caller))
        {
            return caller;
        }

        await ProblemAsync(http, site, StatusCodes.Status429TooManyRequests, BsyncErrorCodes.RateLimited, "Too many open streams for this caller; close one or try again later.", StreamRetryAfter);
        return null;
    }

    /// <summary>
    /// Who holds a stream, within its scope: the user's name identifier or <c>sub</c> claim, else its name; for a caller
    /// without any of them (anonymous, or a principal that names no user) its remote address; and for a caller without
    /// that either (a test host, a Unix socket) its connection, so callers that cannot be told apart never share one
    /// budget of streams. Behind a reverse proxy the remote address is the proxy's unless the forwarded headers middleware
    /// (<c>UseForwardedHeaders</c>) restores the client's, which anonymous streams need to be counted per client.
    /// </summary>
    private static string CallerKey(HttpContext http)
    {
        var user = http.User;
        if (user.Identity?.IsAuthenticated == true
            && (user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value ?? user.Identity.Name) is { Length: > 0 } id)
        {
            return "user:" + id;
        }

        if (http.Connection.RemoteIpAddress is { } address)
        {
            return "address:" + address;
        }

        return "connection:" + (string.IsNullOrEmpty(http.Connection.Id) ? Guid.NewGuid().ToString("N") : http.Connection.Id);
    }

    /// <summary>
    /// One hint stream for several collections of a group (feature <c>hints-multiplex</c>): <c>?collections=a,b</c> names
    /// them; each event's data is the name of a collection that changed in the caller's scope. Every requested collection
    /// is announced once on connect. Unknown names are ignored.
    /// </summary>
    private static async Task MultiplexedHintsAsync(HttpContext http, Site site, BsyncEndpointOptions options, IReadOnlyDictionary<string, IBsyncCommitNotifier> notifiers)
    {
        var scope = await AuthorizeAsync(http, site, options, requireJson: false);
        if (scope is null)
        {
            return;
        }

        var requested = http.Request.Query["collections"].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Uri.UnescapeDataString)
            .Where(notifiers.ContainsKey)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var named = BsyncHintSubscriptions.PerCollectionFromQuery(QueryValue(http, BsyncHintSubscriptions.Parameter), out var problem);
        if (problem is not null)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, problem);
            return;
        }

        if (await OpenStreamAsync(http, site, options, scope) is not { } caller)
        {
            return;
        }

        // From here on the slot is given back however the stream ends (see HintsAsync).
        var subscriptions = new List<IDisposable>();
        var counted = false;
        var holding = true;
        try
        {
            // P3: a bounded wake-up plus the set of collections due, so a burst of commits never queues without limit; each
            // collection subscribes once for this caller's scope.
            var wake = System.Threading.Channels.Channel.CreateBounded<bool>(
                new System.Threading.Channels.BoundedChannelOptions(1) { FullMode = System.Threading.Channels.BoundedChannelFullMode.DropWrite });
            var due = new HashSet<string>(StringComparer.Ordinal);
            void Signal(string collection)
            {
                lock (due)
                {
                    due.Add(collection);
                }

                wake.Writer.TryWrite(true);
            }

            var context = new BsyncCallContext(http.User, scope);
            List<(string Collection, IReadOnlyCollection<BsyncSubscription>? Named, IReadOnlyCollection<string>? Principals)> listening;
            try
            {
                listening = requested
                    .Select(collection => (Collection: collection, Named: (IReadOnlyCollection<BsyncSubscription>?)named?.GetValueOrDefault(collection)))
                    .Select(c => (c.Collection, c.Named, Principals: BsyncHintSubscriptions.Listen(notifiers[c.Collection], context, c.Named, options, site.Logger, c.Collection)))
                    .ToList();
                foreach (var c in listening)
                {
                    subscriptions.Add(BsyncHintHub.For(notifiers[c.Collection]).Subscribe(scope, c.Principals, () => Signal(c.Collection)));
                }
            }
            catch (Exception error) when (!http.RequestAborted.IsCancellationRequested)
            {
                // Before the answer goes out: the client may open the stream again as soon as it sees it.
                options.CloseStream(caller);
                holding = false;
                await StreamSetupFailedAsync(http, site, error);
                return;
            }

            var recheck = new BsyncStreamRecheck(options.TimeProvider);
            site.Count(Ok);
            HintSubscribers.Add(1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
            counted = true;
            using var lifetime = StreamLifetime(http, options);
            http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            http.Response.StatusCode = StatusCodes.Status200OK;
            http.Response.ContentType = "text/event-stream";
            http.Response.Headers.CacheControl = "no-store";
            foreach (var collection in requested)
            {
                Signal(collection);
            }

            var aborted = lifetime.Token;
            while (!aborted.IsCancellationRequested)
            {
                using var keepAlive = CancellationTokenSource.CreateLinkedTokenSource(aborted);
                keepAlive.CancelAfter(options.HintKeepAlive);
                var message = new System.Text.StringBuilder();
                try
                {
                    // Coalesce: one event per collection however many commits arrived meanwhile.
                    await wake.Reader.ReadAsync(keepAlive.Token);
                    if (!await recheck.StillListensAsync(() => StillAuthorized(http, options, scope)
                        && listening.TrueForAll(c => BsyncHintSubscriptions.Unchanged(notifiers[c.Collection], context, c.Named, c.Principals)), aborted))
                    {
                        break;
                    }

                    lock (due)
                    {
                        foreach (var collection in due)
                        {
                            message.Append("event: hint\ndata: ").Append(collection).Append("\n\n");
                        }

                        due.Clear();
                    }
                }
                catch (OperationCanceledException) when (!aborted.IsCancellationRequested)
                {
                    message.Append(": keep-alive\n\n");
                }

                await http.Response.WriteAsync(message.ToString(), aborted);
                await http.Response.Body.FlushAsync(aborted);
            }
        }
        catch (OperationCanceledException)
        {
            // The client disconnected, or the stream reached its lifetime and the client reconnects.
        }
        finally
        {
            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }

            if (holding)
            {
                options.CloseStream(caller);
            }

            if (counted)
            {
                HintSubscribers.Add(-1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
            }
        }
    }

    /// <summary>Checks protocol, schema, content type and scope; writes the problem response and returns null if any fails.</summary>
    private static async Task<string?> AuthorizeAsync(HttpContext http, Site site, BsyncEndpointOptions options, bool requireJson)
    {
        // Fail closed (A1): an anonymous caller never reaches the scope resolver unless the application opted in.
        if (!options.Admits(http))
        {
            await ProblemAsync(http, site, StatusCodes.Status401Unauthorized, BsyncErrorCodes.Unauthorized, "Authentication is required.");
            return null;
        }

        var headers = http.Request.Headers;
        if (!headers.TryGetValue("Bsync-Protocol", out var protocol) || protocol.Count != 1)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "The Bsync-Protocol header is required.");
            return null;
        }

        if (protocol[0] != ProtocolVersion)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.UpgradeRequired, $"Protocol version {protocol[0]} is not supported; this server speaks {ProtocolVersion}.");
            return null;
        }

        if (!headers.TryGetValue("Bsync-Schema", out var schema) || schema.Count != 1 || !options.Accepts(schema[0]!))
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.UpgradeRequired, "The application schema is not supported by this server.");
            return null;
        }

        if (requireJson && !http.Request.HasJsonContentType())
        {
            await ProblemAsync(http, site, StatusCodes.Status415UnsupportedMediaType, BsyncErrorCodes.InvalidRequest, "Content-Type must be application/json.");
            return null;
        }

        var scope = options.ResolveScope(http);
        if (scope is null)
        {
            await ProblemAsync(http, site, StatusCodes.Status403Forbidden, BsyncErrorCodes.Forbidden, "No scope is available for this caller.");
        }

        return scope;
    }

    private const string TooMany = "too-many-operations";

    private static async Task HandleAsync<TRequest, TResponse>(
        HttpContext http,
        Site site,
        BsyncEndpointOptions options,
        JsonTypeInfo<TRequest> requestType,
        JsonTypeInfo<TResponse> responseType,
        Func<BsyncCallContext, TRequest, CancellationToken, Task<TResponse>> call,
        Func<TRequest, string?> validate,
        Action<TResponse>? observe,
        Func<TRequest, string?>? retryKey = null,
        Projection? projection = null,
        Func<JsonElement, TRequest, TRequest>? received = null)
    {
        var scope = await AuthorizeAsync(http, site, options, requireJson: true);
        if (scope is null)
        {
            return;
        }

        // C5: an older client's schema is served through the collection's schema history.
        var schemaId = http.Request.Headers["Bsync-Schema"].ToString();
        var history = projection is null ? null : options.ProjectionFor(schemaId);

        if (http.Request.ContentLength > options.MaxRequestBodyBytes)
        {
            await ProblemAsync(http, site, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The request body is too large.");
            return;
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = options.MaxRequestBodyBytes;
        }

        TRequest? request;

        // A push keeps the JSON of each document as received: operation fingerprints hash it (protocol §4.2). It is parsed
        // as the request's serializer would read it (depth, comments, trailing commas), and canonicalized only once the
        // request passed validation, so an oversized push costs no canonical copies.
        JsonDocument? original = null;
        var documentOptions = BsyncCanonicalJson.DocumentOptions(requestType.Options);
        try
        {
            // Enforced here as well as by the server feature: chunked bodies have no Content-Length and some
            // hosts do not support IHttpMaxRequestBodySizeFeature.
            await using var body = new BsyncLimitedReadStream(http.Request.Body, options.MaxRequestBodyBytes);
            if (history is null && received is null)
            {
                request = await JsonSerializer.DeserializeAsync(body, requestType, http.RequestAborted);
            }
            else if (history is null)
            {
                original = await JsonDocument.ParseAsync(body, documentOptions, http.RequestAborted);
                request = original.RootElement.Deserialize(requestType);
            }
            else
            {
                // The documents as received are those of the replica's schema, before projection (C5), so a change of the
                // projections leaves the fingerprint of a resend unchanged.
                using var bytes = new MemoryStream();
                await body.CopyToAsync(bytes, http.RequestAborted);
                var utf8 = bytes.GetBuffer().AsMemory(0, (int)bytes.Length);
                original = received is null ? null : JsonDocument.Parse(utf8, documentOptions);
                var node = System.Text.Json.Nodes.JsonNode.Parse(utf8.Span, documentOptions: documentOptions);
                if (node is not null && !await ProjectUpAsync(http, site, projection!, new BsyncCallContext(http.User, scope), history, schemaId, node))
                {
                    original?.Dispose();
                    return;
                }

                request = node is null ? default : node.Deserialize(requestType);
            }
        }
        catch (JsonException)
        {
            original?.Dispose();
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "The request body is not a valid Bsync message.");
            return;
        }
        catch (BsyncLimitedReadStream.LimitExceededException)
        {
            original?.Dispose();
            await ProblemAsync(http, site, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The request body is too large.");
            return;
        }
        catch (BadHttpRequestException error) when (error.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            original?.Dispose();
            await ProblemAsync(http, site, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The request body is too large.");
            return;
        }

        using (original)
        {
            if (request is null)
            {
                await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "The request body is empty.");
                return;
            }

            if (validate(request) is { } invalid)
            {
                if (invalid == TooMany)
                {
                    await ProblemAsync(http, site, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The push carries more operations than this server accepts.");
                }
                else
                {
                    await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, invalid);
                }

                return;
            }

            if (original is not null)
            {
                request = received!(original.RootElement, request);
            }
        }

        TResponse response;
        try
        {
            response = await call(new BsyncCallContext(http.User, scope), request, http.RequestAborted);
        }
        catch (BsyncResetRequiredException error)
        {
            await ProblemAsync(http, site, StatusCodes.Status409Conflict, BsyncErrorCodes.ResetRequired, "The checkpoint cannot be served; reset and resnapshot.", reason: error.Reason);
            return;
        }
        catch (BsyncProtocolException error)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, error.Message);
            return;
        }
        catch (BsyncTransportException error)
        {
            LogCause(site, error);
            if (error.ErrorCode == BsyncErrorCodes.Unavailable)
            {
                BsyncRepeatedFailures.Failed(site, retryKey?.Invoke(request));
            }

            await ProblemAsync(http, site, StatusFor(error.ErrorCode), error.ErrorCode, error.Message, error.RetryAfter);
            return;
        }
        catch (Exception error) when (!http.RequestAborted.IsCancellationRequested)
        {
            // A database outage or a bug in the authority: nothing was committed that the client can rely on, so answer
            // with a retryable error and keep the details in the server log only.
            BsyncServerLog.AuthorityFailed(site.Logger, site.Collection, site.Endpoint, error);
            BsyncRepeatedFailures.Failed(site, retryKey?.Invoke(request));
            await ProblemAsync(http, site, StatusCodes.Status503ServiceUnavailable, BsyncErrorCodes.Unavailable, "The server could not process the request; try again later.");
            return;
        }

        BsyncRepeatedFailures.Succeeded(retryKey?.Invoke(request));
        observe?.Invoke(response);
        site.Count(Ok);
        http.Response.StatusCode = StatusCodes.Status200OK;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.ContentType = "application/json; charset=utf-8";
        if (history is null)
        {
            await JsonSerializer.SerializeAsync(http.Response.Body, response, responseType, http.RequestAborted);
            return;
        }

        var projected = JsonSerializer.SerializeToNode(response, responseType)!;
        projection!.Down(history, schemaId, projected);
        await using var writer = new Utf8JsonWriter(http.Response.Body);
        projected.WriteTo(writer);
        await writer.FlushAsync(http.RequestAborted);
    }

    /// <summary>
    /// C5: brings an older client's request up to the stored shape. False when it failed and the problem was answered: a
    /// malformed document is <c>400 invalid-request</c>, and a failed read of the stored documents (or a failing migration)
    /// is a retryable <c>503 unavailable</c>, as for the authority's own call.
    /// </summary>
    private static async Task<bool> ProjectUpAsync(HttpContext http, Site site, Projection projection, BsyncCallContext context, BsyncSchemaMigrations history, string schemaId, System.Text.Json.Nodes.JsonNode node)
    {
        try
        {
            await projection.Up(context, history, schemaId, node, http.RequestAborted);
            return true;
        }
        catch (Exception error) when (error is JsonException or BsyncProtocolException)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "The request body is not a valid Bsync message.");
            return false;
        }
        catch (BsyncTransportException error)
        {
            LogCause(site, error);
            await ProblemAsync(http, site, StatusFor(error.ErrorCode), error.ErrorCode, error.Message, error.RetryAfter);
            return false;
        }
        catch (Exception error) when (!http.RequestAborted.IsCancellationRequested)
        {
            BsyncServerLog.AuthorityFailed(site.Logger, site.Collection, site.Endpoint, error);
            await ProblemAsync(http, site, StatusCodes.Status503ServiceUnavailable, BsyncErrorCodes.Unavailable, "The server could not process the request; try again later.");
            return false;
        }
    }

    /// <summary>
    /// C5: how one endpoint's messages are projected for an older schema: <see cref="Up"/> rewrites the documents of a
    /// request (with access to the stored ones), <see cref="Down"/> the documents of a response.
    /// </summary>
    internal sealed record Projection(
        Func<BsyncCallContext, BsyncSchemaMigrations, string, System.Text.Json.Nodes.JsonNode, CancellationToken, Task> Up,
        Action<BsyncSchemaMigrations, string, System.Text.Json.Nodes.JsonNode> Down);

    /// <summary>Applies <paramref name="transform"/> to the <c>document</c> of every item of the array <paramref name="items"/>.</summary>
    private static void ProjectDocuments(System.Text.Json.Nodes.JsonNode root, string items, Func<System.Text.Json.Nodes.JsonObject, System.Text.Json.Nodes.JsonObject> transform)
    {
        if (root[items] is not System.Text.Json.Nodes.JsonArray array)
        {
            return;
        }

        foreach (var item in array)
        {
            if (item is System.Text.Json.Nodes.JsonObject entry && entry["document"] is System.Text.Json.Nodes.JsonObject document)
            {
                entry["document"] = transform(document);
            }
        }
    }

    /// <summary>
    /// <c>POST {prefix}/pull</c> (task C3, protocol §8.5): <c>{ "collections": { "name": pullRequest, ... } }</c> answered by
    /// <c>{ "results": { "name": { "status": 200, "result": pullResult } | { "status": 409, "problem": {...} } } }</c>.
    /// Each collection is pulled exactly as its own endpoint would, up to <see cref="BsyncEndpointOptions.MaxConcurrentBatchPulls"/>
    /// at a time; one collection's failure does not affect the others. A batch that repeats a name or has more parts than
    /// the group maps is refused with <c>400 invalid-request</c> (A6). Parts are streamed in request order. The body is parsed
    /// with <paramref name="documentOptions"/>: for a push batch, what every collection's serializer accepts, nested in the
    /// batch (<see cref="BsyncCollectionGroupBuilder.PushDocumentOptions"/>).
    /// </summary>
    private static async Task PullBatchAsync(HttpContext http, Site site, BsyncEndpointOptions options, IReadOnlyDictionary<string, BatchPull> pulls, string kind, JsonDocumentOptions documentOptions)
    {
        var scope = await AuthorizeAsync(http, site, options, requireJson: true);
        if (scope is null)
        {
            return;
        }

        if (options.ProjectionFor(http.Request.Headers["Bsync-Schema"].ToString()) is not null)
        {
            // C5: a client on an older schema sends per collection, where its documents are projected.
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        JsonDocument document;
        try
        {
            await using var body = new BsyncLimitedReadStream(http.Request.Body, options.MaxRequestBodyBytes);
            document = await JsonDocument.ParseAsync(body, documentOptions, http.RequestAborted);
        }
        catch (JsonException)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, $"The request body is not a valid {kind} batch.");
            return;
        }
        catch (Exception error) when (error is BsyncLimitedReadStream.LimitExceededException or BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge })
        {
            // A client that batches parts which fit one by one sends them separately when told the whole is too large.
            await ProblemAsync(http, site, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The request body is too large.");
            return;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("collections", out var requested) || requested.ValueKind != JsonValueKind.Object)
            {
                await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, $"The {kind} batch names no collections.");
                return;
            }

            // A6: names are unique and no more than the group maps, so one request cannot start unbounded pulls.
            var names = new List<(string Name, JsonElement Request)>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in requested.EnumerateObject())
            {
                if (!seen.Add(entry.Name))
                {
                    await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, $"The {kind} batch names a collection more than once.");
                    return;
                }

                if (names.Count == pulls.Count)
                {
                    await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, $"The {kind} batch has more parts than this group has collections.");
                    return;
                }

                names.Add((entry.Name, entry.Value));
            }

            // At most MaxConcurrentBatchPulls authority pulls at a time; parts are written in request order as they finish.
            var context = new BsyncCallContext(http.User, scope);
            using var slots = new SemaphoreSlim(options.MaxConcurrentBatchPulls);
            async Task<BatchPart> RunAsync(string name, JsonElement request)
            {
                if (!pulls.TryGetValue(name, out var pull))
                {
                    return BatchPart.Problem(site, StatusCodes.Status404NotFound, BsyncErrorCodes.InvalidRequest, "No such collection in this group.");
                }

                await slots.WaitAsync(http.RequestAborted).ConfigureAwait(false);
                try
                {
                    return await pull(context, request, http.RequestAborted).ConfigureAwait(false);
                }
                finally
                {
                    slots.Release();
                }
            }

            var parts = names.Select(part => (part.Name, Part: RunAsync(part.Name, part.Request))).ToList();
            try
            {
                site.Count(Ok);
                http.Response.StatusCode = StatusCodes.Status200OK;
                http.Response.Headers.CacheControl = "no-store";
                http.Response.ContentType = "application/json; charset=utf-8";

                // Streamed: each part is serialized into the response pipe (no synchronous I/O) and flushed once complete,
                // so the server holds one part at a time instead of the whole batch.
                var body = http.Response.BodyWriter;
                await using var writer = new Utf8JsonWriter(body);
                writer.WriteStartObject();
                writer.WriteStartObject("results");
                foreach (var (name, part) in parts)
                {
                    var result = await part;
                    writer.WriteStartObject(name);
                    writer.WriteNumber("status", result.Status);
                    writer.WritePropertyName(result.Status == StatusCodes.Status200OK ? "result" : "problem");
                    result.Write(writer);
                    writer.WriteEndObject();
                    writer.Flush();
                    await body.FlushAsync(http.RequestAborted);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
                writer.Flush();
                await body.FlushAsync(http.RequestAborted);
            }
            finally
            {
                // Never leave a pull running past the request (the semaphore is disposed with this scope).
                await Task.WhenAll(parts.Select(p => p.Part)).ContinueWith(static _ => { }, TaskScheduler.Default);
            }
        }
    }

    /// <summary>The most pages one collection sends in a row before the stream serves the others (C2).</summary>
    internal const int MaxStreamPagesInARow = 16;

    /// <summary>
    /// <c>POST {prefix}/stream</c> (task C2, feature <c>pull-stream</c>, protocol §8.6): the body names collections as a
    /// pull batch does (<c>{ "collections": { "name": pullRequest | null } }</c>), and the answer is one Server-Sent Events
    /// stream. For a collection with a request, <c>event: page</c> carries <c>{ "collection", "since", "result" }</c>: the
    /// pull of that request, sent on connect and again after every commit in the caller's scope, each continuing from the
    /// previous page's checkpoint (up to <see cref="MaxStreamPagesInARow"/> pages while <c>hasMore</c>). A collection named
    /// with <c>null</c> gets <c>event: hint</c> (its name) instead. A part that fails gets <c>event: problem</c>
    /// (<c>{ "collection", "status", "problem" }</c>) and hints from then on. Each collection's pull is exactly its own
    /// endpoint's (validation, audit, metrics, error codes).
    /// </summary>
    private static async Task PageStreamAsync(HttpContext http, Site site, BsyncEndpointOptions options, IReadOnlyDictionary<string, BatchPull> pulls, IReadOnlyDictionary<string, IBsyncCommitNotifier> notifiers)
    {
        var scope = await AuthorizeAsync(http, site, options, requireJson: true);
        if (scope is null)
        {
            return;
        }

        if (options.ProjectionFor(http.Request.Headers["Bsync-Schema"].ToString()) is not null)
        {
            // C5: a client on an older schema pulls per collection, where its documents are projected.
            http.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        // Each collection's next request (null: hints only), in request order: kept for the stream's lifetime as its compact
        // UTF-8 form, which is passed to the collection's pull as it is.
        var requests = new List<(string Name, JsonElement? Request)>();
        try
        {
            await using var body = new BsyncLimitedReadStream(http.Request.Body, options.MaxRequestBodyBytes);
            using var document = await JsonDocument.ParseAsync(body, cancellationToken: http.RequestAborted);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("collections", out var requested) || requested.ValueKind != JsonValueKind.Object)
            {
                await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "The stream request names no collections.");
                return;
            }

            // A6: names are unique, known and no more than the group maps.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in requested.EnumerateObject())
            {
                if (!seen.Add(entry.Name) || !pulls.ContainsKey(entry.Name) || requests.Count == pulls.Count
                    || entry.Value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Object))
                {
                    await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, $"The stream request names '{entry.Name}' badly.");
                    return;
                }

                // A request above MaxStreamRequestBytes is not kept for the stream: that collection gets hints, and its
                // client pulls it as usual.
                requests.Add((entry.Name, entry.Value.ValueKind == JsonValueKind.Null || System.Runtime.InteropServices.JsonMarshal.GetRawUtf8Value(entry.Value).Length > MaxStreamRequestBytes
                    ? null
                    : entry.Value.Clone()));
            }
        }
        catch (JsonException)
        {
            await ProblemAsync(http, site, StatusCodes.Status400BadRequest, BsyncErrorCodes.InvalidRequest, "The request body is not a valid stream request.");
            return;
        }
        catch (Exception error) when (error is BsyncLimitedReadStream.LimitExceededException or BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge })
        {
            await ProblemAsync(http, site, StatusCodes.Status413PayloadTooLarge, BsyncErrorCodes.PayloadTooLarge, "The request body is too large.");
            return;
        }

        if (await OpenStreamAsync(http, site, options, scope) is not { } caller)
        {
            return;
        }

        // From here on the slot is given back however the stream ends (see HintsAsync).
        var subscriptions = new List<IDisposable>();
        var counted = false;
        var holding = true;
        try
        {
            // P3: a bounded wake-up plus the set of collections due, as the multiplexed hint stream.
            var wake = System.Threading.Channels.Channel.CreateBounded<bool>(
                new System.Threading.Channels.BoundedChannelOptions(1) { FullMode = System.Threading.Channels.BoundedChannelFullMode.DropWrite });
            var due = new HashSet<string>(StringComparer.Ordinal);
            void Signal(string collection)
            {
                lock (due)
                {
                    due.Add(collection);
                }

                wake.Writer.TryWrite(true);
            }

            // C1: a collection's pull request names the subscriptions its replica holds; with sync rules the stream listens for
            // their buckets only. A collection named with null names none, and so does one whose distinct subscriptions do not
            // fit what the stream may still name: at most MaxSubscriptions in all, as a multiplexed hint request (each is
            // authorized again at every wake).
            var context = new BsyncCallContext(http.User, scope);
            List<(string Collection, IReadOnlyCollection<BsyncSubscription>? Named, IReadOnlyCollection<string>? Principals)> listening;
            try
            {
                var budget = BsyncHintSubscriptions.MaxSubscriptions;
                listening = requests
                    .Where(r => notifiers.ContainsKey(r.Name))
                    .Select(r =>
                    {
                        var named = r.Request is { } request ? BsyncHintSubscriptions.FromPullRequest(request, budget) : null;
                        budget -= named?.Count ?? 0;
                        return (Collection: r.Name, Named: (IReadOnlyCollection<BsyncSubscription>?)named);
                    })
                    .ToList()
                    .Select(c => (c.Collection, c.Named, Principals: BsyncHintSubscriptions.Listen(notifiers[c.Collection], context, c.Named, options, site.Logger, c.Collection)))
                    .ToList();
                foreach (var c in listening)
                {
                    subscriptions.Add(BsyncHintHub.For(notifiers[c.Collection]).Subscribe(scope, c.Principals, () => Signal(c.Collection)));
                }
            }
            catch (Exception error) when (!http.RequestAborted.IsCancellationRequested)
            {
                // Before the answer goes out: the client may open the stream again as soon as it sees it.
                options.CloseStream(caller);
                holding = false;
                await StreamSetupFailedAsync(http, site, error);
                return;
            }

            var recheck = new BsyncStreamRecheck(options.TimeProvider);
            site.Count(Ok);
            HintSubscribers.Add(1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
            counted = true;
            using var lifetime = StreamLifetime(http, options);
            http.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            http.Response.StatusCode = StatusCodes.Status200OK;
            http.Response.ContentType = "text/event-stream";
            http.Response.Headers.CacheControl = "no-store";
            foreach (var (name, _) in requests)
            {
                Signal(name);
            }

            var aborted = lifetime.Token;
            var buffer = new System.Buffers.ArrayBufferWriter<byte>();
            while (!aborted.IsCancellationRequested)
            {
                using var keepAlive = CancellationTokenSource.CreateLinkedTokenSource(aborted);
                keepAlive.CancelAfter(options.HintKeepAlive);
                List<string> ready;
                try
                {
                    await wake.Reader.ReadAsync(keepAlive.Token);
                    if (!await recheck.StillListensAsync(() => StillAuthorized(http, options, scope)
                        && listening.TrueForAll(c => BsyncHintSubscriptions.Unchanged(notifiers[c.Collection], context, c.Named, c.Principals)), aborted))
                    {
                        // Revoked since the stream opened (or a subscription's bucket was lost or gained): no page goes out
                        // with credentials the caller no longer has, and the client reconnects with what it holds now.
                        break;
                    }

                    lock (due)
                    {
                        ready = [.. due];
                        due.Clear();
                    }
                }
                catch (OperationCanceledException) when (!aborted.IsCancellationRequested)
                {
                    await http.Response.WriteAsync(": keep-alive\n\n", aborted);
                    await http.Response.Body.FlushAsync(aborted);
                    continue;
                }

                for (var i = 0; i < requests.Count; i++)
                {
                    var (name, request) = requests[i];
                    if (!ready.Contains(name))
                    {
                        continue;
                    }

                    if (request is not { } current)
                    {
                        await http.Response.WriteAsync($"event: hint\ndata: {name}\n\n", aborted);
                        continue;
                    }

                    for (var pages = 0; pages < MaxStreamPagesInARow; pages++)
                    {
                        JsonElement? since = current.TryGetProperty("checkpoint", out var checkpoint) ? checkpoint : null;
                        var part = await pulls[name](context, current, aborted);
                        buffer.ResetWrittenCount();
                        await using (var writer = new Utf8JsonWriter(buffer))
                        {
                            writer.WriteStartObject();
                            writer.WriteString("collection", name);
                            if (part.Status == StatusCodes.Status200OK)
                            {
                                writer.WritePropertyName("since");
                                if (since is { } from)
                                {
                                    from.WriteTo(writer);
                                }
                                else
                                {
                                    writer.WriteNullValue();
                                }

                                writer.WritePropertyName("result");
                            }
                            else
                            {
                                writer.WriteNumber("status", part.Status);
                                writer.WritePropertyName("problem");
                            }

                            part.Write(writer);
                            writer.WriteEndObject();
                        }

                        await http.Response.WriteAsync(part.Status == StatusCodes.Status200OK ? "event: page\ndata: " : "event: problem\ndata: ", aborted);
                        await http.Response.Body.WriteAsync(buffer.WrittenMemory, aborted);
                        await http.Response.WriteAsync("\n\n", aborted);
                        if (part.Status != StatusCodes.Status200OK)
                        {
                            // The client pulls this collection itself and meets the same answer; it gets hints from now on.
                            requests[i] = (name, null);
                            break;
                        }

                        // Continue from the page's checkpoint: read back only the two members the chain needs. The page was
                        // written by this server, its documents as deep as the collection's serializer allows (which may be
                        // more than the reader's default), so no depth limit applies.
                        var reader = new Utf8JsonReader(buffer.WrittenSpan, new JsonReaderOptions { MaxDepth = int.MaxValue });
                        using var page = JsonDocument.ParseValue(ref reader);
                        var result = page.RootElement.GetProperty("result");
                        current = WithCheckpoint(current, result.GetProperty("checkpoint"));
                        requests[i] = (name, current);
                        if (!result.GetProperty("hasMore").GetBoolean())
                        {
                            break;
                        }

                        if (pages == MaxStreamPagesInARow - 1)
                        {
                            // Serve the other collections first; this one goes on at the next wake-up.
                            Signal(name);
                        }
                    }
                }

                await http.Response.Body.FlushAsync(aborted);
            }
        }
        catch (OperationCanceledException)
        {
            // The client disconnected, or the stream reached its lifetime and the client reconnects.
        }
        finally
        {
            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }

            if (holding)
            {
                options.CloseStream(caller);
            }

            if (counted)
            {
                HintSubscribers.Add(-1, new KeyValuePair<string, object?>("bsync.collection", site.Collection));
            }
        }
    }

    /// <summary>
    /// The largest pull request, in bytes of JSON, a page stream keeps for one collection (C2). A larger one is not kept for
    /// the stream's lifetime: that collection gets hints, and its client pulls it with its own requests.
    /// </summary>
    internal const int MaxStreamRequestBytes = 64 * 1024;

    /// <summary>A page stream's next request for a collection: <paramref name="request"/> continued from <paramref name="checkpoint"/>.</summary>
    private static JsonElement WithCheckpoint(JsonElement request, JsonElement checkpoint)
    {
        var buffer = new System.Buffers.ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            var written = false;
            foreach (var member in request.EnumerateObject())
            {
                if (member.NameEquals("checkpoint"))
                {
                    if (written)
                    {
                        continue;
                    }

                    writer.WritePropertyName(member.Name);
                    checkpoint.WriteTo(writer);
                    written = true;
                }
                else
                {
                    member.WriteTo(writer);
                }
            }

            if (!written)
            {
                writer.WritePropertyName("checkpoint");
                checkpoint.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        using var document = JsonDocument.Parse(buffer.WrittenMemory);
        return document.RootElement.Clone();
    }

    /// <summary>One collection's pull within a batch.</summary>
    internal delegate Task<BatchPart> BatchPull(BsyncCallContext context, JsonElement request, CancellationToken cancellationToken);

    /// <summary>One collection's answer within a batch: a status and its body (a pull result or a problem).</summary>
    internal sealed record BatchPart(int Status, Action<Utf8JsonWriter> Write)
    {
        public static BatchPart Problem(Site site, int status, string code, string detail, string? reason = null)
        {
            site.Count(code);
            BsyncServerLog.Refused(site.Logger, status >= 500 ? LogLevel.Warning : LogLevel.Information, site.Collection, site.Endpoint, status, code, reason);
            return new(status, writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("type", "about:blank");
                writer.WriteNumber("status", status);
                writer.WriteString("detail", detail);
                writer.WriteString("code", code);
                if (reason is not null)
                {
                    writer.WriteString("reason", reason);
                }

                writer.WriteEndObject();
            });
        }
    }

    private static int StatusFor(string code) => code switch
    {
        BsyncErrorCodes.ResetRequired => StatusCodes.Status409Conflict,
        BsyncErrorCodes.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        BsyncErrorCodes.RateLimited => StatusCodes.Status429TooManyRequests,
        BsyncErrorCodes.Unauthorized => StatusCodes.Status401Unauthorized,
        BsyncErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        BsyncErrorCodes.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };

    private static Task ProblemAsync(HttpContext http, Site site, int status, string code, string detail, TimeSpan? retryAfter = null, string? reason = null)
    {
        site.Count(code);
        BsyncServerLog.Refused(site.Logger, status >= 500 ? LogLevel.Warning : LogLevel.Information, site.Collection, site.Endpoint, status, code, reason);
        if (retryAfter is { } delay)
        {
            http.Response.Headers.RetryAfter = ((int)Math.Ceiling(delay.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        http.Response.Headers.CacheControl = "no-store";
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (reason is not null)
        {
            extensions["reason"] = reason;
        }

        return Results.Problem(detail: detail, statusCode: status, extensions: extensions)
            .ExecuteAsync(http);
    }
}
