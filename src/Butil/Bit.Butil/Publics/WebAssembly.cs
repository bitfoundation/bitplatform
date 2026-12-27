using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.JSInterop;

namespace Bit.Butil;

/// <summary>
/// Wraps the feature checks of the
/// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/JavaScript_interface">WebAssembly API</see>:
/// whether the browser runs WebAssembly, and which of its features it has.
/// </summary>
/// <remarks>
/// A Blazor app needs the answer because the .NET runtime needs more than the first version of WebAssembly:
/// <see cref="WebAssemblyFeature.Simd"/>, and an exception handling form that depends on the .NET version
/// (<see cref="WebAssemblyFeature.Exnref"/> for .NET 11, <see cref="WebAssemblyFeature.LegacyExceptions"/> for
/// .NET 10). In a browser without them a WebAssembly component never becomes interactive, while Blazor Server
/// works there.
/// <br/>
/// Where a page runs is decided before Blazor starts, when no .NET code runs yet. The same checks are therefore
/// callable from a script of your own, synchronously, as soon as <c>bit-butil.js</c> has loaded:
/// <c>BitButil.webAssembly.isFeatureSupported('exnref')</c>. Name the module in the csproj then
/// (<c>&lt;BitButilScriptModule Include="webAssembly" /&gt;</c>), since publish-time trimming cannot see a call
/// made from JavaScript.
/// </remarks>
[ButilService(typeof(WebAssembly))]
public class WebAssembly(IJSRuntime js)
{
    /// <summary>
    /// True when the browser has <c>WebAssembly</c>. It can be missing from a current one too, as in Safari's
    /// Lockdown Mode.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/JavaScript_interface">WebAssembly</see>
    /// </summary>
    /// <remarks>
    /// A content security policy without <c>'wasm-unsafe-eval'</c> can block compiling a module, but not this check or
    /// the ones below.
    /// <br/>
    /// During prerender/SSR (no JS runtime) this returns <c>default</c> (e.g. <c>false</c>/<c>0</c>)
    /// rather than throwing, so the result can't be distinguished from a genuine value. If you
    /// branch on it, defer the read to <c>OnAfterRenderAsync</c>.
    /// </remarks>
    public ValueTask<bool> IsSupported() => js.Invoke<bool>("BitButil.webAssembly.isSupported");

    /// <summary>
    /// Whether the browser has one WebAssembly feature. False where there is no WebAssembly at all, and during
    /// prerender/SSR.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/JavaScript_interface/validate_static">WebAssembly.validate()</see>
    /// </summary>
    /// <param name="feature">The feature to check for.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="feature"/> is not a defined value.</exception>
    public ValueTask<bool> IsFeatureSupported(WebAssemblyFeature feature)
        => js.Invoke<bool>("BitButil.webAssembly.isFeatureSupported", ToName(feature));

    /// <summary>
    /// Every <see cref="WebAssemblyFeature"/> the browser has, in one call. Empty where there is no WebAssembly at
    /// all, and during prerender/SSR.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/JavaScript_interface/validate_static">WebAssembly.validate()</see>
    /// </summary>
    public async ValueTask<WebAssemblyFeature[]> GetSupportedFeatures()
    {
        var names = await js.Invoke<string[]>("BitButil.webAssembly.getSupportedFeatures");
        return [.. Enum.GetValues<WebAssemblyFeature>().Where(feature => names.Contains(ToName(feature)))];
    }

    /// <summary>
    /// Whether the browser finds a binary module valid, without compiling it. Pass a small module using a feature
    /// that <see cref="WebAssemblyFeature"/> doesn't have yet to check for that feature.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/JavaScript_interface/validate_static">WebAssembly.validate()</see>
    /// </summary>
    /// <param name="module">The bytes of the module (a <c>.wasm</c> file's content).</param>
    /// <returns>
    /// False when the module is malformed or uses a feature the browser lacks, where there is no WebAssembly at all,
    /// and during prerender/SSR.
    /// </returns>
    public ValueTask<bool> Validate(byte[] module)
    {
        ArgumentNullException.ThrowIfNull(module);
        return js.Invoke<bool>("BitButil.webAssembly.validate", module);
    }

    private static string ToName(WebAssemblyFeature feature) => feature switch
    {
        WebAssemblyFeature.Simd => "simd",
        WebAssemblyFeature.RelaxedSimd => "relaxedSimd",
        WebAssemblyFeature.LegacyExceptions => "legacyExceptions",
        WebAssemblyFeature.Exnref => "exnref",
        WebAssemblyFeature.Threads => "threads",
        WebAssemblyFeature.BulkMemory => "bulkMemory",
        WebAssemblyFeature.TailCall => "tailCall",
        WebAssemblyFeature.GarbageCollection => "garbageCollection",
        WebAssemblyFeature.TypedFunctionReferences => "typedFunctionReferences",
        WebAssemblyFeature.ReferenceTypes => "referenceTypes",
        WebAssemblyFeature.Memory64 => "memory64",
        WebAssemblyFeature.MultiMemory => "multiMemory",
        WebAssemblyFeature.MultiValue => "multiValue",
        WebAssemblyFeature.MutableGlobals => "mutableGlobals",
        WebAssemblyFeature.SaturatedFloatToInt => "saturatedFloatToInt",
        WebAssemblyFeature.SignExtensions => "signExtensions",
        WebAssemblyFeature.ExtendedConst => "extendedConst",
        WebAssemblyFeature.WideArithmetic => "wideArithmetic",
        _ => throw new ArgumentOutOfRangeException(nameof(feature), feature, null),
    };
}
