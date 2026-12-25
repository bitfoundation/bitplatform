namespace BitBlazorUI {
    // The keys of a BitFileManager (BL-56 §6, §11). Its rows, tiles and tree hand their keys to .NET, which decides what is
    // selected and where the focus goes; the browser would act on some of those keys as well (Space and the arrows scroll,
    // Ctrl+A selects the page's text, Alt+Left goes back in the browser's history), and so would the list the rows are in
    // (BitVirtualize moves its focus with the arrows, Home, End and the page keys), so this takes the keys they act on away
    // from both, before either sees them. Nothing here decides what a key does.
    //
    // Alt+Left, Alt+Right and Alt+Up go back, forward and up from anywhere in the file manager but a field or a dialog, and
    // the toolbar and the row of the column headers are one tab stop each, the arrow keys moving between their buttons. The
    // handles beside the folder tree and the details pane resize them as they are dragged, and say the width to .NET once
    // they are let go of; how wide the room they share is goes to .NET as well, which bounds them by it.
    //
    // The context menu opens where it is asked for: a right-click (or a long press) on an item, on the list's empty space or
    // on a folder of the tree goes to .NET with the point, in place of the browser's menu, and so do Shift+F10 and the Menu
    // key on an item or a folder, at its middle; the contextmenu event some browsers send for those keys as well is dropped.
    export class FileManager {
        private static _managers = new Map<string, () => void>();

        // The keys that move through the list, which the selection follows; Left and Right move along a row of tiles.
        private static readonly MOVE_KEYS = ['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageDown', 'PageUp'];

        // The keys that move through the tree, which would scroll it too.
        private static readonly TREE_KEYS = ['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End', ' '];

        // The keys of a handle, which would scroll the page.
        private static readonly SPLIT_KEYS = ['ArrowLeft', 'ArrowRight', 'Home', 'End'];

        // The keys of the folder picker's list, which would scroll it.
        private static readonly PICKER_KEYS = ['ArrowDown', 'ArrowUp', 'Home', 'End', 'Backspace'];

        // How long after Shift+F10 or the Menu key a contextmenu event is taken for the one the browser sends for that key.
        private static readonly MENU_KEY_MS = 1000;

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

            // Inside one of this file manager's dialogs (delete, conflict, Move to), which keep their keys and menus; not in a
            // dialog of the app's the file manager itself is in.
            const inDialog = (el: Element) => {
                const dialog = el.closest('.bit-dlg');
                return !!dialog && root.contains(dialog);
            };

            // What a context menu is opened on: an item of the list (by its index), a folder of the tree (by its row), or the
            // list's empty space; null elsewhere, where the browser's menu stays.
            const menuTarget = (el: Element | null): [string, number] | null => {
                if (!el || inDialog(el) || isField(el)) return null;

                const item = el.closest('.bit-flm-row, .bit-flm-til');
                if (item && item.closest('.bit-flm') === root) {
                    const index = Number(item.getAttribute('data-bit-vir-index'));
                    return Number.isInteger(index) && index >= 0 ? ['item', index] : null;
                }

                const node = el.closest('.bit-flm-tni');
                if (node && node.closest('.bit-flm') === root) {
                    const row = Number(node.getAttribute('data-bit-flm-tix'));
                    return Number.isInteger(row) && row >= 0 ? ['tree', row] : null;
                }

                const list = el.closest('.bit-flm-man');
                return list && list.closest('.bit-flm') === root ? ['list', -1] : null;
            };

            let menuKeyAt = -Infinity;

            // Heard in the capture phase on the root, ahead of the list's own listener (on its root, inside this one), which
            // leaves a key whose default was prevented alone.
            const onKeyDown = (e: KeyboardEvent) => {
                if (e.defaultPrevented || Utils.isComposingKey(e)) return;
                const target = e.target as Element | null;
                if (!target || !root.contains(target)) return;

                const key = e.key;

                // Enter keeps the name typed, and would submit a form the file manager is in as well.
                if (key === 'Enter' && own(target, 'bit-flm-rni')) {
                    e.preventDefault();
                    return;
                }

                // Shift+F10 and the Menu key open the context menu of the item or the folder the focus is on, at its middle.
                if ((key === 'ContextMenu' || (key === 'F10' && e.shiftKey)) && !e.altKey && !e.ctrlKey && !e.metaKey) {
                    const where = (isItem(target) || own(target, 'bit-flm-tni')) ? menuTarget(target) : null;
                    if (!where || root.classList.contains('bit-dis')) return;

                    e.preventDefault();
                    menuKeyAt = performance.now();
                    const rect = target.getBoundingClientRect();
                    const x = Math.round(Math.max(rect.left, 0) + Math.min(rect.width, window.innerWidth) / 2);
                    const y = Math.round(Math.max(rect.top, 0) + Math.min(rect.height, window.innerHeight) / 2);
                    Utils.notifyDotNet(dotnetObj, 'ContextMenu', where[0], where[1], x, y);
                    return;
                }

                if (e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey && (key === 'ArrowLeft' || key === 'ArrowRight' || key === 'ArrowUp')) {
                    if (isField(target) || inDialog(target) || target.closest('.bit-flm') !== root) return;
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

                if (target.classList.contains('bit-flm-pkl')) {
                    if (!e.ctrlKey && !e.metaKey && (FileManager.PICKER_KEYS.indexOf(key) >= 0 || (e.altKey && key === 'ArrowUp'))) e.preventDefault();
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

            // A right-click or a long press: the file manager's menu in place of the browser's, where it has one.
            const onContextMenu = (e: MouseEvent) => {
                const target = e.target as Element | null;
                if (!target || !root.contains(target)) return;

                const where = menuTarget(target);
                if (!where) return;

                e.preventDefault();

                // The event a browser sends for the key that has just opened the menu.
                if (e.button !== 2 && performance.now() - menuKeyAt < FileManager.MENU_KEY_MS) return;
                menuKeyAt = -Infinity;

                if (root.classList.contains('bit-dis')) return;
                Utils.notifyDotNet(dotnetObj, 'ContextMenu', where[0], where[1], e.clientX, e.clientY);
            };

            root.addEventListener('keydown', onKeyDown, true);
            root.addEventListener('pointerdown', onPointerDown);
            root.addEventListener('contextmenu', onContextMenu);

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
                root.removeEventListener('contextmenu', onContextMenu);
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

        // The field a name is typed in (an item renamed, a folder created) takes the focus, with the name selected up to the
        // given end (all of it for a negative one). A row brought into view is drawn a moment later, so the field is waited
        // for, up to a second.
        public static editName(root: HTMLElement, end: number) {
            if (!root) return;

            const find = () => Array.from(root.querySelectorAll('input.bit-flm-rni')).find(i => i.closest('.bit-flm') === root) as HTMLInputElement | undefined;
            const edit = (input: HTMLInputElement) => {
                input.focus();
                const length = input.value.length;
                input.setSelectionRange(0, end > 0 && end < length ? end : length);
            };

            const input = find();
            if (input) return edit(input);

            const until = performance.now() + 1000;
            const wait = () => {
                const found = find();
                if (found) return edit(found);
                if (performance.now() < until && root.isConnected) requestAnimationFrame(wait);
            };
            requestAnimationFrame(wait);
        }

        // The point under the narrow toolbar's More button, at its start (its right edge in a layout read right to left),
        // where the menu of the toolbar's actions opens.
        public static menuPoint(root: HTMLElement): number[] | null {
            const button = root ? Array.from(root.querySelectorAll('.bit-flm-ovf')).find(b => b.closest('.bit-flm') === root) : null;
            if (!button) return null;

            const rect = button.getBoundingClientRect();
            return [Math.round(Utils.isRtl(button as HTMLElement) ? rect.right : rect.left), Math.round(rect.bottom)];
        }

        // The folder the picker's arrow keys are on, scrolled into view in its list.
        public static revealOption(listId: string) {
            const list = document.getElementById(listId);
            const active = list?.querySelector('[aria-selected="true"]') as HTMLElement | null;
            active?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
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
