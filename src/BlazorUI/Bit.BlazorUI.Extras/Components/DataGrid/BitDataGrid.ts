namespace BitBlazorUI {
    export class DataGrid {
        // Infinite scrolling asks .NET for the next batch whenever the end of the rows comes within threshold px of the
        // bottom of the viewport. An IntersectionObserver watches a sentinel rendered after the body for that, rather
        // than the viewport's scroll position being read on scroll: it sees every way the end can come into reach - a
        // scroll, a viewport that grows, rows that shrink (a column widened, a detail row collapsed) - and it never takes
        // a sentinel hidden by an ancestor (display:none, a list swapped out for a map) for one in reach, where a hidden
        // viewport measures 0 all round and so reads as at the end after every batch until the whole data set is loaded.
        // Once the data has ended the sentinel says so (data-bit-dtg-end), and nothing more is asked for.
        public static initInfiniteScroll(viewport: HTMLElement, sentinel: HTMLElement, dotNetRef: DotNetObject, threshold: number) {
            const distance = threshold ?? 200;
            let disposed = false;
            // Guards against firing OnInfiniteScrollNearEndAsync again while a prior invocation is still
            // in flight, which would otherwise overlap loads and duplicate interop on rapid scrolling.
            let pending = false;
            // Set by check(), which is only ever called once a batch has reached the page: the next report the observer
            // delivers is measured on every row the grid holds, so .NET need not ask the page again before it loads.
            let afterLoad = false;
            // The one-shot observers of endInReach still waiting for their frame, each with the resolve of its promise.
            const answers = new Map<IntersectionObserver, (inReach: boolean) => void>();

            const load = (measuredAfterLoad: boolean) => {
                if (disposed || pending || sentinel.hasAttribute('data-bit-dtg-end')) return;
                pending = true;
                // The circuit may disconnect (navigation, refresh) between the disposed check and
                // this async call, so swallow the resulting rejection to avoid unhandled console errors.
                // Only re-check once the load settles if the .NET callback reports more data was
                // appended and remains; otherwise stop, so end-of-data (a no-op load) doesn't spin
                // a load()->invoke->check() loop forever.
                Utils.invokeDotNet<boolean>(dotNetRef, 'OnInfiniteScrollNearEndMeasuredAsync', measuredAfterLoad)
                    .then(
                        (more) => { pending = false; if (more) check(); },
                        () => { pending = false; }
                    );
            };

            const inReach: IntersectionObserverInit = { root: viewport, rootMargin: `0px 0px ${distance}px 0px` };

            const observer = new IntersectionObserver(entries => {
                const measuredAfterLoad = afterLoad;
                afterLoad = false;
                // Only the latest state counts: a batch may carry both the leave and the re-enter of the sentinel.
                if (entries[entries.length - 1].isIntersecting) load(measuredAfterLoad);
            }, inReach);

            const answer = (once: IntersectionObserver, inReach: boolean) => {
                const resolve = answers.get(once);
                if (!resolve) return;
                answers.delete(once);
                once.disconnect();
                if (answers.size === 0) document.removeEventListener('visibilitychange', onHidden);
                resolve(inReach);
            };

            // A hidden page runs no frames, so an observer waiting for one would hold .NET's question - and with it every
            // report - until the page is shown again. Answering "out of reach" has the watcher look again instead, and its
            // observer reports once the page is shown.
            const onHidden = () => {
                if (document.hidden) [...answers.keys()].forEach(once => answer(once, false));
            };

            // An observer reports only a change, so a sentinel still in reach after a batch landed (one too short to
            // fill the viewport) would go unreported. Observing it afresh delivers where it is now, measured once the
            // appended rows are laid out: the next batch loads only while it is still in reach - not once a batch has
            // pushed it out, nor while the grid is hidden. Entries still queued from before are stale and dropped.
            const check = () => {
                if (disposed) return;
                afterLoad = true;
                observer.takeRecords();
                observer.unobserve(sentinel);
                observer.observe(sentinel);
            };

            // Observing delivers where the sentinel is from the start, so a first batch that doesn't fill the viewport
            // keeps loading.
            observer.observe(sentinel);

            return {
                check: () => check(),
                // Whether the end is in reach now, measured the way the watcher measures it, at the next frame. .NET asks
                // before it loads a batch, behind the render of every row it holds, so the answer counts them all - which
                // a report measured before the last batch reached the page does not (see OnInfiniteScrollNearEndAsync).
                // A watcher disposed, or a page hidden, answers "out of reach" rather than leave the question waiting.
                endInReach: () => new Promise<boolean>(resolve => {
                    if (disposed || document.hidden) {
                        resolve(false);
                        return;
                    }
                    const once = new IntersectionObserver(entries => answer(once, entries[entries.length - 1].isIntersecting), inReach);
                    if (answers.size === 0) document.addEventListener('visibilitychange', onHidden);
                    answers.set(once, resolve);
                    once.observe(sentinel);
                }),
                scrollToTop: () => { if (viewport) viewport.scrollTop = 0; },
                dispose: () => {
                    disposed = true;
                    observer.disconnect();
                    [...answers.keys()].forEach(once => answer(once, false));
                }
            };
        }

        // Reports the viewport's horizontal scroll offset and width to .NET so column virtualization
        // can pick the visible column window. rAF-throttled, with a px hysteresis so tiny scroll
        // deltas (well inside the overscan) don't cause interop chatter; a viewport resize always
        // re-reports. RTL browsers use negative scrollLeft - normalized on the .NET side.
        public static initHorizontalScroll(viewport: HTMLElement, dotNetRef: DotNetObject, hysteresis: number) {
            const threshold = hysteresis > 0 ? hysteresis : 100;
            let lastLeft = Number.NEGATIVE_INFINITY;
            let lastWidth = -1;
            let ticking = false;
            let disposed = false;

            const report = () => {
                ticking = false;
                if (disposed) return;
                const left = viewport.scrollLeft;
                const width = viewport.clientWidth;
                // A viewport hidden by an ancestor (display:none) measures 0 wide, which would turn column
                // virtualization off and render every column into a grid nobody can see. It keeps the window
                // it last had instead, and the resize observer re-reports once it is shown again.
                if (width === 0) return;
                if (Math.abs(left - lastLeft) < threshold && width === lastWidth) return;
                lastLeft = left;
                lastWidth = width;
                Utils.notifyDotNet(dotNetRef, 'OnHorizontalScrollAsync', left, width);
            };
            const onScroll = () => {
                if (!ticking) {
                    ticking = true;
                    requestAnimationFrame(report);
                }
            };

            viewport.addEventListener('scroll', onScroll, { passive: true });
            const resizeObserver = typeof ResizeObserver !== 'undefined'
                ? new ResizeObserver(() => { lastLeft = Number.NEGATIVE_INFINITY; onScroll(); })
                : null;
            resizeObserver?.observe(viewport);
            setTimeout(report, 0);

            return {
                dispose: () => {
                    disposed = true;
                    viewport.removeEventListener('scroll', onScroll);
                    resizeObserver?.disconnect();
                }
            };
        }

        // Touch/pen drag-and-drop for row and column reordering. Native HTML5 drag-and-drop (which the
        // grid uses for mouse) does not fire on touch devices, so this drives the same .NET reorder
        // pipeline from pointer events instead. Mouse pointers are ignored here to avoid double-handling.
        // Rows are identified by their data-ri (dataset index) attribute, columns by data-col (column id);
        // both attributes are only rendered while the corresponding reorder feature is enabled.
        public static initPointerReorder(root: HTMLElement, dotNetRef: DotNetObject) {
            let dragging: { kind: 'row' | 'col', from: string } | null = null;
            let overEl: HTMLElement | null = null;
            // The pointer that started the drag. Its originating element captures it so move/up keep
            // firing even when a touch/pen drag leaves the grid (otherwise the drag would silently
            // stall, leaving `dragging` and the drop-target highlight stuck), and move/up/cancel only
            // act for this pointer so a second concurrent touch can't mutate or end the drag.
            let activePointerId: number | null = null;

            const clearOver = () => { overEl?.classList.remove('bit-dtg-drop-target'); overEl = null; };

            const startDrag = (e: PointerEvent, drag: { kind: 'row' | 'col', from: string }) => {
                dragging = drag;
                activePointerId = e.pointerId;
                try { (e.target as HTMLElement).setPointerCapture(e.pointerId); } catch { /* pointer no longer active */ }
                e.preventDefault();
            };

            const onPointerDown = (e: PointerEvent) => {
                if (e.pointerType === 'mouse') return; // mouse uses native HTML5 DnD
                if (dragging) return; // a drag is already in progress on another pointer
                const target = e.target as HTMLElement | null;
                if (!target) return;

                const handle = target.closest('.bit-dtg-drag-handle');
                if (handle) {
                    const row = handle.closest('[data-ri]') as HTMLElement | null;
                    if (!row) return;
                    startDrag(e, { kind: 'row', from: row.getAttribute('data-ri')! });
                    return;
                }

                const hcell = target.closest('.bit-dtg-hcell[data-col]') as HTMLElement | null;
                if (hcell && !target.closest('.bit-dtg-resizer')) {
                    startDrag(e, { kind: 'col', from: hcell.getAttribute('data-col')! });
                }
            };

            const onPointerMove = (e: PointerEvent) => {
                if (!dragging || e.pointerId !== activePointerId) return;
                // elementFromPoint hit-tests the layout under the finger regardless of event capture.
                const under = document.elementFromPoint(e.clientX, e.clientY) as HTMLElement | null;
                const candidate = dragging.kind === 'row'
                    ? under?.closest('[data-ri]') as HTMLElement | null
                    : under?.closest('.bit-dtg-hcell[data-col]') as HTMLElement | null;
                if (candidate !== overEl) {
                    clearOver();
                    if (candidate && root.contains(candidate)) {
                        overEl = candidate;
                        overEl.classList.add('bit-dtg-drop-target');
                    }
                }
            };

            const onPointerUp = (e: PointerEvent) => {
                if (!dragging || e.pointerId !== activePointerId) return;
                const attr = dragging.kind === 'row' ? 'data-ri' : 'data-col';
                const to = overEl?.getAttribute(attr);
                const { kind, from } = dragging;
                dragging = null;
                activePointerId = null;
                clearOver();
                if (to != null && to !== from) {
                    // The circuit may be tearing down mid-drop, which Utils.notifyDotNet lets go of.
                    if (kind === 'row') {
                        Utils.notifyDotNet(dotNetRef, 'OnPointerRowDropAsync', parseInt(from, 10), parseInt(to, 10));
                    } else {
                        Utils.notifyDotNet(dotNetRef, 'OnPointerColumnDropAsync', from, to);
                    }
                }
            };

            const onPointerCancel = (e: PointerEvent) => {
                if (e.pointerId !== activePointerId) return;
                dragging = null;
                activePointerId = null;
                clearOver();
            };

            root.addEventListener('pointerdown', onPointerDown);
            root.addEventListener('pointermove', onPointerMove);
            root.addEventListener('pointerup', onPointerUp);
            root.addEventListener('pointercancel', onPointerCancel);

            return {
                dispose: () => {
                    root.removeEventListener('pointerdown', onPointerDown);
                    root.removeEventListener('pointermove', onPointerMove);
                    root.removeEventListener('pointerup', onPointerUp);
                    root.removeEventListener('pointercancel', onPointerCancel);
                    clearOver();
                }
            };
        }

        // Publishes the height of the sticky header and footer on the viewport as --bit-dtg-head-h/--bit-dtg-foot-h,
        // which the stylesheet turns into scroll padding: whatever the browser scrolls into view inside the viewport
        // (a cell the arrow keys move to, a checkbox reached with Tab) then stops below the header and above the
        // footer instead of under them (WCAG 2.4.11). Both can change height at any time (wrapped titles, a filter
        // row, a footer appearing), and so does the table they sit in, which is what is observed.
        // The width of what is in view of the columns goes with them as --bit-dtg-view-w, which the empty, loading and
        // error messages are laid out in. It is written a frame after it is reported: a message wrapping to its new width
        // changes the height of the viewport, which the observer reporting it would raise as a ResizeObserver loop error.
        // Blazor renders the style attribute of the viewport too (its height, the frozen widths, Styles.Viewport), and
        // drops all of these whenever it writes a new one, with no resize to follow: they are put back as that happens.
        public static observeStickyBands(viewport: HTMLElement) {
            if (!viewport || typeof ResizeObserver === 'undefined') return { dispose: () => { } };

            let width = 0;
            let frame = 0;

            const publishWidth = () => {
                // A hidden viewport has no width; it keeps the last one until it is shown and reported again.
                if (width > 0) viewport.style.setProperty('--bit-dtg-view-w', `${width}px`);
            };

            const update = () => {
                const table = viewport.firstElementChild;
                const header = table?.querySelector<HTMLElement>(':scope > .bit-dtg-header');
                const footer = table?.querySelector<HTMLElement>(':scope > .bit-dtg-footer');
                viewport.style.setProperty('--bit-dtg-head-h', `${header?.offsetHeight ?? 0}px`);
                viewport.style.setProperty('--bit-dtg-foot-h', `${footer?.offsetHeight ?? 0}px`);
            };

            const observer = new ResizeObserver(entries => {
                update();
                width = entries.find(e => e.target === viewport)?.contentRect.width || width;
                cancelAnimationFrame(frame);
                frame = requestAnimationFrame(publishWidth);
            });
            observer.observe(viewport);
            if (viewport.firstElementChild) observer.observe(viewport.firstElementChild);
            update();

            // Its own writes are reported here as well, and find the header's height in place.
            const styleObserver = new MutationObserver(() => {
                if (viewport.style.getPropertyValue('--bit-dtg-head-h')) return;
                update();
                publishWidth();
            });
            styleObserver.observe(viewport, { attributes: true, attributeFilter: ['style'] });

            return {
                dispose: () => {
                    observer.disconnect();
                    styleObserver.disconnect();
                    cancelAnimationFrame(frame);
                }
            };
        }

        // Syncs the "some but not all rows selected" state onto the select-all checkbox.
        // indeterminate is a DOM property with no attribute equivalent, so Blazor markup can't set it.
        public static setIndeterminate(element: HTMLInputElement, value: boolean) {
            if (element) element.indeterminate = value;
        }

        // Puts the focus back into a column header after its column moved: moving an element in the DOM drops the
        // focus it held. The sort button is the header's own control, so it is preferred; a header that is not
        // sortable falls back to its first focusable child (the resize handle).
        public static focusHeader(root: HTMLElement, columnId: string) {
            const header = root?.querySelector<HTMLElement>(`.bit-dtg-header-row .bit-dtg-hcell[data-col="${CSS.escape(columnId)}"]`);
            if (!header) return;
            const target = header.querySelector<HTMLElement>('button.bit-dtg-htext')
                ?? Utils.firstFocusable(header);
            target?.focus();
        }

        // Moves the focus into an editor that has just opened, so Enter/F2, a double-click or the Edit button
        // leave the user typing rather than on a cell (or a button) that no longer holds the control. A blank
        // column id means the row's first editor. Only the cells of this grid count, not those of a grid nested
        // in a detail row. Text is selected, so typing replaces the value the way it does in a spreadsheet.
        // An editor opened by typing into its cell (typed) takes the keys gathered while it was opening instead -
        // see the cell key guard - and an input event tells .NET about them as if they had been typed into it.
        public static focusEditor(root: HTMLElement, columnId: string, typed?: boolean) {
            if (!root) return;
            const gathered = typedText.get(root);
            const text = gathered?.text;
            typedText.delete(root);
            // An editor opened another way (Enter, F2, a double-click) also takes what was typed into its cell while it
            // was opening: the cell key guard gathered those keys and cancelled them, so they would otherwise be lost.
            // Typed over the selected value, as they would have been had the editor already held the focus.
            if (!typed && gathered && Date.now() - gathered.at < typedTextLifetime) typed = true;
            const cells = Array.from(root.querySelectorAll<HTMLElement>('[data-bit-dtg-edit]'))
                .filter(c => c.closest('.bit-dtg') === root);
            const cell = (columnId ? cells.find(c => c.dataset.bitDtgEdit === columnId) : undefined) ?? cells[0];
            const target = cell ? Utils.firstFocusable(cell) : undefined;
            if (!target) return;
            target.focus();
            if (!(target instanceof HTMLInputElement) || !['text', 'search', 'number', 'email', 'tel', 'url'].includes(target.type)) return;
            if (typed) {
                // A key that reached .NET after the editor had already claimed the gathered text asks again, with
                // nothing left to hand over: the editor keeps what it holds, unselected, so typing runs on.
                if (text === undefined) return;
                // Inserted the way typing inserts it, replacing the selected value: a number input refuses a value
                // set from script that is not yet a number ("12." on the way to "12.5"), but keeps one typed into it.
                // Both paths raise the input event that tells .NET.
                try { target.select(); } catch { }
                const inserted = text.length > 0 ? document.execCommand('insertText', false, text) : document.execCommand('delete');
                if (!inserted) {
                    target.value = text;
                    target.dispatchEvent(new Event('input', { bubbles: true }));
                }
                return;
            }
            try { target.select(); } catch { }
        }

        // Moves the focus to the first focusable match of the selectors, tried in order, inside this grid - not inside
        // a grid nested in one of its detail rows. Used when the control that held the focus is about to go away (a
        // clear button that disappears with what it cleared) or to move (a keyed item that follows its column).
        // With onlyIfLost the focus is left alone where the user has already taken it somewhere else in the meantime:
        // it is lost while nothing holds it, or a control that has been disabled does, which some engines still report.
        public static focusFirst(root: HTMLElement, selectors: string[], onlyIfLost?: boolean) {
            if (!root) return;
            if (onlyIfLost) {
                const active = (root.getRootNode() as Document | ShadowRoot).activeElement;
                if (active && active !== document.body && active !== document.documentElement && !active.matches(':disabled')) return;
            }
            for (const selector of selectors ?? []) {
                let matches: HTMLElement[];
                try {
                    matches = Array.from(root.querySelectorAll<HTMLElement>(selector));
                } catch {
                    continue;
                }
                const target = matches.find(el => el.closest('.bit-dtg') === root && Utils.isFocusableElement(el));
                if (target) {
                    target.focus();
                    return;
                }
            }
        }

        // Puts the focus on a row's command button (Edit) once the Save/Cancel button that held it is gone.
        public static focusRowCommand(root: HTMLElement, ariaRowIndex: number) {
            const row = Array.from(root?.querySelectorAll<HTMLElement>(`.bit-dtg-row[aria-rowindex="${ariaRowIndex}"]`) ?? [])
                .find(r => r.closest('.bit-dtg') === root);
            row?.querySelector<HTMLElement>('.bit-dtg-cell-command button:not([disabled])')?.focus();
        }

        // Scrolls a row into view (RevealItemAsync), below the sticky header and above the footer - the scroll padding
        // the stylesheet derives from them. A virtualized row outside the rendered window has no element yet, so the
        // viewport is scrolled to its place instead (position rows of rowHeight down the body; -1 when not virtualized),
        // and Virtualize renders it there.
        public static revealRow(root: HTMLElement, ariaRowIndex: number, position: number, rowHeight: number) {
            const row = Array.from(root?.querySelectorAll<HTMLElement>(`.bit-dtg-row[aria-rowindex="${ariaRowIndex}"]`) ?? [])
                .find(r => r.closest('.bit-dtg') === root);
            if (row) {
                row.scrollIntoView({ block: 'nearest' });
                return;
            }

            const viewport = root?.querySelector<HTMLElement>(':scope > .bit-dtg-viewport');
            const body = viewport?.querySelector<HTMLElement>(':scope > .bit-dtg-table > .bit-dtg-body');
            if (!viewport || !body || position < 0) return;

            const style = getComputedStyle(viewport);
            const head = parseFloat(style.getPropertyValue('--bit-dtg-head-h')) || 0;
            const foot = parseFloat(style.getPropertyValue('--bit-dtg-foot-h')) || 0;
            const top = body.getBoundingClientRect().top - viewport.getBoundingClientRect().top + viewport.scrollTop + position * rowHeight;
            if (top - head < viewport.scrollTop) {
                viewport.scrollTop = top - head;
            } else if (top + rowHeight > viewport.scrollTop + viewport.clientHeight - foot) {
                viewport.scrollTop = top + rowHeight - viewport.clientHeight + foot;
            }
        }

        // Cell edit mode commits when the focus leaves the open cell. A focusout whose relatedTarget is still
        // inside the cell (a custom EditTemplate with several controls) is a move within it, not a departure -
        // and so is one into a popup the cell's editor opened (a dropdown's list, a date picker's calendar), which
        // the callout JS moves to the body and which only the opener's aria-controls / aria-owns ties back to it.
        // The edit then commits once the focus or a press lands outside both. The cell carries the number of its
        // edit, so a late report cannot commit the edit opened after it.
        public static initCellEditBlur(root: HTMLElement, dotNetRef: DotNetObject) {
            if (!root) return { dispose: () => { } };
            // The edit whose focus went into one of its popups, still to commit when the user moves on from it.
            let away: { cell: HTMLElement, version: number } | null = null;
            // The last element pressed: a press on a part of a popup that takes no focus blurs with no relatedTarget.
            let pressed: Node | null = null;
            // A commit nobody waits for: one that never reaches the grid is an edit whose grid (or whose page) went away
            // under it, which the focus moving on cannot do anything about (see Utils.notifyDotNet).
            const commit = (version: number) => { Utils.notifyDotNet(dotNetRef, 'OnCellEditBlurAsync', version); };
            const onFocusOut = (e: FocusEvent) => {
                const cell = (e.target as HTMLElement | null)?.closest<HTMLElement>('[data-bit-dtg-edit-version]');
                if (!cell || cell.closest('.bit-dtg') !== root) return;
                const version = Number(cell.dataset.bitDtgEditVersion);
                const next = (e.relatedTarget as Node | null) ?? pressed;
                if (next && cell.contains(next)) return;
                if (next && isOwnedBy(cell, next)) {
                    away = { cell, version };
                    return;
                }
                away = null;
                commit(version);
            };
            // Capture phase, so a popup that stops the event still reports where the user went.
            const onElsewhere = (e: Event) => {
                if (e.type === 'pointerdown') pressed = e.target as Node | null;
                if (!away) return;
                const target = e.target as Node | null;
                if (!away.cell.isConnected) {
                    away = null;
                    return;
                }
                if (target && (away.cell.contains(target) || isOwnedBy(away.cell, target))) return;
                const version = away.version;
                away = null;
                commit(version);
            };
            // A press is only the cause of the blur it is in the middle of, never of a later one (Tab out to the browser).
            const onReleased = () => pressed = null;
            root.addEventListener('focusout', onFocusOut);
            document.addEventListener('focusin', onElsewhere, true);
            document.addEventListener('pointerdown', onElsewhere, true);
            document.addEventListener('pointerup', onReleased, true);
            document.addEventListener('pointercancel', onReleased, true);
            return {
                dispose: () => {
                    root.removeEventListener('focusout', onFocusOut);
                    document.removeEventListener('focusin', onElsewhere, true);
                    document.removeEventListener('pointerdown', onElsewhere, true);
                    document.removeEventListener('pointerup', onReleased, true);
                    document.removeEventListener('pointercancel', onReleased, true);
                }
            };
        }

        // Has the grid's cells, rows and headers told which keys were pressed inside a surface rendered in their
        // content (see reportNestedSurfaceKey), which the cell key guard works out for every key it sees, and its
        // cells and rows which clicks landed on a control in a cell (see reportCellControlClick), which the cell click
        // guard works out for every click it sees. Called again for a grid it already watches - a render retrying a
        // call that timed out after it had run - it keeps what that grid was told: the script tells .NET only what
        // changes, so a watch starting over would take .NET to hold values it may not.
        public static watchNestedTargets(root: HTMLElement, dotNetRef: DotNetObject) {
            if (!root) return;

            const watch = nestedTargetWatches.get(root);
            if (watch) watch.dotNetRef = dotNetRef;
            else nestedTargetWatches.set(root, { dotNetRef, nested: false, onControl: false });
        }

        // Measures an element's rendered width. Used when a column resize starts so the drag begins
        // from the column's real on-screen width even when its Width is expressed in %/fr units
        // (which .NET cannot resolve to pixels on its own).
        public static getWidth(element: HTMLElement): number {
            return element ? element.getBoundingClientRect().width : 0;
        }

        // Measures the widest rendered content of one column (its header included) so .NET can
        // auto-fit the column to it. Each cell is laid out at its content's own width for a moment
        // (width: max-content), which is what a cell's box says once nothing stretches it: neither the
        // column's track nor the label of a header, which grows to fill its cell. Its scrollWidth could
        // not tell that: it is never less than the cell's current width, so a fitted column could only
        // grow - by its padding on every fit - and never shrink to content narrower than itself.
        public static measureColumnContentWidth(root: HTMLElement, ariaColIndex: number): number {
            if (!root) return 0;
            const cells: HTMLElement[] = [];
            root.querySelectorAll(`[aria-colindex="${ariaColIndex}"]`).forEach(node => {
                const cell = node as HTMLElement;
                // A spanning cell's content belongs to several columns, so it would over-size this one.
                if (cell.style.gridColumn) return;
                // The filter row's editors stretch to the column (.bit-dtg-filter-wrap is width:100%), so their
                // own width is the column's current one: auto-fit is about the header and the data.
                if (cell.closest('.bit-dtg-filter-row')) return;
                cells.push(cell);
            });
            // Every cell is switched to its content's width before any is measured, and all are put back after the
            // last: a measurement between two writes would lay the whole grid out again once per cell.
            const widths = cells.map(cell => cell.style.width);
            cells.forEach(cell => cell.style.width = 'max-content');
            let widest = 0;
            cells.forEach(cell => widest = Math.max(widest, cell.getBoundingClientRect().width));
            cells.forEach((cell, i) => cell.style.width = widths[i]);
            // A couple of pixels of slack keeps the fitted column from re-clipping on sub-pixel rounding.
            return widest > 0 ? Math.ceil(widest) + 2 : 0;
        }

        // Copies text to the system clipboard, reporting whether it landed. The async Clipboard API is
        // unavailable on insecure origins and can be denied by permission, so this falls back to the
        // legacy execCommand path over an off-screen textarea before giving up.
        public static async copyToClipboard(text: string): Promise<boolean> {
            try {
                if (navigator.clipboard && window.isSecureContext) {
                    await navigator.clipboard.writeText(text);
                    return true;
                }
            } catch { /* fall through to the legacy path */ }

            try {
                const area = document.createElement('textarea');
                area.value = text;
                // Keep it out of view and unfocusable-by-scroll so copying doesn't jump the page.
                area.setAttribute('readonly', '');
                area.style.position = 'fixed';
                area.style.top = '-1000px';
                area.style.opacity = '0';
                document.body.appendChild(area);
                area.select();
                const ok = document.execCommand('copy');
                document.body.removeChild(area);
                return ok;
            } catch {
                return false;
            }
        }

        // Samples the grid's rendered theme (computed styles of representative cells) so a styled
        // Excel export can bake the on-screen colors/fonts into the workbook. The grid's colors come
        // from CSS theme variables that .NET cannot resolve, so this is the only faithful source.
        // Selection/editing/message rows are skipped: their cells are recolored by transient state.
        public static getExportStyles(root: HTMLElement): object | null {
            if (!root) return null;

            const toHex = (color: string | null | undefined) => {
                if (!color) return null;
                const m = color.match(/rgba?\(\s*(\d+)[,\s]+(\d+)[,\s]+(\d+)(?:[,\s/]+([\d.]+%?))?\s*\)/);
                if (!m) return null;
                if (m[4] !== undefined && parseFloat(m[4]) === 0) return null; // fully transparent
                const hex = (n: string) => parseInt(n, 10).toString(16).padStart(2, '0');
                return `#${hex(m[1])}${hex(m[2])}${hex(m[3])}`;
            };
            const styleOf = (el: Element | null | undefined) => el ? getComputedStyle(el as HTMLElement) : null;
            const isBold = (s: CSSStyleDeclaration | null) => !!s && (s.fontWeight === 'bold' || parseInt(s.fontWeight, 10) >= 600);
            const isItalic = (s: CSSStyleDeclaration | null) => !!s && s.fontStyle.includes('italic');

            const header = styleOf(root.querySelector('.bit-dtg-header-row .bit-dtg-hcell'));
            const rows = root.querySelectorAll(
                '.bit-dtg-body > .bit-dtg-row:not(.bit-dtg-selected):not(.bit-dtg-editing):not(.bit-dtg-message-row):not(.bit-dtg-placeholder-row)');
            const cellOdd = styleOf(rows[0]?.querySelector('.bit-dtg-cell'));
            const cellEven = styleOf(rows[1]?.querySelector('.bit-dtg-cell'));
            if (!header && !cellOdd) return null;

            const rowBackground = toHex(cellOdd?.backgroundColor);
            const evenBackground = toHex(cellEven?.backgroundColor);
            return {
                headerBackground: toHex(header?.backgroundColor),
                headerForeground: toHex(header?.color),
                headerBold: isBold(header),
                headerItalic: isItalic(header),
                rowBackground: rowBackground,
                rowForeground: toHex(cellOdd?.color),
                rowBold: isBold(cellOdd),
                rowItalic: isItalic(cellOdd),
                // Only report a stripe when the second row really renders differently (grid is striped).
                stripeBackground: evenBackground && evenBackground !== rowBackground ? evenBackground : null,
                borderColor: toHex(styleOf(rows[0])?.borderBottomColor),
            };
        }

        // Triggers a client-side file download for the given text content. Used by CSV export so the
        // (potentially large) CSV is generated only on demand instead of living in a DOM attribute and
        // being regenerated on every render. Uses a Blob + object URL to avoid data-URI length limits.
        public static download(fileName: string, content: string, mimeType: string) {
            DataGrid.downloadBlob(fileName, new Blob([content], { type: mimeType || 'text/plain;charset=utf-8' }));
        }

        // Binary variant used by the Excel export: the .NET side sends the workbook bytes as base64.
        public static downloadBase64(fileName: string, base64: string, mimeType: string) {
            const binary = atob(base64);
            const bytes = new Uint8Array(binary.length);
            for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
            DataGrid.downloadBlob(fileName, new Blob([bytes], { type: mimeType || 'application/octet-stream' }));
        }

        private static downloadBlob(fileName: string, blob: Blob) {
            const url = URL.createObjectURL(blob);
            const anchor = document.createElement('a');
            anchor.href = url;
            anchor.download = fileName || 'download';
            document.body.appendChild(anchor);
            anchor.click();
            document.body.removeChild(anchor);
            // Revoke after the click has been dispatched so the download isn't cancelled prematurely.
            setTimeout(() => URL.revokeObjectURL(url), 0);
        }
    }

    // Reorder drag handles move rows with ArrowUp/ArrowDown. The browser's default for those keys is to
    // scroll the page/grid, which must be cancelled *before* the event reaches Blazor's .NET handler.
    // Blazor evaluates @onkeydown:preventDefault at render time, so it can't decide based on the upcoming
    // key and lags a keystroke behind. A single capture-phase listener decides per-key up front and only
    // cancels the arrow keys on a focused drag handle, so Tab/Enter/Space keep working and the .NET
    // keydown handler still runs to actually move the row.
    // The column headers own two more keys the same way: a focused resize handle (a separator) moves its edge with
    // the arrows and takes it to its limits with Home/End, and Ctrl+Left/Right anywhere in a reorderable header
    // (one that carries data-col) moves the column. Left alone, both would also scroll the viewport sideways.
    const resizerKeys = new Set(['ArrowLeft', 'ArrowRight', 'Home', 'End', 'Enter']);
    let reorderKeyGuardInstalled = false;
    function installReorderKeyGuard() {
        if (reorderKeyGuardInstalled || typeof document === 'undefined') return;
        reorderKeyGuardInstalled = true;
        document.addEventListener('keydown', (e: KeyboardEvent) => {
            const target = e.target as HTMLElement | null;
            if (target?.classList?.contains('bit-dtg-resizer') && resizerKeys.has(e.key) && !e.altKey && !e.metaKey) {
                e.preventDefault();
                return;
            }
            if (e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey && (e.key === 'ArrowLeft' || e.key === 'ArrowRight') &&
                target?.closest?.('.bit-dtg-hcell[data-col]')) {
                e.preventDefault();
                return;
            }
            if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return;
            if (target?.classList?.contains('bit-dtg-drag-handle')) {
                // Don't cancel the default while the row is being edited: keyboard reordering is
                // short-circuited in that state (matching the .NET handler and the draggable guard),
                // so swallowing the arrow keys here would needlessly block scrolling during an edit.
                if (target.closest('.bit-dtg-row')?.classList?.contains('bit-dtg-editing')) return;
                e.preventDefault();
            }
        }, { capture: true });
    }

    // bit-trim: owners BitDataGrid
    installReorderKeyGuard();

    // A column's resize handle sits inside its header, which is draggable while the column can be reordered. Firefox
    // starts the header's native drag from a press on the handle (the press is not cancelled - that would also keep
    // the handle from taking the focus), so the drag that should move the column's edge moved the column instead.
    // The handle pressed last is remembered, and a drag of the header holding it is cancelled before it starts;
    // the resize overlay then receives the pointer moves as it does in other browsers.
    let pressedResizer: Element | null = null;
    let resizeDragGuardInstalled = false;
    function installResizeDragGuard() {
        if (resizeDragGuardInstalled || typeof document === 'undefined') return;
        resizeDragGuardInstalled = true;
        document.addEventListener('pointerdown', (e: PointerEvent) => {
            pressedResizer = (e.target as Element | null)?.closest?.('.bit-dtg-resizer') ?? null;
        }, { capture: true });
        const release = () => pressedResizer = null;
        document.addEventListener('pointerup', release, { capture: true });
        document.addEventListener('dragend', release, { capture: true });
        document.addEventListener('dragstart', (e: DragEvent) => {
            const target = e.target as Node | null;
            if (pressedResizer && target?.contains?.(pressedResizer)) e.preventDefault();
        }, { capture: true });
    }

    installResizeDragGuard();

    // A focused, navigable data cell owns the arrow / page / home / end / enter / F2 keys
    // (cell-to-cell movement and the edit lifecycle). Their browser defaults -- scrolling the
    // page/grid, submitting a surrounding form -- must be cancelled *before* the event reaches
    // Blazor's .NET handler. As with the reorder guard, @onkeydown:preventDefault can't do this (it's
    // evaluated at render time, can't know the upcoming key, and lags one keystroke), so a single
    // capture-phase listener decides per-key up front. Tab and ordinary typing are left untouched so
    // focus can still leave the grid and editors keep receiving characters.
    // Space is grid-owned too: it toggles the focused row's selection, so its page-scroll default must
    // be cancelled exactly like the arrow keys'.
    // Escape is not among them: the cell claims it (data-bit-esc, see _BitDataGridCell and
    // Utils.claimEscape) exactly while an edit is open for it to cancel, which is what prevents its
    // default then. Preventing it here as well would take every Escape pressed on a cell away from a
    // dialog the grid sits in, the ones the grid does nothing with included.
    const cellNavKeys = new Set([
        'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight',
        'Home', 'End', 'PageUp', 'PageDown', 'Enter', 'F2', ' '
    ]);
    // Keys that should stay with a self-managed control nested inside a cell. Escape is intentionally
    // excluded so it keeps bubbling to the grid as the universal "cancel edit" affordance, while the
    // navigation keys, Enter (commit), F2 (enter edit) and Space are kept with the embedded control.
    // Space matters because a row acting as its own detail toggle (see _BitDataGridRow) handles it on
    // the row element: letting it bubble would type-and-toggle in an editor input, and would toggle a
    // second time on top of the click a nested button synthesizes from Space.
    const nestedControlKeys = new Set([
        'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight',
        'Home', 'End', 'PageUp', 'PageDown', 'Enter', 'F2', ' '
    ]);
    // Controls inside an editor that have their own Enter/Escape semantics and must not have those
    // keys cancelled by the grid (buttons, selects, textareas, links and contenteditable regions).
    // Plain text INPUTs are intentionally excluded so the edit-flow keeps treating Enter as commit and
    // Escape as cancel for grid-owned editor inputs (see the edit-row branch below).
    function isSelfManagedEditKeyControl(el: HTMLElement): boolean {
        if (el.isContentEditable) return true;
        switch (el.tagName) {
            case 'BUTTON':
            case 'SELECT':
            case 'TEXTAREA':
            case 'A':
                return true;
            default:
                return false;
        }
    }
    // Controls nested inside a read-only / navigable templated cell that own their own keyboard
    // behavior and must be excluded from grid key routing. This is the self-managed set plus INPUT:
    // a plain text input dropped into a custom (non-editing) cell template needs its caret movement,
    // typing, Enter and F2 to stay with the input rather than triggering cell navigation. The edit-row
    // Enter/Escape flow deliberately uses isSelfManagedEditKeyControl instead, so a grid-owned editor
    // input still commits on Enter and cancels on Escape.
    function isSelfManagedCellKeyControl(el: HTMLElement): boolean {
        return el.tagName === 'INPUT' || isSelfManagedEditKeyControl(el);
    }
    // Ctrl/⌘+C (copy the selection) and Ctrl/⌘+A (select every row of the view) are handled by the
    // focused cell's .NET handler, so their browser defaults have to go the same way the arrow keys'
    // do: left alone, Ctrl+A would also run the document's own select-all -- painting a text selection
    // over the grid -- and the Ctrl+C that follows would race the native copy of that selection against
    // the grid's own clipboard write. Both shortcuts are conditional on the grid's parameters, which
    // the root element publishes (see BitDataGrid.razor); a grid that owns neither leaves them to the
    // browser. Alt+ combinations are not the shortcut and stay untouched.
    function isGridOwnedShortcut(cell: HTMLElement, e: KeyboardEvent): boolean {
        if (!(e.ctrlKey || e.metaKey) || e.altKey) return false;
        const key = e.key.toLowerCase();
        if (key !== 'a' && key !== 'c') return false;
        const root = cell.closest('.bit-dtg') as HTMLElement | null;
        if (!root) return false;
        return key === 'c'
            ? root.hasAttribute('data-bit-dtg-copy')
            : root.hasAttribute('data-bit-dtg-select-all');
    }

    // Whether a node sits in a popup the container opened: inside an element that a control in the container names
    // with aria-controls or aria-owns - the one tie a popup moved to the body keeps with its opener - or, a few levels
    // deep, in a popup opened from such a popup (a submenu).
    function isOwnedBy(container: HTMLElement, node: Node, depth = 0): boolean {
        if (depth > 3) return false;
        for (let el = node instanceof Element ? node : node.parentElement; el; el = el.parentElement) {
            if (!el.id) continue;
            const id = CSS.escape(el.id);
            const opener = document.querySelector(`[aria-controls~="${id}"], [aria-owns~="${id}"]`);
            if (!opener || opener === el) continue;
            if (container.contains(opener) || isOwnedBy(container, opener, depth + 1)) return true;
        }
        return false;
    }

    // Typing into a focused cell opens its editor (see BitDataGrid.OpensEditorByTyping), but the editor exists only
    // once .NET has rendered it - a round trip, over a network in Blazor Server - and every key typed before then
    // lands on the cell. They are gathered here, per grid, and handed to the editor when it takes the focus. A gather
    // left unclaimed (the edit was refused) goes stale after a pause, so it cannot leak into a later edit.
    const typedText = new WeakMap<HTMLElement, { text: string, at: number }>();
    const typedTextLifetime = 1500;
    function gatherTypedKey(cell: HTMLElement, e: KeyboardEvent): boolean {
        const kind = cell.getAttribute('data-bit-dtg-typable');
        if (!kind || e.ctrlKey || e.metaKey || e.altKey) return false;
        const root = cell.closest('.bit-dtg') as HTMLElement | null;
        if (!root) return false;
        const now = Date.now();
        const last = typedText.get(root);
        const gathering = !!last && now - last.at < typedTextLifetime;
        const clears = e.key === 'Backspace';
        // Space selects the row, so it cannot start a gather - but once one is under way it is a typed space (the
        // edit has opened in .NET by the time it gets there, and the opening cell no longer takes the key).
        if (!clears && (e.key.length !== 1 || (e.key === ' ' && !gathering))) return false;
        // A number starts the way BitDataGrid.IsTypingKey lets it (no exponent: that key opens nothing in .NET, so
        // gathering it would only prefix the next gather); an exponent can follow once one is under way.
        if (!clears && kind === 'number' && !(gathering ? /[0-9+\-.,eE]/ : /[0-9+\-.,]/).test(e.key)) return false;
        typedText.set(root, { text: clears ? '' : (gathering ? last!.text : '') + e.key, at: now });
        return true;
    }

    // A dialog, a panel or a modal rendered in a cell's or a header's template - a confirmation, a lookup - is a surface
    // of its own, and the keys pressed in it are its own and the page's: the surfaces stop no key, so the page's
    // shortcuts keep working while one is open. The cell's, the row's and the header's .NET keydown handlers would
    // hear them on the way out too, and cancel the edit on its Escape, delete the row on its Delete, move the focus
    // out of it on its arrows. So the grids the key bubbles through are told whether it was pressed in such a surface
    // ahead of the keydown Blazor dispatches - only when that changes, which a grid without a surface in it never sees
    // - and their handlers leave it alone (BitDataGrid.KeyInNestedSurface). Each grid around the key is told on its own,
    // as a grid in a dialog in another grid's cell is that surface's, not the outer grid's.
    function reportNestedSurfaceKey(target: HTMLElement): boolean {
        let innermost: boolean | null = null;
        for (let root = target.closest<HTMLElement>('.bit-dtg'); root; root = root.parentElement?.closest<HTMLElement>('.bit-dtg') ?? null) {
            const nested = Utils.isInNestedSurface(target, root);
            innermost ??= nested;
            const watch = nestedTargetWatches.get(root);
            if (watch) tellNestedTarget(watch, 'nested', 'OnNestedSurfaceKey', nested);
        }
        return innermost === true;
    }

    // What each grid's .NET side was last told, KeyInNestedSurface and ClickOnCellControl, both false until the script
    // says otherwise. Only a change is sent, so a value whose call failed - a circuit reconnecting, a call cut short -
    // is forgotten (undefined) rather than taken as held: the next key or click sends it again, where keeping it would
    // leave .NET on the stale one for as long as the user's clicks happen to agree with the script's.
    type NestedTargetWatch = { dotNetRef: DotNetObject, nested?: boolean, onControl?: boolean };
    const nestedTargetWatches = new WeakMap<HTMLElement, NestedTargetWatch>();
    function tellNestedTarget(watch: NestedTargetWatch, field: 'nested' | 'onControl', method: string, value: boolean) {
        if (watch[field] === value) return;
        watch[field] = value;
        Utils.invokeDotNet(watch.dotNetRef, method, value).catch(() => { watch[field] = undefined; });
    }

    // A click on a control in a cell - a button, a link or an input of a template, the grid's own checkbox and
    // toggles - is the control's, and so is one anywhere in a surface rendered in a cell's content, and one in a grid
    // rendered there, whose own cells and rows have it. The cell's and the row's .NET click, double-click and context
    // menu handlers would hear it on its way out too, and select the row, expand its detail, open the cell's editor and
    // raise OnRowClick, OnRowDoubleClick, OnCellClick, OnCellDoubleClick and OnCellContextMenu on top of what the
    // control did. So, the way they are told about the keys of a surface (reportNestedSurfaceKey), the grids whose rows
    // the click lands in are told whether it is a control's ahead of the click Blazor dispatches - only when that
    // changes - and their handlers leave it alone (BitDataGrid.ClickOnCellControl). What a control is, Utils.isInteractive
    // says, which an element's data-bit-interactive overrides either way; the grid's own control cells are their
    // controls' all over. The walk goes along the event's composed path, so a button in the open shadow root of a
    // custom element counts as the button it is rather than as its host.
    // The answer is not carried by a custom event type of the cells and the rows instead (Scripts/Events.ts): Blazor
    // dispatches such an alias of the click in a pass of its own, which a template's @onclick:stopPropagation does not
    // stop, so the clicks an app already keeps from the row that way would reach it again.
    // The browser's context menu is the cell's to suppress while the grid handles the cell's (data-bit-dtg-contextmenu),
    // and never a control's in it, whose own (open the link, paste) is the one the user asked for.
    const ownControlCells = ['bit-dtg-cell-reorder', 'bit-dtg-cell-detail', 'bit-dtg-cell-select', 'bit-dtg-cell-command'];
    function reportCellControlClick(e: MouseEvent) {
        const target = e.target as Element | null;
        // Most clicks of a page are nowhere near a grid.
        if (target?.nodeType !== 1 || !target.closest('.bit-dtg')) return;

        // Whether something between the target and the current grid's cell owns the click, the cell, and whether the
        // walk is past the grid's row - the gated handlers are on the cells and the rows, nowhere else of the grid.
        let onControl = false, inRow = false;
        let cell: Element | null = null;
        for (const node of e.composedPath()) {
            if ((node as Node).nodeType !== 1) continue;
            const el = node as Element;
            const classes = el.classList;
            if (classes.contains('bit-dtg')) {
                if (inRow) {
                    const owned = onControl || Utils.isInNestedSurface(target, el);
                    const watch = nestedTargetWatches.get(el as HTMLElement);
                    if (watch) tellNestedTarget(watch, 'onControl', 'OnCellControlClick', owned);
                    if (e.type === 'contextmenu' && !owned && cell?.hasAttribute('data-bit-dtg-contextmenu')) e.preventDefault();
                }
                // A grid in another one's cell has the clicks landing in it: they are not the outer grid's cells'.
                onControl = true;
                inRow = false;
                cell = null;
            } else if (inRow) {
                continue;
            } else if (classes.contains('bit-dtg-row')) {
                inRow = true;
            } else if (classes.contains('bit-dtg-cell')) {
                // The cell's own tabindex is the grid's navigation, not a control.
                if (ownControlCells.some(c => classes.contains(c))) onControl = true;
                cell = el;
            } else if (!onControl && Utils.isInteractive(el)) {
                onControl = true;
            }
        }
    }

    let cellClickGuardInstalled = false;
    function installCellClickGuard() {
        if (cellClickGuardInstalled || typeof document === 'undefined') return;
        cellClickGuardInstalled = true;
        // Capture-phase on the document, so the grids hear of the click before Blazor's own listener dispatches it.
        document.addEventListener('click', reportCellControlClick, { capture: true });
        document.addEventListener('dblclick', reportCellControlClick, { capture: true });
        document.addEventListener('contextmenu', reportCellControlClick, { capture: true });
    }
    installCellClickGuard();

    let cellKeyGuardInstalled = false;
    function installCellKeyGuard() {
        if (cellKeyGuardInstalled || typeof document === 'undefined') return;
        cellKeyGuardInstalled = true;
        document.addEventListener('keydown', (e: KeyboardEvent) => {
            const target = e.target as HTMLElement | null;
            if (!target) return;

            // A key pressed in a surface rendered in the grid's content is that surface's: nothing below applies to it.
            if (target instanceof Element && reportNestedSurfaceKey(target)) return;

            // A self-managed interactive control (button/select/textarea/link/contenteditable) can be
            // focused *inside* a navigable or editing cell via a custom cell/edit template. The cell's
            // @onkeydown handler is wired through Blazor's document-level delegation, so a grid-owned key
            // pressed on such a descendant would still bubble up to the cell and trigger cell navigation
            // (Arrow/Home/End/Page/F2) or commit/cancel the edit (Enter/Escape) -- stealing the key from
            // the embedded control. Stop propagation here so the key stays with the control; its native
            // behavior is preserved because preventDefault is intentionally not called. This is checked
            // before the cell-target branch below, which only matches when the cell itself is focused.
            // The grid's own editors (.bit-dtg-editor) are the exception: their Enter commits and their other
            // keys are ignored by the editing cell, so they bubble on to it. So is a row's reorder handle for
            // ArrowUp/ArrowDown: they are its own keys, handled by its @onkeydown (_BitDataGridRow's
            // HandleReorderKeyDown), which stopping them here would never reach; their scrolling default is
            // cancelled by the reorder guard above, and the row's own handler takes only Enter/Space.
            const ownerCell = target.closest('.bit-dtg-cell') as HTMLElement | null;
            if (ownerCell && ownerCell !== target && nestedControlKeys.has(e.key) && isSelfManagedCellKeyControl(target)
                && !target.classList.contains('bit-dtg-editor')
                && !((e.key === 'ArrowUp' || e.key === 'ArrowDown') && target.classList.contains('bit-dtg-drag-handle'))) {
                e.stopPropagation();
                return;
            }

            // In Cell mode Tab moves the edit to the next cell, which the editing cell's .NET handler does; the
            // browser's own Tab would leave the grid (the other cells are out of the tab order). A Tab that
            // stays among the controls of one custom editor is left native and kept from that handler.
            if (e.key === 'Tab') {
                const editingCell = target.closest<HTMLElement>('.bit-dtg-cell-editing');
                if (!editingCell) return;
                // The editor's controls that can take the focus, in DOM order: the first and last are the boundaries.
                const controls = Utils.getFocusables(editingCell);
                const index = controls.indexOf(target);
                const staysInside = e.shiftKey ? index > 0 : index >= 0 && index < controls.length - 1;
                if (staysInside) e.stopPropagation();
                else e.preventDefault();
                return;
            }

            // The navigable cell is the focused element itself (a div.bit-dtg-cell with a tabindex).
            // Suppress the grid-owned keys here so arrow/page/home/end never scroll the viewport.
            if (target.classList?.contains('bit-dtg-cell') && target.hasAttribute('tabindex')) {
                // Gathering comes first: a Space typed while an editor is opening is text, not the selection key.
                if (gatherTypedKey(target, e)) e.preventDefault();
                else if (cellNavKeys.has(e.key)) e.preventDefault();
                else if (isGridOwnedShortcut(target, e)) e.preventDefault();
                return;
            }

            // The row itself is the detail toggle when the toggle column is hidden and cell navigation
            // is off (see _BitDataGridRow): it is focusable and activates on Enter/Space like a button,
            // so Space must not also scroll the page. Enter has no default worth cancelling on a div.
            if (e.key === ' ' && target.classList?.contains('bit-dtg-row') && target.hasAttribute('tabindex')) {
                e.preventDefault();
                return;
            }

            // While inline-editing the focus sits on the editor input inside the row, so the edit
            // lifecycle keys (Enter commits, Escape cancels) are grid-owned. Enter's native action is
            // cancelled here, leaving caret movement and typing to the input. Escape's is not: the
            // editing cell claims it (data-bit-esc, see _BitDataGridCell and Utils.claimEscape) whenever
            // its handler cancels the edit, with or without cell navigation, which prevents the default
            // then - and an Escape with a modifier cancels nothing, and goes on to a dialog the grid sits in.
            if (e.key === 'Enter' &&
                (target.closest('.bit-dtg-row')?.classList?.contains('bit-dtg-editing') || target.closest('.bit-dtg-cell-editing'))) {
                // Don't swallow the key for nested controls that own their keyboard behavior:
                // a <button> activates on Enter, a <select> opens/commits a choice, a <textarea>
                // inserts a newline, and a contenteditable region edits text. Suppressing here would
                // break those controls. Plain editor inputs aren't excluded, so Enter still avoids a
                // surrounding form submit for them.
                if (isSelfManagedEditKeyControl(target)) return;
                e.preventDefault();
            }
        }, { capture: true });
    }
    installCellKeyGuard();
}
