namespace BitBlazorUI {
    export class DragDrop {
        private static _listeners: { [key: string]: any } = {};

        public static setup(key: string, containerSelector: string, dragElementSelector: string) {
            DragDrop.remove(key, dragElementSelector);

            const element = document.querySelector(containerSelector) as HTMLElement;
            // The drag selector may point to the container itself (the default) or to a descendant.
            const dragElement = (element?.matches(dragElementSelector) ? element : element?.querySelector(dragElementSelector)) as HTMLElement;
            if (!element || !dragElement) return;

            const listeners: any = {};
            DragDrop._listeners[key] = listeners;

            let x = 0;
            let y = 0;
            // What the surface declared for itself before a drag pinned its width over the top, for as long as
            // that pin is in place and null the rest of the time.
            let pinnedOver: string | null = null;
            let pinnedWidth = '';
            // Where the last move left the surface, and what its inline left/top read as since then, or null until one.
            let moved: { left: number, top: number, writtenLeft: string, writtenTop: string } | null = null;

            // Everything written here goes into the style and the class attributes, which are Blazor's too: a render that
            // changes one of them (another Width, a refused dismissal's animation) sets the whole of it again, and what was
            // written is gone with what it replaced. So it is written back whenever that happens, before the next paint.
            // Nothing is written that is still there, which is what keeps this from answering itself.
            const observer = new MutationObserver(restore);
            observer.observe(element, { attributes: true, attributeFilter: ['style', 'class'] });
            if (dragElement !== element) observer.observe(dragElement, { attributes: true, attributeFilter: ['style', 'class'] });
            listeners['observer'] = observer;

            listeners['pointerdown'] = handlePointerDown;
            listeners['dragElement'] = dragElement;
            listeners['element'] = element;
            dragElement.addEventListener('pointerdown', handlePointerDown);
            markHandle();

            function markHandle() {
                if (dragElement.style.cursor !== 'move') dragElement.style.cursor = 'move';
                if (!dragElement.classList.contains('bit-mdl-nta')) dragElement.classList.add('bit-mdl-nta');
            }

            function restore() {
                markHandle();

                // The render said what width the surface has now, which is what the end of a move gives back.
                if (pinnedOver !== null && element.style.width !== pinnedWidth) {
                    pinnedOver = element.style.width;
                    listeners['pinnedOver'] = pinnedOver;
                    element.style.width = pinnedWidth;
                }

                if (!moved) return;

                const { left, top, writtenLeft, writtenTop } = moved;
                if (element.style.left === writtenLeft && element.style.top === writtenTop) return;

                place(left, top);
            }

            function handlePointerDown(e: PointerEvent) {
                // Only the primary button drags: a right-click is a context menu and a middle-click is a
                // paste on some platforms, and neither is a request to move the window.
                if (e.button !== 0) return;

                if (DragDrop.isInteractive(e.target as Element | null, dragElement)) return;

                x = e.clientX;
                y = e.clientY;

                // The box is pinned to the width it has right now, so it cannot reflow under the pointer
                // mid-move. What it declared for itself is remembered rather than thrown away: a Modal renders
                // a real inline width of its own from its Width parameter, and Blazor does not rewrite a style
                // attribute it has not changed, so blanking the property would drop that width for good.
                const { width } = element.getBoundingClientRect();
                pinnedOver = element.style.width;
                listeners['pinnedOver'] = pinnedOver;
                element.style.width = `${width}px`;
                pinnedWidth = element.style.width;

                document.addEventListener('pointermove', handlePointerMove);
                listeners['pointermove'] = handlePointerMove;

                document.addEventListener('pointerup', handlePointerUp);
                listeners['pointerup'] = handlePointerUp;

                // A pointercancel (the browser taking the gesture over for a scroll, the pointer leaving
                // the window) never fires a pointerup, which would otherwise leave the move handler bound
                // to the document and the surface following the pointer with no button held down.
                document.addEventListener('pointercancel', handlePointerUp);
                listeners['pointercancel'] = handlePointerUp;

                // A press is a move from here on, never the start of the browser's own drag: a press on the handle
                // that lands inside a selection made before it - one that reaches the handle from the content, even
                // though the handle cannot be selected itself - would otherwise drag that text away in Firefox, and
                // an image or a link in the handle would be dragged out of it in every engine, the pointer stream
                // being cancelled under the move either way.
                document.addEventListener('dragstart', handleDragStart, true);
                listeners['dragstart'] = handleDragStart;
            }

            function handleDragStart(e: DragEvent) {
                e.preventDefault();
            }

            function handlePointerMove(e: PointerEvent) {
                e.preventDefault();

                place(element.offsetLeft - (x - e.clientX), element.offsetTop - (y - e.clientY));

                x = e.clientX;
                y = e.clientY;
            }

            function place(left: number, top: number) {
                // Dragging is not a way to lose the surface: it stays inside the area it was positioned
                // in, so it can never be pushed past an edge and out of reach of the pointer that would
                // have to bring it back. A surface larger than that area is pinned to the top left of it
                // rather than clamped to a negative bound.
                const parent = element.offsetParent as HTMLElement | null;
                if (parent) {
                    left = Math.max(0, Math.min(left, parent.clientWidth - element.offsetWidth));
                    top = Math.max(0, Math.min(top, parent.clientHeight - element.offsetHeight));
                }

                element.style.left = `${left}px`;
                element.style.top = `${top}px`;

                moved = { left, top, writtenLeft: element.style.left, writtenTop: element.style.top };
            }

            function handlePointerUp() {
                // The pin was only ever for the length of the move, so the surface is given its own width
                // declaration back the moment the pointer comes up.
                if (pinnedOver !== null) {
                    element.style.width = pinnedOver;
                    pinnedOver = null;
                    delete listeners['pinnedOver'];
                }

                document.removeEventListener('pointermove', handlePointerMove);
                document.removeEventListener('pointerup', handlePointerUp);
                document.removeEventListener('pointercancel', handlePointerUp);
                document.removeEventListener('dragstart', handleDragStart, true);
            }
        }

        // Whether the pointerdown landed on something the user was reaching for rather than on the drag
        // surface itself (Utils.isInteractive), which must not turn into a drag. The drag surface of a Dialog
        // or a Modal can be the whole container, which puts every control the consumer put inside it under
        // the same handler: without this, reaching for a field, dragging a slider or selecting a word would
        // move the window. The walk stops at the drag element, which is excluded: it is the handle, and on a
        // fully draggable surface it is the container - which carries a tabindex of its own.
        private static isInteractive(target: Element | null, dragElement: HTMLElement) {
            try {
                let node = target;
                while (node && node !== dragElement) {
                    if (Utils.isInteractive(node)) return true;
                    node = node.parentElement;
                }
                return false;
            } catch (e) {
                console.error("BitBlazorUI.DragDrop.isInteractive:", e);
                return false;
            }
        }

        public static remove(key: string, dragElementSelector: string) {
            const listeners = DragDrop._listeners[key];
            if (!listeners) return;

            listeners['observer']?.disconnect();

            // Use the originally-bound drag element so cleanup still targets the
            // correct element even if the selector resolves differently now.
            const dragElement = (listeners['dragElement'] as HTMLElement) ?? (document.querySelector(dragElementSelector) as HTMLElement);
            if (dragElement) {
                dragElement.removeEventListener('pointerdown', listeners['pointerdown']);
                dragElement.style.cursor = '';
                dragElement.classList.remove('bit-mdl-nta');
            }

            // The drag writes the surface's position onto it, and that outlives the surface wherever it is
            // kept in the DOM between showings. A surface that comes back is a new showing, so it comes back
            // where it was laid out rather than where it was last left, which is what it already does
            // everywhere it is unmounted instead. The width is not blanked along with it - the surface may
            // have declared one of its own, and blanking would take that away with nothing to put it back -
            // so only a pin this cleanup has landed in the middle of is given back here.
            const element = listeners['element'] as HTMLElement;
            if (element) {
                element.style.left = '';
                element.style.top = '';

                if (listeners['pinnedOver'] !== undefined) {
                    element.style.width = listeners['pinnedOver'];
                }
            }

            document.removeEventListener('pointermove', listeners['pointermove']);
            document.removeEventListener('pointerup', listeners['pointerup']);
            document.removeEventListener('pointercancel', listeners['pointercancel']);
            document.removeEventListener('dragstart', listeners['dragstart'], true);

            delete listeners['observer'];
            delete listeners['pointerdown'];
            delete listeners['pointermove'];
            delete listeners['pointerup'];
            delete listeners['pointercancel'];
            delete listeners['dragstart'];
            delete listeners['dragElement'];
            delete listeners['element'];
            delete listeners['pinnedOver'];
            delete DragDrop._listeners[key];
        }
    }
}

// bit-lazy: teardown DragDrop.remove
