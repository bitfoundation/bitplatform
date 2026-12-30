namespace BitBlazorUI {
    type TextInput = HTMLInputElement | HTMLTextAreaElement;

    // A text input of the page as it was before the app started: key is what tells it from the others (see keyOf), and
    // index its place among the ones of the same key, of which there were count. The element is let go of once it is
    // replaced with nothing to hand over: it would keep all of the page that was replaced along with it in memory.
    interface PrerenderedInput {
        element: TextInput | null;
        id: string;
        key: string;
        index: number;
        count: number;
    }

    export namespace Utils {

        // Set by the first run of this script: an app loading the modules from two places runs it twice.
        export let _keepsPrerendered: boolean | undefined;

        // The marked inputs of the page (data-bit-prerendered) and the address they were found at.
        let inputs: PrerenderedInput[] = [];
        let address = '';

        // The marked input holding the focus, still named once the app has replaced it, until the user or a script
        // puts the focus somewhere else.
        let focused: TextInput | null = null;

        // The input that focus was handed over to.
        let refocused: TextInput | null = null;

        const textInputs = (root: ParentNode) => Array.from(root.querySelectorAll<TextInput>('input, textarea'));

        // The address without its fragment: a jump to an anchor of the page is still that page.
        const currentAddress = () => location.href.split('#')[0];

        // What an input and the one replacing it have in common. Their ids are not: a generated one differs between the
        // two renders.
        const keyOf = (input: TextInput) => JSON.stringify([
            input.tagName, input.type, input.name, input.classList[0], input.placeholder, input.inputMode,
            input.getAttribute('autocomplete'), input.getAttribute('aria-label'), input.labels?.[0]?.textContent?.trim()
        ]);

        // What the user (or the browser's autofill) wrote into an input: its text once it is neither the one it was
        // rendered with nor the one the focus swapped in (see takeFocus). An emptied input has none, so the value the
        // app starts with stands.
        const typedText = (input: TextInput) =>
            input.value !== input.defaultValue && input.value !== input.getAttribute('data-bit-focus-value') ? input.value : '';

        // The elements are kept rather than their texts: one taken out of the page still holds its text and its caret.
        export function keepPrerendered() {
            const all = textInputs(document).map(element => ({ element, key: keyOf(element) }));
            const counts = new Map<string, number>();

            const found = all.map(({ element, key }) => {
                const index = counts.get(key) ?? 0;
                counts.set(key, index + 1);

                return { element, key, index };
            });

            inputs = found.filter(i => i.element.hasAttribute('data-bit-prerendered'))
                          .map(i => ({ ...i, id: i.element.id, count: counts.get(i.key)! }));

            address = currentAddress();

            focused = inputs.find(i => i.element === document.activeElement)?.element ?? null;
        }

        // An input that arrived after the script ran (a streamed render, an enhanced navigation) is met as it is used.
        export function notePrerendered(e: Event) {
            const input = e.composedPath()[0] as TextInput;
            const isMarked = input instanceof Element && input.hasAttribute('data-bit-prerendered');

            if (isMarked && (address !== currentAddress() || !inputs.some(i => i.element === input))) keepPrerendered();

            if (e.type === 'focusin') focused = isMarked ? input : null;
        }

        // Once the microtask runs, an input the app has replaced is out of the page, and one the user left is not.
        export function leavePrerendered() {
            const left = focused;

            queueMicrotask(() => {
                if (left && focused === left && left.isConnected && left !== document.activeElement) focused = null;
                if (refocused !== document.activeElement) refocused = null;
            });
        }

        // The user pressed somewhere else since the input was replaced, so its focus is not one to give back anymore. A key
        // is no such sign: it is one more typed into the input, on its way to be handed over.
        export function forgetReplacedFocus() {
            if (focused && !focused.isConnected) focused = null;
        }

        // Hands what was typed into the prerendered inputs of a component over to the ones that have just replaced them,
        // along with the caret and the focus. The text is raised as the events typing it would have raised, so it is
        // bound, validated and debounced like any other.
        // Answers whether an auto focus of the component has to be left out: the prerendered inputs had theirs as the page
        // was shown, and the user has moved on to another one since.
        export function takeOverPrerendered(root: HTMLElement): boolean {
            if (address !== currentAddress()) inputs = [];
            if (!root || !inputs.length) return false;

            const replaced = inputs.filter(i => !i.element?.isConnected);

            for (const input of replaced) {
                if (input.element && input.element !== focused && !typedText(input.element)) input.element = null;
            }

            const pending = replaced.filter(i => i.element);

            if (pending.length) {
                for (const input of textInputs(root)) {
                    const from = findReplaced(input, pending);
                    if (!from?.element) continue;

                    inputs.splice(inputs.indexOf(from), 1);
                    pending.splice(pending.indexOf(from), 1);

                    takeOver(input, from.element);
                }
            }

            const user = focused ?? refocused;

            return user !== null && !root.contains(user) && textInputs(root).some(i => findReplaced(i, replaced));
        }

        // The input the given one replaced: the one of the same id, where the app gave it one, or the one of the same
        // key and the same place among those of that key. Where their number differs there is no telling which is
        // which, and a text is rather lost than put into the wrong input.
        function findReplaced(input: TextInput, replaced: PrerenderedInput[]) {
            const sameId = input.id && replaced.find(i => i.id === input.id);
            if (sameId) return sameId;

            const key = keyOf(input);
            const candidates = replaced.filter(i => i.key === key);
            if (!candidates.length) return undefined;

            const current = textInputs(document).filter(i => keyOf(i) === key);

            return candidates.find(i => i.count === current.length && i.index === current.indexOf(input));
        }

        function takeOver(input: TextInput, from: TextInput) {
            const text = typedText(from);
            const { selectionStart, selectionEnd, selectionDirection } = from;

            if (from === focused) {
                focused = null;

                const active = document.activeElement;
                if (!active || active === document.body) {
                    refocused = input;
                    input.focus({ preventScroll: true });
                }
            }

            if (!text || input.disabled || input.readOnly) return;

            const isFocused = input.matches(':focus');

            input.value = text;

            if (isFocused && selectionStart !== null) {
                try {
                    input.setSelectionRange(selectionStart, selectionEnd, selectionDirection ?? undefined);
                } catch {
                    // Selection APIs are not available on every input type.
                }
            }

            input.dispatchEvent(new Event('input', { bubbles: true }));

            if (isFocused) {
                raiseOwedChange(input, text);
            } else {
                input.dispatchEvent(new Event('change', { bubbles: true }));
            }
        }

        // The text of the input still being typed in is not finished, so its change event waits for the end of the edit,
        // as it does for any other. The browser owes none for a text a script wrote, so unless the user types on (and the
        // browser raises its own) it is raised here: ahead of the blur, and of the submit an Enter leads to.
        function raiseOwedChange(input: TextInput, text: string) {
            const controller = new AbortController();
            const { signal } = controller;

            const raise = () => {
                controller.abort();
                if (input.isConnected) input.dispatchEvent(new Event('change', { bubbles: true }));
            };

            input.addEventListener('change', () => controller.abort(), { signal });

            window.addEventListener('blur', e => {
                if (e.target === input) raise();
            }, { capture: true, signal });

            window.addEventListener('keypress', e => {
                if (e.target === input && e.key === 'Enter' && input.tagName === 'INPUT' && !e.defaultPrevented && input.value === text) raise();
            }, { signal });
        }
    }
}

// bit-trim: markup data-bit-prerendered
// Kept wherever an input can be marked, and loaded ahead of the app's start, while the prerendered inputs are still there.
namespace BitBlazorUI {
    if (!Utils._keepsPrerendered) {
        Utils._keepsPrerendered = true;

        window.addEventListener('focusin', Utils.notePrerendered, true);
        window.addEventListener('input', Utils.notePrerendered, true);
        window.addEventListener('focusout', Utils.leavePrerendered, true);
        window.addEventListener('pointerdown', Utils.forgetReplacedFocus, true);

        Utils.keepPrerendered();
    }
}
