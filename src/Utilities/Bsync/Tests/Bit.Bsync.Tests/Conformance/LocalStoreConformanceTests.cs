using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

/// <summary>
/// Runs the shared <see cref="BsyncLocalStoreConformance"/> cases (also run in browsers for IndexedDB) against a
/// provider. A provider is not supported until every case passes.
/// </summary>
public abstract class LocalStoreConformanceTests
{
    public static TestRows<string> CaseNames()
    {
        var data = new TestRows<string>();
        foreach (var conformanceCase in BsyncLocalStoreConformance.Cases)
        {
            data.Add(conformanceCase.Name);
        }

        return data;
    }

    public static TestRows<string> IndexCaseNames()
    {
        var data = new TestRows<string>();
        foreach (var conformanceCase in BsyncLocalStoreIndexConformance.Cases)
        {
            data.Add(conformanceCase.Name);
        }

        return data;
    }

    /// <summary>Creates an empty store.</summary>
    protected abstract Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateStoreAsync();

    /// <summary>Creates an empty store that maintains <see cref="BsyncLocalStoreIndexConformance.Indexes"/>.</summary>
    protected abstract Task<IBsyncLocalStore<BsyncConformanceDocument>> CreateIndexedStoreAsync();

    [TestMethod]
    [DynamicData(nameof(CaseNames))]
    public Task Conformance(string name) =>
        BsyncLocalStoreConformance.Cases.Single(c => c.Name == name).RunAsync(CreateStoreAsync);

    [TestMethod]
    [DynamicData(nameof(IndexCaseNames))]
    public Task IndexConformance(string name) =>
        BsyncLocalStoreIndexConformance.Cases.Single(c => c.Name == name).RunAsync(CreateIndexedStoreAsync);
}
