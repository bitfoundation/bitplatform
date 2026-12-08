using System.Reflection;
using Bit.Bsync.Tests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.PackageConsumer.Tests;

/// <summary>The conformance suites as an out-of-repository provider would run them: only the Bsync package (namespace Bit.Bsync.Testing).</summary>
[TestClass]
public sealed class PackagedConformanceTests
{
    public static TestRows<string> AuthorityCases()
    {
        var data = new TestRows<string>();
        foreach (var conformanceCase in BsyncAuthorityConformance.Cases)
        {
            data.Add(conformanceCase.Name);
        }

        return data;
    }

    public static TestRows<string> StoreCases()
    {
        var data = new TestRows<string>();
        foreach (var conformanceCase in BsyncLocalStoreConformance.Cases)
        {
            data.Add(conformanceCase.Name);
        }

        return data;
    }

    [TestMethod]
    [DynamicData(nameof(AuthorityCases))]
    public Task InMemoryAuthority(string name) =>
        BsyncAuthorityConformance.Cases.Single(c => c.Name == name).RunAsync(new BsyncInMemoryAuthorityDriver());

    [TestMethod]
    [DynamicData(nameof(StoreCases))]
    public Task InMemoryStore(string name) =>
        BsyncLocalStoreConformance.Cases.Single(c => c.Name == name).RunAsync(() =>
            Task.FromResult<IBsyncLocalStore<BsyncConformanceDocument>>(new BsyncInMemoryLocalStore<BsyncConformanceDocument>(BsyncDocumentCloner.Json(BsyncConformanceJsonContext.Default.BsyncConformanceDocument))));

    [TestMethod]
    public void ReferencesTheRequestedPackageVersion()
    {
        var expected = typeof(PackagedConformanceTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(a => a.Key == "BsyncPackageVersion").Value;
        var actual = typeof(BsyncAuthorityConformance).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        // bitplatform stamps assemblies with ReleaseVersion's numeric form ("11.1.0-pre-01" becomes "11.1.0.01").
        var numeric = expected.Replace("-pre-", ".", StringComparison.Ordinal);
        Assert.IsTrue(
            (actual + "+").StartsWith($"{expected}+", StringComparison.Ordinal) || (actual + "+").StartsWith($"{numeric}+", StringComparison.Ordinal),
            $"The packaged assembly is {actual}, not {expected}.");
    }
}
