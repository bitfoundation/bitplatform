using Bit.Bsync.Tests.Conformance;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.PostgreSql;

/// <summary>The public authority conformance suite against PostgreSQL (one collection per authority, one database per class).</summary>
[TestClass]
public sealed class PostgreSqlAuthorityConformanceTests : AuthorityConformanceTests
{
    private static PostgresFixture _fixture = null!;

    private const BsyncAuthorityCapabilities Supported = BsyncAuthorityCapabilities.All;

    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new PostgreSqlDriver(_fixture);

    [ClassInitialize]
    public static async Task CreateDatabaseAsync(TestContext context)
    {
        _fixture = new();
        await _fixture.InitializeAsync();
    }

    [ClassCleanup]
    public static Task DropDatabaseAsync() => _fixture.DisposeAsync();

    public static TestRows<string> SupportedCaseNames() => CaseNamesFor(Supported);

    [TestMethod]
    [DynamicData(nameof(SupportedCaseNames))]
    public Task Conformance(string name) => RunAsync(name);

    private sealed class PostgreSqlDriver(PostgresFixture fixture) : IBsyncAuthorityConformanceDriver
    {
        public BsyncAuthorityCapabilities Capabilities => Supported;

        public async Task<BsyncAuthorityUnderTest> CreateAsync(BsyncAuthorityConformanceOptions options, CancellationToken cancellationToken = default) =>
            new PostgreSqlUnderTest(await BsyncPostgreSqlSyncAuthority<BsyncConformanceDocument>.CreateAsync(
                new BsyncPostgreSqlSyncAuthorityOptions<BsyncConformanceDocument>
                {
                    DataSource = fixture.Database.DataSource,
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

    private sealed class PostgreSqlUnderTest(BsyncPostgreSqlSyncAuthority<BsyncConformanceDocument> authority) : BsyncAuthorityUnderTest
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
