using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Conformance;

/// <summary>
/// Runs the public <see cref="BsyncAuthorityConformance"/> cases (package <c>Bit.Bsync.Testing</c>) against a driver. An authority is
/// not supported until every case passes. Multi-instance, restart and commit-ordering drills are added per provider.
/// </summary>
public abstract class AuthorityConformanceTests
{
    public static TestRows<string> CaseNames() => CaseNamesFor(BsyncAuthorityCapabilities.All);

    /// <summary>The cases a driver with <paramref name="capabilities"/> runs.</summary>
    protected static TestRows<string> CaseNamesFor(BsyncAuthorityCapabilities capabilities)
    {
        var data = new TestRows<string>();
        foreach (var conformanceCase in BsyncAuthorityConformance.CasesFor(capabilities))
        {
            data.Add(conformanceCase.Name);
        }

        return data;
    }

    /// <summary>The driver under test.</summary>
    protected abstract IBsyncAuthorityConformanceDriver Driver { get; }

    /// <summary>Runs one case. Each provider class declares the theory over the cases its driver supports.</summary>
    protected Task RunAsync(string name)
    {
        var conformanceCase = BsyncAuthorityConformance.Cases.Single(c => c.Name == name);
        Assert.IsTrue(
            (conformanceCase.Requires & ~Driver.Capabilities) == 0,
            $"The driver does not declare {conformanceCase.Requires & ~Driver.Capabilities}.");
        return conformanceCase.RunAsync(Driver);
    }
}
