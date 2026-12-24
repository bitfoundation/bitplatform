namespace BitBlazorUI {
    export namespace Utils {

        export let _typedInput: EventTarget | null = null;

        // Follows the element that has been typed in since it took the focus (see isTypedIn). Utils.TypedInput.ts adds it
        // on the document element in the capture phase, for every input and every focusin. The focus coming in starts
        // over, whichever element it comes to, so only the one holding it is ever remembered.
        export function trackTypedInput(e: Event) {
            if (e.type === 'focusin') {
                Utils._typedInput = null;
            } else if (e.target === document.activeElement) {
                Utils._typedInput = e.target;
            }
        }

        // Whether the element holds the focus and has been typed in since it took it. A script that selects the text of
        // an input as the focus comes in, but is set up when the input has the focus already, asks this first: over a
        // slow connection that setup arrives round trips after the input was shown, and selecting what has been typed
        // by then hands it all to the next key to replace.
        export function isTypedIn(element: Element) {
            return Utils._typedInput === element && document.activeElement === element;
        }
    }
}

// bit-trim: markup BitBlazorUI.Utils.registerSelectOnFocus BitBlazorUI.TextField.setupSelectOnFocus
// Kept with the calls that set up a selection on focus, and loaded as the app starts rather than with them: what is typed
// before such a call arrives is the very thing it has to know of.
document.documentElement.addEventListener('input', (e: Event) => BitBlazorUI.Utils.trackTypedInput(e), { capture: true, passive: true });
document.documentElement.addEventListener('focusin', (e: Event) => BitBlazorUI.Utils.trackTypedInput(e), { capture: true, passive: true });
