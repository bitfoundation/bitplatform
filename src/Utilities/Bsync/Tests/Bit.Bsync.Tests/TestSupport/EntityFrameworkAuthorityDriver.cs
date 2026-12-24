namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// The conformance driver of the EF Core authority (O1) on any provider: <paramref name="database"/> returns the context
/// factory of a database whose Bsync tables exist, and what to do when the authority is disposed. Every authority gets its
/// own collection.
/// </summary>
public sealed class EntityFrameworkAuthorityDriver(Func<CancellationToken, Task<(Func<BsyncTablesDb> CreateContext, Action? Cleanup)>> database) : IBsyncAuthorityConformanceDriver
{
    /// <summary>Every capability: the EF Core authority passes the whole suite.</summary>
    public const BsyncAuthorityCapabilities Supported = BsyncAuthorityCapabilities.All;

    public BsyncAuthorityCapabilities Capabilities => Supported;

    public async Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var (createContext, cleanup) = await database(cancellationToken);
        try
        {
            var authority = await BsyncEntityFrameworkSyncAuthority<BsyncConformanceDocument, BsyncTablesDb>.CreateAsync(
                new BsyncEntityFrameworkSyncAuthorityOptions<BsyncConformanceDocument, BsyncTablesDb>
                {
                    CreateContext = createContext,
                    DocumentType = BsyncConformanceJsonContext.Default.BsyncConformanceDocument,
                    Collection = $"c{Guid.NewGuid():N}",
                    PhysicalClock = options.Clock,
                    MaxClockSkew = options.MaxClockSkew,
                    Validator = options.Validator,
                    CanRead = options.CanRead,
                    ScopeFingerprint = options.ScopeFingerprint,
                    Readers = options.Readers,
                    PrincipalKey = options.PrincipalKey,
                    Rules = options.Rules,
                    CanChangeReaders = options.CanChangeReaders,
                    WriteHandler = options.WriteHandler,
                    MaxDocumentBytes = options.MaxDocumentBytes ?? 4 * 1024 * 1024,
                    MaxPageBytes = options.MaxPageBytes ?? 16 * 1024 * 1024,
                },
                cancellationToken);
            return new UnderTest(authority, cleanup);
        }
        catch
        {
            cleanup?.Invoke();
            throw;
        }
    }

    private sealed class UnderTest(BsyncEntityFrameworkSyncAuthority<BsyncConformanceDocument, BsyncTablesDb> authority, Action? cleanup) : BsyncAuthorityUnderTest
    {
        public override IBsyncAuthority<BsyncConformanceDocument> Authority => authority;

        public override Task PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            authority.PurgeTombstonesAsync(scope, throughVersion, cancellationToken);

        public override Task PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            authority.PurgeReceiptsAsync(scope, throughVersion, cancellationToken);

        public override Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default) =>
            authority.BeginNewEpochAsync(versionFloor, cancellationToken);

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            cleanup?.Invoke();
        }
    }
}
