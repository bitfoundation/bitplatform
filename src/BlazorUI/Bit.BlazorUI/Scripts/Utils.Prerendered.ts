namespace BitBlazorUI {
    type TextInput = HTMLInputElement | HTMLTextAreaElement;

    // A text input of the page as it was before the app started, and the places it had among the ones like it (see
    // placesOf). The element is let go of once it is replaced with nothing to hand over: it would keep all of the page
    // that was replaced along with it in memory.
    interface PrerenderedInput {
        element: TextInput | null;
        places: string[];
        // Whether the app has asked for what was replaced and found no use for this one, or had the time to.
        unclaimed: boolean;
    }

    // What was typed into a prerendered input: nothing where its text is the one it held anyway.
    interface PrerenderedEdit {
        text: string;
        held: string;
        start: number | null;
        end: number | null;
        direction: 'forward' | 'backward' | 'none' | null;
        // Whether it was the user who put the caret where it is.
        touched: boolean;
    }

    interface PrerenderedState {
        // The marked inputs of the page (data-bit-prerendered), the ones replaced since at the end, and the address they
        // were found at.
        inputs: PrerenderedInput[];
        address: string;
        // The marked input holding the focus, still named once the app has replaced it, until the user or a script
        // puts the focus somewhere else.
        focused: TextInput | null;
        // The input that focus was handed over to, or is once it can take it.
        refocused: TextInput | null;
        // The text inputs written into by the user, or by the browser's autofill.
        typed: WeakSet<Element>;
        // What the user has pressed on, or pressed a key in: an input the page focused itself is not among them.
        touched: WeakSet<EventTarget>;
        // Sees the inputs coming and going, and the page being left, for as long as any input is kept.
        changes: MutationObserver;
    }

    export namespace Utils {

        // Set by the first run of this script: an app loading the modules from two places runs it twice, and the functions of
        // the second run go on with what the first one has kept.
        export let _prerendered: PrerenderedState | undefined;

        const textInputs = (root: ParentNode) => Array.from(root.querySelectorAll<TextInput>('input, textarea'));

        // The address without its fragment: a jump to an anchor of the page is still that page.
        const currentAddress = () => location.href.split('#')[0];

        // What an input and the one replacing it have in common. Their ids are not: a generated one differs between the
        // two renders.
        const keyOf = (input: TextInput) => JSON.stringify([
            input.tagName, input.type, input.name, input.classList[0], input.placeholder, input.inputMode,
            input.getAttribute('autocomplete'), input.getAttribute('aria-label'), input.labels?.[0]?.textContent?.trim()
        ]);

        // The places of every text input of the page: which one it is of how many of the same key, inside each element around
        // it that has an id - the component's own root among them, where the app gave it an Id - from the nearest one out, and
        // in the whole page. An id generated anew by each render is a place nothing else ever has.
        function placesOf() {
            const counts = new Map<string, number>();

            const inputs = textInputs(document).map(element => {
                const keys = [keyOf(element)];
                for (let el = element.parentElement?.closest('[id]'); el; el = el.parentElement?.closest('[id]')) {
                    keys.splice(-1, 0, `${el.id} ${keys[keys.length - 1]}`);
                }

                const places = keys.map(key => {
                    const place = (counts.get(key) ?? 0) + 1;
                    counts.set(key, place);

                    return { key, place };
                });

                return { element, places };
            });

            return new Map(inputs.map(({ element, places }) =>
                [element, places.map(({ key, place }) => `${place} of ${counts.get(key)} ${key}`)] as const));
        }

        // The text an input was rendered with, as its value reads it: a textarea turns the line endings of Windows into its
        // own, an email or a url input trims it, and the like.
        function renderedText(input: TextInput) {
            const pristine = document.createElement(input.tagName) as TextInput;
            if (input instanceof HTMLInputElement) (pristine as HTMLInputElement).type = input.type;
            pristine.defaultValue = input.defaultValue;

            return pristine.value;
        }

        // What the user (or the browser's autofill) wrote into an input: its text once it is neither the one it was
        // rendered with nor the one the focus swapped in (see takeFocus). An emptied input has none, so the value the
        // app starts with stands.
        function typedText(input: TextInput) {
            if (!Utils._prerendered!.typed.has(input)) return '';

            return input.value !== renderedText(input) && input.value !== input.getAttribute('data-bit-focus-value') ? input.value : '';
        }

        // Finds the marked inputs of the page as it is now. The elements are kept rather than their texts: one taken out of
        // the page still holds its text and its caret, and stays kept until it is handed over.
        export function keepPrerendered() {
            const state = Utils._prerendered!;
            const address = currentAddress();
            const replaced = state.address === address ? state.inputs.filter(i => !i.element?.isConnected) : [];

            const marked: PrerenderedInput[] = [];
            placesOf().forEach((places, element) => {
                if (element.hasAttribute('data-bit-prerendered')) marked.push({ element, places, unclaimed: false });
            });

            state.inputs = [...marked, ...replaced];
            state.address = address;

            state.focused = marked.find(i => i.element === document.activeElement)?.element
                         ?? replaced.find(i => i.element && i.element === state.focused)?.element
                         ?? null;

            // Other inputs arriving (a streamed render) change the places of the ones that are here, and a replaced one
            // nothing has asked for is let go of as the page is left.
            if (state.inputs.length) {
                state.changes.observe(document, { childList: true, subtree: true });
            } else {
                state.changes.disconnect();
            }
        }

        // Keeps the text there is as the script first runs: typed in the meantime, unless the browser may have put it back
        // itself, as it does with the texts of a page that is reloaded or gone back to. One it puts back later on raises no
        // input event, so it is not taken for a typed one either.
        export function keepTypedBefore() {
            const navigation = performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming | undefined;
            if (navigation && navigation.type !== 'navigate' && navigation.type !== 'prerender') return;

            for (const input of textInputs(document)) {
                if (input.hasAttribute('data-bit-prerendered') && input.value !== renderedText(input)) Utils._prerendered!.typed.add(input);
            }
        }

        export function noteChanges(records: MutationRecord[]) {
            const state = Utils._prerendered!;
            const holdsInput = (nodes: NodeList) => Array.from(nodes).some(n =>
                n instanceof Element && (n.matches('input, textarea') || n.querySelector('input, textarea') !== null));

            // The page shown next may have no input at all, and coming back to this one is no time to hand anything over.
            const isLeft = state.address !== currentAddress();

            if (isLeft || !state.inputs.length || records.some(r => holdsInput(r.addedNodes) || holdsInput(r.removedNodes))) {
                Utils.keepPrerendered();
            }
        }

        // An input that arrived after the script ran (a streamed render, an enhanced navigation) is met as it is used.
        export function notePrerendered(e: Event) {
            const state = Utils._prerendered!;
            const input = e.composedPath()[0] as TextInput;
            const isMarked = input instanceof Element && input.hasAttribute('data-bit-prerendered');

            if (e.type === 'input' && input instanceof Element) state.typed.add(input);

            if (isMarked && (state.address !== currentAddress() || !state.inputs.some(i => i.element === input))) Utils.keepPrerendered();

            if (e.type === 'focusin') {
                state.focused = isMarked ? input : null;
                if (state.refocused !== input) state.refocused = null;
            }
        }

        // Once the microtask runs, an input the app has replaced is out of the page, and one the user left is not.
        export function leavePrerendered() {
            const state = Utils._prerendered!;
            const left = state.focused;

            queueMicrotask(() => {
                if (left && state.focused === left && left.isConnected && left !== document.activeElement) state.focused = null;
                if (state.refocused !== document.activeElement) state.refocused = null;
            });
        }

        // The user pressed somewhere else since the input was replaced, so its focus is not one to give back anymore. A key
        // is no such sign: it is one more typed into the input, on its way to be handed over.
        export function forgetReplacedFocus(e: Event) {
            const state = Utils._prerendered!;

            state.touched.add(e.composedPath()[0]);

            if (state.focused && !state.focused.isConnected) state.focused = null;
            if (state.refocused !== document.activeElement) state.refocused = null;
        }

        // An input the page shows from here on may be one the user has just asked for ("Add row"), so what the app has found
        // no input for by now is let go of, rather than put into that one. An input whose component has yet to ask for its
        // text (a round trip after it was replaced) has it kept for one more time.
        export function forgetUnclaimed(e: Event) {
            const state = Utils._prerendered!;

            if (e.type === 'keydown') {
                state.touched.add(e.composedPath()[0]);

                if ((e as KeyboardEvent).key !== 'Enter') return;
            }

            state.inputs = state.inputs.filter(i => i.element?.isConnected || !i.unclaimed);
            for (const input of state.inputs) {
                if (!input.element?.isConnected) input.unclaimed = true;
            }
        }

        // Hands what was typed into the prerendered inputs of a component over to the ones that have just replaced them,
        // along with the caret and the focus. The text is raised as the events typing it would have raised, so it is
        // bound, validated and debounced like any other.
        // Answers whether an auto focus of the component has to be left out: the prerendered inputs had theirs as the page
        // was shown, and the user has moved on to another one since.
        export function takeOverPrerendered(root: HTMLElement): boolean {
            const state = Utils._prerendered;
            if (!state) return false;

            if (state.address !== currentAddress()) state.inputs = [];
            if (!root || !state.inputs.length) return false;

            const replaced = state.inputs.filter(i => !i.element?.isConnected);

            for (const input of replaced) {
                input.unclaimed = true;
                if (input.element && input.element !== state.focused && !typedText(input.element)) input.element = null;
            }

            const pending = replaced.filter(i => i.element);

            const isFocusElsewhere = () => {
                const user = state.focused ?? state.refocused;

                return user !== null && !root.contains(user);
            };

            if (!pending.length && !isFocusElsewhere()) return false;

            const places = placesOf();
            const inputs = textInputs(root);

            for (const input of inputs) {
                const from = findReplaced(places.get(input), pending);
                if (!from?.element) continue;

                state.inputs.splice(state.inputs.indexOf(from), 1);
                pending.splice(pending.indexOf(from), 1);

                takeOver(state, input, from.element);
            }

            return isFocusElsewhere() && inputs.some(i => findReplaced(places.get(i), replaced));
        }

        // The input that had one of the places given, the nearest one first. Where the number of the inputs alike differs
        // there is no telling which is which, and a text is rather lost than put into the wrong input.
        function findReplaced(places: string[] | undefined, replaced: PrerenderedInput[]) {
            for (const place of places ?? []) {
                const found = replaced.find(i => i.places.includes(place));
                if (found) return found;
            }

            return undefined;
        }

        function takeOver(state: PrerenderedState, input: TextInput, from: TextInput) {
            if (from === state.focused) {
                state.focused = null;
                state.refocused = input;
            }

            writeEdit(state, input, {
                text: typedText(from),
                held: from.value,
                start: from.selectionStart,
                end: from.selectionEnd,
                direction: from.selectionDirection,
                touched: state.touched.has(from)
            });
        }

        function writeEdit(state: PrerenderedState, input: TextInput, edit: PrerenderedEdit) {
            // Typed into since it replaced the other one, over a slow connection: that is the newer text.
            if (state.typed.has(input)) return;

            if (state.refocused === input && !input.disabled) giveFocus(state, input);

            // An input the app has yet to enable (a form still loading its data) takes the text once it is.
            if ((edit.text && (input.disabled || input.readOnly)) || (state.refocused === input && input.disabled)) {
                const enabled = new MutationObserver(() => {
                    if (input.disabled || (edit.text && input.readOnly)) return;

                    enabled.disconnect();
                    writeEdit(state, input, edit);
                });
                enabled.observe(input, { attributes: true, attributeFilter: ['disabled', 'readonly'] });

                return;
            }

            const isFocused = input.matches(':focus');

            if (edit.text) input.value = edit.text;

            // In a text not typed in the caret stays where it was as well, but for one the focus has just selected as it is
            // meant to (see takeFocus), unless the user had put the caret somewhere.
            const keepsCaret = edit.text || (input.value === edit.held && (edit.touched || !input.hasAttribute('data-bit-select-focus')));

            if (isFocused && edit.start !== null && keepsCaret) {
                try {
                    input.setSelectionRange(edit.start, edit.end, edit.direction ?? undefined);
                    // The caret is where the user put it, so nothing selects the text anymore (see takeFocus).
                    Utils.noteInput(input as HTMLInputElement);
                } catch {
                    // Selection APIs are not available on every input type.
                }
            }

            if (!edit.text) return;

            input.dispatchEvent(new Event('input', { bubbles: true }));

            if (isFocused) {
                raiseOwedChange(input, edit.text);
            } else {
                input.dispatchEvent(new Event('change', { bubbles: true }));
            }
        }

        function giveFocus(state: PrerenderedState, input: TextInput) {
            const active = document.activeElement;
            if (active === input) return;

            if (!active || active === document.body) {
                input.focus({ preventScroll: true });
            } else {
                state.refocused = null;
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
    if (!Utils._prerendered) {
        Utils._prerendered = {
            inputs: [],
            address: '',
            focused: null,
            refocused: null,
            typed: new WeakSet(),
            touched: new WeakSet(),
            changes: new MutationObserver(records => Utils.noteChanges(records))
        };

        window.addEventListener('focusin', Utils.notePrerendered, true);
        window.addEventListener('input', Utils.notePrerendered, true);
        window.addEventListener('focusout', Utils.leavePrerendered, true);
        window.addEventListener('pointerdown', Utils.forgetReplacedFocus, true);
        window.addEventListener('click', Utils.forgetUnclaimed, true);
        window.addEventListener('keydown', Utils.forgetUnclaimed, true);

        Utils.keepTypedBefore();
        Utils.keepPrerendered();
    }
}
