using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Surfaces;

/// <summary>
/// The JS interop calls a test saw, with the calls that open and close a surface in one (Utils.openSurface,
/// Utils.closeSurface; J2 of docs/plans/Performance/03-js-interop-and-scripts.md) expanded into the steps the script
/// takes for them - the calls those steps were before, with the arguments they were made with - so a test reads which
/// step a surface took, in what order and with what, as it did. Every other call is passed on as it was made.
/// Mirrors Scripts/Utils.Surfaces.ts: a step added there is added here.
/// </summary>
internal sealed class SurfaceSteps(BunitJSInterop jsInterop) : IEnumerable<JSRuntimeInvocation>
{
    private const string Utils = "BitBlazorUI.Utils.";

    public static SurfaceSteps Of(BunitJSInterop jsInterop) => new(jsInterop);

    /// <summary>The steps and calls of the given identifier, in the order they were taken.</summary>
    public IReadOnlyList<JSRuntimeInvocation> this[string identifier] => this.Where(i => i.Identifier == identifier).ToList();

    /// <summary>The one step or call of the given identifier, as bUnit's <c>VerifyInvoke</c> answers it: fails unless there is exactly one.</summary>
    public JSRuntimeInvocation VerifyInvoke(string identifier)
    {
        var invocations = this[identifier];
        Microsoft.VisualStudio.TestTools.UnitTesting.Assert.HasCount(1, invocations, $"\"{identifier}\" was not taken the expected number of times.");
        return invocations[0];
    }

    public IEnumerator<JSRuntimeInvocation> GetEnumerator()
    {
        foreach (var invocation in jsInterop.Invocations)
        {
            switch (invocation.Identifier)
            {
                case Utils + "openSurface":
                    foreach (var step in Open(invocation)) yield return step;
                    break;
                case Utils + "closeSurface":
                    foreach (var step in Close(invocation)) yield return step;
                    break;
                default:
                    yield return invocation;
                    break;
            }
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private static IEnumerable<JSRuntimeInvocation> Open(JSRuntimeInvocation call)
    {
        var a = call.Arguments;
        var key = a[0];

        // What a panel sets up on its first opening, for the rest of its life.
        if (a.Count > 16 && a[16] is string transitionEndId && a[2] is not null) yield return Step(call, "setupTransitionEnd", transitionEndId, a[2]);
        if (a.Count > 17 && a[17] is string escapeGuardId && a[2] is not null) yield return Step(call, "setupEscapeGuard", escapeGuardId, a[2]);

        if (a[1] is string escapeId && a[2] is not null) yield return Step(call, a[3] is true ? "setupSurfaceEscape" : "watchEscape", escapeId, a[2]);
        if (a[4] is true) yield return a[5] is string scopeId ? Step(call, "storeFocus", key, scopeId) : Step(call, "storeFocus", key);
        if (a[6] is string trapAnchorId) yield return Step(call, "setupFocusTrap", key, trapAnchorId);
        if (a[7] is true) yield return Step(call, "lockScroll", key, a[8]);
        if (a[9] is string forwardRootId) yield return Step(call, "forwardScroll", key, forwardRootId, a[10]);
        if (a[11] is true) yield return Step(call, "lockScroll", key, a[12], false);
        if (a[13] is true) yield return Step(call, "focusFirstElement", key, a[14], a[15]);
    }

    private static IEnumerable<JSRuntimeInvocation> Close(JSRuntimeInvocation call)
    {
        var a = call.Arguments;
        var key = a[0];

        if (a[1] is string escapeId) yield return Step(call, a[2] is true ? "disposeSurfaceEscape" : "unwatchEscape", escapeId);
        if (a[3] is true) yield return Step(call, "disposeFocusTrap", key);
        if (a[4] is true) yield return Step(call, "unlockScroll", key);
        if (a[5] is true) yield return Step(call, "stopForwardScroll", key);
        if (a[6] is true) yield return Step(call, "unlockScroll", key);
        if (a[7] is true) yield return Step(call, "restoreFocus", key, true, a[8]);
    }

    private static JSRuntimeInvocation Step(JSRuntimeInvocation call, string name, params object?[] arguments)
        => new(Utils + name, call.CancellationToken, arguments, call.ResultType, call.InvocationMethodName);
}
