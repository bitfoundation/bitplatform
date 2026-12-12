namespace BitBlazorUI {
    // The resizing of a BitTileLayout's tiles by their handles (BL-53 PR 2). A pointer drag of a handle snaps the tile to
    // whole cells as it goes, shown at once on the tile itself (its grid-column and grid-row), and tells .NET the spans it
    // ends at; Escape puts the tile back. The arrow keys on a handle add or take a column (Left and Right, the way the
    // layout reads) or a row (Up and Down). .NET clamps the spans to the tile's limits, changes them through the app and
    // answers with the spans the tile has, which the tile then shows. Moving the tiles is BitSortable's, not this script's.
    export class BitTileLayout {
        public static setup(root: HTMLElement, dotnet: DotNetObject) {
            let session: {
                handle: HTMLElement;
                tile: HTMLElement;
                pointerId: number;
                input: string;
                start: DOMRect;
                rtl: boolean;
                columns: number;
                rows: number;
                spans: [number, number];
                style: string;
            } | null = null;

            const handleOf = (target: EventTarget | null) => {
                const handle = target instanceof Element ? target.closest<HTMLElement>('.bit-tly-rsz') : null;
                return handle && root.contains(handle) && handle.closest('.bit-tly') === root ? handle : null;
            };

            const tileOf = (handle: HTMLElement) => handle.closest<HTMLElement>('[data-bit-srt-item]');

            // Where the tile is in the list of the tiles: the index of its item in Items, as the sortable renders them.
            const indexOf = (tile: HTMLElement) => {
                const tiles = Array.from(tile.parentElement?.children ?? [])
                    .filter(c => c.hasAttribute('data-bit-srt-item') && c.hasAttribute('data-bit-srt-placeholder') === false);
                return tiles.indexOf(tile);
            };

            const number = (handle: HTMLElement, name: string, fallback: number) => {
                const value = parseInt(handle.getAttribute(name) ?? '', 10);
                return isNaN(value) ? fallback : value;
            };

            const clamp = (handle: HTMLElement, columns: number, rows: number): [number, number] => [
                Math.min(Math.max(columns, number(handle, 'data-bit-tly-min-cols', 1)), number(handle, 'data-bit-tly-max-cols', columns)),
                Math.min(Math.max(rows, number(handle, 'data-bit-tly-min-rows', 1)), number(handle, 'data-bit-tly-max-rows', Infinity)),
            ];

            const show = (tile: HTMLElement, [columns, rows]: [number, number]) => {
                tile.style.gridColumn = `span ${columns}`;
                tile.style.gridRow = `span ${rows}`;
            };

            // The keyboard steps of a handle that .NET has not answered all of yet: the spans the last one asked for, which
            // the next key goes on from (the handle's own attributes lag behind, and a render of an earlier step can write
            // them back), the number of the last one, whose answer alone is shown, and how many are out.
            const steps = new WeakMap<HTMLElement, { spans: [number, number]; last: number; out: number }>();

            // .NET resizes the tile and answers with the spans it has (the app may have kept, or changed, them).
            const send = async (tile: HTMLElement, columns: number, rows: number, input: string): Promise<[number, number] | null> => {
                const index = indexOf(tile);
                if (index < 0) return null;
                try {
                    const answer = await Utils.invokeDotNet<string>(dotnet, 'ResizeTile', index, columns, rows, input);
                    const [c, r] = (answer ?? '').split(',').map(n => parseInt(n, 10));
                    return isNaN(c) || isNaN(r) ? null : [c, r];
                } catch {
                    return null; // The layout left the page.
                }
            };

            const end = (commit: boolean) => {
                const s = session;
                if (!s) return;
                session = null;
                s.tile.classList.remove('bit-tly-rsg');
                try { s.handle.releasePointerCapture(s.pointerId); } catch { }
                window.removeEventListener('keydown', onEscape, true);
                Utils.removeEscapeGesture(takesEscape);

                const changed = s.spans[0] !== s.columns || s.spans[1] !== s.rows;
                if (commit && changed) {
                    send(s.tile, s.spans[0], s.spans[1], s.input).then(spans => {
                        if (!s.tile.isConnected) return;
                        // No answer (.NET failed or the tile is gone from the list): the tile goes back as it was.
                        if (spans) show(s.tile, spans);
                        else s.tile.setAttribute('style', s.style);
                    });
                } else {
                    s.tile.setAttribute('style', s.style);
                }
            };

            // Escape puts a tile being resized back as it was, and is claimed: it does nothing else. The listeners that would
            // take it first (a shown tooltip) are told the press is the resize's, and one a component already claimed is
            // left alone.
            const takesEscape = () => session !== null;
            const onEscape = (e: KeyboardEvent) => {
                if (e.key !== 'Escape' || e.defaultPrevented || !session || Utils.isComposingKey(e)) return;
                e.preventDefault();
                end(false);
            };

            const onPointerDown = (e: PointerEvent) => {
                const handle = handleOf(e.target);
                if (!handle || session || (e.pointerType === 'mouse' && e.button !== 0)) return;
                if (handle.hasAttribute('disabled') || handle.getAttribute('aria-disabled') === 'true') return;
                const tile = tileOf(handle);
                if (!tile || !tile.parentElement) return;

                e.preventDefault();
                const columns = number(handle, 'data-bit-tly-cols', 1);
                const rows = number(handle, 'data-bit-tly-rows', 1);
                session = {
                    handle, tile, pointerId: e.pointerId, input: e.pointerType || 'mouse',
                    start: tile.getBoundingClientRect(), rtl: Utils.isRtl(tile.parentElement as HTMLElement), columns, rows, spans: [columns, rows], style: tile.getAttribute('style') ?? '',
                };
                try { handle.setPointerCapture(e.pointerId); } catch { }
                tile.classList.add('bit-tly-rsg');
                window.addEventListener('keydown', onEscape, true);
                Utils.addEscapeGesture(takesEscape);
            };

            // The spans under the pointer: the cells from the tile's start corner to the pointer, by the grid's own column
            // width, row height and gaps.
            const onPointerMove = (e: PointerEvent) => {
                const s = session;
                if (!s || e.pointerId !== s.pointerId) return;
                const grid = s.tile.parentElement!;
                const css = getComputedStyle(grid);
                const columnGap = parseFloat(css.columnGap) || 0;
                const rowGap = parseFloat(css.rowGap) || 0;
                const cellWidth = parseFloat(css.gridTemplateColumns.split(' ')[0]) || s.start.width / s.columns;
                const cellHeight = parseFloat(css.gridAutoRows) || s.start.height / s.rows;
                const width = s.rtl ? s.start.right - e.clientX : e.clientX - s.start.left;
                const height = e.clientY - s.start.top;
                const spans = clamp(s.handle,
                    Math.max(1, Math.round((width + columnGap) / (cellWidth + columnGap))),
                    Math.max(1, Math.round((height + rowGap) / (cellHeight + rowGap))));
                if (spans[0] === s.spans[0] && spans[1] === s.spans[1]) return;
                s.spans = spans;
                show(s.tile, spans);
            };

            const onPointerUp = (e: PointerEvent) => {
                if (session && e.pointerId === session.pointerId) end(true);
            };

            const onPointerCancel = (e: PointerEvent) => {
                if (session && e.pointerId === session.pointerId) end(false);
            };

            // The arrows on a handle: a column more or less (by the way the layout reads), a row more or less.
            const onKeyDown = (e: KeyboardEvent) => {
                const handle = handleOf(e.target);
                if (!handle || session || Utils.isComposingKey(e) || e.altKey || e.ctrlKey || e.metaKey) return;
                if (handle.hasAttribute('disabled') || handle.getAttribute('aria-disabled') === 'true') return;
                const tile = tileOf(handle);
                if (!tile) return;

                const forward = Utils.isRtl(handle) ? -1 : 1;
                const arrows: Record<string, [number, number]> = {
                    ArrowRight: [forward, 0], ArrowLeft: [-forward, 0], ArrowDown: [0, 1], ArrowUp: [0, -1],
                };
                const delta = arrows[e.key];
                if (!delta) return;

                e.preventDefault();
                const step = steps.get(handle) ?? { spans: [number(handle, 'data-bit-tly-cols', 1), number(handle, 'data-bit-tly-rows', 1)] as [number, number], last: 0, out: 0 };
                const spans = clamp(handle, Math.max(1, step.spans[0] + delta[0]), Math.max(1, step.spans[1] + delta[1]));
                const id = ++step.last;
                step.spans = spans;
                step.out++;
                steps.set(handle, step);
                send(tile, spans[0], spans[1], 'keyboard').then(answer => {
                    step.out--;
                    if (id === step.last && answer) {
                        step.spans = answer;
                        if (tile.isConnected) show(tile, answer);
                    }
                    if (step.out === 0) steps.delete(handle);
                });
            };

            root.addEventListener('pointerdown', onPointerDown);
            root.addEventListener('pointermove', onPointerMove);
            root.addEventListener('pointerup', onPointerUp);
            root.addEventListener('pointercancel', onPointerCancel);
            root.addEventListener('keydown', onKeyDown);

            return {
                dispose() {
                    end(false);
                    root.removeEventListener('pointerdown', onPointerDown);
                    root.removeEventListener('pointermove', onPointerMove);
                    root.removeEventListener('pointerup', onPointerUp);
                    root.removeEventListener('pointercancel', onPointerCancel);
                    root.removeEventListener('keydown', onKeyDown);
                },
            };
        }
    }
}
