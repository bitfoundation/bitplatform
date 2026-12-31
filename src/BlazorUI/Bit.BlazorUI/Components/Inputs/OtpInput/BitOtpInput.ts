namespace BitBlazorUI {
    export class OtpInput {
        private static abortControllers: { [key: string]: AbortController } = {};
        // How many times .NET has answered a key of each input, through answerInput and focusAfterInput.
        private static answers = new WeakMap<HTMLInputElement, number>();
        // The input the script moved the focus on from, for each input it moved it to, until .NET answers that key,
        // the user types into the input or the focus leaves it.
        private static advancedFrom = new WeakMap<HTMLInputElement, HTMLInputElement>();

        // The input the script moved the focus on to last, until the focus leaves it.
        private static advancedTo: HTMLInputElement | null = null;
        // How many keys each input has been typed since the focus got to it, or was put on it by an answer of .NET.
        private static typedKeys = new WeakMap<HTMLInputElement, number>();
        // How many times the user has clicked an input of each component, by its root element, and whether a key has been typed
        // since the last of them.
        private static clicks = new WeakMap<Element, { count: number, typed: boolean }>();

        /**
         * The listeners are delegated to the root element instead of being attached to every input, so
         * that a component whose Length changes keeps working without re-registering anything, and so
         * that a single AbortController can detach all of them (plus the WebOTP request) on dispose.
         */
        public static setup(id: string, dotnetObj: DotNetObject, root: HTMLElement, smsAutoFill: boolean) {
            if (!root) return;

            OtpInput.dispose(id);

            const abortCtrl = new AbortController();
            OtpInput.abortControllers[id] = abortCtrl;
            const signal = abortCtrl.signal;

            OtpInput.clicks.delete(root);

            // focusin instead of focus, since only the former bubbles up to the root element.
            root.addEventListener('focusin', (e: Event) => {
                const input = OtpInput.getInput(e);
                if (!input) return;

                OtpInput.typedKeys.set(input, 0);
                input.select();
            }, { signal });

            root.addEventListener('focusout', (e: Event) => {
                const input = OtpInput.getInput(e);
                if (!input) return;

                OtpInput.advancedFrom.delete(input);
                if (OtpInput.advancedTo === input) OtpInput.advancedTo = null;
            }, { signal });

            // A key typed into a box moves the focus on to the next box at once rather than a round trip later, once .NET
            // has taken the key: on Blazor Server the keys typed in the meantime would otherwise land behind the key in
            // the same box, or in the next box over the key .NET writes there as the focus gets to it. .NET still
            // decides what the key writes and where the focus ends up (focusAfterInput). The move waits for the event
            // to reach .NET first, so the box the focus leaves reports its key before its focusout, and it is not made
            // once .NET has answered the key already - on WebAssembly, where .NET runs first, it may have refused it.
            root.addEventListener('input', (e: Event) => {
                const input = OtpInput.getInput(e);
                if (!input) return;

                const clicks = OtpInput.clicks.get(root);
                if (clicks) clicks.typed = true;

                OtpInput.advancedFrom.delete(input);
                if (document.activeElement === input) OtpInput.typedKeys.set(input, (OtpInput.typedKeys.get(input) ?? 0) + 1);

                if ((e as InputEvent).inputType !== 'insertText' || !input.value.trim()) return;

                const answered = OtpInput.answers.get(input) ?? 0;

                // On document, where a listener added while the event is on its way there runs after Blazor's and every other
                // one of the page, rather than in a timer, which a busy page runs after the next key: that key would land
                // behind this one in the same box. A page that stops the event there still lets it get to this listener,
                // where one on window would never hear of it. Only a page that stops it for good gets the timer.
                const onDocumentInput = (ev: Event) => {
                    if (ev === e) advance();
                };
                const advance = () => {
                    document.removeEventListener('input', onDocumentInput);
                    window.clearTimeout(timer);

                    if (signal.aborted) return;
                    if ((OtpInput.answers.get(input) ?? 0) !== answered) return;
                    if (document.activeElement !== input) return;

                    const next = OtpInput.getNext(root, input);
                    if (!next || next.disabled || next.readOnly) return;

                    next.focus();
                    OtpInput.advancedFrom.set(next, input);
                    OtpInput.advancedTo = next;
                };

                document.addEventListener('input', onDocumentInput, { signal });
                const timer = window.setTimeout(advance);
            }, { signal });

            // A click says where the typing goes on, whatever the keys before it still lead to: .NET is told, ahead of the
            // keys typed after it, and the answers to the keys before it leave the focus alone (focusAfterInput). mousedown
            // rather than pointerdown, which a touch that only scrolls the page raises too.
            root.addEventListener('mousedown', (e: MouseEvent) => {
                const input = OtpInput.getInput(e);
                if (!input) return;

                const count = (OtpInput.clicks.get(root)?.count ?? 0) + 1;
                OtpInput.clicks.set(root, { count, typed: false });

                dotnetObj.invokeMethodAsync('ClickInput', OtpInput.getIndex(root, input), count).catch(() => {
                    // the component may already be disposed at this point, which is not an error here.
                });
            }, { signal });

            // The mouseup that ends a click puts the caret where it landed and drops the selection the
            // handler above just made - in WebKit even when the click is the one that brought the focus in.
            // That would leave the caret before the single character the box holds rather than over it, and
            // a Backspace pressed there has nothing to delete, so a box clicked into to correct it would
            // never clear. The default action is swallowed instead: there is no caret to place in a box
            // holding one character, which is the very reason the character is selected to begin with.
            root.addEventListener('mouseup', (e: MouseEvent) => {
                const input = OtpInput.getInput(e);
                if (!input) return;

                e.preventDefault();
                input.select();
            }, { signal });

            // The row of boxes reads as a single field, so the gaps between them (and the separators
            // sitting in those gaps) have to behave like a part of it rather than as dead space. A click
            // that misses a box lands on the input the typing is meant to carry on in, which is the first
            // one left to fill, or on the last one when the code is already complete.
            root.addEventListener('click', (e: Event) => {
                if (OtpInput.getInput(e)) return;

                const target = e.target as HTMLElement;
                if (!target?.closest?.('.bit-otp-iwr')) return;

                const inputs = Array.from(root.querySelectorAll<HTMLInputElement>('input.bit-otp-inp'))
                                    .filter(i => !i.disabled && !i.readOnly);
                if (!inputs.length) return;

                (inputs.find(i => !i.value) ?? inputs[inputs.length - 1]).focus();
            }, { signal });

            // A code is copied as often as it is pasted (out of one tab and into another, out of the page
            // and into an app), and each box being an input of its own is what would otherwise turn a copy
            // into the single character the focused box holds. The whole code goes onto the clipboard
            // instead, which is what a single input holding it would have handed over.
            root.addEventListener('copy', (e: ClipboardEvent) => {
                OtpInput.writeCodeToClipboard(e, root);
            }, { signal });

            // A cut is that same copy, with the code taken out of the inputs afterwards. The clipboard has
            // to be written synchronously here, so the clearing is what is left to the round trip.
            root.addEventListener('cut', (e: ClipboardEvent) => {
                if (!OtpInput.writeCodeToClipboard(e, root)) return;

                dotnetObj.invokeMethodAsync('ClearValue').catch(() => {
                    // the component may already be disposed at this point, which is not an error here.
                });
            }, { signal });

            root.addEventListener('paste', async (e: ClipboardEvent) => {
                const input = OtpInput.getInput(e);
                if (!input) return;

                e.preventDefault();

                const pastedValue = e.clipboardData?.getData('Text');
                if (!pastedValue) return;

                await OtpInput.setValue(dotnetObj, pastedValue, OtpInput.getIndex(root, input));
            }, { signal });

            if (smsAutoFill) {
                OtpInput.setupSmsAutoFill(dotnetObj, signal);
            }
        }

        /**
         * Blurs the input that currently has the focus inside the component, which is what dismisses the
         * virtual keyboard of a phone once the code is complete. Nothing happens when the focus is
         * somewhere else on the page, so a component that filled itself in the background never steals
         * the focus away from what the user is doing.
         */
        public static blur(root: HTMLElement) {
            if (!root) return;

            const active = document.activeElement as HTMLElement;

            if (!active || !root.contains(active)) return;

            active.blur?.();
        }

        /**
         * Moves the focus to the input a horizontal arrow went to, unless the user has moved on from that arrow
         * since. The arrow is acted on two round trips after it was pressed - one for the direction the row is
         * laid out in (see Utils.isRtl), which refuses an arrow a Tab has already overtaken, and this one - and a
         * Tab that arrives between the two, as it does whenever the first is answered quickly, would otherwise
         * have its focus pulled back by the arrow it came after.
         */
        public static focusAfterArrow(input: HTMLInputElement) {
            if (!input) return;

            if (Utils._arrowKeyOvertaken && Utils._arrowKeyTarget && document.activeElement !== Utils._arrowKeyTarget) return;

            input.focus();
        }

        /**
         * Moves the focus to the input .NET has decided a key typed into another one leads to: the next one, or the
         * same one again when the key was refused. The focus is moved only while it is still where that key left it,
         * on the input it was typed into or on the one the script moved it on to (see setup), filled or not: keys
         * typed since have moved it further, and it stays with them. The character of the input is selected even when
         * the focus is there already, so the next key replaces it.
         *
         * keys, when given, is how many keys the input had been typed by that key: more of them since leave the focus to
         * their own answers. Returns whether keys typed since have overtaken this one, so .NET knows the next ones it hears
         * of were typed before the focus was put right, or null when there was no input to act on. text, given along with keys,
         * is what the input shows once that key is its last: a render answering an earlier key may have written over it, which
         * Blazor does not know of.
         *
         * clicks, when given, is how many clicks .NET had heard of by that key: one more since leaves the focus where the user
         * put it, and the keys typed after it are the ones that have overtaken this one.
         */
        public static focusAfterInput(to: HTMLInputElement, from: HTMLInputElement, keys: number | null, text: string | null, clicks: number | null): boolean | null {
            if (!to || !from) return null;

            OtpInput.answerInput(from);

            const clicked = OtpInput.clicks.get(from.closest('.bit-otp')!);
            if (clicks !== null && clicked && clicks < clicked.count) return clicked.typed;

            const active = document.activeElement as HTMLInputElement;
            if (active === from) {
                if (keys !== null && (OtpInput.typedKeys.get(from) ?? 0) > keys) return true;
            } else if (OtpInput.advancedFrom.get(active) !== from) {
                return active !== null && active === OtpInput.advancedTo &&
                       active.closest('.bit-otp-iwr') === from.closest('.bit-otp-iwr');
            }

            if (keys !== null && from.value !== (text ?? '')) from.value = text ?? '';

            OtpInput.advancedFrom.delete(active);
            to.focus();
            to.select();
            OtpInput.typedKeys.set(to, 0);

            return false;
        }

        /**
         * Moves the focus to the input the typing goes on in after a whole code was written into another one, as long as
         * the focus is inside the component: a code handed over from the prerendered page, or filled in by a browser
         * extension, does not take it from where the user is by then.
         */
        public static focusAfterCode(to: HTMLInputElement, from: HTMLInputElement) {
            if (!to || !from) return;

            const active = (from.getRootNode() as Document | ShadowRoot).activeElement;
            if (!active || !from.closest('.bit-otp')?.contains(active)) return;

            to.focus();
        }

        /**
         * Tells the script that .NET has refused the key just typed into an input, while the event of that key is still on
         * its way (on WebAssembly, where .NET runs within it), so the focus is not moved on to come right back.
         */
        public static answerInput(input: HTMLInputElement) {
            if (!input) return;

            OtpInput.answers.set(input, (OtpInput.answers.get(input) ?? 0) + 1);
        }

        /**
         * Submits the form the component sits in the way pressing Enter would. requestSubmit rather than
         * submit, since only the former runs the constraint validation and raises the submit event, which
         * is the one an EditForm listens to.
         */
        public static submit(root: HTMLElement) {
            const form = root?.closest('form');
            if (!form || typeof form.requestSubmit !== 'function') return;

            form.requestSubmit();
        }

        public static dispose(id: string) {
            const ac = OtpInput.abortControllers[id];
            if (!ac) return;

            ac.abort();
            delete OtpInput.abortControllers[id];
        }

        private static getInput(e: Event): HTMLInputElement | null {
            const target = e.target as HTMLInputElement;

            return target?.tagName === 'INPUT' && target.classList.contains('bit-otp-inp') ? target : null;
        }

        /**
         * Puts the whole code on the clipboard of the event, and reports whether it did. A code that is
         * not shown is left alone (the boxes are holding a masking character rather than the code, and a
         * password input refuses to be copied for the very same reason), and so is an empty one.
         */
        private static writeCodeToClipboard(e: ClipboardEvent, root: HTMLElement): boolean {
            if (!OtpInput.getInput(e)) return false;
            if (!e.clipboardData) return false;

            // A code that is not shown is kept off the clipboard altogether rather than only being left to
            // the browser: what the boxes hold is the masking character, and handing that over is neither
            // of any use nor what the password input this reproduces would do.
            if (root.dataset.bitOtpNocopy === 'true') {
                e.preventDefault();
                return false;
            }

            const code = Array.from(root.querySelectorAll<HTMLInputElement>('input.bit-otp-inp'))
                              .map(i => i.value)
                              .join('');
            if (!code) return false;

            e.clipboardData.setData('text/plain', code);
            e.preventDefault();

            return true;
        }

        private static getNext(root: Element | null, input: HTMLInputElement): HTMLInputElement | undefined {
            if (!root) return undefined;

            const inputs = Array.from(root.querySelectorAll<HTMLInputElement>('input.bit-otp-inp'));
            const index = inputs.indexOf(input);

            return index < 0 ? undefined : inputs[index + 1];
        }

        private static getIndex(root: HTMLElement, input: HTMLInputElement): number {
            const inputs = Array.from(root.querySelectorAll('input.bit-otp-inp'));

            return Math.max(inputs.indexOf(input), 0);
        }

        private static async setValue(dotnetObj: DotNetObject, value: string, index: number) {
            try {
                await dotnetObj.invokeMethodAsync("SetValue", value, index);
            } catch (e) {
                // the component may already be disposed at this point, which is not an error here.
            }
        }

        private static setupSmsAutoFill(dotnetObj: DotNetObject, signal: AbortSignal) {
            // The WebOTP API is only available to a secure top level browsing context, and the credential
            // management API it hangs off of is missing altogether outside of one, so asking for the
            // feature alone is not enough to know that the call below can be made.
            if (!('OTPCredential' in window)) return;
            if (!navigator.credentials?.get) return;
            if (window.top !== window.self) return;

            try {
                navigator.credentials.get({
                    otp: { transport: ['sms'] },
                    signal: signal
                } as any).then(async (otp: any) => {
                    if (!otp?.code) return;

                    await OtpInput.setValue(dotnetObj, otp.code, 0);
                }).catch(() => {
                    // the request is aborted on dispose and rejected when the user dismisses it.
                });
            } catch (e) {
                // a browser that rejects the request synchronously (an insecure context above all) must
                // not take the rest of the component down with it.
            }
        }
    }
}

// bit-lazy: teardown OtpInput.dispose
