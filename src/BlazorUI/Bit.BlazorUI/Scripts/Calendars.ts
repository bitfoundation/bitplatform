namespace BitBlazorUI {
    export class Calendars {
        private static _handlers = new Map<string, AbortController>();

        // The watches on the width standalone pickers have to lay their panes out in (watchWidth), by calendar.
        private static _widthWatches = new Map<string, () => void>();

        // The time input a press of the pointer is giving the focus to, until the press is released.
        private static _pressedTimeInput: HTMLInputElement | null = null;

        private static _navKeys = ['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageUp', 'PageDown'];

        // The hour and minute inputs of the time picker a calendar can carry.
        private static _timeInputs = '.bit-cal-tin, .bit-dtp-tin, .bit-dtrp-tin';

        // The field of a picker, which is the only text input of one: the callout of a date picker holds
        // nothing but buttons and the number inputs above.
        private static _fields = '.bit-dtp-inp, .bit-dtrp-inp';

        // Attaches the keydown listeners that prevent the default behavior (scrolling the page) of the keys
        // the calendar and the field of a picker are operated with - the actual keyboard logic runs in the
        // Blazor keydown handlers, which cannot conditionally preventDefault per key. The tab order of a
        // picker's callout is held by the callout itself while it floats as a modal dialog (see the trapFocus
        // of Callouts.toggle), so it is registered and taken back with every open and close.
        // The id is the calendar itself: the root of a standalone one, the callout of a picker. A picker
        // passes the id of its field wrapper as well, since that part of it - the field and the clear
        // button on it - sits outside of the callout the rest of it is in.
        public static setup(id: string, componentId: string | null) {
            Calendars.dispose(id);

            const root = document.getElementById(id);
            if (!root) return;

            const controller = new AbortController();

            root.addEventListener('keydown', e => Calendars.preventScroll(e), { signal: controller.signal });

            // A time input takes the focus with its text selected, so the first digit typed into it replaces the part
            // instead of being appended to it. It is selected here, as the focus lands, rather than from .NET a round
            // trip later: by then the focus may have moved on - a quick Tab or Shift+Tab - and select() pulls it back
            // onto the input in Chromium and WebKit. A read-only input has nothing to replace, so it is left alone.
            root.addEventListener('focusin', e => Calendars.selectTimeInput(e), { signal: controller.signal });

            // A press of the pointer that gives a time input the focus goes on to collapse that selection to a caret at
            // the press point in WebKit, so the release of the press selects the text once more.
            root.addEventListener('mousedown', e => Calendars.notePressedTimeInput(e), { signal: controller.signal });
            root.addEventListener('mouseup', e => Calendars.reselectPressedTimeInput(e), { signal: controller.signal });

            document.getElementById(componentId ?? '')
                ?.addEventListener('keydown', e => Calendars.preventScroll(e), { signal: controller.signal });

            Calendars._handlers.set(id, controller);
        }

        public static dispose(id: string) {
            Calendars.unwatchWidth(id);

            const controller = Calendars._handlers.get(id);
            if (!controller) return;

            controller.abort();
            Calendars._handlers.delete(id);
        }

        // Tells a standalone picker whether its container is too narrow for its panes side by side: the answer for now is
        // returned, and every change of it is reported to OnWidthChange. The panes are measured rather than estimated,
        // since the size of a day, the spacing of a theme and the names of the months all decide how wide they are - so
        // the watch has to start on a picker that shows them side by side. Without panes to fold it only ends the last one.
        public static watchWidth(id: string, dotnetObj: DotNetObject, canFold: boolean) {
            Calendars.unwatchWidth(id);

            const root = document.getElementById(id);
            const panes = root?.querySelector<HTMLElement>('.bit-dtp-grp, .bit-dtrp-grp');
            if (!root || !panes || !canFold) return false;

            // The width the panes were last measured to need side by side: a folded picker has none to measure.
            let needed = Calendars.widthOf(panes);
            // What the picker is known to have been told, or null while a report to it is on its way or was lost.
            let known: boolean | null = Calendars.isNarrowerThan(root, needed) ?? false;
            const initial = known;

            let ended = false;
            let isReporting = false;
            let retry: number | undefined;

            const check = async () => {
                if (ended) return;

                // The picker is gone without its dispose having reached the page, as when its connection was lost.
                if (!root.isConnected) {
                    Calendars.unwatchWidth(id);
                    return;
                }

                if (isReporting) return;

                if (known === false) needed = Calendars.widthOf(panes);

                const isNarrow = Calendars.isNarrowerThan(root, needed);
                if (isNarrow === null || isNarrow === known) return;

                known = null;
                isReporting = true;
                window.clearTimeout(retry);

                const focused = document.activeElement?.closest('.bit-dtp-mwp, .bit-dtp-twp, .bit-dtrp-mwp, .bit-dtrp-twp');
                const isDelivered = await Calendars.reportWidth(dotnetObj, isNarrow, !!focused && root.contains(focused));

                isReporting = false;
                if (ended) return;

                // A report is lost with the connection of a Blazor Server page, so it is made again until it gets through.
                if (!isDelivered) {
                    retry = window.setTimeout(check, 2000);
                    return;
                }

                // The width may have moved on while the report was on its way.
                known = isNarrow;
                check();
            };

            // Its panes tell what the picker needs. The container alone does not tell the room there is for it: one that
            // shrinks to fit its content keeps the width of a folded picker however much room there is around it, so
            // everything it is in is watched, and the window as well.
            // The check waits for a frame of its own: it lays the panes out anew, and on WebAssembly the picker answers its
            // report right away, so the boxes watched here would change from inside the observer's callback - which the
            // browser reports as a "ResizeObserver loop completed with undelivered notifications" error (WebKit as an
            // uncaught one).
            let frame = 0;
            const observer = new ResizeObserver(() => {
                if (frame) return;

                frame = requestAnimationFrame(() => {
                    frame = 0;

                    check();
                });
            });
            observer.observe(panes);
            for (let element = root.parentElement; element; element = element.parentElement) {
                observer.observe(element);
            }
            window.addEventListener('resize', check);

            Calendars._widthWatches.set(id, () => {
                ended = true;
                observer.disconnect();
                cancelAnimationFrame(frame);
                window.clearTimeout(retry);
                window.removeEventListener('resize', check);
            });

            return initial;
        }

        // Whether the report went through. One on its way as the connection drops is never answered, so it counts as lost
        // after a while.
        private static async reportWidth(dotnetObj: DotNetObject, isNarrow: boolean, isFocusInSidePane: boolean) {
            let timeout: number | undefined;

            try {
                return await Promise.race([
                    dotnetObj.invokeMethodAsync('OnWidthChange', isNarrow, isFocusInSidePane).then(() => true),
                    new Promise<boolean>(resolve => timeout = window.setTimeout(() => resolve(false), 10000))
                ]);
            } catch {
                return false;
            } finally {
                window.clearTimeout(timeout);
            }
        }

        // The width the panes take on a single line, however they are laid out now.
        private static widthOf(panes: HTMLElement) {
            const style = panes.style.cssText;

            panes.style.setProperty('width', 'max-content', 'important');
            panes.style.setProperty('flex-wrap', 'nowrap', 'important');
            const width = Calendars.layoutWidthOf(panes);

            panes.style.cssText = style;

            return width;
        }

        // The width of a box with no padding or border, with its fraction and before any transform - or 0 when it has none.
        private static layoutWidthOf(element: HTMLElement) {
            return parseFloat(getComputedStyle(element).width) || 0;
        }

        private static unwatchWidth(id: string) {
            Calendars._widthWatches.get(id)?.();
            Calendars._widthWatches.delete(id);
        }

        // Whether the element cannot grow to the width, or null while it is not laid out at all (a hidden tab). A
        // calendar is as wide as its content, and so may its container be, so neither says how much room there is: a
        // content that would take the whole width, and can wrap down to nothing, is laid out in it for the measurement.
        private static isNarrowerThan(root: HTMLElement, width: number) {
            if (root.offsetWidth === 0) return null;

            const probe = document.createElement('div');
            probe.style.cssText = 'display:flex;flex-wrap:wrap;height:0;overflow:hidden;visibility:hidden';

            // A little more than the width, since the widths of the parts are rounded.
            const parts = 10;
            for (let i = 0; i < parts; i++) {
                const part = document.createElement('div');
                part.style.cssText = `flex:none;width:${(width + 1) / parts}px`;
                probe.appendChild(part);
            }

            root.appendChild(probe);
            const available = Calendars.layoutWidthOf(probe);
            probe.remove();

            return available < width;
        }

        public static focusCell(cellId: string, preventScroll?: boolean) {
            document.getElementById(cellId)?.focus({ preventScroll: !!preventScroll });
        }

        private static selectTimeInput(e: FocusEvent) {
            const input = Calendars.timeInputOf(e.target);
            if (input) Calendars.selectText(input);
        }

        // Only a press that moves the focus onto the input counts: one in an input that already has it places the
        // caret, as a press in any input does.
        private static notePressedTimeInput(e: MouseEvent) {
            const input = e.button === 0 ? Calendars.timeInputOf(e.target) : null;
            Calendars._pressedTimeInput = input && input !== document.activeElement ? input : null;
        }

        private static reselectPressedTimeInput(e: MouseEvent) {
            const input = Calendars._pressedTimeInput;
            Calendars._pressedTimeInput = null;

            // A press released outside the input, or one that left it without the focus, is not a click into it.
            if (!input || e.target !== input || input !== document.activeElement) return;

            // The release's default is prevented too, for an engine that collapses the selection on the release itself.
            e.preventDefault();
            Calendars.selectText(input);
        }

        // The hour or minute input of a calendar's time picker, unless it is read-only or disabled.
        private static timeInputOf(target: EventTarget | null) {
            const input = target as HTMLInputElement | null;
            if (!input || input.tagName !== 'INPUT' || !input.matches(Calendars._timeInputs)) return null;

            return input.readOnly || input.disabled ? null : input;
        }

        private static selectText(input: HTMLInputElement) {
            try {
                input.select();
            } catch { } // an input that takes no selection keeps what it has
        }

        // Which keys the browser has to be stopped from scrolling the page with depends on what holds the
        // focus, since the same key is typed with, navigated with or unused depending on where it lands.
        private static preventScroll(e: KeyboardEvent) {
            const target = e.target as HTMLElement | null;
            if (!target) return;

            // Every button of a picker - the day, month and year cells the grids navigate with the arrows,
            // the headers and the arrows that page them, today, clear, and the spin and meridiem buttons of
            // the time picker - has no use of its own for any of these keys, so scrolling the page is all
            // the browser would do with them. The space bar and Enter are deliberately not among them:
            // those are what presses a button.
            if (target.closest('button')) {
                if (Calendars._navKeys.indexOf(e.key) === -1) return;

                e.preventDefault();
                return;
            }

            const input = target.closest('input');
            if (!input) return;

            // The time inputs step themselves with the arrows and move their caret with Home and End, so
            // only the keys that do nothing there but scroll are stopped.
            if (input.matches(Calendars._timeInputs)) {
                if (e.key !== 'PageUp' && e.key !== 'PageDown' && e.key !== ' ') return;

                e.preventDefault();
                return;
            }

            // The field opens the callout with the very keys the browser scrolls the page with, so a key it
            // has just opened its callout with must not also scroll the page out from under it. The space
            // bar and Enter count only while the field is read-only, which is exactly when nothing is typed
            // with them: there they open the callout of a closed field instead of scrolling the page or
            // submitting the form around it. An editable field types a space and submits with Enter.
            if (!input.matches(Calendars._fields)) return;

            if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
                e.preventDefault();
                return;
            }

            if (!input.readOnly) return;

            if (e.key === ' ' || (e.key === 'Enter' && input.getAttribute('aria-expanded') !== 'true')) {
                e.preventDefault();
            }
        }

    }
}

// bit-lazy: teardown Calendars.dispose
