using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class CalloutsJsRuntimeExtensions
{
    // The distance in pixels every callout keeps from the edges of the screen unless its component names another
    // one: enough for it to read as floating over the page rather than being cut off by a phone's edge.
    internal const int DefaultCollisionPadding = 8;

    internal static ValueTask<bool> BitCalloutToggleCallout<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        DotNetObjectReference<T> dotnetObj,
        string componentId,
        ElementReference? component,
        string calloutId,
        ElementReference? callout,
        string overlayId,
        bool isCalloutOpen,
        BitResponsiveMode responsiveMode,
        BitDropDirection dropDirection,
        // The direction the component's Dir names, or null when it leaves it to the page or the content (see
        // BitComponentBase.ExplicitRtl): the callout then reads the one the component is laid out in.
        bool? isRtl,
        string scrollContainerId,
        int scrollOffset,
        string headerId,
        string footerId,
        bool setCalloutWidth,
        bool fixedCalloutWidth,
        int maxWindowWidth,
        // An optional cap on the scrollable content of the callout, in pixels. It is applied on top of
        // the space the viewport leaves, so it can only ever make the list shorter; zero means the
        // viewport alone decides, which is what the components that do not offer a cap pass.
        int maxHeight = 0,
        // The id of the arrow (beak) element that points at the anchor of the callout, or an empty string
        // for the callouts that show none, which is what every component without an arrow passes.
        string arrowId = "",
        // Extra distance in pixels between the anchor and the callout, on top of the 1px the placement
        // always leaves; zero keeps the callout tucked against its anchor.
        int gap = 0,
        // Keeps a scroll or a resize of the page from dismissing the callout: it is re-anchored to its
        // anchor instead. Another callout opening still takes over from it.
        bool noDismiss = false,
        // The side of the anchor the callout is preferably placed on ("top", "bottom", "start" or "end"),
        // or an empty string to leave the placement entirely to the drop direction.
        string preferredSide = "",
        // How the callout is lined up with the anchor across the side it is placed on ("center" or "end"),
        // or an empty string for the start-edge alignment every component without the choice gets.
        string alignment = "",
        // Keeps the callout on the preferred side even when it does not fit there, instead of flipping it
        // to the opposite one. It has nothing to hold in place without a preferred side.
        bool noFlip = false,
        // The distance in pixels the callout keeps from the edges of the screen, taken off the room every
        // side is measured against; zero lets the callout go right up to them.
        int collisionPadding = DefaultCollisionPadding,
        // The distance in pixels the callout is slid along the axis it is aligned on, inwards from the edge
        // of the component the alignment lined it up with; zero keeps it on that edge, and a centered
        // callout has no edge for it to run from.
        int alignmentOffset = 0,
        // The distance in pixels the arrow is kept away from the corners of the callout, so that it never
        // lands on a rounded one; zero takes the default the placement keeps on its own.
        int arrowPadding = 0,
        // Keeps a scroll or a resize of the page from dismissing the callout, without what noDismiss also
        // takes away: a click outside of it still closes it. It is re-anchored to its anchor instead.
        bool noScrollDismiss = false,
        // Keeps Tab and Shift+Tab cycling inside the callout while it is open, which is what a callout that
        // reports itself a modal dialog has to do. It is registered with every open and taken back with every
        // close, so it never outlives the dialog it is for.
        bool trapFocus = false,
        // Dismisses the callout once the focus has moved on from both the component and the callout to somewhere
        // else on the page - a Tab or Shift+Tab from a field that keeps the focus while its popup is open, which
        // would otherwise leave the popup open behind an overlay that swallows every click that could dismiss it.
        // The component is told through its CloseCallout callback, as for any other dismissal from outside.
        bool dismissOnFocusLeave = false,
        // The id of the trigger the callout is put into the tab order right after while it is open (see
        // Utils.setupTabOut), or an empty string for none. It rides on the open and the close themselves, so it
        // costs no round trip of its own and is taken back with every way the callout can close.
        string tabOutTriggerId = "",
        // The id of the root of the component, which its popup is rendered beside rather than inside. What the
        // consumer declared on the root for the popup too - the custom properties of Style and Styles.Root,
        // ForceAnimation's bit-fam - is carried into the popup while it is relocated to the body; an empty string
        // carries nothing, which is what a callout opened from inside another one passes.
        string rootId = "",
        // Whether the component's .NET keydown handlers on its root and on the callout act on Escape, and so have to
        // be told the Escapes a surface nested in either of them answers apart from their own, through their
        // OnEscapeVerdict callback (see Utils.watchNestedEscape). It rides on the open and the close themselves, so it
        // costs no round trip of its own.
        bool nestedEscape = false) where T : class
    {
        return jsRuntime.Invoke<bool>(
            "BitBlazorUI.Callouts.toggle",
            BitCalloutToggleArgs(dotnetObj, componentId, component, calloutId, callout, overlayId, isCalloutOpen, responsiveMode,
                                 dropDirection, isRtl, scrollContainerId, scrollOffset, headerId, footerId, setCalloutWidth,
                                 fixedCalloutWidth, maxWindowWidth, maxHeight, arrowId, gap, noDismiss, preferredSide, alignment,
                                 noFlip, collisionPadding, alignmentOffset, arrowPadding, noScrollDismiss, trapFocus,
                                 dismissOnFocusLeave, tabOutTriggerId, rootId, nestedEscape));
    }

    // The arguments of Callouts.toggle, in the order it takes them (what each one is for is said on BitCalloutToggleCallout
    // above), for the toggle itself and for the calls that toggle the callout as one of their steps (BitCalloutOpen,
    // BitCalloutClose).
    internal static object?[] BitCalloutToggleArgs<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        DotNetObjectReference<T> dotnetObj,
        string componentId,
        ElementReference? component,
        string calloutId,
        ElementReference? callout,
        string overlayId,
        bool isCalloutOpen,
        BitResponsiveMode responsiveMode,
        BitDropDirection dropDirection,
        bool? isRtl,
        string scrollContainerId,
        int scrollOffset,
        string headerId,
        string footerId,
        bool setCalloutWidth,
        bool fixedCalloutWidth,
        int maxWindowWidth,
        int maxHeight = 0,
        string arrowId = "",
        int gap = 0,
        bool noDismiss = false,
        string preferredSide = "",
        string alignment = "",
        bool noFlip = false,
        int collisionPadding = DefaultCollisionPadding,
        int alignmentOffset = 0,
        int arrowPadding = 0,
        bool noScrollDismiss = false,
        bool trapFocus = false,
        bool dismissOnFocusLeave = false,
        string tabOutTriggerId = "",
        string rootId = "",
        bool nestedEscape = false) where T : class
    {
        return
        [
            dotnetObj,
            componentId,
            component,
            calloutId,
            callout,
            overlayId,
            isCalloutOpen,
            (int)responsiveMode,
            (int)dropDirection,
            isRtl,
            scrollContainerId,
            scrollOffset,
            headerId,
            footerId,
            setCalloutWidth,
            fixedCalloutWidth,
            maxWindowWidth,
            maxHeight,
            arrowId,
            gap,
            noDismiss,
            preferredSide,
            alignment,
            noFlip,
            collisionPadding,
            alignmentOffset,
            arrowPadding,
            noScrollDismiss,
            trapFocus,
            dismissOnFocusLeave,
            tabOutTriggerId,
            rootId,
            nestedEscape
        ];
    }

    // A BitCallout's open in one round trip (see Callouts.open): the keyboard handed over as BitCalloutSetupKeyboard does
    // (none of it asked for, none set up), the callout toggled open with the arguments of BitCalloutToggleArgs, the page
    // held under the lock key (the body, without the room of its scrollbar given back), the content focused or the trigger
    // inside the anchor the click left unfocused, and the popup relationship written onto the trigger of the aria anchor.
    // Returns 1 when a focus origin was remembered, plus 2 when the relationship landed on a trigger inside the anchor.
    internal static ValueTask<int> BitCalloutOpen<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        string calloutId,
        DotNetObjectReference<T> dotnetObj,
        bool storeFocusOrigin,
        bool escape,
        string? escapeTriggerId,
        bool focusTrap,
        string? tabOutTriggerId,
        string? lockKey,
        bool focusContent,
        string? focusTriggerId,
        string? ariaAnchorId,
        string? ariaHasPopup,
        object?[] toggleArgs) where T : class
    {
        return jsRuntime.Invoke<int>("BitBlazorUI.Callouts.open",
                                     [calloutId, dotnetObj, storeFocusOrigin, escape, escapeTriggerId, focusTrap, tabOutTriggerId,
                                      lockKey, focusContent, focusTriggerId, ariaAnchorId, ariaHasPopup, .. toggleArgs]);
    }

    // A BitCallout's close in one round trip (see Callouts.close): whether the focus is inside the callout read before it
    // is hidden, the keyboard taken back (the focus origin forgotten unless the focus is handed back to it), the page
    // released, the callout toggled closed with the arguments of BitCalloutToggleArgs (none for one the script has hidden
    // already), the focus handed back - to the origin, else the trigger of the focus anchor - where it was inside and
    // returnFocus asks for it, and the popup relationship written. Returns 2 when the relationship landed on a trigger
    // inside the anchor.
    internal static ValueTask<int> BitCalloutClose(
        this IJSRuntime jsRuntime,
        string calloutId,
        bool returnFocus,
        string? unlockKey,
        string? focusAnchorId,
        string? ariaAnchorId,
        string? ariaHasPopup,
        object?[] toggleArgs)
    {
        return jsRuntime.Invoke<int>("BitBlazorUI.Callouts.close",
                                     [calloutId, returnFocus, unlockKey, focusAnchorId, ariaAnchorId, ariaHasPopup, .. toggleArgs]);
    }

    // Re-applies the space the scrollable content of the open callout cannot use, for the parts above
    // it that come and go while it stays open. It does nothing when the given callout is not the open one.
    internal static ValueTask BitCalloutUpdateScrollOffset(this IJSRuntime jsRuntime, string calloutId, int scrollOffset)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Callouts.updateScrollOffset", calloutId, scrollOffset);
    }

    // Lays every open callout out again against what it is placed on, with the inputs it was opened with.
    // It is what a callout that is still open and has only moved needs - a context menu brought along to a
    // second right-click, a content that has changed size - since going through the toggle would replay the
    // entry animation of a callout that never went anywhere.
    internal static ValueTask BitCalloutReposition(this IJSRuntime jsRuntime)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Callouts.reposition");
    }

    // Lays the open callout out again with the placement its parameters ask for now, in place of the one it was opened
    // with (what each argument is for is said on BitCalloutToggleCallout above). It does nothing when the given callout
    // is not open.
    internal static ValueTask BitCalloutUpdatePlacement(
        this IJSRuntime jsRuntime,
        string calloutId,
        BitDropDirection dropDirection,
        bool? isRtl,
        int maxWindowWidth,
        int gap,
        string preferredSide,
        string alignment,
        bool noFlip,
        int collisionPadding,
        int alignmentOffset,
        int arrowPadding)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Callouts.updatePlacement", calloutId, (int)dropDirection, isRtl, maxWindowWidth, gap,
                                    preferredSide, alignment, noFlip, collisionPadding, alignmentOffset, arrowPadding);
    }

    internal static ValueTask BitCalloutClearCallout(this IJSRuntime jsRuntime, string calloutId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Callouts.clear", calloutId);
    }

    // Hands the keyboard over to an opening BitCallout in one round trip: remembers the element the focus is on,
    // listens for Escape on the page, traps the focus, or puts the callout in the tab order after its trigger -
    // each only where asked for (a null trigger id asks for no tab-out). Returns whether a focus origin was
    // remembered, which it is not for a focus that was on the body or already inside the callout.
    internal static ValueTask<bool> BitCalloutSetupKeyboard<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        string calloutId,
        DotNetObjectReference<T> dotnetObj,
        bool storeFocusOrigin,
        bool escape,
        string? escapeTriggerId,
        bool focusTrap,
        string? tabOutTriggerId) where T : class
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.Callouts.setupKeyboard",
                                      calloutId, dotnetObj, storeFocusOrigin, escape, escapeTriggerId, focusTrap, tabOutTriggerId);
    }

    // Switches the keyboard handling of an open BitDropMenu (or of a BitMenuButton the pointer opened, in the
    // "focusIn" mode) over to the given mode ("focusIn", "focusTrap" or "tabOut"; null leaves it as it is), taking
    // back what the previous one registered, and moves the focus into the callout last where asked for - all in one
    // round trip (see Callouts.setupMenuKeyboard).
    internal static ValueTask BitCalloutSetupMenuKeyboard<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime,
        string calloutId,
        DotNetObjectReference<T> dotnetObj,
        string? mode,
        string triggerId,
        string rootId,
        bool focusFirst) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Callouts.setupMenuKeyboard", calloutId, dotnetObj, mode, triggerId, rootId, focusFirst);
    }

    // Whether the last dismissal of the callout was a click outside it, asked once (see Callouts.takeClickDismissal).
    internal static ValueTask<bool> BitCalloutTakeClickDismissal(this IJSRuntime jsRuntime, string calloutId)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.Callouts.takeClickDismissal", calloutId);
    }

    // Takes back everything BitCalloutSetupKeyboard or BitCalloutSetupMenuKeyboard may have set up, in one round trip.
    internal static ValueTask BitCalloutDisposeKeyboard(this IJSRuntime jsRuntime, string calloutId, bool forgetFocusOrigin)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Callouts.disposeKeyboard", calloutId, forgetFocusOrigin);
    }
}
