namespace BitBlazorUI {
    export namespace Utils {

        // How long an option that is not rendered yet is waited for: the render that draws it is a round trip of its own
        // under Blazor Server.
        const optionTimeout = 1000;

        // How long an option that had to be scrolled to is kept in view for after the rows last changed: the list measures
        // itself again with the rows it is now showing and moves them, each time a render - a round trip - later.
        const optionSettleTime = 500;

        // How long all of it may take, for a list whose rows never settle.
        const optionMaxTime = 5000;

        // Scrolls the option of a listbox into view, inside the list and with the list. The list may be virtualized, and the
        // option not rendered: then the list is scrolled to where the option should be, by the options that are there, until
        // it is. A later call takes over from an earlier one, and so does the user scrolling the list. With onlyFocused, a
        // list the focus is not on stays as it is, from the moment the focus leaves it.
        export function showOption(list: HTMLElement, optionId: string, index: number, itemSize: number, onlyFocused = false) {
            if (!list || !optionId) return;

            const isLeft = () => onlyFocused && document.activeElement !== list;
            if (isLeft()) return;

            const el = list as any;
            const call = el.__bitShownOption = {};
            const start = performance.now();
            const controller = new AbortController();
            let deadline = start + optionTimeout;
            let searched = false;
            let rows: string | null = null;

            const step = () => {
                const now = performance.now();

                if (el.__bitShownOption !== call || list.isConnected === false || isLeft() || now > deadline) {
                    controller.abort();
                    return;
                }

                const option = document.getElementById(optionId);

                // One that was there from the start stays where it is.
                if (option && searched === false) {
                    option.scrollIntoView({ block: 'nearest', inline: 'nearest' });
                    return;
                }

                if (searched === false) {
                    searched = true;
                    for (const type of ['wheel', 'touchmove', 'pointerdown']) {
                        list.addEventListener(type, () => { if (el.__bitShownOption === call) el.__bitShownOption = null; },
                                              { passive: true, signal: controller.signal });
                    }
                }

                // Other rows are the answer to the last scroll, and there may be another one to come.
                const first = list.querySelector('[role="option"][aria-posinset]')?.getAttribute('aria-posinset') ?? null;
                if (first !== rows) {
                    rows = first;
                    deadline = Math.min(now + (option ? optionSettleTime : optionTimeout), start + optionMaxTime);
                }

                if (option) {
                    option.scrollIntoView({ block: 'nearest', inline: 'nearest' });
                } else {
                    const top = getOptionTop(list, index, itemSize);
                    if (Math.abs(top - list.scrollTop) > 1) list.scrollTop = top;
                }

                requestAnimationFrame(step);
            };

            step();
        }

        // Where a list has to be scrolled to for an option that is not rendered to end up in the middle of it: from the
        // nearest end of the rows that are, at the height they have.
        function getOptionTop(list: HTMLElement, index: number, itemSize: number) {
            const rows = list.querySelectorAll('[role="option"][aria-posinset]');

            let place = 0;
            let size = itemSize;
            let top = 0;

            if (rows.length > 0) {
                const first = rows[0].getBoundingClientRect();
                const last = rows[rows.length - 1].getBoundingClientRect();
                const start = parseInt(rows[0].getAttribute('aria-posinset')!, 10) - 1;
                const after = index > start;

                size = (last.bottom - first.top) / rows.length || itemSize;
                place = after ? start + rows.length : start;
                top = (after ? last.bottom : first.top) - list.getBoundingClientRect().top - list.clientTop + list.scrollTop;
            }

            top += (index - place) * size - (list.clientHeight - size) / 2;

            return Math.max(0, Math.min(top, list.scrollHeight - list.clientHeight));
        }

        // Looks after a listbox that holds the focus itself and says in data-bit-lbx-active which option is the active one. The
        // option is what aria-activedescendant names while it is rendered: a name of nothing is an error, and a browser may
        // not look at it again once the option is there.
        // It is also shown as the keyboard comes to the list, the way the browser does with an option that takes the focus. A
        // click leaves the list where it is, or the item under the pointer would move away from it. The listeners are
        // garbage-collected with the list, and calling it again only takes the new size.
        export function watchActiveOption(list: HTMLElement, itemSize: number) {
            const el = list as any;
            if (!el) return;

            const watched = el.__bitOptionSize !== undefined;
            el.__bitOptionSize = itemSize;
            if (watched) return;

            const getActive = () => list.getAttribute('data-bit-lbx-active');

            let named: string | null = null;
            const name = () => {
                const optionId = getActive();
                const next = optionId && document.getElementById(optionId) ? optionId : null;
                if (next === named) return;

                named = next;
                if (next) list.setAttribute('aria-activedescendant', next);
                else list.removeAttribute('aria-activedescendant');
            };

            name();
            new MutationObserver(name).observe(list, { childList: true, attributes: true, attributeFilter: ['data-bit-lbx-active'] });

            // Firefox does not make an element :focus-visible that was focused by a click and is then used by the keyboard.
            list.addEventListener('keydown', e => {
                if (/^(Control|Shift|Alt|AltGraph|Meta)$/.test(e.key) === false) list.setAttribute('data-bit-lbx-keys', '');
            });
            for (const type of ['pointerdown', 'blur']) {
                list.addEventListener(type, () => list.removeAttribute('data-bit-lbx-keys'));
            }

            list.addEventListener('focus', () => {
                const optionId = getActive();
                if (!optionId || Utils.hasKeyboardFocus(list) === false) return;

                // The id of an option ends with its place.
                const index = parseInt(optionId.substring(optionId.lastIndexOf('-') + 1), 10);
                if (index >= 0) Utils.showOption(list, optionId, index, el.__bitOptionSize);
            });
        }
    }
}
