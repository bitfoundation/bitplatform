using System.Text.Encodings.Web;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bit.Bsync.Tests.Http;

/// <summary>An authority that always delegates to the server an <see cref="InMemorySyncServerRef"/> currently holds (so restores are visible over HTTP).</summary>
public sealed class RefAuthority(InMemorySyncServerRef server) : IBsyncAuthority<Note>
{
    public BsyncAuthorityLimits Limits => server.Server.Limits;

    public Task<BsyncPullResult<Note>> PullAsync(BsyncCallContext context, BsyncPullRequest request, CancellationToken cancellationToken = default) =>
        server.Server.PullAsync(context, request, cancellationToken);

    public Task<BsyncPushResult<Note>> PushAsync(BsyncCallContext context, BsyncPushRequest<Note> request, CancellationToken cancellationToken = default) =>
        server.Server.PushAsync(context, request, cancellationToken);
}
