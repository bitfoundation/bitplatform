using Bit.Bsync.Tests.TestSupport;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

/// <summary>
/// O1 I07: the public authority conformance suite against the EF Core authority on SQLite tables whose text columns
/// compare case-insensitively (<c>NOCASE</c>), as SQL Server's default collation does, so the ordinal key columns are held
/// to it in every run (not only in the SQL Server and PostgreSQL suites).
/// </summary>
[TestClass]
public sealed class EntityFrameworkSqliteNocaseAuthorityConformanceTests : AuthorityConformanceTests
{
    protected override IBsyncAuthorityConformanceDriver Driver { get; } = new EntityFrameworkAuthorityDriver(async _ =>
    {
        var file = new EntityFrameworkSqliteFile();
        await file.CreateTablesAsync(wal: true, nocase: true);
        return (file.Create, file.Dispose);
    });

    public static TestRows<string> SupportedCaseNames() => CaseNamesFor(EntityFrameworkAuthorityDriver.Supported);

    [TestMethod]
    [DynamicData(nameof(SupportedCaseNames))]
    public Task Conformance(string name) => RunAsync(name);
}
