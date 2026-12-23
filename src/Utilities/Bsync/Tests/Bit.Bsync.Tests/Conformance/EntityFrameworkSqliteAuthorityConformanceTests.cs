using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

/// <summary>O1: the public authority conformance suite against the EF Core authority on SQLite (one database file per authority).</summary>
[TestClass]
public sealed class EntityFrameworkSqliteAuthorityConformanceTests : AuthorityConformanceTests
{
    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new EntityFrameworkAuthorityDriver(async _ =>
    {
        var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync(wal: true);
        return (file.Create, file.Dispose);
    });

    public static TestRows<string> SupportedCaseNames() => CaseNamesFor(EntityFrameworkAuthorityDriver.Supported);

    [TestMethod]
    [DynamicData(nameof(SupportedCaseNames))]
    public Task Conformance(string name) => RunAsync(name);
}
