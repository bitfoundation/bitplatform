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
    /// <summary>Fixed-width 128-bit SIMD (<c>v128</c>). The .NET runtime needs it.</summary>
    Simd,

    /// <summary>The relaxed SIMD instructions, whose results may differ slightly between processors.</summary>
    RelaxedSimd,

    /// <summary>
    /// The older form of exception handling (<c>try</c> / <c>catch</c>). The .NET 10 runtime needs it;
    /// .NET 11 needs <see cref="Exnref"/> instead.
    /// </summary>
    LegacyExceptions,

    /// <summary>
    /// The standardized form of exception handling (<c>try_table</c> and the <c>exnref</c> type). The .NET 11
    /// runtime needs it; .NET 10 needs <see cref="LegacyExceptions"/> instead.
    /// </summary>
    Exnref,

    /// <summary>
    /// Shared memories and atomic instructions, in a page that can use them: without cross-origin isolation the
    /// browser withholds <c>SharedArrayBuffer</c>, and this is reported as not supported.
    /// </summary>
    Threads,

    /// <summary>Copying and filling whole ranges of memory in one instruction (<c>memory.copy</c>, <c>memory.fill</c>).</summary>
    BulkMemory,

    /// <summary>Calls that replace the caller's stack frame (<c>return_call</c>).</summary>
    TailCall,

    /// <summary>Structs and arrays managed by the browser's own garbage collector.</summary>
    GarbageCollection,

    /// <summary>References to functions of a known type, called without a runtime check (<c>call_ref</c>).</summary>
    TypedFunctionReferences,

    /// <summary>References to host objects and functions as values (<c>externref</c>, <c>funcref</c>).</summary>
    ReferenceTypes,

    /// <summary>Memories with 64-bit addresses, which may grow past 4 GB.</summary>
    Memory64,

    /// <summary>More than one memory in a module.</summary>
    MultiMemory,

    /// <summary>Functions and blocks with more than one result.</summary>
    MultiValue,

    /// <summary>Mutable globals that are imported or exported.</summary>
    MutableGlobals,

    /// <summary>Float-to-integer conversions that saturate instead of trapping (<c>i32.trunc_sat_f32_s</c>).</summary>
    SaturatedFloatToInt,

    /// <summary>Sign-extension instructions (<c>i32.extend8_s</c>).</summary>
    SignExtensions,

    /// <summary>Arithmetic in constant expressions, such as a data segment's offset.</summary>
    ExtendedConst,

    /// <summary>128-bit integer arithmetic (<c>i64.add128</c>, <c>i64.mul_wide_u</c>).</summary>
    WideArithmetic
}
