using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Map;

[TestClass]
public class BitMapScriptTests
{
    [TestMethod]
    public void TheScriptSuiteShouldPassAgainstTheCompiledModules()
        => NodeScriptTests.Run("Bit.BlazorUI.Extras", "Components", "Extras", "Map", "Scripts");
}
