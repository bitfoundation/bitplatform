using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>The public authority conformance suite against SQL Server (one collection per authority, one database per class).</summary>
[TestClass]
public sealed class SqlServerAuthorityConformanceTests : AuthorityConformanceTests
{
    private static SqlServerFixture _fixture = null!;

    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new SqlServerDriver(_fixture);

    [ClassInitialize]
    public static async Task CreateDatabaseAsync(TestContext context)
    {
        _fixture = new();
        await _fixture.InitializeAsync();
    }

    [ClassCleanup]
    public static Task DropDatabaseAsync() => _fixture.DisposeAsync();

    [TestMethod]
    [DynamicData(nameof(CaseNames))]
    public Task Conformance(string name) => RunAsync(name);

    private sealed class SqlServerDriver(SqlServerFixture fixture) : IBsyncAuthorityConformanceDriver
    {
        public BsyncAuthorityCapabilities Capabilities => BsyncAuthorityCapabilities.All;

        public async Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default) =>
            new SqlServerUnderTest(await BsyncSqlServerSyncAuthority<BsyncConformanceDocument>.CreateAsync(
                new BsyncSqlServerSyncAuthorityOptions<BsyncConformanceDocument>
                {
                    ConnectionString = fixture.Database.ConnectionString,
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
                cancellationToken));
    }

    private sealed class SqlServerUnderTest(BsyncSqlServerSyncAuthority<BsyncConformanceDocument> authority) : BsyncAuthorityUnderTest
    {
        public override IBsyncAuthority<BsyncConformanceDocument> Authority => authority;

        public override Task PurgeTombstonesAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            authority.PurgeTombstonesAsync(scope, throughVersion, cancellationToken);

        public override Task PurgeReceiptsAsync(string scope, long throughVersion, CancellationToken cancellationToken = default) =>
            authority.PurgeReceiptsAsync(scope, throughVersion, cancellationToken);

        public override Task BeginNewEpochAsync(long versionFloor, CancellationToken cancellationToken = default) =>
            authority.BeginNewEpochAsync(versionFloor, cancellationToken);
    }
}
