using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

internal static class UtilsJsRuntimeExtensions
{
    // A question the script answers at once and that changes nothing: asked in-process on WebAssembly, where the
    // asynchronous call costs a promise and a second crossing for the answer. A failure is handed back in the task, as
    // the asynchronous call does, so a caller that keeps the task and awaits it later meets it there.
    private static ValueTask<T> Read<[DynamicallyAccessedMembers(IJSRuntimeExtensions.JsonSerialized)] T>(this IJSRuntime jsRuntime, string identifier, params object?[]? args)
    {
        if (OperatingSystem.IsBrowser() is false) return jsRuntime.Invoke<T>(identifier, args);

        try
        {
            return jsRuntime.FastInvoke<T>(identifier, args);
        }
        catch (Exception ex)
        {
            return ValueTask.FromException<T>(ex);
        }
    }


    internal static ValueTask<decimal> BitUtilsGetBodyWidth(this IJSRuntime jsRuntime)
    {
        return jsRuntime.Read<decimal>("BitBlazorUI.Utils.getBodyWidth");
    }


    internal static ValueTask BitUtilsSetProperty(this IJSRuntime jsRuntime, ElementReference element, string property, object? value)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setProperty", element, property, value);
    }


    internal static ValueTask<string> BitUtilsGetProperty(this IJSRuntime jsRuntime, ElementReference element, string property)
    {
        return jsRuntime.Invoke<string>("BitBlazorUI.Utils.getProperty", element, property);
    }


    // 2 when the browser has finished the img, 1 while it is painting one it knows the size of, 0 otherwise.
    internal static ValueTask<int> BitUtilsGetImageProgress(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.Invoke<int>("BitBlazorUI.Utils.getImageProgress", element);
    }


    // Whether an interactive router has navigated to the page shown now, rather than a page load or an enhanced navigation.
    internal static ValueTask<bool> BitUtilsIsRoutedPage(this IJSRuntime jsRuntime)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.Utils.isRoutedPage");
    }


    // Focuses an element as soon as it no longer has the class hiding it, unless the focus has moved on by then.
    internal static ValueTask BitUtilsFocusOnceShown(this IJSRuntime jsRuntime, ElementReference element, string hiddenClass, bool preventScroll)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.focusOnceShown", element, hiddenClass, preventScroll);
    }


    // Whether an auto focus of the component has to be left out, as the user is in another input (see Utils.Prerendered.ts).
    internal static ValueTask<bool> BitUtilsTakeOverPrerendered(this IJSRuntime jsRuntime, ElementReference root)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.Utils.takeOverPrerendered", root);
    }


    internal static ValueTask<string[]> BitUtilsGetChildrenAttributes(this IJSRuntime jsRuntime, string containerId, string attribute)
    {
        return jsRuntime.Invoke<string[]>("BitBlazorUI.Utils.getChildrenAttributes", containerId, attribute);
    }


    // Whether the element is laid out right to left, which is what a Dir left unset (the page's direction) or set to
    // Auto (the content's) comes down to - only the browser knows either.
    internal static ValueTask<bool> BitUtilsIsRtl(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.Read<bool>("BitBlazorUI.Utils.isRtl", element);
    }

    // The same, asked for a horizontal arrow the key handler moves the focus for: the script refuses it with
    // ArrowKeyOvertaken once a Tab or a pointer press has taken the focus from where the key was pressed.
    internal static ValueTask<bool> BitUtilsIsRtlArrow(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.Read<bool>("BitBlazorUI.Utils.isRtl", element, true);
    }

    // What Utils.isRtl throws for an arrow key the user has moved on from (Utils.ARROW_KEY_OVERTAKEN).
    internal const string ArrowKeyOvertaken = "BitBlazorUI: the arrow key was overtaken";


    internal static ValueTask<BoundingClientRect> BitUtilsGetBoundingClientRect(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.Read<BoundingClientRect>("BitBlazorUI.Utils.getBoundingClientRect", element);
    }


    internal static ValueTask BitUtilsFocusFirstElement(this IJSRuntime jsRuntime, string elementId, string? selector = null, ElementReference? fallback = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.focusFirstElement", elementId, selector, fallback);
    }

    // Focuses the first field of the form around the marker that reports itself invalid; see Utils.focusFirstInvalid.
    internal static ValueTask BitUtilsFocusFirstInvalid(this IJSRuntime jsRuntime, ElementReference marker)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.focusFirstInvalid", marker);
    }

    // Focuses the trigger inside the given container unless the focus is already in it; see Utils.focusClickedTrigger.
    internal static ValueTask BitUtilsFocusClickedTrigger(this IJSRuntime jsRuntime, string containerId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.focusClickedTrigger", containerId);
    }

    // Starts remembering whether the focus is inside a container whose items come and go; see Utils.trackFocus.
    internal static ValueTask BitUtilsTrackFocus(this IJSRuntime jsRuntime, ElementReference container)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.trackFocus", container);
    }

    // Moves the focus to the element unless the user has moved it out of the container; see Utils.followFocus.
    internal static ValueTask BitUtilsFollowFocus(this IJSRuntime jsRuntime, ElementReference container, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.followFocus", container, element);
    }

    // Focuses an item of a list that scrolls and brings the whole of it into view; see Utils.focusOption.
    internal static ValueTask BitUtilsFocusOption(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.focusOption", element);
    }

    // Scrolls an option of a listbox into view, one that is not rendered yet included; see Utils.showOption.
    internal static ValueTask BitUtilsShowOption(this IJSRuntime jsRuntime, ElementReference list, string optionId, int index, float itemSize, bool onlyFocused = false)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.showOption", list, optionId, index, itemSize, onlyFocused);
    }

    // Shows the active option of a listbox as the keyboard comes to the list; see Utils.watchActiveOption.
    internal static ValueTask BitUtilsWatchActiveOption(this IJSRuntime jsRuntime, ElementReference list, float itemSize)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.watchActiveOption", list, itemSize);
    }


    // Mirrors the popup relationship of a popup component onto the element the user actually reaches: the
    // anchor of a callout is a plain container around the consumer's own trigger, and relationship
    // attributes on a container no screen reader ever lands on are attributes no screen reader ever reads.
    // An empty hasPopup takes the attribute away again, for the popups that are not one of the kinds the
    // property can name. Returns whether the attributes landed on a trigger inside the anchor rather than
    // on the anchor itself.
    internal static ValueTask<bool> BitUtilsSyncAriaPopup(this IJSRuntime jsRuntime, string anchorId, string popupId, bool isOpen, string? hasPopup)
    {
        return jsRuntime.Invoke<bool>("BitBlazorUI.Utils.syncAriaPopup", anchorId, popupId, isOpen, hasPopup ?? string.Empty);
    }


    // Stops watching the anchor BitUtilsSyncAriaPopup keeps the relationship on the current trigger of.
    internal static ValueTask BitUtilsDisposeAriaPopup(this IJSRuntime jsRuntime, string anchorId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeAriaPopup", anchorId);
    }


    // Mirrors the relationship a tooltip declares onto the element the reader actually lands on: a tooltip
    // renders the consumer's anchor inside a plain container of its own, and a relationship declared on a
    // container that is neither focusable nor interactive is one no screen reader ever reads. An empty
    // attribute takes the mirrored one away again.
    internal static ValueTask BitUtilsSyncAriaDescription(this IJSRuntime jsRuntime, string rootId, string tooltipId, string attribute)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.syncAriaDescription", rootId, tooltipId, attribute);
    }


    // Registers the Escape a shown tooltip takes for itself - pressed inside it, or anywhere on the page while the
    // pointer rests on it - and mirrors its relationship onto the anchor in the same call; see Utils.setupTooltip.
    internal static ValueTask BitUtilsSetupTooltip<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string rootId, string tooltipId, string attribute, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setupTooltip", rootId, tooltipId, attribute, dotnetObj);
    }


    internal static ValueTask BitUtilsDisposeTooltip(this IJSRuntime jsRuntime, string rootId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeTooltip", rootId);
    }


    internal static ValueTask<bool> BitUtilsContainsActiveElement(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.Read<bool>("BitBlazorUI.Utils.containsActiveElement", elementId);
    }


    internal static ValueTask<bool> BitUtilsPrefersReducedMotion(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.Read<bool>("BitBlazorUI.Utils.prefersReducedMotion", element);
    }


    internal static ValueTask<bool> BitUtilsIsHoverDevice(this IJSRuntime jsRuntime)
    {
        return jsRuntime.Read<bool>("BitBlazorUI.Utils.isHoverDevice");
    }


    // `anchorId` is the element around the container that catches the focus a press on the overlay moves
    // and hands it on into the container; see Utils.setupFocusTrap.
    internal static ValueTask BitUtilsSetupFocusTrap(this IJSRuntime jsRuntime, string elementId, string? anchorId = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setupFocusTrap", elementId, anchorId);
    }


    internal static ValueTask BitUtilsDisposeFocusTrap(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeFocusTrap", elementId);
    }


    // Answers an Escape pressed inside a surface through the OnEscape callback, only when nothing inside it took
    // the key first (an IME composition, a control, a component whose own popup is open, a surface nested inside
    // it); see Utils.setupSurfaceEscape.
    internal static ValueTask BitUtilsSetupSurfaceEscape<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string elementId, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setupSurfaceEscape", elementId, dotnetObj);
    }


    internal static ValueTask BitUtilsDisposeSurfaceEscape(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeSurfaceEscape", elementId);
    }


    // Hands the keyboard back to the page around the trigger when Tab leaves either end of a popup that is
    // relocated to the body, and reports it through the OnTabOut callback; see Utils.setupTabOut.
    internal static ValueTask BitUtilsSetupTabOut<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string elementId, string triggerId, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setupTabOut", elementId, triggerId, dotnetObj);
    }


    internal static ValueTask BitUtilsDisposeTabOut(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeTabOut", elementId);
    }


    internal static ValueTask BitUtilsDisposeEscapeGuard(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeEscapeGuard", elementId);
    }


    // Reports, through the OnEscapeVerdict callback, as each Escape goes down inside the root while it claims the key
    // (data-bit-esc), whether it was claimed by something inside the root rather than by the root itself; see
    // Utils.watchEscapeClaim.
    internal static ValueTask BitUtilsWatchEscapeClaim<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(
        this IJSRuntime jsRuntime, string id, ElementReference root, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.watchEscapeClaim", id, root, dotnetObj);
    }

    internal static ValueTask BitUtilsUnwatchEscapeClaim(this IJSRuntime jsRuntime, string id)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.unwatchEscapeClaim", id);
    }


    // Calls OnEscape for each Escape pressed inside the element that nothing inside it had the better claim to -
    // an open dropdown or menu opened from inside it, an input method composing, a control that prevented the
    // key's default; see Utils.watchEscape.
    internal static ValueTask BitUtilsWatchEscape<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string elementId, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.watchEscape", elementId, dotnetObj);
    }

    internal static ValueTask BitUtilsUnwatchEscape(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.unwatchEscape", elementId);
    }


    // Calls OnEscape for each Escape pressed while a layer that covers the page is open, wherever the focus is,
    // as long as nothing had the better claim to the key and the layer is the topmost one; see
    // Utils.watchLayerEscape.
    internal static ValueTask BitUtilsWatchLayerEscape<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string elementId, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.watchLayerEscape", elementId, dotnetObj);
    }

    internal static ValueTask BitUtilsUnwatchLayerEscape(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.unwatchLayerEscape", elementId);
    }


    // Resolves once the exit animation of the element and its direct children has played out, bounded by a
    // timeout; see Utils.waitForAnimations.
    internal static ValueTask BitUtilsWaitForAnimations(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.waitForAnimations", elementId);
    }


    // Reports the end of the transform transition of an element back to .NET, which is when a surface that
    // slides has actually finished sliding.
    internal static ValueTask BitUtilsSetupTransitionEnd<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string elementId, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setupTransitionEnd", elementId, dotnetObj);
    }


    internal static ValueTask BitUtilsDisposeTransitionEnd(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposeTransitionEnd", elementId);
    }


    // Records the element the focus is on right now under the given key, so that a popup which is about to
    // take the focus over can hand it back to whatever opened it once it closes. scopeId names the popup itself,
    // for one whose focus may already be inside it: that focus is no origin, and one stored earlier is kept.
    internal static ValueTask BitUtilsStoreFocus(this IJSRuntime jsRuntime, string key, string? scopeId = null)
    {
        return scopeId is null
            ? jsRuntime.InvokeVoid("BitBlazorUI.Utils.storeFocus", key)
            : jsRuntime.InvokeVoid("BitBlazorUI.Utils.storeFocus", key, scopeId);
    }


    // The same store, reporting whether an origin was stored, which it is not for a focus that was on the body
    // or already inside the scope.
    internal static ValueTask<bool> BitUtilsTryStoreFocus(this IJSRuntime jsRuntime, string key, string? scopeId = null)
    {
        return scopeId is null
            ? jsRuntime.Invoke<bool>("BitBlazorUI.Utils.storeFocus", key)
            : jsRuntime.Invoke<bool>("BitBlazorUI.Utils.storeFocus", key, scopeId);
    }


    // Hands the focus back to the element stored under the given key and forgets it. With onlyWhenLost the
    // focus is only handed back while nothing else holds it, which after the popup was taken out of the page
    // is the case the restore exists for: a focus that has since moved elsewhere belongs to whoever moved it.
    // A focus still inside the element named by scopeId - a popup that stays in the page while it closes - counts
    // as lost too. With preventScroll the page stays where it is, for a popup closed by a link that has just scrolled it.
    internal static ValueTask BitUtilsRestoreFocus(this IJSRuntime jsRuntime, string key, bool onlyWhenLost = true, string? scopeId = null, bool preventScroll = false)
    {
        return preventScroll
            ? jsRuntime.InvokeVoid("BitBlazorUI.Utils.restoreFocus", key, onlyWhenLost, scopeId, preventScroll)
            : jsRuntime.InvokeVoid("BitBlazorUI.Utils.restoreFocus", key, onlyWhenLost, scopeId);
    }


    // The same hand-back, reporting whether the focus was taken care of - handed back, or left where the user put
    // it: false when there was no origin to hand it back to (the focus was on the body when the popup opened) or
    // the origin has left the page, which leaves the caller the focus to place itself.
    internal static ValueTask<bool> BitUtilsTryRestoreFocus(this IJSRuntime jsRuntime, string key, bool onlyWhenLost = true, string? scopeId = null, bool preventScroll = false)
    {
        return preventScroll
            ? jsRuntime.Invoke<bool>("BitBlazorUI.Utils.restoreFocus", key, onlyWhenLost, scopeId, preventScroll)
            : jsRuntime.Invoke<bool>("BitBlazorUI.Utils.restoreFocus", key, onlyWhenLost, scopeId);
    }


    // Drops the element stored under the given key without focusing it, for a component disposed while its
    // popup is still open.
    internal static ValueTask BitUtilsForgetFocus(this IJSRuntime jsRuntime, string key)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.forgetFocus", key);
    }


    // Stops the given element (the page itself when no selector is given) from scrolling while the popup
    // registered under the given key is open. The locks are counted, so a page held by more than one popup
    // is only handed back once the last of them lets go, and the room the scrollbar took is added back as
    // padding so that taking it away does not shift the page sideways - unless the caller is one that has
    // always let the page shift by the width of the scrollbar, which turns the compensation off.
    internal static ValueTask BitUtilsLockScroll(this IJSRuntime jsRuntime, string key, string? selector = null, bool compensate = true)
    {
        return compensate
            ? jsRuntime.InvokeVoid("BitBlazorUI.Utils.lockScroll", key, selector)
            : jsRuntime.InvokeVoid("BitBlazorUI.Utils.lockScroll", key, selector, false);
    }

    // The same hold, taken on an element the caller already has a reference to rather than on one named by a
    // selector - the scroller of an application shell, which no selector of the consumer's is needed to find.
    internal static ValueTask BitUtilsLockScroll(this IJSRuntime jsRuntime, string key, ElementReference scroller)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.lockScroll", key, scroller);
    }


    // The same hold, reporting the scroll offset of the scroller it took, which an absolutely positioned surface
    // laid out inside that scroller is pushed down by. The compensation for the room the scrollbar took can be
    // turned off for the callers that have always let the page shift by its width.
    internal static ValueTask<float> BitUtilsLockScrollWithOffset(this IJSRuntime jsRuntime, string key, string? selector, bool compensate = true)
    {
        return jsRuntime.Invoke<float>("BitBlazorUI.Utils.lockScroll", key, selector, compensate);
    }

    internal static ValueTask<float> BitUtilsLockScrollWithOffset(this IJSRuntime jsRuntime, string key, ElementReference scroller, bool compensate = true)
    {
        return jsRuntime.Invoke<float>("BitBlazorUI.Utils.lockScroll", key, scroller, compensate);
    }


    // Releases the scroll lock held under the given key.
    internal static ValueTask BitUtilsUnlockScroll(this IJSRuntime jsRuntime, string key)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.unlockScroll", key);
    }


    // Opens a surface that holds the page in one call (Utils.openSurface): watches its Escapes (escapeId), records the
    // focus, traps it (trapAnchorId), holds the page (lock) or forwards the gestures to the scroller behind
    // (forwardRootId), takes the overflow of a scroller (takeOverflow), and focuses its content - each step the call it
    // was, for the ones asked for. A scroller is a selector, an ElementReference, or null for the page. Returns the
    // scroll offset of the scroller whose overflow was taken, else 0.
    // The reference is typed and annotated as BitUtilsWatchEscape's is, so a trimmed app keeps the callbacks the watch
    // calls back through it. A surface that sets nothing up until it first opens (BitPanel) names its transition-end
    // element and its Escape guard's root on that open, both told through the same reference.
    internal static ValueTask<float> BitUtilsOpenSurface<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(
        this IJSRuntime jsRuntime, string key, string? escapeId, DotNetObjectReference<T>? dotnetObj, bool surfaceEscape, bool storeFocus,
        string? storeScopeId, string? trapAnchorId, bool @lock, object? lockScroller, string? forwardRootId, object? forwardScroller,
        bool takeOverflow, object? overflowScroller, bool focusFirst, string? focusSelector = null, ElementReference? focusFallback = null,
        string? transitionEndId = null, string? escapeGuardId = null)
        where T : class
    {
        return jsRuntime.Invoke<float>("BitBlazorUI.Utils.openSurface", key, escapeId, dotnetObj, surfaceEscape, storeFocus, storeScopeId, trapAnchorId,
                                       @lock, lockScroller, forwardRootId, forwardScroller, takeOverflow, overflowScroller, focusFirst,
                                       focusSelector, focusFallback, transitionEndId, escapeGuardId);
    }

    // Closes a surface in one call (Utils.closeSurface): the steps of BitUtilsOpenSurface taken back, and the focus handed
    // back while nothing else holds it, a focus still inside restoreScopeId counting as lost.
    internal static ValueTask BitUtilsCloseSurface(this IJSRuntime jsRuntime, string key, string? escapeId, bool surfaceEscape, bool trap, bool unlock, bool stopForward,
                                                   bool giveOverflowBack, bool restoreFocus, string? restoreScopeId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.closeSurface", key, escapeId, surfaceEscape, trap, unlock, stopForward, giveOverflowBack, restoreFocus,
                                    restoreScopeId);
    }


    // Hands the wheel and the touch drag that land on the popup registered under the given key to the given
    // scroller, for the popups that cover the page without holding it: their layer is fixed to the viewport,
    // so a gesture on it is chained to the document rather than to the region an application shell scrolls.
    internal static ValueTask BitUtilsForwardScroll(this IJSRuntime jsRuntime, string key, string rootId, string? selector = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.forwardScroll", key, rootId, selector);
    }

    // The same forwarding, aimed at an element the caller already has a reference to rather than at one named
    // by a selector - the scroller of an application shell, first of all.
    internal static ValueTask BitUtilsForwardScroll(this IJSRuntime jsRuntime, string key, string rootId, ElementReference scroller)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.forwardScroll", key, rootId, scroller);
    }


    // Takes back the gesture forwarding registered under the given key.
    internal static ValueTask BitUtilsStopForwardScroll(this IJSRuntime jsRuntime, string key)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.stopForwardScroll", key);
    }



    internal static ValueTask BitUtilsPreventDefaultKeys(this IJSRuntime jsRuntime, string elementId, string[] keys)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.preventDefaultKeys", elementId, keys);
    }


    internal static ValueTask BitUtilsDisposePreventDefaultKeys(this IJSRuntime jsRuntime, string elementId)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.disposePreventDefaultKeys", elementId);
    }


    internal static ValueTask BitUtilsScrollElementIntoView(this IJSRuntime jsRuntime, string targetElementId, bool focus = false)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.scrollElementIntoView", targetElementId, focus);
    }


    internal static ValueTask BitUtilsScrollToOffset(this IJSRuntime jsRuntime, ElementReference element, double offset, bool horizontal, bool smooth)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.scrollTo", element, offset, horizontal, smooth);
    }


    internal static ValueTask BitUtilsScrollToEnd(this IJSRuntime jsRuntime, ElementReference element, bool horizontal, bool smooth)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.scrollToEnd", element, horizontal, smooth);
    }


    internal static ValueTask BitUtilsScrollToChild(this IJSRuntime jsRuntime, ElementReference element, ElementReference container, int index, double extraOffset, bool horizontal, bool smooth)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.scrollToChild", element, container, index, extraOffset, horizontal, smooth);
    }


    internal static ValueTask BitUtilsRegisterButtonKeys(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.registerButtonKeys", element);
    }


    internal static ValueTask BitUtilsRegisterPreventPointerDown(this IJSRuntime jsRuntime, ElementReference element, bool active, int clickThreshold = 0, string? clickAxis = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.registerPreventPointerDown", element, active, clickThreshold, clickAxis);
    }


    internal static ValueTask BitUtilsRegisterPreventWheel(this IJSRuntime jsRuntime, ElementReference element, bool active, bool verticalOnly)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.registerPreventWheel", element, active, verticalOnly);
    }


    internal static ValueTask BitUtilsRegisterPreventKeys(this IJSRuntime jsRuntime, ElementReference element, string[] keys)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.registerPreventKeys", element, keys);
    }


    internal static ValueTask BitUtilsRegisterNavigationKeys<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] T>(this IJSRuntime jsRuntime, ElementReference element, string[] keys, DotNetObjectReference<T> dotnetObj) where T : class
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.registerNavigationKeys", element, keys, dotnetObj);
    }


    internal static ValueTask BitUtilsRegisterSpinInput(this IJSRuntime jsRuntime, ElementReference element, string[] keys, bool preventShiftWheel)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.registerSpinInput", element, keys, preventShiftWheel);
    }


    internal static ValueTask<BitOverflowMetrics?> BitUtilsGetOverflowMetrics(this IJSRuntime jsRuntime, string containerId, string childSelector)
    {
        return jsRuntime.InvokeJson("BitBlazorUI.Utils.getOverflowMetrics", BitOverflowMetricsJsonContext.Default.BitOverflowMetrics, containerId, childSelector);
    }


    // fromCurrent and culture are the ones of a "char" search (see Utils.focusItem): whether the focused item is searched
    // too, and the culture the search is matched in.
    internal static ValueTask BitUtilsFocusItem(this IJSRuntime jsRuntime, string containerId, string selector, string mode, string? character, bool fromCurrent = false, string? culture = null)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.focusItem", containerId, selector, mode, character, false, fromCurrent, culture);
    }


    internal static ValueTask BitUtilsSelectText(this IJSRuntime jsRuntime, ElementReference element)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.selectText", element);
    }


    internal static ValueTask BitUtilsSetStyle(this IJSRuntime jsRuntime, ElementReference element, string key, string value)
    {
        return jsRuntime.InvokeVoid("BitBlazorUI.Utils.setStyle", element, key, value);
    }
}
