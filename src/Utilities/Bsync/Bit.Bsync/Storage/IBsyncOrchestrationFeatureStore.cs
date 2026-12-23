namespace Bit.Bsync;

/// <summary>
/// Optional provider barrier for feature formats older binaries cannot safely use. Before the first upgrade the host
/// must close older processes/tabs under exclusive account ownership. Upgrading prevents subsequent old opens; it
/// cannot revoke already-open legacy providers. The barrier is permanent unless an explicit offline downgrade exists.
/// </summary>
public interface IBsyncOrchestrationFeatureStore : IBsyncOrchestrationStore
{
    /// <summary>Durably requires feature version 2 for protected payloads/chunked encryption or 3 for package-set references; refuses unsupported versions without mutation.</summary>
    Task RequireFeatureVersionAsync(int version, CancellationToken cancellationToken = default);
}
