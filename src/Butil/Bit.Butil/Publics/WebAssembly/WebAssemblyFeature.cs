namespace Bit.Butil;

/// <summary>
/// A feature added to WebAssembly after its first version, which a browser may or may not have.
/// <br/>
/// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly">WebAssembly</see>
/// </summary>
/// <remarks>
/// In JavaScript, <c>BitButil.webAssembly.isFeatureSupported</c> takes the same names in camelCase:
/// <c>'exnref'</c>, <c>'relaxedSimd'</c>.
/// </remarks>
public enum WebAssemblyFeature
{
    /// <summary>
    /// Fixed-width 128-bit SIMD (<c>v128</c>). The .NET runtime needs it.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Value_types/v128">v128</see>
    /// </summary>
    Simd,

    /// <summary>
    /// The relaxed SIMD instructions, whose results may differ slightly between processors.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/SIMD">SIMD instructions</see>
    /// </summary>
    RelaxedSimd,

    /// <summary>
    /// The older form of exception handling (<c>try</c> / <c>catch</c>). The .NET 10 runtime needs it;
    /// .NET 11 needs <see cref="Exnref"/> instead.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Exception_handling">Exception handling instructions</see>
    /// </summary>
    LegacyExceptions,

    /// <summary>
    /// The standardized form of exception handling (<c>try_table</c> and the <c>exnref</c> type). The .NET 11
    /// runtime needs it; .NET 10 needs <see cref="LegacyExceptions"/> instead.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Exception_handling/try_table">try_table</see>
    /// </summary>
    Exnref,

    /// <summary>
    /// Shared memories and atomic instructions, in a page that can use them: without cross-origin isolation the
    /// browser withholds <c>SharedArrayBuffer</c>, and this is reported as not supported.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Guides/Understanding_the_text_format#webassembly_threads">WebAssembly threads</see>
    /// </summary>
    Threads,

    /// <summary>
    /// Copying and filling whole ranges of memory in one instruction (<c>memory.copy</c>, <c>memory.fill</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Memory/copy">memory.copy</see>
    /// </summary>
    BulkMemory,

    /// <summary>
    /// Calls that replace the caller's stack frame (<c>return_call</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Control_flow/call">call</see>
    /// </summary>
    TailCall,

    /// <summary>
    /// Structs and arrays managed by the browser's own garbage collector.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Reference">Reference instructions</see>
    /// </summary>
    GarbageCollection,

    /// <summary>
    /// References to functions of a known type, called without a runtime check (<c>call_ref</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Definitions/types/func">func type definition</see>
    /// </summary>
    TypedFunctionReferences,

    /// <summary>
    /// References to host objects and functions as values (<c>externref</c>, <c>funcref</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Guides/Understanding_the_text_format#reference_types">Reference types</see>
    /// </summary>
    ReferenceTypes,

    /// <summary>
    /// Memories with 64-bit addresses, which may grow past 4 GB.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Definitions/memory">memory</see>
    /// </summary>
    Memory64,

    /// <summary>
    /// More than one memory in a module.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Guides/Understanding_the_text_format#multiple_memories">Multiple memories</see>
    /// </summary>
    MultiMemory,

    /// <summary>
    /// Functions and blocks with more than one result.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Guides/Understanding_the_text_format#multi-value_webassembly">Multi-value WebAssembly</see>
    /// </summary>
    MultiValue,

    /// <summary>
    /// Mutable globals that are imported or exported.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Definitions/global">global</see>
    /// </summary>
    MutableGlobals,

    /// <summary>
    /// Float-to-integer conversions that saturate instead of trapping (<c>i32.trunc_sat_f32_s</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Numeric/trunc_f32_s">trunc_f32_s</see>
    /// </summary>
    SaturatedFloatToInt,

    /// <summary>
    /// Sign-extension instructions (<c>i32.extend8_s</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Numeric/extend8_s">extend8_s</see>
    /// </summary>
    SignExtensions,

    /// <summary>
    /// Arithmetic in constant expressions, such as a data segment's offset.
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Definitions/data">data</see>
    /// </summary>
    ExtendedConst,

    /// <summary>
    /// 128-bit integer arithmetic (<c>i64.add128</c>, <c>i64.mul_wide_u</c>).
    /// <br/>
    /// <see href="https://developer.mozilla.org/en-US/docs/WebAssembly/Reference/Numeric/add128">add128</see>
    /// </summary>
    WideArithmetic
}
