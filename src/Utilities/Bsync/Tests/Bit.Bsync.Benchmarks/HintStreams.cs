using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Bit.Bsync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

/// <summary>
/// P3: "hints &lt;streams&gt;" opens that many Server-Sent Events hint streams against a Kestrel host on loopback (one
/// principal each, one tenant scope, read membership), then measures how long the streams take to open, how long one
/// commit takes to reach the one principal it concerns (and that nobody else wakes), how long a commit to everyone takes
/// to reach every stream, and the server's working set. Client and server share the process.
/// </summary>
public static class HintStreams
{
    public static async Task RunAsync(int count)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Listen(IPAddress.Loopback, 0);
            kestrel.Limits.MaxConcurrentConnections = null;
            kestrel.Limits.MaxConcurrentUpgradedConnections = null;
        });
        var app = builder.Build();
        app.Use((http, next) =>
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, http.Request.Headers["X-Principal"].ToString())], "bench"));
            return next(http);
        });
        var server = new BsyncInMemorySyncServer<BenchDocument>(new BsyncInMemorySyncServerOptions<BenchDocument>
        {
            Cloner = Workload.Clone,
            Fingerprint = BsyncDocumentCloner.JsonFingerprint(BenchJson.Default.BenchDocument),
            Readers = document => document.Title.Split(',', StringSplitOptions.RemoveEmptyEntries),
            PrincipalKey = caller => caller.Principal.Identity?.Name,
        });
        app.MapBitBsyncCollection("bench", server, BsyncJsonTypes<BenchDocument>.From(HintJson.Default), new BsyncEndpointOptions
        {
            SupportedSchemas = new HashSet<string>(["bench-v1"], StringComparer.Ordinal),
            ResolveScope = _ => "tenant",
            AllowAnonymous = true,
        });
        await app.StartAsync();
        var address = app.Urls.First();

        using var handler = new SocketsHttpHandler { MaxConnectionsPerServer = int.MaxValue, PooledConnectionLifetime = Timeout.InfiniteTimeSpan };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(address), Timeout = Timeout.InfiniteTimeSpan };
        var heard = new int[count];
        var opened = new TaskCompletionSource[count];
        var woken = new TaskCompletionSource[count];
        using var stop = new CancellationTokenSource();

        // Clients connect at most 256 at a time, as reconnecting browsers spread over a few seconds would; a burst of
        // 10,000 simultaneous connects overflows the loopback listen backlog.
        using var connecting = new SemaphoreSlim(256);
        var timer = Stopwatch.StartNew();
        var streams = new List<Task>(count);
        for (var i = 0; i < count; i++)
        {
            opened[i] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            woken[i] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await connecting.WaitAsync();
            var index = i;
            _ = opened[i].Task.ContinueWith(_ => connecting.Release(), TaskScheduler.Default);
            streams.Add(Task.Run(() => ListenAsync(client, index, heard, opened[index], () => woken, stop.Token)));
        }

        await Task.WhenAll(opened.Select(o => o.Task)).WaitAsync(TimeSpan.FromMinutes(5));
        var openTime = timer.Elapsed;

        // One commit that concerns one principal.
        var clock = new BsyncHybridLogicalClock("bench");
        Array.Clear(heard);
        timer.Restart();
        await server.PushAsync(Caller("user-7"), new BsyncPushRequest<BenchDocument>([Operation("one", "user-7", clock)]));
        await woken[7].Task.WaitAsync(TimeSpan.FromMinutes(1));
        var oneTime = timer.Elapsed;
        await Task.Delay(500);
        var others = heard.Sum() - heard[7];

        // One commit that concerns everyone (a publisher write: principals unknown).
        for (var i = 0; i < count; i++)
        {
            woken[i] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        timer.Restart();
        await server.UpsertAsync("tenant", new BenchDocument { Id = "all", Title = "user-0", UpdatedAt = clock.Now() });
        await Task.WhenAll(woken.Select(w => w.Task)).WaitAsync(TimeSpan.FromMinutes(5));
        var allTime = timer.Elapsed;

        var process = Process.GetCurrentProcess();
        process.Refresh();
        Console.WriteLine(
            $"streams={count} open={openTime.TotalSeconds:0.00}s oneCommitToItsReader={oneTime.TotalMilliseconds:0.0}ms otherStreamsWoken={others} " +
            $"commitToAll={allTime.TotalMilliseconds:0}ms workingSet={process.WorkingSet64 / 1048576.0:0}MiB (client and server in one process)");

        stop.Cancel();
        await app.StopAsync();
        try
        {
            await Task.WhenAll(streams).WaitAsync(TimeSpan.FromSeconds(30));
        }
        catch (Exception error) when (error is OperationCanceledException or HttpRequestException or IOException or TimeoutException)
        {
        }
    }

    private static BsyncCallContext Caller(string name) =>
        new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "bench")), "tenant");

    private static BsyncPushOperation<BenchDocument> Operation(string id, string readers, BsyncHybridLogicalClock clock) =>
        new(Guid.NewGuid().ToString("N"), id, null, new BenchDocument { Id = id, Title = readers, UpdatedAt = clock.Now() });

    private static async Task ListenAsync(HttpClient client, int index, int[] heard, TaskCompletionSource opened, Func<TaskCompletionSource[]> woken, CancellationToken stopping)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "sync/collections/bench/hints");
            request.Headers.Add("Bsync-Protocol", "1");
            request.Headers.Add("Bsync-Schema", "bench-v1");
            request.Headers.Add("X-Principal", $"user-{index}");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stopping);
            response.EnsureSuccessStatusCode();
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(stopping));
            var first = true;
            while (await reader.ReadLineAsync(stopping) is { } line)
            {
                if (!line.StartsWith("event: resync", StringComparison.Ordinal))
                {
                    continue;
                }

                if (first)
                {
                    first = false;
                    opened.TrySetResult();
                    continue;
                }

                Interlocked.Increment(ref heard[index]);
                woken()[index].TrySetResult();
            }
        }
        catch (Exception error) when (error is OperationCanceledException or HttpRequestException or IOException)
        {
            if (!stopping.IsCancellationRequested)
            {
                Console.Error.WriteLine($"stream {index}: {error.Message}");
            }

            opened.TrySetException(error);
        }
    }
}

[JsonSerializable(typeof(BenchDocument))]
[JsonSerializable(typeof(BsyncPullRequest))]
[JsonSerializable(typeof(BsyncPullResult<BenchDocument>))]
[JsonSerializable(typeof(BsyncPushRequest<BenchDocument>))]
[JsonSerializable(typeof(BsyncPushResult<BenchDocument>))]
public sealed partial class HintJson : JsonSerializerContext;
