namespace BitBlazorUI {
    export namespace Utils {

        // The steps of opening a surface that holds the page - a modal, a panel, a dialog - in one call, and of closing
        // it in one, rather than a round trip each: on a circuit every step waited for the one before it, so a surface
        // opened after four or five of them. Each step is the function it was, in the order it was taken; the component
        // decides which ones a surface takes, as it did, and passes the rest as null or false. The one step no component
        // decides is its place among the open ones, which the page itself tells (Utils.stackSurface). Drag stays a call of
        // its own: few surfaces are dragged, and naming it here would keep its script in every app that opens one.

        // Opens a surface: puts it over the ones already open (Utils.stackSurface), watches its Escapes, records the
        // focus it takes over, traps the focus, holds the page or forwards the gestures that land on it, takes the
        // overflow of the scroller it is laid out in, and focuses its content.
        // Returns the scroll offset of that scroller where the overflow was taken (offsetScroller), else 0.
        export function openSurface(
            key: string,
            // The root whose Escapes are watched (Utils.watchEscape), or null; a surface that answers them itself has them
            // set up as a surface's instead (Utils.setupSurfaceEscape).
            escapeId: string | null,
            dotnetObj: DotNetObject | null,
            surfaceEscape: boolean,
            // Whether the focus is recorded under the key, to be handed back on close (Utils.storeFocus), and the element
            // a focus already inside of is no origin (its scopeId), or null.
            storeFocus: boolean,
            storeScopeId: string | null,
            // The anchor of the focus trap set up on the key's element (Utils.setupFocusTrap), or null for no trap.
            trapAnchorId: string | null,
            // Whether the page is held (Utils.lockScroll), and the scroller held: a selector, an element, or null for the page.
            lock: boolean,
            lockScroller: string | HTMLElement | null,
            // The root whose gestures are forwarded to the scroller behind (Utils.forwardScroll), or null.
            forwardRootId: string | null,
            forwardScroller: string | HTMLElement | null,
            // Whether the overflow of a scroller is taken, without the scrollbar's room given back, reporting its offset.
            takeOverflow: boolean,
            overflowScroller: string | HTMLElement | null,
            // Whether the content of the key's element takes the focus (Utils.focusFirstElement), what it looks for first
            // and what takes it when nothing does.
            focusFirst: boolean,
            focusSelector: string | null,
            focusFallback: HTMLElement | null,
            // What a surface that sets up nothing until it first opens (a panel) sets up then, for the rest of its life:
            // the element whose transform transition reports its end (Utils.setupTransitionEnd) and the root whose
            // Escapes are guarded (Utils.setupEscapeGuard), each told through the reference above, or null. Set up ahead
            // of the focus moving in, so the first press in the surface finds the guard.
            transitionEndId: string | null = null,
            escapeGuardId: string | null = null): number {
            Utils.stackSurface();

            if (dotnetObj) {
                if (transitionEndId) {
                    Utils.setupTransitionEnd(transitionEndId, dotnetObj);
                }

                if (escapeGuardId) {
                    Utils.setupEscapeGuard(escapeGuardId, dotnetObj);
                }
            }

            if (escapeId && dotnetObj) {
                if (surfaceEscape) {
                    Utils.setupSurfaceEscape(escapeId, dotnetObj);
                } else {
                    Utils.watchEscape(escapeId, dotnetObj);
                }
            }

            if (storeFocus) {
                Utils.storeFocus(key, storeScopeId);
            }

            if (trapAnchorId) {
                Utils.setupFocusTrap(key, trapAnchorId);
            }

            if (lock) {
                Utils.lockScroll(key, lockScroller);
            }

            if (forwardRootId) {
                Utils.forwardScroll(key, forwardRootId, forwardScroller);
            }

            const offset = takeOverflow ? Utils.lockScroll(key, overflowScroller, false) : 0;

            if (focusFirst) {
                Utils.focusFirstElement(key, focusSelector, focusFallback);
            }

            return offset;
        }

        // Closes a surface: the steps of openSurface taken back, in the order the component took them back, and the focus
        // handed back to what had it before - while nothing else holds it (Utils.restoreFocus with onlyWhenLost), a focus
        // still inside the element named by restoreScopeId counting as lost. Not a teardown: it moves the focus. The ones it
        // covered are given their layers back as it leaves the screen, whatever took it away (Utils.watchSurfaces).
        export function closeSurface(
            key: string,
            escapeId: string | null,
            surfaceEscape: boolean,
            trap: boolean,
            unlock: boolean,
            stopForward: boolean,
            giveOverflowBack: boolean,
            restoreFocus: boolean,
            restoreScopeId: string | null) {
            if (escapeId) {
                if (surfaceEscape) {
                    Utils.disposeSurfaceEscape(escapeId);
                } else {
                    Utils.unwatchEscape(escapeId);
                }
            }

            if (trap) {
                Utils.disposeFocusTrap(key);
            }

            if (unlock) {
                Utils.unlockScroll(key);
            }

            if (stopForward) {
                Utils.stopForwardScroll(key);
            }

            if (giveOverflowBack) {
                Utils.unlockScroll(key);
            }

            if (restoreFocus) {
                // A surface closed while a key is being pressed - an Enter answered in a field of it, which WebAssembly
                // handles synchronously inside the keydown - would hand the focus back to whatever opened it before the
                // press is over, and the keypress of the same press would then activate that button and open the
                // surface again. Such a restore waits for the press to be over, as the round trips the close was made
                // of used to make it wait.
                const restore = () => Utils.restoreFocus(key, true, restoreScopeId);
                if (typeof window !== 'undefined' && window.event instanceof KeyboardEvent) {
                    setTimeout(restore, 0);
                } else {
                    restore();
                }
            }
        }
    }
}
