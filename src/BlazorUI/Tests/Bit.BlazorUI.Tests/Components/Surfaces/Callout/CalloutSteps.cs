using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Callout;

/// <summary>
/// The JS interop calls a test saw, with the calls that open and close a BitCallout in one (Callouts.open,
/// Callouts.close; J2 of docs/plans/Performance/03-js-interop-and-scripts.md) expanded into the steps the script takes for
/// them - the calls those steps were before, with the arguments they were made with - so a test reads which step a callout
/// took, in what order and with what, as it did. Every other call is passed on as it was made.
/// What the script decides from the page is not expanded: whether the focus was inside the callout, and so whether the
/// close forgets the focus origin or hands the focus back (<c>Callouts.disposeKeyboard</c> is taken with the callout's id
/// alone); a test of that reads the close call's own arguments (<see cref="Closes"/>).
/// bUnit keeps the calls grouped by identifier rather than in the order they were made, so the steps of every open come
/// before those of every close: a step's place is its order among the opens, or among the closes. A test after the last
/// open of a callout that was closed before reads that open's own arguments (<see cref="ToggleArguments"/>).
/// Mirrors Scripts/Callouts.Surface.ts: a step added there is added here.
/// </summary>
internal sealed class CalloutSteps(BunitJSInterop jsInterop) : IEnumerable<JSRuntimeInvocation>
{
    private const string Callouts = "BitBlazorUI.Callouts.";
    private const string Utils = "BitBlazorUI.Utils.";

    // The arguments of Callouts.open and Callouts.close ahead of the toggle's.
    private const int OpenArguments = 12;
    private const int CloseArguments = 6;

    public static CalloutSteps Of(BunitJSInterop jsInterop) => new(jsInterop);

    /// <summary>The steps and calls of the given identifier, in the order they were taken.</summary>
    public IReadOnlyList<JSRuntimeInvocation> this[string identifier] => this.Where(i => i.Identifier == identifier).ToList();

    /// <summary>The calls that opened the callout, as they were made.</summary>
    public IReadOnlyList<JSRuntimeInvocation> Opens => jsInterop.Invocations[Callouts + "open"];

    /// <summary>The calls that closed the callout, as they were made.</summary>
    public IReadOnlyList<JSRuntimeInvocation> Closes => jsInterop.Invocations[Callouts + "close"];

    /// <summary>The arguments the given open or close call toggled the callout with, as Callouts.toggle takes them.</summary>
    public static IReadOnlyList<object?> ToggleArguments(JSRuntimeInvocation call)
        => [.. call.Arguments.Skip(call.Identifier == Callouts + "open" ? OpenArguments : CloseArguments)];

    public IEnumerator<JSRuntimeInvocation> GetEnumerator()
    {
        foreach (var invocation in jsInterop.Invocations)
        {
            switch (invocation.Identifier)
            {
                case Callouts + "open":
                    foreach (var step in Open(invocation)) yield return step;
                    break;
                case Callouts + "close":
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
        var calloutId = a[0];

        if (a[2] is true || a[3] is true || a[5] is true || a[6] is string)
        {
            yield return Step(call, Callouts + "setupKeyboard", calloutId, a[1], a[2], a[3], a[4], a[5], a[6]);
        }

        yield return Step(call, Callouts + "toggle", [.. a.Skip(OpenArguments)]);

        if (a[7] is string lockKey) yield return Step(call, Utils + "lockScroll", lockKey, "body", false);

        if (a[8] is true) yield return Step(call, Utils + "focusFirstElement", calloutId);
        else if (a[9] is string triggerId) yield return Step(call, Utils + "focusClickedTrigger", triggerId);

        if (a[10] is string anchorId) yield return Step(call, Utils + "syncAriaPopup", anchorId, calloutId, true, a[11] ?? "");
    }

    private static IEnumerable<JSRuntimeInvocation> Close(JSRuntimeInvocation call)
    {
        var a = call.Arguments;
        var calloutId = a[0];

        if (a[1] is true) yield return Step(call, Utils + "containsActiveElement", calloutId);

        yield return Step(call, Callouts + "disposeKeyboard", calloutId);

        if (a[2] is string unlockKey) yield return Step(call, Utils + "unlockScroll", unlockKey);

        if (a.Count > CloseArguments) yield return Step(call, Callouts + "toggle", [.. a.Skip(CloseArguments)]);

        if (a[4] is string anchorId) yield return Step(call, Utils + "syncAriaPopup", anchorId, calloutId, false, a[5] ?? "");
    }

    private static JSRuntimeInvocation Step(JSRuntimeInvocation call, string identifier, params object?[] arguments)
        => new(identifier, call.CancellationToken, arguments, call.ResultType, call.InvocationMethodName);
}
