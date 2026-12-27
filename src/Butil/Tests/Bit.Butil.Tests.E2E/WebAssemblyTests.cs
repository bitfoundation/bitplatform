using Bit.Butil.Tests.E2E.Infrastructure;
using Microsoft.Playwright;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Butil.Tests.E2E;

/// <summary>The WebAssembly feature checks, from C# and from a script that runs before Blazor.</summary>
[TestClass]
public class WebAssemblyTests : ButilPageTest
{
    // What a module has to contain to use the feature: its instruction's opcode, or the encoding it adds. Taken from
    // the specification rather than copied from the script, so a probe filed under another feature's name is caught.
    private static readonly Dictionary<string, int[]> FeatureBytes = new()
    {
        ["Simd"] = [0xFD, 0x62],                        // i8x16.popcnt
        ["RelaxedSimd"] = [0xFD, 0x80, 0x02],           // i8x16.relaxed_swizzle
        ["LegacyExceptions"] = [0x06, 0x40, 0x19],      // try, catch_all
        ["Exnref"] = [0x1F, 0x40],                      // try_table
        ["Threads"] = [0xFE, 0x10],                     // i32.atomic.load
        ["BulkMemory"] = [0xFC, 0x0A],                  // memory.copy
        ["TailCall"] = [0x12, 0x00],                    // return_call 0
        ["GarbageCollection"] = [0x01, 0x5F],           // one type, a struct
        ["TypedFunctionReferences"] = [0x14, 0x00],     // call_ref 0
        ["ReferenceTypes"] = [0xD0, 0x70],              // ref.null func
        ["Memory64"] = [0x05, 0x03, 0x01, 0x04],        // a memory section with one memory, addressed by i64
        ["MultiMemory"] = [0x05, 0x05, 0x02],           // a memory section with two memories
        ["MultiValue"] = [0x60, 0x00, 0x02, 0x7F, 0x7F], // (func (result i32 i32))
        ["MutableGlobals"] = [0x03, 0x7F, 0x01],        // the import of a (global (mut i32))
        ["SaturatedFloatToInt"] = [0xFC, 0x00],         // i32.trunc_sat_f32_s
        ["SignExtensions"] = [0xC0],                    // i32.extend8_s
        ["ExtendedConst"] = [0x41, 0x01, 0x41, 0x02, 0x6A], // i32.const 1, i32.const 2, i32.add
        ["WideArithmetic"] = [0xFC, 0x13],              // i64.add128
    };

    [TestMethod]
    public async Task Features_The_Browser_Has_Are_Reported_The_Same_One_By_One_And_Together()
    {
        await ClickAndExpectAsync("wasm-features", "wasm:features:");
        var parts = (await CurrentStatusAsync())["wasm:features:".Length..].Split('/');

        Assert.AreEqual("True", parts[0], "IsFeatureSupported and GetSupportedFeatures disagree.");

        // Everything a current Chromium has, so a probe whose module is broken is one that shows up here. It has no
        // wide arithmetic yet, which is left out so that a browser that ships it doesn't fail the test.
        string[] missing = [.. parts[2].Split(',', StringSplitOptions.RemoveEmptyEntries).Where(feature => feature is not "WideArithmetic")];

        // The engine has threads either way; the page can only use them when it gets a SharedArrayBuffer.
        var hasSharedMemory = await Page.EvaluateAsync<bool>("typeof SharedArrayBuffer === 'function'");
        string[] expected = hasSharedMemory ? [] : ["Threads"];
        CollectionAssert.AreEqual(expected, missing, $"Missing: {parts[2]}.");
    }

    [TestMethod]
    public async Task Every_Feature_Is_Checked_With_A_Module_That_Uses_It()
    {
        await Page.EvaluateAsync("() => { window.SharedArrayBuffer ??= function () { }; }");

        foreach (var (feature, bytes) in FeatureBytes)
        {
            // An engine that has this one feature: the only module it finds valid is one that uses it.
            await Page.EvaluateAsync("""
                bytes => {
                    WebAssembly.validate = module => module.some((_, start) => bytes.every((byte, i) => module[start + i] === byte));
                }
                """, bytes);

            await ClickAndExpectAsync("wasm-features", $"wasm:features:True/{feature}/");

            // The page lists the rest of the enum as missing, so one without bytes above shows up here.
            var missing = (await CurrentStatusAsync()).Split('/')[2].Split(',');
            CollectionAssert.AreEquivalent(FeatureBytes.Keys.Where(name => name != feature).ToArray(), missing);
        }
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
        const string checks = """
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
            """;

        // A script's load event is dispatched before the next script on the page runs, and Blazor's comes after the
        // bundle on every host: this is where an app's own script decides where Blazor runs. It doesn't bubble, so
        // the listener has to capture.
        await Page.AddInitScriptAsync($$"""
            document.addEventListener('load', e => {
                if (!e.target.src?.includes('bit-butil.js')) return;
                window.checksBeforeBlazor = [typeof window.Blazor === 'undefined', ...({{checks}})()];
            }, true);
            """);
        await Page.ReloadAsync(new() { Timeout = 90_000 });
        await Assertions.Expect(Page.Locator("#status")).ToHaveTextAsync("ready", new() { Timeout = 90_000 });

        var beforeBlazor = await Page.EvaluateAsync<bool[]?>("window.checksBeforeBlazor");
        Assert.IsNotNull(beforeBlazor, "The checks did not run when bit-butil.js loaded.");
        CollectionAssert.AreEqual(Enumerable.Repeat(true, 7).ToArray(), beforeBlazor, $"Before Blazor: {string.Join(',', beforeBlazor)}.");

        var answers = await Page.EvaluateAsync<bool[]>(checks);
        CollectionAssert.AreEqual(Enumerable.Repeat(true, 6).ToArray(), answers);
    }
}
