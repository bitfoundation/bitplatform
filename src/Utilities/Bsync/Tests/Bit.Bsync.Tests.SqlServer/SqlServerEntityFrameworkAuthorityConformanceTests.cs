using Bit.Bsync.Tests.Conformance;
using Bit.Bsync.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>
/// O1: the public authority conformance suite against the EF Core authority on the SQL Server EF provider (one database per
/// class, its Bsync tables created from the model, one collection per authority).
/// </summary>
[TestClass]
public sealed class SqlServerEntityFrameworkAuthorityConformanceTests : AuthorityConformanceTests
{
    private static SqlServerFixture _fixture = null!;

    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new EntityFrameworkAuthorityDriver(_ =>
        Task.FromResult<(Func<BsyncTablesDb>, Action?)>((() => new BsyncTablesDb(Options()), null)));

    [ClassInitialize]
    public static async Task CreateDatabaseAsync(TestContext context)
    {
        _fixture = new();
        await _fixture.InitializeAsync();
        await using var db = new BsyncTablesDb(Options());
        await db.Database.EnsureCreatedAsync();
    }

    [ClassCleanup]
    public static Task DropDatabaseAsync() => _fixture.DisposeAsync();

    public static TestRows<string> SupportedCaseNames() => CaseNamesFor(EntityFrameworkAuthorityDriver.Supported);

    [TestMethod]
    [DynamicData(nameof(SupportedCaseNames))]
    public Task Conformance(string name) => RunAsync(name);

    private static DbContextOptions<BsyncTablesDb> Options() =>
        new DbContextOptionsBuilder<BsyncTablesDb>().UseSqlServer(_fixture.Database.ConnectionString).Options;
}
