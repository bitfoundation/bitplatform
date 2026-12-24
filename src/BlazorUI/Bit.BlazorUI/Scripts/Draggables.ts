namespace BitBlazorUI {
    export class Draggables {
        // One entry per component, under the id it goes by for as long as it lives (its UniqueId) rather than the id of its
        // element, which an app may change - or hand to another element - at any render.
        private static _drags = new Map<string, Drag>();

        // The inline properties a move writes, and so the ones it has to give back.
        private static readonly PROPERTIES = ['left', 'top', 'right', 'bottom', 'transform'];

        // Written beside them, for isHeld to tell the move's values from the app's, which may be the very same ones.
        private static readonly HELD = '--bit-drg-held';

        // dotnetObj is still taken, for the callers that hand one over, but a drag no longer calls back through it: the
        // drag is followed and its click swallowed here (see handlePointerMove).
        public static enable(
            id: string,
            dotnetObj: DotNetObject | undefined,
            element: HTMLElement | null,
            selector: string | undefined) {
            const dragElement = selector ? document.querySelector(selector) as HTMLElement : element;

            if (!element || !dragElement) return;

            const known = Draggables._drags.get(id);
            if (known?.element === element && known.listeners) return;

            const ac = new AbortController();
            // One that is known already is made draggable again, where the last move left it.
            const drag = known?.element === element ? known : Draggables.replace(id, element);
            drag.listeners = ac;

            let sx = 0;
            let sy = 0;
            let thresholdDragged = false;
            // The pointer the drag under way follows, or null between drags. Another contact (a second finger on the
            // button) neither moves the button nor ends the drag, and a press of its own does not restart it.
            let pointerId: number | null = null;
            // Takes back the watch for the click the last drag made, while there is one (see swallowNextClick).
            let stopSwallowing: (() => void) | null = null;

            // What the stylesheet keeps the touches from the browser by, which would take a drag for a scroll: only while there
            // is a script here to answer them, and as an attribute .NET does not know of, since a render that changes the
            // element's classes drops any class but its own.
            dragElement.setAttribute('data-bit-drag', '');
            ac.signal.addEventListener('abort', () => dragElement.removeAttribute('data-bit-drag'));

            dragElement.addEventListener('pointerdown', handlePointerDown, { signal: ac.signal });

            // WCAG 2.2 SC 2.5.7 (Dragging Movements): everything a drag can do has to be reachable without
            // one. The arrow keys move the focused element by a step, Shift by a coarser one, so a keyboard
            // or switch user can push it off whatever it is covering. It is bound to the drag element rather
            // than the document, so nothing is hijacked until the element itself has the focus.
            dragElement.addEventListener('keydown', handleKeyDown, { signal: ac.signal });

            function handlePointerDown(e: PointerEvent) {
                //e.preventDefault();
                //e.stopPropagation();

                // A new press is no part of the last drag, so neither is the click it makes.
                stopSwallowing?.();

                // Only the primary button (a finger and the tip of a pen included) drags: another one opens a menu or a
                // tab, and the menu may keep the release that would end the drag. It is asked here alone - a release
                // is told by its pointer, since the last button let go of need not be the one that was pressed first.
                if (e.button !== 0) return;

                // Only a pointer that is not primary is turned away while a drag is under way: a primary one is the
                // first contact of its kind, so the drag it would be refused for has lost its end - it restarts the
                // drag rather than leave the button undraggable for good.
                if (pointerId !== null && e.pointerId !== pointerId && e.isPrimary === false) return;

                pointerId = e.pointerId;
                sx = e.clientX;
                sy = e.clientY;
                thresholdDragged = false;
                drag.origin = null;

                document.addEventListener('pointerup', handlePointerUp, { signal: ac.signal });
                document.addEventListener('pointermove', handlePointerMove, { signal: ac.signal });
                // A drag the browser takes away (a system gesture, an alert, a contact it turns into a pan) ends in a
                // pointercancel and never in a pointerup, so it is ended the same way. Left running, the document would
                // go on moving the element under every later pointer, a mouse merely hovering included, and the
                // component would never hear that the drag is over (BitButton would swallow its next click as the
                // one that ends a drag).
                document.addEventListener('pointercancel', handlePointerUp, { signal: ac.signal });
                // A link, an image and selected text are dragged by the browser itself, which takes the pointer away from
                // here once it starts. It is refused on the document, since a draggable ancestor gets that event instead
                // of the element pressed, and in the capture phase, ahead of the ancestor's own handler.
                document.addEventListener('dragstart', handleDragStart, { capture: true, signal: ac.signal });

                // An iframe the pointer passes over would take the moves and the release for itself. It is what was pressed
                // that captures, and not the drag element around it, since the click goes to whatever holds the pointer.
                try {
                    (e.target as Element).setPointerCapture(e.pointerId);
                } catch { } // the pointer is gone already
            }

            function handleDragStart(e: Event) {
                e.preventDefault();
                e.stopPropagation();
            }

            // A drag tells .NET nothing: the element follows the pointer here, and the one thing a drag means to the
            // component - that the click its release makes is no press of it - is settled here too (swallowNextClick).
            // A drag on the server is then no round trip at all, rather than one a move.
            function handlePointerMove(e: PointerEvent) {
                //e.preventDefault();
                //e.stopPropagation();

                if (e.pointerId !== pointerId) return;

                // A mouse with no button held was let go of where the release could not be heard.
                if (e.pointerType === 'mouse' && e.buttons === 0) {
                    handlePointerUp(e);
                    return;
                }

                const diffX = e.clientX - sx;
                const diffY = e.clientY - sy;

                if (!thresholdDragged) {
                    thresholdDragged = Math.abs(diffX) > 5 || Math.abs(diffY) > 5;

                    if (!thresholdDragged) return;

                    drag.origin = Draggables.measure(drag);
                }

                if (!drag.origin) return;

                Draggables.moveTo(drag, drag.origin.left + diffX / drag.origin.zoom, drag.origin.top + diffY / drag.origin.zoom, drag.origin);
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

                const at = Draggables.measure(drag);

                Draggables.moveTo(drag, at.left + step[0] * distance, at.top + step[1] * distance, at);
            }

            function handlePointerUp(e: PointerEvent) {
                //e.preventDefault();
                //e.stopPropagation();

                if (e.pointerId !== pointerId) return;

                pointerId = null;
                drag.origin = null;

                document.removeEventListener('pointerup', handlePointerUp);
                document.removeEventListener('pointermove', handlePointerMove);
                document.removeEventListener('pointercancel', handlePointerUp);
                document.removeEventListener('dragstart', handleDragStart, true);

                // The click the release of a drag makes on the element is the drag's own, not a press of it (BitButton
                // would raise OnClick, and a link would navigate). A cancelled pointer makes no click.
                if (thresholdDragged && e.type === 'pointerup') swallowNextClick();
            }

            // Stops the next click on the drag element before it reaches anything else - Blazor's handlers listen
            // further up - and gives up on it at the next press, or after a moment, should the browser make none.
            function swallowNextClick() {
                const swallow = (e: Event) => {
                    e.preventDefault();
                    e.stopPropagation();
                };

                const stop = () => {
                    dragElement!.removeEventListener('click', swallow, true);
                    if (stopSwallowing === stop) stopSwallowing = null;
                };

                stopSwallowing = stop;
                dragElement!.addEventListener('click', swallow, { capture: true, once: true, signal: ac.signal });
                window.setTimeout(stop, 400);
            }
        }

        // Drops the position a drag or a nudge wrote, so the element goes back to wherever its own styles
        // anchor it. It is what a component calls when the anchor itself changes: the inline left/top outrank
        // every rule that positions the element, so without this they would silently win for good.
        // An element that was not moved has nothing of a move to drop, and its inline style is the app's alone.
        // A drag under way is let go of too, and does nothing more until the next press: it goes by where the element was
        // in the box it had, and would write the dropped position again with the pointer's next move.
        public static reset(id: string) {
            const drag = Draggables._drags.get(id);
            if (!drag?.move) return;

            const { own, watch } = drag.move;

            watch.abort();
            drag.move = null;
            drag.origin = null;

            if (!drag.listeners) Draggables._drags.delete(id);

            // A render that set the style attribute again has already put the app's own values back.
            if (!Draggables.isHeld(drag)) return;

            const style = drag.element.style;

            style.removeProperty(Draggables.HELD);

            for (const [name, value, priority] of own) {
                // A transform other than the move's own was set since, by a script of the app, and is left to it.
                if (name === 'transform' && style.transform !== 'none') continue;

                style.setProperty(name, value, priority);
            }
        }

        // Lets go of the pointer and the keys. With keepsMove the component lives on, not draggable but where it was
        // moved to: the move holds until the anchor changes (reset), through every render in between, one that replaces the
        // element included, which is why it is handed the element. Without it the component is gone, and all that was kept
        // for it goes with it.
        public static disable(id: string, keepsMove?: boolean, element?: HTMLElement | null) {
            const drag = Draggables._drags.get(id);
            if (!drag) return;

            drag.listeners?.abort();
            drag.listeners = null;
            drag.origin = null;

            if (keepsMove && drag.move) {
                if (element && element !== drag.element) Draggables.replace(id, element);
                return;
            }

            drag.move?.watch.abort();
            Draggables._drags.delete(id);
        }

        // Starts an entry for the element a component renders by now. One it rendered before (a button given an Href is a
        // link) is let go of, and its move is taken over.
        private static replace(id: string, element: HTMLElement): Drag {
            const known = Draggables._drags.get(id);
            const drag: Drag = { element, listeners: null, origin: null, move: null };

            Draggables._drags.set(id, drag);

            known?.listeners?.abort();
            known?.move?.watch.abort();

            if (known?.move?.position) {
                Draggables.takeOver(drag).position = known.move.position;
                Draggables.restore(drag);
            }

            return drag;
        }

        // Both the pointer and the keys move the element by a delta, and both read where it is now the same way: off the
        // used values of its own left/top/right/bottom, which are what a move writes. They are told from the box the
        // element is positioned in, whatever that is (the viewport, one wider than the screen on a phone, a container with
        // its scrollbar on the left, a page with no positioned ancestor at all), and they leave every transform out, a
        // rotation and the translate property included. That last one is no part of the position: BitButton's hover lift
        // moves the element by it while the pointer is over it.
        // An anchor that centres the element (BitButton's TopCenter, Center, ...) shifts it by a translate of its own on
        // top of left/top, so that shift is folded into the position the move writes, and the move drops the transform
        // with the anchor's edges: left in place, it would carry the element half its size away from where the pointer or
        // the key put it, and past the edge the move is clamped to. A transform in the element's inline style is the
        // app's and stays, so what it shifts is taken off again by what is written (offsetX/offsetY), as the margin is,
        // which left/top come before.
        // The box is read once the edges are let go of, when the four values and the element add up to it, and so is the
        // margin: an auto one centres the element between its edges, and is nothing without them. So this writes, and a
        // move has to follow it at once, as every caller's does.
        // A key reads it for every press; a drag once, as it crosses its threshold, and moves from there: a read after
        // the previous move's write would lay the page out again on every move.
        private static measure(drag: Drag): Placement {
            const element = drag.element;
            const style = getComputedStyle(element);
            const px = (value: string) => parseFloat(value) || 0;

            const shift = Draggables.translation(element);
            const kept = element.style.transform ? shift : { x: 0, y: 0 };
            const width = element.offsetWidth;
            const height = element.offsetHeight;
            const left = px(style.left) + px(style.marginLeft) + shift.x;
            const top = px(style.top) + px(style.marginTop) + shift.y;

            const { position } = Draggables.takeOver(drag);
            element.style.right = 'unset';
            element.style.bottom = 'unset';

            const at: Placement = {
                left,
                top,
                width,
                height,
                boundsWidth: px(style.left) + px(style.marginLeft) + element.offsetWidth + px(style.marginRight) + px(style.right),
                boundsHeight: px(style.top) + px(style.marginTop) + element.offsetHeight + px(style.marginBottom) + px(style.bottom),
                offsetX: kept.x + px(style.marginLeft),
                offsetY: kept.y + px(style.marginTop),
                marginRight: px(style.marginRight),
                zoom: Draggables.zoom(element)
            };

            // An element that was moved is where the move put it, even while a transition the app gives left is still
            // taking it there: read off the layout, a key pressed again meanwhile would fall short of its step.
            if (position) {
                const fitted = Draggables.fit(position, at);

                at.left = fitted.left + at.offsetX;
                at.top = fitted.top + at.offsetY;
            }

            return at;
        }

        // The one place a move is made, so a nudge lands exactly where a drag would: pinned by its top-left corner,
        // with the edges it may have been anchored to released. It is kept inside the box it is positioned in, since a
        // move that drops it past an edge leaves the user with no way to reach it again - the pointer has nothing left
        // to grab and the keys nothing focused. It only writes: the box and the element's size come measured (measure),
        // so a move lays nothing out to read them.
        private static moveTo(drag: Drag, left: number, top: number, at: Placement) {
            const move = Draggables.takeOver(drag);

            move.position = Draggables.fit({ left: left - at.offsetX, top: top - at.offsetY }, at);

            Draggables.write(drag, move.position);
        }

        // Puts the element back where the last move left it, or as near to it as its box allows by now: the box may have
        // got smaller since, and the render that took the position away may have made the element bigger. The position
        // itself is left as it was, so a box that is small for a moment (a phone on its side) does not move it for good.
        private static restore(drag: Drag) {
            const move = drag.move;
            if (!move?.position) return;

            // The style attribute was set again, so what it holds now is what the app wants there without the move.
            if (!Draggables.isHeld(drag)) move.own = Draggables.readOwn(drag.element);

            Draggables.write(drag, move.position);

            // An element that is not displayed has no box to be kept in: it is fitted once a render shows it again.
            if (!drag.element.offsetWidth) return;

            let at = Draggables.measure(drag);

            // An auto width is no more than the room its left leaves, so an element reaching the far edge may be a label
            // squeezed against it that has room enough further in. It is measured again from the corner then, and only
            // then: a transition the app gives left would otherwise run from there on every render.
            if (at.left + at.width + at.marginRight > at.boundsWidth - 1) {
                Draggables.write(drag, { left: -at.offsetX, top: -at.offsetY });
                at = Draggables.measure(drag);
            }

            // A drag under way goes on from where it started, in the box as it is now.
            if (drag.origin) drag.origin = { ...at, left: drag.origin.left, top: drag.origin.top };

            Draggables.write(drag, Draggables.fit(move.position, at));
        }

        private static write(drag: Drag, position: Position) {
            const style = drag.element.style;

            style.left = `${position.left}px`;
            style.top = `${position.top}px`;

            style.right = 'unset';
            style.bottom = 'unset';
            if (!style.transform) style.transform = 'none';
            style.setProperty(Draggables.HELD, '1');

            // These writes are no change to answer: left in the queue, they would call restore again without end.
            drag.move?.observer.takeRecords();
        }

        // Starts keeping the move of an element, unless one is kept already: what its inline style held before is
        // remembered for reset, and the position is watched over from here on.
        // It is written into the style attribute, which is Blazor's too: a render that changes the element's style sets
        // the whole attribute again, and the move would be gone with what it replaced. So the position is written back
        // whenever that happens - before the next paint, since an observer is called at the end of the task that changed
        // the attribute, and with no call from .NET. On WebAssembly the same render's OnAfterRenderAsync runs in that
        // very task, ahead of the observer, so a script measuring the element from there asks for the position first, with
        // a bit-settle event (Callouts.settleAnchor).
        private static takeOver(drag: Drag): Move {
            if (drag.move) return drag.move;

            const element = drag.element;
            const watch = new AbortController();
            const observer = new MutationObserver(() => Draggables.restore(drag));

            observer.observe(element, { attributes: true, attributeFilter: ['style'] });
            watch.signal.addEventListener('abort', () => observer.disconnect());

            window.addEventListener('resize', () => {
                // An element that left the page with no word from .NET (a circuit that was lost) is not held on to.
                if (element.isConnected) Draggables.restore(drag); else watch.abort();
            }, { signal: watch.signal });
            element.addEventListener('bit-settle', () => {
                if (!Draggables.isHeld(drag)) Draggables.restore(drag);
            }, { signal: watch.signal });

            return drag.move = { position: null, own: Draggables.readOwn(element), observer, watch };
        }

        // Whether the inline style is still the one a move wrote, told by the mark it leaves there: a render sets the whole
        // attribute again, and the mark is gone with the rest. The position's own values would not tell, since the app may
        // write any of them itself.
        private static isHeld(drag: Drag) {
            return drag.element.style.getPropertyValue(Draggables.HELD) !== '';
        }

        private static readOwn(element: HTMLElement) {
            return Draggables.PROPERTIES.map(name =>
                [name, element.style.getPropertyValue(name), element.style.getPropertyPriority(name)] as [string, string, string]);
        }

        // The translation part of the element's computed transform, in pixels (a translate(-50%) included).
        private static translation(element: HTMLElement) {
            const transform = getComputedStyle(element).transform;

            if (!transform || transform === 'none') return { x: 0, y: 0 };

            const matrix = new DOMMatrixReadOnly(transform);

            return { x: matrix.m41, y: matrix.m42 };
        }

        // The CSS zoom the element is under, its ancestors' included, which WebKit has no property for.
        private static zoom(element: HTMLElement) {
            const current = (element as any).currentCSSZoom;
            if (current) return current as number;

            let zoom = 1;

            for (let node: Element | null = element; node; node = node.parentElement) {
                zoom *= parseFloat(getComputedStyle(node).getPropertyValue('zoom')) || 1;
            }

            return zoom;
        }

        // The left/top nearest to the given ones that keep the element inside its box.
        private static fit(position: Position, at: Placement): Position {
            return {
                left: Draggables.clamp(position.left + at.offsetX, at.boundsWidth - at.width) - at.offsetX,
                top: Draggables.clamp(position.top + at.offsetY, at.boundsHeight - at.height) - at.offsetY
            };
        }

        // A box smaller than the element it holds has a negative maximum, which would otherwise clamp to
        // the far side instead of the near one.
        private static clamp(value: number, max: number) {
            return Math.min(Math.max(value, 0), Math.max(max, 0));
        }
    }

    // The left and top a move writes.
    type Position = { left: number, top: number };

    // Where a dragged element is, the box it is kept in and its own size, measured at once (Draggables.measure), with how
    // far its margin and the app's own transform draw it from the left/top it is given, and the CSS zoom it is under: the
    // pointer is told in pixels of the page, everything else here in the element's own.
    type Placement = {
        left: number, top: number, boundsWidth: number, boundsHeight: number, width: number, height: number,
        offsetX: number, offsetY: number, marginRight: number, zoom: number
    };

    // What is kept of a moved element until the move is dropped: where the last drag or nudge left it, the inline values
    // (name, value, priority) that were there without the move, and what watches over the position.
    type Move = { position: Position | null, own: [string, string, string][], observer: MutationObserver, watch: AbortController };

    // A component's element: listeners while it is draggable, origin while a drag is under way - where the element was,
    // and the box it is kept in, when the drag crossed its threshold - and move from its first move on.
    type Drag = { element: HTMLElement, listeners: AbortController | null, origin: Placement | null, move: Move | null };
}