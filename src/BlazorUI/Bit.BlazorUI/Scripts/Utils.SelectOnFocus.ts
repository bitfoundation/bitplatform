namespace BitBlazorUI {
    // What is known of a text input since it took the focus. It is kept on the element itself, so it goes with it.
    interface FocusState {
        // Its text as it took the focus, or as the last change event since.
        settled: string;
        // That text of the visit before, when the input was left with another one no change event had committed.
        owed: string | null;
        // Whether it was typed in.
        typed: boolean;
        // Whether its text was selected and the press that may have brought the focus is not over yet.
        justSelected: boolean;
        // The text swapped in as the focus came in, and the one it replaced (see takeFocus).
        swapped: string | null;
        replaced: string;
    }

    type FocusedInput = HTMLInputElement & {
        __bitFocus?: FocusState;
        // The text the last change event committed, and the data-bit-focus-value there was then (see takeFocus).
        __bitCommitted?: { text: string, focusText: string | null } | null;
    };

    export namespace Utils {

        // Set by the first run of this script: an app loading the modules from two places runs it twice.
        export let _selectsOnFocus: boolean | undefined;

        // The text input an event is of, the one inside a shadow tree included; null for anything else.
        export function textInputOf(e: Event): HTMLInputElement | null {
            const target = e.composedPath()[0];

            return target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement ? target as HTMLInputElement : null;
        }

        // Selects the whole text of an input marked with data-bit-select-focus as it takes the focus, so that typing
        // replaces what it holds. It is done from the markup, at the focus event itself, with nothing for .NET to call:
        // a select() sent from there in answer to the focus, or a listener set up after the render that shows the input,
        // arrives round trips late over a slow connection, when the first keys are already in the input or the caret was
        // placed in it - and what was typed by then would be selected, and replaced by the next key.
        // An input whose text reads otherwise while it is edited (BitNumberField's NumberFormat: "$1,234" is edited as
        // "1234") names that text in data-bit-focus-value, and it is swapped in here as well, before the select(), for
        // the same reason. The render .NET makes in answer to the focus carries the text the input held before, which is
        // what it carried already, so it writes nothing; and leaveFocus puts the text back, as long as the swapped one is
        // still what the input holds - anything typed or stepped since is .NET's to render.
        // An input returned to before .NET has answered its last change still names the text of the value before that
        // change, so nothing is swapped over the text just committed.
        export function takeFocus(input: FocusedInput) {
            const last = input.__bitFocus;
            const owed = last && last.settled !== input.value ? last.settled : null;
            const state: FocusState = input.__bitFocus = { settled: '', owed, typed: false, justSelected: false, swapped: null, replaced: '' };

            const focusText = input.getAttribute('data-bit-focus-value');
            const committed = input.__bitCommitted;
            const unanswered = committed && committed.text === input.value && committed.focusText === focusText;

            if (focusText !== null && focusText !== input.value && !unanswered) {
                state.replaced = input.value;
                state.swapped = focusText;
                input.value = focusText;
            }

            state.settled = input.value;

            if (!input.hasAttribute('data-bit-select-focus')) return;

            Utils.selectFocused(input);

            // WebKit puts the caret into an input it focuses for its autofocus attribute after the focus event.
            if (!input.autofocus) return;

            setTimeout(() => {
                if (input.__bitFocus !== state || state.typed || !input.matches(':focus')) return;

                if (input.selectionStart !== null && input.selectionStart === input.selectionEnd) Utils.selectFocused(input);
            });
        }

        // Selects the text of the input holding the focus. An empty one has nothing to select, and the mouseup of the
        // press that focused it is left alone.
        export function selectFocused(input: FocusedInput) {
            if (!input.value) return;

            if (input.__bitFocus) input.__bitFocus.justSelected = true;

            try {
                input.select();
            } catch {
                // Selection APIs are not available on every input type.
            }
        }

        export function leaveFocus(input: FocusedInput) {
            const state = input.__bitFocus;
            if (!state) return;

            state.justSelected = false;

            if (state.swapped !== null && input.value === state.swapped) {
                input.value = state.replaced;
            }

            state.swapped = null;
        }

        // The mark came or went while the input holds the focus. Turned on, it selects the text the way the focus would
        // have, unless that is a text being typed: what was typed before the mark was last taken away was entered by
        // then, and nothing is being typed into a read-only input.
        export function toggleSelectOnFocus(input: FocusedInput) {
            const state = input.__bitFocus;
            if (!state) return;

            if (!input.hasAttribute('data-bit-select-focus')) {
                state.typed = false;
                state.justSelected = false;
            } else if (!state.typed || input.readOnly) {
                Utils.selectFocused(input);
            }
        }

        export function noteInput(input: FocusedInput) {
            if (input.__bitFocus) input.__bitFocus.typed = true;
        }

        export function noteChange(input: FocusedInput) {
            const state = input.__bitFocus;
            if (!state) return;

            state.settled = input.value;
            state.owed = null;

            // The text the swap replaced stands for the very number data-bit-focus-value names, so there is no answer to
            // wait for when it was typed again.
            input.__bitCommitted = input.value === state.replaced
                ? null
                : { text: input.value, focusText: input.getAttribute('data-bit-focus-value') };
        }

        // The click that gives the input its focus ends with a mouseup that puts the caret where it landed and drops the
        // selection again, so that one mouseup is swallowed. Only that one: a press on an input that is already focused
        // places the caret where it lands. The focus of a press is given during the default action of its mousedown, so
        // the input still counts as unfocused in pressInput.
        export function pressInput(input: FocusedInput) {
            if (input.__bitFocus && input.matches(':focus')) input.__bitFocus.justSelected = false;
        }

        export function releaseInput(input: FocusedInput, e: MouseEvent) {
            if (!input.__bitFocus?.justSelected) return;

            input.__bitFocus.justSelected = false;
            e.preventDefault();
        }

        // The text the input held as it last took the focus, or as the last change event since: what the browser compares
        // its text with to tell whether it owes a change event (see TextField.setupMaskedChange).
        export function settledText(input: FocusedInput) {
            return input.__bitFocus ? input.__bitFocus.settled : input.value;
        }

        // The text a change event is still owed against from the visit before this one; null when none is (see
        // TextField.setupMaskedChange).
        export function owedText(input: FocusedInput) {
            return input.__bitFocus ? input.__bitFocus.owed : null;
        }
    }
}

// bit-trim: markup data-bit-select-focus data-bit-focus-value
// Kept wherever an input can be marked, and loaded as the app starts, so an input is selected the first time it is focused.
// The listeners are on the window in the capture phase, ahead of Blazor's: an OnFocus handler placing the caret has the
// last word.
namespace BitBlazorUI {
    if (!Utils._selectsOnFocus) {
        Utils._selectsOnFocus = true;

        const listen = <K extends keyof WindowEventMap>(type: K, listener: (input: HTMLInputElement, e: WindowEventMap[K]) => void) =>
            window.addEventListener(type, e => {
                const input = Utils.textInputOf(e);
                if (input) listener(input, e);
            }, true);

        // Only the input holding the focus is watched.
        const marks = new MutationObserver(records => Utils.toggleSelectOnFocus(records[0].target as HTMLInputElement));

        listen('focus', input => {
            Utils.takeFocus(input);

            marks.disconnect();
            marks.observe(input, { attributes: true, attributeFilter: ['data-bit-select-focus'] });
        });

        listen('blur', input => {
            marks.disconnect();
            Utils.leaveFocus(input);
        });

        listen('input', input => Utils.noteInput(input));
        listen('change', input => Utils.noteChange(input));
        listen('mousedown', input => Utils.pressInput(input));
        listen('mouseup', (input, e) => Utils.releaseInput(input, e));
    }
}
