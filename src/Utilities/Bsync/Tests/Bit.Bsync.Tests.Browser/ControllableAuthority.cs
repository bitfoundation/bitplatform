using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>An authority whose backing in-memory server can be replaced (restore) and whose pushes can be delayed.</summary>
public sealed class ControllableAuthority : IBsyncAuthority<BsyncConformanceDocument>
{
    public ControllableAuthority() => Reset();

    public BsyncInMemorySyncServer<BsyncConformanceDocument> Server { get; private set; } = null!;

    public TimeSpan PushDelay { get; set; }

    public BsyncAuthorityLimits Limits => Server.Limits;

    public static BsyncInMemorySyncServerOptions<BsyncConformanceDocument> Options(BsyncInMemorySyncServerBackup<BsyncConformanceDocument>? restoreFrom = null, long versionFloor = 0) => new()
    {
        Cloner = BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
        Fingerprint = BsyncDocumentCloner.JsonFingerprint(BsyncConformanceJsonContext.Default.BsyncConformanceDocument),
        RestoreFrom = restoreFrom,
        VersionFloor = versionFloor,
    };

    public void Reset() => Server = new BsyncInMemorySyncServer<BsyncConformanceDocument>(Options());

    public void Restore(BsyncInMemorySyncServerBackup<BsyncConformanceDocument> backup) =>
        Server = new BsyncInMemorySyncServer<BsyncConformanceDocument>(Options(backup, Server.HighestVersion));

    public Task<BsyncPullResult<BsyncConformanceDocument>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
        Server.PullAsync(context, request, cancellationToken);

    public async Task<BsyncPushResult<BsyncConformanceDocument>> PushAsync(BsyncCallContext context, BsyncPushRequest<BsyncConformanceDocument> request, CancellationToken cancellationToken = default)
    {
        if (PushDelay > TimeSpan.Zero)
        {
            await Task.Delay(PushDelay, cancellationToken);
        }

        return await Server.PushAsync(context, request, cancellationToken);
    }
}
