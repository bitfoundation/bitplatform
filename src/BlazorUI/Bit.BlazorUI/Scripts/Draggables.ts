namespace BitBlazorUI {
    export class Draggables {
        private static _abortControllers: { [key: string]: AbortController } = {};

        // The left and top the last drag or nudge of each element wrote, until the move is dropped (reset) or the
        // element is let go of (disable).
        private static _positions: { [key: string]: { left: string, top: string } } = {};

        // dotnetObj is still taken, for the callers that hand one over, but a drag no longer calls back through it: the
        // drag is followed and its click swallowed here (see handlePointerMove).
        public static enable(
            id: string,
            dotnetObj: DotNetObject | undefined,
            selector: string | undefined) {
            if (Draggables._abortControllers[id]) return;

            const ac = new AbortController();
            Draggables._abortControllers[id] = ac;

            const element = document.getElementById(id) as HTMLElement;
            const dragElement = selector ? document.querySelector(selector) as HTMLElement : element;

            if (!element || !dragElement) return;

            let sx = 0;
            let sy = 0;
            let thresholdDragged = false;
            // Where the element was, and the box it is kept in, when the drag under way crossed its threshold: every
            // move writes that position plus how far the pointer has gone since the press, so it reads no layout of
            // its own (a read after the previous move's write would lay the page out again on every move).
            let origin: Placement | null = null;
            // The pointer the drag under way follows, or null between drags. Another contact (a second finger on the
            // button) neither moves the button nor ends the drag, and a press of its own does not restart it.
            let pointerId: number | null = null;

            dragElement.classList.add('bit-nta');
            const origCursor = dragElement.style.cursor;

            dragElement.addEventListener('pointerdown', handlePointerDown, { signal: ac.signal });

            // WCAG 2.2 SC 2.5.7 (Dragging Movements): everything a drag can do has to be reachable without
            // one. The arrow keys move the focused element by a step, Shift by a coarser one, so a keyboard
            // or switch user can push it off whatever it is covering. It is bound to the drag element rather
            // than the document, so nothing is hijacked until the element itself has the focus.
            dragElement.addEventListener('keydown', handleKeyDown, { signal: ac.signal });

            // The position is written into the style attribute, which is Blazor's too: a render that changes the
            // element's style sets the whole attribute again, and the move would be gone with what it replaced. So the
            // position is written back whenever that happens - before the next paint, since an observer is called at the
            // end of the task that changed the attribute, and with no call from .NET.
            const styleObserver = new MutationObserver(writePosition);
            styleObserver.observe(element, { attributes: true, attributeFilter: ['style'] });
            ac.signal.addEventListener('abort', () => styleObserver.disconnect());

            async function handlePointerDown(e: PointerEvent) {
                //e.preventDefault();
                //e.stopPropagation();

                // Only a pointer that is not primary is turned away while a drag is under way: a primary one is the
                // first contact of its kind, so the drag it would be refused for has lost its end - it restarts the
                // drag rather than leave the button undraggable for good.
                if (pointerId !== null && e.pointerId !== pointerId && e.isPrimary === false) return;

                pointerId = e.pointerId;
                sx = e.clientX;
                sy = e.clientY;
                thresholdDragged = false;
                origin = null;

                document.addEventListener('pointerup', handlePointerUp, { signal: ac.signal });
                document.addEventListener('pointermove', handlePointerMove, { signal: ac.signal });
                // A drag the browser takes away (a system gesture, an alert, a contact it turns into a pan) ends in a
                // pointercancel and never in a pointerup, so it is ended the same way. Left running, the document would
                // go on moving the element under every later pointer, a mouse merely hovering included, and the
                // component would never hear that the drag is over (BitButton would swallow its next click as the
                // one that ends a drag).
                document.addEventListener('pointercancel', handlePointerUp, { signal: ac.signal });

                dragElement.style.cursor = 'grabbing';
            }

            // A drag tells .NET nothing: the element follows the pointer here, and the one thing a drag means to the
            // component - that the click its release makes is no press of it - is settled here too (swallowNextClick).
            // A drag on the server is then no round trip at all, rather than one a move.
            function handlePointerMove(e: PointerEvent) {
                //e.preventDefault();
                //e.stopPropagation();

                if (e.pointerId !== pointerId) return;

                const diffX = e.clientX - sx;
                const diffY = e.clientY - sy;

                if (!thresholdDragged) {
                    thresholdDragged = Math.abs(diffX) > 5 || Math.abs(diffY) > 5;

                    if (!thresholdDragged) return;

                    origin = measure();
                }

                if (!origin) return;

                move(origin.left + diffX, origin.top + diffY, origin);
            }

            function handleKeyDown(e: KeyboardEvent) {
                const steps: { [key: string]: [number, number] } = {
                    ArrowLeft: [-1, 0],
                    ArrowRight: [1, 0],
                    ArrowUp: [0, -1],
                    ArrowDown: [0, 1],
                };

                const step = steps[e.key];
                if (!step || e.altKey || e.ctrlKey || e.metaKey) return;

                // The arrow keys scroll the page by default, and the element being moved is usually pinned
                // over what is scrolling, so the two would fight for the same press.
                e.preventDefault();

                const distance = e.shiftKey ? 24 : 8;

                const at = measure();

                move(at.left + step[0] * distance, at.top + step[1] * distance, at);
            }

            // Both the pointer and the keys move the element by a delta, and both read where it is now the
            // same way: left/top mean the offset parent's box for an absolutely positioned element, and the
            // viewport for a fixed one - which is what its own rect is measured against, scrolling included.
            // An anchor that centres the element (BitButton's TopCenter, Center, ...) shifts it by a translate of its
            // own on top of left/top, so that shift is folded into the position the move writes, and move() drops the
            // transform with the anchor's edges: left in place, it would carry the element half its size away from
            // where the pointer or the key put it - on the very first move - and past the edge the move is clamped to.
            // The fixed element's rect already includes the shift; offsetLeft/offsetTop do not.
            // The rect also includes the element's translate property, which move() leaves in place since it is not
            // part of the position (BitButton's hover lift moves the element by it while the pointer is over it), so
            // it is taken back out: written into top/left, it would add the lift to the position on every move.
            // A key reads it for every press; a drag once, as it crosses its threshold, and moves from there.
            function measure(): Placement {
                const parent = element.offsetParent as HTMLElement | null;
                const width = element.offsetWidth;
                const height = element.offsetHeight;

                if (parent) {
                    const shift = translation();

                    return { left: element.offsetLeft + shift.x, top: element.offsetTop + shift.y, boundsWidth: parent.clientWidth, boundsHeight: parent.clientHeight, width, height };
                }

                const rect = element.getBoundingClientRect();
                const lift = ownTranslate();

                return { left: rect.left - lift.x, top: rect.top - lift.y, boundsWidth: document.documentElement.clientWidth, boundsHeight: document.documentElement.clientHeight, width, height };
            }

            // The one place the element's position is written, so a nudge lands exactly where a drag would:
            // pinned by its top-left corner, with the edges it may have been anchored to released. It is kept
            // inside the box it is positioned in, since a move that drops it past an edge leaves the user with
            // no way to reach it again - the pointer has nothing left to grab and the keys nothing focused. It only
            // writes: the box and the element's size come measured (measure), so a move lays nothing out to read them.
            function move(left: number, top: number, at: Placement) {
                Draggables._positions[id] = {
                    left: `${clamp(left, at.boundsWidth - at.width)}px`,
                    top: `${clamp(top, at.boundsHeight - at.height)}px`
                };

                writePosition();
            }

            function writePosition() {
                const position = Draggables._positions[id];
                if (!position) return;

                element.style.left = position.left;
                element.style.top = position.top;

                element.style.right = 'unset';
                element.style.bottom = 'unset';
                element.style.transform = 'none';

                // These writes are no change to answer: left in the queue, they would call this again without end.
                styleObserver.takeRecords();
            }

            // The translation part of the element's computed transform, in pixels (a translate(-50%) included).
            function translation() {
                const transform = getComputedStyle(element).transform;

                if (!transform || transform === 'none') return { x: 0, y: 0 };

                const matrix = new DOMMatrixReadOnly(transform);

                return { x: matrix.m41, y: matrix.m42 };
            }

            // The element's computed translate property, in pixels - mid-transition too, since the computed value is
            // the one drawn. Its two lengths are pixels or a percentage of the element's own box; a value that is
            // neither (a calc() mixing the two) counts as no shift.
            function ownTranslate() {
                const value = getComputedStyle(element).getPropertyValue('translate');

                if (!value || value === 'none') return { x: 0, y: 0 };

                const [x, y] = value.trim().split(/\s+/);

                return { x: toPixels(x, element.offsetWidth), y: toPixels(y, element.offsetHeight) };
            }

            function toPixels(length: string | undefined, size: number) {
                if (!length || !/^-?[\d.]+(e[+-]?\d+)?(px|%)$/i.test(length)) return 0;

                const value = parseFloat(length);

                return length.endsWith('%') ? value * size / 100 : value;
            }

            // A box smaller than the element it holds has a negative maximum, which would otherwise clamp to
            // the far side instead of the near one.
            function clamp(value: number, max: number) {
                return Math.min(Math.max(value, 0), Math.max(max, 0));
            }

            function handlePointerUp(e: PointerEvent) {
                //e.preventDefault();
                //e.stopPropagation();

                if (e.pointerId !== pointerId) return;

                pointerId = null;
                origin = null;

                document.removeEventListener('pointerup', handlePointerUp);
                document.removeEventListener('pointermove', handlePointerMove);
                document.removeEventListener('pointercancel', handlePointerUp);

                dragElement.style.cursor = origCursor;
                //dragElement.classList.remove('bit-nta');

                // The click the release of a drag makes on the element is the drag's own, not a press of it (BitButton
                // would raise OnClick, and a link would navigate). A cancelled pointer makes no click.
                if (thresholdDragged && e.type === 'pointerup') swallowNextClick();
            }

            // Stops the next click on the drag element before it reaches anything else - Blazor's handlers listen
            // further up - and gives up on it after a moment, should the browser make none.
            function swallowNextClick() {
                const swallow = (e: Event) => {
                    e.preventDefault();
                    e.stopPropagation();
                };

                dragElement.addEventListener('click', swallow, { capture: true, once: true, signal: ac.signal });
                window.setTimeout(() => dragElement.removeEventListener('click', swallow, true), 400);
            }
        }

        // Drops the position a drag or a nudge wrote, so the element goes back to wherever its own styles
        // anchor it. It is what a component calls when the anchor itself changes: the inline left/top outrank
        // every rule that positions the element, so without this they would silently win for good.
        public static reset(id: string) {
            delete Draggables._positions[id];

            const element = document.getElementById(id);
            if (!element) return;

            element.style.left = '';
            element.style.top = '';
            element.style.right = '';
            element.style.bottom = '';
            element.style.transform = '';
        }

        public static disable(id: string) {
            const ac = Draggables._abortControllers[id];
            if (!ac) return;

            ac.abort();

            delete Draggables._abortControllers[id];
            delete Draggables._positions[id];
        }
    }

    // Where a dragged element is, the box it is kept in and its own size, measured at once (Draggables.measure).
    type Placement = { left: number, top: number, boundsWidth: number, boundsHeight: number, width: number, height: number };
}