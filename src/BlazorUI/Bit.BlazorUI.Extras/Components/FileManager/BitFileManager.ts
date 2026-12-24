namespace BitBlazorUI {
    // The keys of a BitFileManager (BL-56 §6, §11). Its rows, tiles and tree hand their keys to .NET, which decides what is
    // selected and where the focus goes; the browser would act on some of those keys as well (Space and the arrows scroll,
    // Ctrl+A selects the page's text, Alt+Left goes back in the browser's history), and so would the list the rows are in
    // (BitVirtualize moves its focus with the arrows, Home, End and the page keys), so this takes the keys they act on away
    // from both, before either sees them. Nothing here decides what a key does.
    //
    // Alt+Left, Alt+Right and Alt+Up go back, forward and up from anywhere in the file manager but a field, and the toolbar
    // and the row of the column headers are one tab stop each, the arrow keys moving between their buttons. The handles
    // beside the folder tree and the details pane resize them as they are dragged, and say the width to .NET once they are
    // let go of; how wide the room they share is goes to .NET as well, which bounds them by it.
    export class FileManager {
        private static _managers = new Map<string, () => void>();

        // The keys that move through the list, which the selection follows; Left and Right move along a row of tiles.
        private static readonly MOVE_KEYS = ['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageDown', 'PageUp'];

        // The keys that move through the tree, which would scroll it too.
        private static readonly TREE_KEYS = ['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End', ' '];

        // The keys of a handle, which would scroll the page.
        private static readonly SPLIT_KEYS = ['ArrowLeft', 'ArrowRight', 'Home', 'End'];

        public static setup(id: string, root: HTMLElement, dotnetObj: DotNetObject) {
            FileManager.dispose(id);
            if (!root) return;

            // An element of this file manager, not of one nested in it.
            const own = (el: Element | null, cls: string) => !!el && el.classList.contains(cls) && el.closest('.bit-flm') === root;
            const isItem = (el: Element | null) => own(el, 'bit-flm-row') || own(el, 'bit-flm-til');

            const isField = (el: Element | null) => {
                if (!el) return false;
                const tag = el.tagName;
                return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || (el as HTMLElement).isContentEditable;
            };

            // Heard in the capture phase on the root, ahead of the list's own listener (on its root, inside this one), which
            // leaves a key whose default was prevented alone.
            const onKeyDown = (e: KeyboardEvent) => {
                if (e.defaultPrevented || Utils.isComposingKey(e)) return;
                const target = e.target as Element | null;
                if (!target || !root.contains(target)) return;

                const key = e.key;

                if (e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey && (key === 'ArrowLeft' || key === 'ArrowRight' || key === 'ArrowUp')) {
                    if (isField(target) || target.closest('.bit-flm') !== root) return;
                    e.preventDefault();
                    Utils.notifyDotNet(dotnetObj, 'Shortcut', key, isItem(target));
                    return;
                }

                if (isItem(target)) {
                    if (e.altKey || (e.metaKey && key !== 'a' && key !== 'A')) return;

                    const moves = FileManager.MOVE_KEYS.indexOf(key) >= 0;
                    const selectsAll = (key === 'a' || key === 'A') && (e.ctrlKey || e.metaKey) && !e.shiftKey;
                    const space = key === ' ';
                    const up = key === 'Backspace' && !e.ctrlKey && !e.shiftKey;

                    if (moves || selectsAll || space || up) e.preventDefault();
                    return;
                }

                if (own(target, 'bit-flm-tni')) {
                    if (!e.altKey && !e.ctrlKey && !e.metaKey && FileManager.TREE_KEYS.indexOf(key) >= 0) e.preventDefault();
                    return;
                }

                if (own(target, 'bit-flm-spl')) {
                    if (!e.altKey && !e.ctrlKey && !e.metaKey && FileManager.SPLIT_KEYS.indexOf(key) >= 0) e.preventDefault();
                    return;
                }

                FileManager.rove(e, target, root);
            };

            // A handle dragged: its pane follows the pointer, within the handle's own bounds, and .NET hears the width the
            // pane is left at. The tree is at the start of the line, the pane at its end, so the pointer moving toward the
            // end widens the one and narrows the other.
            const onPointerDown = (e: PointerEvent) => {
                const handle = e.target as HTMLElement | null;
                if (e.button !== 0 || !handle || !own(handle, 'bit-flm-spl') || handle.getAttribute('aria-disabled') === 'true') return;

                const which = handle.getAttribute('data-bit-flm-split');
                const pane = which === 'tree' ? handle.previousElementSibling as HTMLElement | null : handle.nextElementSibling as HTMLElement | null;
                if (!pane) return;

                e.preventDefault();
                handle.setPointerCapture(e.pointerId);
                handle.classList.add('bit-flm-sdr');

                const min = Number(handle.getAttribute('aria-valuemin')) || 0;
                const max = Number(handle.getAttribute('aria-valuemax')) || Number.MAX_SAFE_INTEGER;
                const startX = e.clientX;
                const startWidth = pane.getBoundingClientRect().width;
                const endward = Utils.isRtl(root) ? -1 : 1;
                const grows = which === 'tree' ? 1 : -1;
                let width = startWidth;

                const onMove = (m: PointerEvent) => {
                    width = Math.min(max, Math.max(min, startWidth + (m.clientX - startX) * endward * grows));
                    pane.style.inlineSize = `${Math.round(width)}px`;
                };

                const onUp = () => {
                    handle.removeEventListener('pointermove', onMove);
                    handle.removeEventListener('pointerup', onUp);
                    handle.removeEventListener('pointercancel', onUp);
                    handle.classList.remove('bit-flm-sdr');
                    if (handle.hasPointerCapture(e.pointerId)) handle.releasePointerCapture(e.pointerId);
                    if (Math.round(width) !== Math.round(startWidth)) Utils.notifyDotNet(dotnetObj, 'Resized', which, Math.round(width));
                };

                handle.addEventListener('pointermove', onMove);
                handle.addEventListener('pointerup', onUp);
                handle.addEventListener('pointercancel', onUp);
            };

            root.addEventListener('keydown', onKeyDown, true);
            root.addEventListener('pointerdown', onPointerDown);

            // The width of the room of the panes: at once, and then once a resize settles.
            const body = Array.from(root.children).find(c => c.classList.contains('bit-flm-bdy'));
            let told = 0;
            let timer: number | undefined;
            const tell = () => {
                const width = body!.clientWidth;
                if (!width || width === told) return;
                told = width;
                Utils.notifyDotNet(dotnetObj, 'Measured', width);
            };
            const observer = new ResizeObserver(() => {
                if (!told) return tell();
                window.clearTimeout(timer);
                timer = window.setTimeout(tell, 100);
            });
            if (body) observer.observe(body);

            FileManager._managers.set(id, () => {
                observer.disconnect();
                window.clearTimeout(timer);
                root.removeEventListener('keydown', onKeyDown, true);
                root.removeEventListener('pointerdown', onPointerDown);
            });
        }

        public static dispose(id: string) {
            const stop = FileManager._managers.get(id);
            if (!stop) return;
            FileManager._managers.delete(id);
            stop();
        }

        // An address of the bytes of a file the details pane previews (an image, a sound or a video sent as a stream).
        public static async objectUrl(stream: any, contentType: string): Promise<string | null> {
            if (!stream) return null;
            const buffer: ArrayBuffer = await stream.arrayBuffer();
            return URL.createObjectURL(new Blob([buffer], contentType ? { type: contentType } : undefined));
        }

        // The bytes at an address the browser may load, which the details pane previews a PDF from. No more than the limit is
        // read of it.
        public static async readUrl(url: string, limit: number): Promise<Blob> {
            const response = await fetch(url);
            if (!response.ok || !response.body) throw new Error(`The file could not be read (${response.status}).`);

            const reader = response.body.getReader();
            const chunks: BlobPart[] = [];
            let size = 0;
            for (;;) {
                const { done, value } = await reader.read();
                if (done) return new Blob(chunks);

                size += value.byteLength;
                if (size > limit) {
                    reader.cancel().catch(() => { });
                    throw new Error('The file is too large to preview.');
                }
                chunks.push(value as BlobPart);
            }
        }

        // Lets go of an address objectUrl made.
        public static revokeUrl(url: string) {
            if (url && url.startsWith('blob:')) URL.revokeObjectURL(url);
        }

        // The arrow keys, Home and End between the buttons of the toolbar or of the header row: the one the focus goes to
        // becomes the group's tab stop. The next button is on the left in a layout read right to left.
        private static rove(e: KeyboardEvent, target: Element, root: HTMLElement) {
            if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;

            const key = e.key;
            if (key !== 'ArrowLeft' && key !== 'ArrowRight' && key !== 'Home' && key !== 'End') return;

            const group = target.closest('[data-bit-flm-rove]') as HTMLElement | null;
            if (!group || group.closest('.bit-flm') !== root || target.tagName !== 'BUTTON') return;

            const buttons = Array.from(group.querySelectorAll('button')).filter(b => b.offsetParent !== null || b === target) as HTMLElement[];
            const at = buttons.indexOf(target as HTMLElement);
            if (at < 0 || buttons.length < 2) return;

            const forward = Utils.isRtl(group) ? 'ArrowLeft' : 'ArrowRight';
            const next = key === 'Home' ? 0
                       : key === 'End' ? buttons.length - 1
                       : key === forward ? (at + 1) % buttons.length
                       : (at - 1 + buttons.length) % buttons.length;

            e.preventDefault();
            buttons.forEach((b, i) => b.setAttribute('tabindex', i === next ? '0' : '-1'));
            buttons[next].focus();
        }
    }
}

// bit-lazy: teardown FileManager.dispose FileManager.revokeUrl
