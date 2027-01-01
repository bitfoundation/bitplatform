using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.Chart;

[TestClass]
public class BitChartScriptTests
{
    [TestMethod]
    public void TheScriptSuiteShouldPassAgainstTheCompiledModules()
        => NodeScriptTests.Run("Bit.BlazorUI.Extras.Chart", "Components", "Extras", "Chart", "Scripts");
}
