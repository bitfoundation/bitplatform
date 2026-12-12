using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Bit.BevTools;

/// <summary>
/// Whether the app runs compiled with Native AOT: no IL, and metadata only for the members the app reflects on (its
/// components, through the renderer). There a stack frame's method, a lambda's body and a method's symbols can't be read,
/// and an object of any other type shows no members, so what reads them reports a gap instead of an answer.
/// </summary>
internal static class BevToolsNativeAot
{
    /// <summary>
    /// Set by tests only, to run the Native AOT paths on the JIT. What is cached per type from it (the redactor's
    /// constructor parameters, the inspector's members) keeps the answer it got first, so such a test uses types of its own.
    /// </summary>
    public static bool IsRunning { get; internal set; } = !RuntimeFeature.IsDynamicCodeSupported && !HasIL();

    // Mono's ahead-of-time compilation (iOS) has no dynamic code either, but keeps the IL and every method's metadata.
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Asks whether the runtime has IL at all: Native AOT throws.")]
    private static bool HasIL()
    {
        try
        {
            return typeof(BevToolsNativeAot).GetMethod(nameof(HasIL), BindingFlags.NonPublic | BindingFlags.Static)?.GetMethodBody() is not null;
        }
        catch
        {
            return false;
        }
    }
}
