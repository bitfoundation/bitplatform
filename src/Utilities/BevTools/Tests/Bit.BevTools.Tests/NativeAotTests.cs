namespace Bit.BevTools.Tests;

/// <summary>
/// The Native AOT paths, run on the JIT by setting <see cref="BevToolsNativeAot.IsRunning"/>. What is cached per type
/// from it keeps the answer it got first, so the types read here are read by no other test.
/// </summary>
[TestClass]
public class NativeAotTests
{
    private sealed record AotMemo(string Title);

    private sealed record AotGrant(string User, string Handle);

    // Not a record: under Native AOT nothing tells it apart from one, so its sensitive parameter redacts the property.
    private sealed class AotLock([BevToolsSensitive] string Code)
    {
        public string Code { get; } = "#" + Code.Length;
    }

    private static BevToolsObjectInspector Create()
    {
        var options = new BevToolsOptions();
        return new BevToolsObjectInspector(options, new BevToolsRedactor(options.SensitiveNamePatterns));
    }

    private static T UnderNativeAot<T>(Func<T> read)
    {
        var running = BevToolsNativeAot.IsRunning;
        BevToolsNativeAot.IsRunning = true;
        try
        {
            return read();
        }
        finally
        {
            BevToolsNativeAot.IsRunning = running;
        }
    }

    /// <summary>
    /// Native AOT may show some members of an application type only (one the app reads by name), so a sensitive one its
    /// ToString prints can be missing from what the inspector checks: the type is shown by its name, its members still
    /// one by one.
    /// </summary>
    [TestMethod]
    public void An_application_types_ToString_is_not_shown_even_when_members_of_it_are()
    {
        var memo = new AotMemo("visible-title");

        StringAssert.Contains(Create().Describe("memo", memo).Display, "visible-title", "on the JIT, a clean record shows its ToString");
        var display = UnderNativeAot(() => Create().Describe("memo", memo).Display);

        Assert.IsFalse(display.Contains("visible-title", StringComparison.Ordinal), display);
        Assert.AreEqual("\"visible-title\"", UnderNativeAot(() => Create().Children(memo, "")).Single(c => c.Name == nameof(AotMemo.Title)).Display);
    }

    [TestMethod]
    public void A_framework_type_holding_an_application_type_is_the_applications()
    {
        var pair = new KeyValuePair<string, AotGrant>("grant", new AotGrant("ada", "opaque-handle"));

        var display = UnderNativeAot(() => Create().Describe("pair", pair).Display);

        Assert.IsFalse(display.Contains("opaque-handle", StringComparison.Ordinal), display);
    }

    [TestMethod]
    public void A_framework_types_ToString_is_still_shown()
    {
        // Not a scalar the inspector formats itself (a Version, a Uri): its ToString is the one that is checked.
        Assert.AreEqual("[count, 3]", UnderNativeAot(() => Create().Describe("pair", new KeyValuePair<string, int>("count", 3)).Display));
    }

    [TestMethod]
    public void A_package_named_after_Microsoft_or_System_is_not_the_framework()
    {
        Assert.IsTrue(BevToolsObjectInspector.IsFrameworkAssembly("System.Private.CoreLib"));
        Assert.IsTrue(BevToolsObjectInspector.IsFrameworkAssembly("Microsoft.AspNetCore.Components"));
        Assert.IsTrue(BevToolsObjectInspector.IsFrameworkAssembly("Microsoft.Extensions.Logging.Abstractions"));
        Assert.IsTrue(BevToolsObjectInspector.IsFrameworkAssembly("Microsoft.JSInterop"));
        Assert.IsFalse(BevToolsObjectInspector.IsFrameworkAssembly("Microsoft.Identity.Client"));
        Assert.IsFalse(BevToolsObjectInspector.IsFrameworkAssembly("Microsoft.Graph"));
        Assert.IsFalse(BevToolsObjectInspector.IsFrameworkAssembly("System.IdentityModel.Tokens.Jwt"));
    }

    [TestMethod]
    public void A_sensitive_constructor_parameter_of_any_type_redacts_the_property_of_its_name()
    {
        var children = UnderNativeAot(() => Create().Children(new AotLock("opaque-code"), ""));

        Assert.AreEqual(BevToolsNodeKind.Redacted, children.Single(c => c.Name == nameof(AotLock.Code)).Kind);
    }

    [TestMethod]
    public void The_stack_is_not_read_for_the_method_that_called()
    {
        var site = UnderNativeAot(() => BevToolsCallSites.Find(0));

        Assert.IsNull(site.Component);
        Assert.AreEqual(BevToolsCallSites.NativeAot, site.Missing);
    }
}
