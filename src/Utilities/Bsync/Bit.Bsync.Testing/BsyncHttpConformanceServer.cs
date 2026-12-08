
namespace Bit.Bsync;

/// <summary>
/// A running HTTP server that exposes an authority under test at <see cref="BsyncHttpAuthorityDriver.Collection"/> with
/// schema <see cref="BsyncHttpAuthorityDriver.SchemaId"/> and <see cref="BsyncHttpAuthorityDriver.Json"/>. The host decides how a
/// caller is authenticated; its scope resolver must map each caller to <see cref="BsyncCallContext.Scope"/>.
/// </summary>
public abstract class BsyncHttpConformanceServer : IAsyncDisposable
{
    /// <summary>
    /// An <see cref="HttpClient"/> (with <see cref="HttpClient.BaseAddress"/> set) whose requests the server
    /// authenticates as <paramref name="caller"/>.
    /// </summary>
    public abstract HttpClient CreateClient(BsyncCallContext caller);

    /// <summary>Stops the server.</summary>
    public abstract ValueTask DisposeAsync();
}
