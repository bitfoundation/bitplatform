using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>Stops the browsers and the host that the browser test classes share, after the whole run.</summary>
[TestClass]
public sealed class BrowserAssembly
{
    [AssemblyCleanup]
    public static Task StopBrowsersAsync() => BrowserFixture.StopAsync();
}
