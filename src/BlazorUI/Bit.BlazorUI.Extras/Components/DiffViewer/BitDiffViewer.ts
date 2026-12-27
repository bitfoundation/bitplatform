namespace BitBlazorUI {
    // The sideways scroll of a BitDiffViewer (BL-55 §8). A row holds both sides, so a side cannot scroll on its own the way
    // a box does: each side has one scroll bar under the lines instead, as wide as its longest line, and its scroll moves
    // the text of that side's cells by a variable on the body (--bit-dfv-sxo, -sxn, -sxi), which costs no render. A
    // sideways wheel or touch swipe over a side scrolls that side's bar, and so do the arrow keys on the focused bar. The
    // bars and the code are laid out left to right whatever the page reads, so the offset is a plain scrollLeft.
    //
    // The keys of the changes and the folds (BL-55 §6) are heard here too: F7 and Shift+F7 anywhere in the viewer, taken
    // from the browser (Firefox and Chromium offer caret browsing on F7), and Enter on a fold's row. A row the focus moves
    // to is told to the viewer, so a move to a change starts from the row the user is on, however they got there.
    //
    // And the parts of acting on a change (BL-55 §7): the Revert and Take buttons of a change join the tab order while the
    // focus is on their row, and a selection started on one side's text keeps to that side. A selection is also kept where a
    // render draws its lines again, as it does once the colors of a long text are found.
    export class DiffViewer {
        private static _viewers = new Map<string, { root: HTMLElement, stop: () => void }>();

        public static setup(id: string, root: HTMLElement, dotnetObj: DotNetObject) {
            DiffViewer.dispose(id);
            if (!root) return;

            // The row of the grid an element is in, and its place among all the rows (aria-rowindex, from 1), which the
            // viewer writes on each row it draws.
            const rowOf = (target: EventTarget | null) => {
                const el = target as Element | null;
                const row = el && el.closest ? el.closest('.bit-dfv-lst [aria-rowindex]') as HTMLElement | null : null;
                return row && root.contains(row) ? row : null;
            };
            const indexOf = (row: HTMLElement | null) => row ? parseInt(row.getAttribute('aria-rowindex') || '0', 10) - 1 : -1;

            const onKeyDown = (e: KeyboardEvent) => {
                if (e.defaultPrevented || e.altKey || e.ctrlKey || e.metaKey) return;
                const target = e.target as Element | null;

                if (e.key === 'F7') {
                    // A move from the lines takes the focus to the change's first row; one from a button or a scroll bar
                    // leaves the focus where it is.
                    const inGrid = !!(target && target.closest && target.closest('.bit-dfv-lst'));
                    e.preventDefault();
                    Utils.notifyDotNet(dotnetObj, 'GoToChange', !e.shiftKey, indexOf(rowOf(target)), inGrid);
                } else if (e.key === 'Enter' && !e.shiftKey) {
                    // Only on the fold's row itself: on one of its buttons, Enter is the button's own click.
                    const row = rowOf(target);
                    if (!row || row !== target || !row.querySelector('.bit-dfv-fld')) return;
                    e.preventDefault();
                    Utils.notifyDotNet(dotnetObj, 'Expand', indexOf(row));
                }
            };

            // The buttons of a change (Revert, Take) are in the tab order only while the focus is on their row or in it, so
            // the grid stays one tab stop and Tab from a change's first row reaches them.
            let actionRow: HTMLElement | null = null;
            const setActions = (row: HTMLElement, on: boolean) => {
                row.querySelectorAll('.bit-dfv-act').forEach(b => b.setAttribute('tabindex', on ? '0' : '-1'));
            };

            const onFocusIn = (e: FocusEvent) => {
                const row = rowOf(e.target);
                if (actionRow && row !== actionRow) setActions(actionRow, false);
                actionRow = row;
                // The same row too: its buttons may have been drawn since the focus was last on it.
                if (row) setActions(row, true);

                const index = indexOf(row);
                if (index >= 0) Utils.notifyDotNet(dotnetObj, 'RowFocused', index);
            };

            const onFocusOut = (e: FocusEvent) => {
                const next = e.relatedTarget as Node | null;
                if (!actionRow || (next && actionRow.contains(next))) return;
                setActions(actionRow, false);
                actionRow = null;
            };

            // A render draws every button out of the tab order, so the buttons it puts into the row the focus is on - an
            // action that left a change on that row, Actions turned on - are put into it again. A row gone from the page,
            // or one the focus left without a focusout (its focused button removed), has its buttons out of it.
            const onRowsChanged = () => {
                if (!actionRow) return;
                const active = document.activeElement;
                const focused = actionRow.isConnected && !!active && actionRow.contains(active);
                setActions(actionRow, focused);
                if (!focused) actionRow = null;
            };

            // The selection, while an end of it is in a line of the viewer. A line drawn again in other colors has new text
            // nodes, which would leave the selection empty, so an end in a line is noted by its row, its side and how many
            // characters into the text it is. An end elsewhere stays where it is.
            type End = { node: Node, offset: number, line: { row: string, side: string, text: string, at: number } | null };
            let selected: { anchor: End, focus: End } | null = null;

            const endOf = (node: Node, offset: number): End => {
                const el = (node instanceof Element ? node : node.parentElement);
                const code = el ? el.closest('.bit-dfv-cod') : null;
                const cell = code ? code.closest('[data-bit-dfv-side]') : null;
                const row = rowOf(code);
                if (!code || !cell || !row) return { node, offset, line: null };

                const range = document.createRange();
                range.selectNodeContents(code);
                range.setEnd(node, offset);
                return {
                    node, offset, line: {
                        row: row.getAttribute('aria-rowindex') || '',
                        side: cell.getAttribute('data-bit-dfv-side') || '',
                        text: code.textContent || '',
                        at: range.toString().length
                    }
                };
            };

            const onSelectionChange = () => {
                selected = null;
                const selection = document.getSelection();
                if (!selection || selection.isCollapsed || !selection.anchorNode || !selection.focusNode) return;
                if (!root.contains(selection.anchorNode) && !root.contains(selection.focusNode)) return;

                const anchor = endOf(selection.anchorNode, selection.anchorOffset);
                const focus = endOf(selection.focusNode, selection.focusOffset);
                if (anchor.line || focus.line) selected = { anchor, focus };
            };

            // Where an end is now: at the same character of its line, if the row still shows that line.
            const placeOf = (end: End): [Node, number] | null => {
                const line = end.line;
                if (!line) return end.node.isConnected ? [end.node, end.offset] : null;

                const code = root.querySelector(`.bit-dfv-lst [aria-rowindex="${line.row}"] [data-bit-dfv-side="${line.side}"] .bit-dfv-cod`);
                if (!code || code.textContent !== line.text) return null;

                const texts = document.createTreeWalker(code, NodeFilter.SHOW_TEXT);
                let left = line.at;
                for (let text = texts.nextNode(); text; text = texts.nextNode()) {
                    const length = (text.nodeValue || '').length;
                    if (left <= length) return [text, left];
                    left -= length;
                }
                return [code, 0];
            };

            const keepSelection = () => {
                if (!selected) return;
                const { anchor, focus } = selected;
                const selection = document.getSelection();
                if (!selection || (selection.anchorNode === anchor.node && selection.anchorOffset === anchor.offset &&
                                   selection.focusNode === focus.node && selection.focusOffset === focus.offset)) return;

                const from = placeOf(anchor);
                const to = placeOf(focus);
                // The selection set here is heard as any other, which notes its new ends.
                if (from && to) selection.setBaseAndExtent(from[0], from[1], to[0], to[1]);
                selected = null;
            };

            const observer = new MutationObserver(() => {
                onRowsChanged();
                keepSelection();
            });
            observer.observe(root, { childList: true, subtree: true });

            // A scroll does not bubble, so the bars are heard in the capture phase, all of them through the root, which
            // stays while the bars come and go with the texts.
            const onScroll = (e: Event) => {
                const bar = e.target as HTMLElement | null;
                if (!bar || !bar.classList || !bar.classList.contains('bit-dfv-hsb')) return;
                DiffViewer.apply(bar);
            };

            // The bar of the side an event happened over, when that side has more to scroll to.
            const barOf = (target: EventTarget | null) => {
                const el = target as Element | null;
                const cell = el && el.closest ? el.closest('[data-bit-dfv-side]') : null;
                if (!cell || !root.contains(cell)) return null;
                const side = cell.getAttribute('data-bit-dfv-side');
                const bar = root.querySelector(`.bit-dfv-hsb[data-bit-dfv-side="${side}"]`) as HTMLElement | null;
                return bar && bar.scrollWidth > bar.clientWidth ? bar : null;
            };

            const onWheel = (e: WheelEvent) => {
                if (e.ctrlKey) return;
                let delta = e.deltaX !== 0 ? e.deltaX : (e.shiftKey ? e.deltaY : 0);
                if (delta === 0) return;
                if (e.deltaMode === 1) delta *= 16;
                else if (e.deltaMode === 2) delta *= 400;

                const bar = barOf(e.target);
                if (!bar) return;

                const before = bar.scrollLeft;
                bar.scrollLeft = before + delta;
                // Only a wheel that moved the side is taken from the page: at the side's edge it scrolls what is around.
                if (bar.scrollLeft !== before) e.preventDefault();
            };

            // A touch swipe over a side. Its cells leave a sideways pan to the script (touch-action: pan-y), so the moves
            // of a finger panning sideways come here, and scroll the side's bar; a pan up or down is the list's own
            // scroll, which cancels the pointer. A bar itself scrolls natively.
            let drag: { id: number, x: number, left: number, bar: HTMLElement } | null = null;

            // A selection keeps to the side it starts in: a press on a side's text marks the body with that side, and the
            // stylesheet makes the other side's text unselectable until a press elsewhere.
            const markSelection = (target: Element | null) => {
                const body = root.querySelector('.bit-dfv-bdy') as HTMLElement | null;
                if (!body) return;
                const cell = target && target.closest ? target.closest('.bit-dfv-cel') : null;
                const side = cell && root.contains(cell) ? cell.getAttribute('data-bit-dfv-side') : null;
                if (side === 'o' || side === 'n') body.setAttribute('data-bit-dfv-sel', side);
                else body.removeAttribute('data-bit-dfv-sel');
            };

            const onPointerDown = (e: PointerEvent) => {
                if (e.button === 0) markSelection(e.target as Element | null);
                if (e.pointerType !== 'touch' || drag) return;
                const target = e.target as Element | null;
                if (!target || !target.closest || target.closest('.bit-dfv-hsb')) return;
                const bar = barOf(target);
                if (!bar) return;
                drag = { id: e.pointerId, x: e.clientX, left: bar.scrollLeft, bar };
            };

            const onPointerMove = (e: PointerEvent) => {
                if (!drag || e.pointerId !== drag.id) return;
                drag.bar.scrollLeft = drag.left - (e.clientX - drag.x);
            };

            const onPointerEnd = (e: PointerEvent) => {
                if (drag && e.pointerId === drag.id) drag = null;
            };

            root.addEventListener('scroll', onScroll, true);
            root.addEventListener('wheel', onWheel, { passive: false });
            root.addEventListener('pointerdown', onPointerDown);
            root.addEventListener('pointermove', onPointerMove);
            root.addEventListener('pointerup', onPointerEnd);
            root.addEventListener('pointercancel', onPointerEnd);
            root.addEventListener('keydown', onKeyDown);
            root.addEventListener('focusin', onFocusIn);
            root.addEventListener('focusout', onFocusOut);
            document.addEventListener('selectionchange', onSelectionChange);

            DiffViewer._viewers.set(id, {
                root,
                stop: () => {
                    document.removeEventListener('selectionchange', onSelectionChange);
                    root.removeEventListener('keydown', onKeyDown);
                    root.removeEventListener('focusin', onFocusIn);
                    root.removeEventListener('focusout', onFocusOut);
                    root.removeEventListener('scroll', onScroll, true);
                    root.removeEventListener('wheel', onWheel);
                    root.removeEventListener('pointerdown', onPointerDown);
                    root.removeEventListener('pointermove', onPointerMove);
                    root.removeEventListener('pointerup', onPointerEnd);
                    root.removeEventListener('pointercancel', onPointerEnd);
                    observer.disconnect();
                    drag = null;
                    actionRow = null;
                    selected = null;
                }
            });
        }

        // After a render that drew new bars (a change of the View, whose bars start unscrolled), sets each side's offset to
        // the scroll of its bar, and takes back the offset of a side that has no bar any more.
        public static sync(id: string) {
            const viewer = DiffViewer._viewers.get(id);
            if (!viewer) return;
            const body = viewer.root.querySelector('.bit-dfv-bdy') as HTMLElement | null;
            if (!body) return;

            for (const side of ['o', 'n', 'i']) {
                const bar = body.querySelector(`.bit-dfv-hsb[data-bit-dfv-side="${side}"]`) as HTMLElement | null;
                if (bar) DiffViewer.apply(bar);
                else body.style.removeProperty(`--bit-dfv-sx${side}`);
            }
        }

        public static dispose(id: string) {
            const viewer = DiffViewer._viewers.get(id);
            if (!viewer) return;
            DiffViewer._viewers.delete(id);
            viewer.stop();
        }

        // Moves a side's text to the scroll of its bar, and says how far the bar is scrolled, in percent.
        private static apply(bar: HTMLElement) {
            const side = bar.getAttribute('data-bit-dfv-side');
            const body = bar.closest('.bit-dfv-bdy') as HTMLElement | null;
            if (!side || !body) return;

            const left = Math.max(0, bar.scrollLeft);
            body.style.setProperty(`--bit-dfv-sx${side}`, `${left}px`);

            const max = bar.scrollWidth - bar.clientWidth;
            bar.setAttribute('aria-valuenow', String(max > 0 ? Math.round(Math.min(left, max) / max * 100) : 0));
        }
    }
}

// bit-lazy: teardown DiffViewer.dispose
