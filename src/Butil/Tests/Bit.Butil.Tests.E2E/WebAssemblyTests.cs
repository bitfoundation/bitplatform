using Bit.Butil.Tests.E2E.Infrastructure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Butil.Tests.E2E;

/// <summary>The WebAssembly feature checks, from C# and from a script that runs before Blazor.</summary>
[TestClass]
public class WebAssemblyTests : ButilPageTest
{
    [TestMethod]
    public async Task Features_The_Browser_Has_Are_Reported_The_Same_One_By_One_And_Together()
    {
        await ClickAndExpectAsync("wasm-features", "wasm:features:");
        var parts = (await CurrentStatusAsync())["wasm:features:".Length..].Split('/');

        Assert.AreEqual("True", parts[0], "IsFeatureSupported and GetSupportedFeatures disagree.");

        // What the .NET runtime needs, which a current Chromium has.
        var features = parts[1].Split(',');
        CollectionAssert.Contains(features, "Simd");
        CollectionAssert.Contains(features, "Exnref");

        // The engine has threads either way; the page can only use them when it gets a SharedArrayBuffer.
        var hasSharedMemory = await Page.EvaluateAsync<bool>("typeof SharedArrayBuffer === 'function'");
        Assert.AreEqual(hasSharedMemory, features.Contains("Threads"));
    }

    [TestMethod]
    public async Task Every_Feature_Has_A_Check_In_The_Script()
    {
        // An engine that has everything, so a feature missing from the answer is one whose name the script doesn't know.
        await Page.EvaluateAsync("() => { WebAssembly.validate = () => true; window.SharedArrayBuffer ??= function () { }; }");

        await ClickAndExpectAsync("wasm-features", "wasm:features:");

        var parts = (await CurrentStatusAsync())["wasm:features:".Length..].Split('/');

        Assert.AreEqual("True", parts[0], "IsFeatureSupported and GetSupportedFeatures disagree.");
        Assert.AreEqual("", parts[2], "The script has no check for these.");
    }

    [TestMethod]
    public async Task Validate_Tells_A_Valid_Module_From_A_Broken_One()
    {
        await ClickAndExpectAsync("wasm-validate", "wasm:validate:");

        Assert.AreEqual("wasm:validate:True/True/False/False", await CurrentStatusAsync());
    }

    [TestMethod]
    public async Task Everything_Is_Unsupported_Without_WebAssembly()
    {
        // Not the whole object: the runtime of a WebAssembly host still uses the rest of it.
        await Page.EvaluateAsync("() => { WebAssembly.validate = undefined; }");

        await ClickAndExpectAsync("wasm-validate", "wasm:validate:");
        Assert.AreEqual("wasm:validate:False/False/False/False", await CurrentStatusAsync());

        await ClickAndExpectAsync("wasm-features", "wasm:features:");
        StringAssert.StartsWith(await CurrentStatusAsync(), "wasm:features:True//");
    }

    [TestMethod]
    public async Task The_Checks_Are_Synchronous_From_A_Script_And_Refuse_Unknown_Names()
    {
        // === rather than truthiness: a promise would be truthy as well.
        var answers = await Page.EvaluateAsync<bool[]>("""
            () => {
                const wasm = BitButil.webAssembly;
                return [
                    wasm.isSupported() === true,
                    wasm.isFeatureSupported('exnref') === true,
                    wasm.getSupportedFeatures().includes('exnref'),
                    wasm.isFeatureSupported('Exnref') === false,
                    wasm.isFeatureSupported('constructor') === false,
                    wasm.isFeatureSupported() === false
                ];
            }
            """);

        CollectionAssert.AreEqual(Enumerable.Repeat(true, 6).ToArray(), answers);
    }
}
