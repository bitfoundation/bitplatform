namespace BitBlazorUI {
    export namespace Callouts {

        // A BitCallout's open in one call, and its close in one, rather than a round trip per step (J2 of
        // docs/plans/Performance/03-js-interop-and-scripts.md): on a circuit every step waited for the one before it, so a
        // callout opened by a click was shown, focused and announced only after four or five of them. Each step is the
        // function it was, in the order it was taken; the component decides which ones an open or a close takes, as it did,
        // and passes the rest as null or false. The arguments of the toggle come last, as Callouts.toggle takes them.

        // Hands the keyboard over (setupKeyboard: the focus origin remembered first, before anything moves the focus), shows
        // and places the callout (toggle), holds the page under a modal one, moves the focus - into the content, or onto the
        // trigger an engine left unfocused after the click on it (Utils.focusClickedTrigger) - and writes the popup
        // relationship onto the trigger inside the anchor (Utils.syncAriaPopup). Returns 1 when a focus origin was
        // remembered, plus 2 when the relationship landed on a trigger inside the anchor.
        export function open(
            calloutId: string,
            dotnetObj: DotNetObject,
            storeFocusOrigin: boolean,
            escape: boolean,
            escapeTriggerId: string | null,
            focusTrap: boolean,
            tabOutTriggerId: string | null,
            // The key the page is held under (Utils.lockScroll of the body, the room of the scrollbar not given back),
            // or null.
            lockKey: string | null,
            focusContent: boolean,
            // The anchor whose trigger takes the focus a click did not give it, or null.
            focusTriggerId: string | null,
            // The anchor the popup relationship is written onto, or null to leave it as it is.
            ariaAnchorId: string | null,
            ariaHasPopup: string | null,
            ...toggleArgs: any[]): number {
            const stored = (storeFocusOrigin || escape || focusTrap || !!tabOutTriggerId)
                && Callouts.setupKeyboard(calloutId, dotnetObj, storeFocusOrigin, escape, escapeTriggerId, focusTrap, tabOutTriggerId);

            Callouts.toggle(...(toggleArgs as Parameters<typeof Callouts.toggle>));

            if (lockKey) {
                Utils.lockScroll(lockKey, 'body', false);
            }

            if (focusContent) {
                Utils.focusFirstElement(calloutId);
            } else if (focusTriggerId) {
                Utils.focusClickedTrigger(focusTriggerId);
            }

            const onTrigger = !!ariaAnchorId && Utils.syncAriaPopup(ariaAnchorId, calloutId, true, ariaHasPopup ?? '');

            return (stored ? 1 : 0) | (onTrigger ? 2 : 0);
        }

        // Whether the focus is the callout's to hand back is read first, since hiding the element it sits in is what drops
        // it to the body; then the keyboard is taken back (the focus origin forgotten unless it is about to be handed back
        // to), the page released, the callout hidden (toggle; none passed for one the script has hidden already), the focus
        // handed back - to the origin, else the anchor's trigger - and the relationship written. Returns 2 when the
        // relationship landed on a trigger inside the anchor. Not a teardown: it moves the focus.
        export function close(
            calloutId: string,
            // Whether the focus is handed back where it was inside the callout.
            returnFocus: boolean,
            unlockKey: string | null,
            // The anchor whose trigger takes the focus when no origin was remembered, or null.
            focusAnchorId: string | null,
            ariaAnchorId: string | null,
            ariaHasPopup: string | null,
            ...toggleArgs: any[]): number {
            const restore = returnFocus && Utils.containsActiveElement(calloutId);

            Callouts.disposeKeyboard(calloutId, !restore);

            if (unlockKey) {
                Utils.unlockScroll(unlockKey);
            }

            if (toggleArgs.length) {
                Callouts.toggle(...(toggleArgs as Parameters<typeof Callouts.toggle>));
            }

            if (restore) {
                // A close made inside a keydown - an Enter answered in a field of the callout, which WebAssembly handles
                // synchronously inside the press - would hand the focus to the trigger before the press is over, and the
                // keypress of the same press would activate it and open the callout again. Such a hand-back waits for the
                // press to be over, as the round trips the close was made of used to make it wait (Utils.closeSurface).
                const handBack = () => {
                    if (Utils.restoreFocus(calloutId, true, calloutId) === false && focusAnchorId) {
                        Utils.focusFirstElement(focusAnchorId);
                    }
                };
                if (typeof window !== 'undefined' && window.event instanceof KeyboardEvent) {
                    setTimeout(handBack, 0);
                } else {
                    handBack();
                }
            }

            const onTrigger = !!ariaAnchorId && Utils.syncAriaPopup(ariaAnchorId, calloutId, false, ariaHasPopup ?? '');

            return onTrigger ? 2 : 0;
        }
    }
}
