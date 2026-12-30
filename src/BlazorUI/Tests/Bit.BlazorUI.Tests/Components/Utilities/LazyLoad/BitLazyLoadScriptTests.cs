using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Utilities.LazyLoad;

[TestClass]
public class BitLazyLoadScriptTests
{
    [TestMethod]
    public void TheScriptSuiteShouldPassAgainstTheCompiledModules()
        => NodeScriptTests.Run("Bit.BlazorUI", "Components", "Utilities", "LazyLoad", "Scripts");
}
