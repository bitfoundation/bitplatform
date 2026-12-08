namespace Bit.Bsync;

/// <summary>
/// Creates authorities for <see cref="BsyncAuthorityConformance"/>. Implement it once per authority (and per way of
/// reaching it, see <see cref="BsyncHttpAuthorityDriver"/>); <see cref="BsyncInMemoryAuthorityDriver"/> is the reference.
/// </summary>
public interface IBsyncAuthorityConformanceDriver
{
    /// <summary>The optional behaviour this driver can exercise.</summary>
    BsyncAuthorityCapabilities Capabilities { get; }

    /// <summary>Creates a new, empty authority configured as <paramref name="options"/> says. Each call returns an independent authority.</summary>
    Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default);
}
