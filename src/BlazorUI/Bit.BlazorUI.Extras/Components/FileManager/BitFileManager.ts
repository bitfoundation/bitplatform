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
    //
    // Items of the list and folders of the tree are dragged onto a folder (a row, a tile, a folder of the tree) or the list's
    // empty space (the folder shown): this decides where a drag would land, marks it, scrolls the list and the tree near their
    // edges, expands a folder of the tree the drag rests on, and tells .NET which items a drag carries and where they were let
    // go of, moved or (with Ctrl, or Option on macOS) copied. Files dragged from the desktop land the same way: a hidden file
    // input takes them (its DropZoneSelector), and this tells .NET where, just before, as it does for files pasted.
    export class FileManager {
        private static _managers = new Map<string, () => void>();

        // The files on their way straight from the browser to an upload target, by the file manager and their key.
        private static _sends = new Map<string, XMLHttpRequest>();

        // The type of the data of a drag of a file manager's items, which holds the id of the file manager they are of.
        private static readonly ITEMS_TYPE = 'application/x-bit-flm';

        // How long a drag rests on a collapsed folder of the tree before it expands.
        private static readonly EXPAND_MS = 800;

        // How far from the edge of the list or the tree a drag scrolls it, and by how much at a time.
        private static readonly SCROLL_EDGE = 40;
        private static readonly SCROLL_STEP = 12;

        // How often the progress of a file sent to an upload target is told.
        private static readonly PROGRESS_MS = 200;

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

        // The key of the last drop or paste of files, whichever file manager of the page it was on.
        private static _filesKey = 0;

        // Marks a drop or a paste of files with a key of its own, which the file input that takes it hands over with the files
        // (BitFileInput.ts): however long it takes to read a folder, .NET knows which drop they came from.
        private static keyFiles(e: Event): number {
            return (e as any).__bitFilesKey = ++FileManager._filesKey;
        }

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

            // The kind of the pointer last pressed: a long press of a touch screen opens the context menu, never a drag.
            let pointerType = '';
            const onPointerType = (e: PointerEvent) => { pointerType = e.pointerType; };

            const hasType = (e: DragEvent, type: string) => !!e.dataTransfer && Array.prototype.includes.call(e.dataTransfer.types, type);

            // A drag of this file manager's items: where it started, and whether that item was selected (the selection goes
            // along with it).
            let dragFrom: { el: Element, area: string, index: number, selected: boolean } | null = null;

            // Where a drag lands: a folder of the list or of the tree that takes a drop, or else the list's empty space (an
            // item that is no folder included) for the folder shown, where it takes one; null where it does not land.
            const dropTarget = (el: EventTarget | null): { el: Element, area: string, index: number } | null => {
                if (!(el instanceof Element) || !root.contains(el) || inDialog(el)) return null;

                const folder = el.closest('[data-bit-flm-fld]');
                if (folder && folder.closest('.bit-flm') === root) {
                    const tree = folder.classList.contains('bit-flm-tni');
                    const index = Number(folder.getAttribute(tree ? 'data-bit-flm-tix' : 'data-bit-vir-index'));
                    if (Number.isInteger(index) && index >= 0) return { el: folder, area: tree ? 'tree' : 'item', index };
                }

                const list = el.closest('.bit-flm-man');
                return list && list.closest('.bit-flm') === root && root.hasAttribute('data-bit-flm-acc') ? { el: list, area: 'list', index: -1 } : null;
            };

            // Moved rather than copied, unless the file manager only copies, or Ctrl (Option on macOS) is held where it does both.
            const effectOf = (e: DragEvent) => {
                const effects = root.getAttribute('data-bit-flm-dnd') || '';
                return effects === 'c' || (effects.indexOf('c') >= 0 && (e.ctrlKey || e.altKey)) ? 'copy' : 'move';
            };

            // A drag never lands on an item it carries, nor moves the items of the list into the folder they are in.
            const refuses = (target: { el: Element, area: string }, effect: string) => {
                if (!dragFrom) return true;
                if (target.el === dragFrom.el) return true;
                if (target.area === 'list') return dragFrom.area === 'item' && effect === 'move';
                return target.area === 'item' && dragFrom.area === 'item' && dragFrom.selected && target.el.getAttribute('aria-selected') === 'true';
            };

            // The one place a drag would land, marked.
            let marked: Element | null = null;
            const mark = (el: Element | null) => {
                if (el === marked) return;
                marked?.classList.remove('bit-flm-dov');
                marked = el;
                marked?.classList.add('bit-flm-dov');
            };

            // A collapsed folder of the tree the drag rests on expands.
            let resting: Element | null = null;
            let restTimer: number | undefined;
            const rest = (el: EventTarget | null) => {
                const node = el instanceof Element ? el.closest('.bit-flm-tni') : null;
                const at = node && node.closest('.bit-flm') === root && node.getAttribute('aria-expanded') === 'false' ? node : null;
                if (at === resting) return;

                window.clearTimeout(restTimer);
                resting = at;
                if (!at) return;

                restTimer = window.setTimeout(() => {
                    resting = null;
                    const row = Number(at.getAttribute('data-bit-flm-tix'));
                    if (at.isConnected && Number.isInteger(row)) Utils.notifyDotNet(dotnetObj, 'DragExpand', row);
                }, FileManager.EXPAND_MS);
            };

            // The list and the tree scroll while a drag is near their top or bottom.
            const scrollNearEdge = (e: DragEvent) => {
                const box = e.target instanceof Element ? e.target.closest('.bit-flm-lst, .bit-flm-tre') as HTMLElement | null : null;
                if (!box || box.closest('.bit-flm') !== root) return;

                const rect = box.getBoundingClientRect();
                const edge = Math.min(FileManager.SCROLL_EDGE, rect.height / 4);
                if (e.clientY < rect.top + edge) box.scrollTop -= FileManager.SCROLL_STEP;
                else if (e.clientY > rect.bottom - edge) box.scrollTop += FileManager.SCROLL_STEP;
            };

            const endDrag = () => {
                dragFrom = null;
                mark(null);
                window.clearTimeout(restTimer);
                resting = null;
            };

            const onDragStart = (e: DragEvent) => {
                dragFrom = null;
                const source = e.target instanceof Element ? e.target.closest('[draggable="true"]') : null;
                if (!source || !e.dataTransfer || source.closest('.bit-flm') !== root || root.classList.contains('bit-dis')) return;

                const effects = root.getAttribute('data-bit-flm-dnd');
                const tree = own(source, 'bit-flm-tni');
                const index = Number(source.getAttribute(tree ? 'data-bit-flm-tix' : 'data-bit-vir-index'));
                if (!effects || pointerType === 'touch' || (!tree && !isItem(source)) || !Number.isInteger(index) || index < 0) {
                    e.preventDefault();
                    return;
                }

                dragFrom = { el: source, area: tree ? 'tree' : 'item', index, selected: source.getAttribute('aria-selected') === 'true' };
                e.dataTransfer.setData(FileManager.ITEMS_TYPE, id);
                e.dataTransfer.effectAllowed = effects === 'mc' ? 'copyMove' : effects === 'm' ? 'move' : 'copy';
                Utils.notifyDotNet(dotnetObj, 'DragStart', dragFrom.area, index);
            };

            // Files of the desktop over a place they do not land in: the file input, which hears the drag after this, would
            // take them anywhere in its zone, so the window, after it, says they do not land.
            let filesRefused = false;

            const onDragOver = (e: DragEvent) => {
                filesRefused = false;
                if (!e.dataTransfer) return;

                if (hasType(e, FileManager.ITEMS_TYPE)) {
                    scrollNearEdge(e);
                    rest(e.target);

                    // Another file manager's items are none of this one's.
                    const target = dragFrom ? dropTarget(e.target) : null;
                    const effect = effectOf(e);
                    if (!target || refuses(target, effect)) return mark(null);

                    e.preventDefault();
                    e.dataTransfer.dropEffect = effect;
                    return mark(target.el);
                }

                if (!hasType(e, 'Files') || !root.hasAttribute('data-bit-flm-up')) return;

                scrollNearEdge(e);
                rest(e.target);
                const target = dropTarget(e.target);
                filesRefused = !target;
                mark(target ? target.el : null);
            };

            const onWindowDragOver = (e: DragEvent) => {
                if (filesRefused && e.dataTransfer && root.contains(e.target as Node)) e.dataTransfer.dropEffect = 'none';
                filesRefused = false;
            };

            const onDragLeave = (e: DragEvent) => {
                if (!root.contains(e.relatedTarget as Node | null)) {
                    mark(null);
                    window.clearTimeout(restTimer);
                    resting = null;
                }
            };

            // Files of the desktop let go of: .NET hears where, before the file input hands them over.
            const onDropCapture = (e: DragEvent) => {
                if (hasType(e, FileManager.ITEMS_TYPE) || !hasType(e, 'Files') || !root.hasAttribute('data-bit-flm-up')) return;

                mark(null);
                const target = dropTarget(e.target);
                if (target) Utils.notifyDotNet(dotnetObj, 'FileDrop', target.area, target.index, FileManager.keyFiles(e));
            };

            // Items let go of onto a folder.
            const onDrop = (e: DragEvent) => {
                if (!hasType(e, FileManager.ITEMS_TYPE)) return;

                const target = dragFrom ? dropTarget(e.target) : null;
                const effect = effectOf(e);
                const refused = !target || refuses(target, effect);
                endDrag();
                if (refused) return;

                e.preventDefault();
                Utils.notifyDotNet(dotnetObj, 'DropItems', target!.area, target!.index, effect === 'copy');
            };

            // Files pasted: into the folder of the tree the focus is on, or the folder shown.
            const onPaste = (e: ClipboardEvent) => {
                const target = e.target as Element | null;
                if (!e.clipboardData || e.clipboardData.files.length === 0 || !root.hasAttribute('data-bit-flm-up')) return;
                if (!target || !root.contains(target) || isField(target) || inDialog(target)) return;

                // Where the file input takes a paste: the body (its drop zone), not the toolbar.
                const zone = target.closest('[data-bit-flm-zone]');
                if (!zone || zone.closest('.bit-flm') !== root) return;

                const node = own(target, 'bit-flm-tni') && target.hasAttribute('data-bit-flm-fld') ? Number(target.getAttribute('data-bit-flm-tix')) : NaN;
                Utils.notifyDotNet(dotnetObj, 'FileDrop', Number.isInteger(node) ? 'tree' : 'list', Number.isInteger(node) ? node : -1, FileManager.keyFiles(e));
            };

            root.addEventListener('keydown', onKeyDown, true);
            root.addEventListener('pointerdown', onPointerDown);
            root.addEventListener('pointerdown', onPointerType, true);
            root.addEventListener('contextmenu', onContextMenu);
            root.addEventListener('dragstart', onDragStart);
            root.addEventListener('dragover', onDragOver);
            root.addEventListener('dragleave', onDragLeave);
            root.addEventListener('drop', onDropCapture, true);
            root.addEventListener('drop', onDrop);
            root.addEventListener('dragend', endDrag);
            root.addEventListener('paste', onPaste, true);
            window.addEventListener('dragover', onWindowDragOver);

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
                endDrag();
                root.removeEventListener('keydown', onKeyDown, true);
                root.removeEventListener('pointerdown', onPointerDown);
                root.removeEventListener('pointerdown', onPointerType, true);
                root.removeEventListener('contextmenu', onContextMenu);
                root.removeEventListener('dragstart', onDragStart);
                root.removeEventListener('dragover', onDragOver);
                root.removeEventListener('dragleave', onDragLeave);
                root.removeEventListener('drop', onDropCapture, true);
                root.removeEventListener('drop', onDrop);
                root.removeEventListener('dragend', endDrag);
                root.removeEventListener('paste', onPaste, true);
                window.removeEventListener('dragover', onWindowDragOver);
            });
        }

        public static dispose(id: string) {
            // The files it was still sending go no further.
            FileManager._sends.forEach((xhr, key) => {
                if (key.startsWith(`${id}:`)) xhr.abort();
            });

            const stop = FileManager._managers.get(id);
            if (!stop) return;
            FileManager._managers.delete(id);
            stop();
        }

        // Sends a file a hidden file input holds straight to an upload target (a presigned address, an endpoint of the app's),
        // as the request's body or a field of a form, telling .NET how far it got now and then, and the status it ended with
        // (0 without an answer, -1 when aborted). False when the file is not there to send.
        public static send(id: string, dotnetObj: DotNetObject, key: number, inputId: string, fileId: string, url: string,
                           method: string, headers: string[], formField: string | null): boolean {
            let file: File | null = null;
            try {
                file = FileInput.openReadStream(inputId, fileId);
            } catch { /* not in the input any more */ }
            if (!file) return false;

            const name = `${id}:${key}`;
            const xhr = new XMLHttpRequest();
            let told = 0;

            const done = (status: number) => {
                if (FileManager._sends.get(name) !== xhr) return;
                FileManager._sends.delete(name);
                Utils.notifyDotNet(dotnetObj, 'UploadDone', key, status);
            };

            xhr.upload.onprogress = e => {
                const now = performance.now();
                if (now - told < FileManager.PROGRESS_MS) return;
                told = now;
                Utils.notifyDotNet(dotnetObj, 'UploadProgress', key, e.loaded);
            };
            xhr.onload = () => done(xhr.status);
            xhr.onerror = () => done(0);
            xhr.ontimeout = () => done(0);
            xhr.onabort = () => done(-1);

            try {
                xhr.open(method || 'PUT', url);
                for (let i = 0; i + 1 < headers.length; i += 2) xhr.setRequestHeader(headers[i], headers[i + 1]);

                FileManager._sends.set(name, xhr);
                if (formField) {
                    const form = new FormData();
                    form.append(formField, file, file.name);
                    xhr.send(form);
                } else {
                    xhr.send(file);
                }
            } catch {
                FileManager._sends.delete(name);
                return false;
            }

            return true;
        }

        // Aborts a file send is sending.
        public static abortSend(id: string, key: number) {
            FileManager._sends.get(`${id}:${key}`)?.abort();
        }

        // Has the browser download the file at an address, under a name (an address of another origin names it itself, with
        // a Content-Disposition of its own).
        public static download(url: string, name: string) {
            const link = document.createElement('a');
            link.href = url;
            link.download = name || '';
            link.rel = 'noopener';
            link.style.display = 'none';
            document.body.appendChild(link);
            link.click();
            link.remove();
        }

        // Has the browser save the bytes of a stream as a file; the address made of them is let go of once the download has
        // had the time to take them.
        public static async save(stream: any, name: string, contentType: string) {
            const buffer: ArrayBuffer = await stream.arrayBuffer();
            const url = URL.createObjectURL(new Blob([buffer], contentType ? { type: contentType } : undefined));
            FileManager.download(url, name);
            window.setTimeout(() => URL.revokeObjectURL(url), 10000);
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

        // The point under a button of the toolbar (the narrow toolbar's More, or Upload), at its start (its right edge in a
        // layout read right to left), where its menu opens.
        public static menuPoint(root: HTMLElement, buttonClass: string): number[] | null {
            const button = root && buttonClass ? Array.from(root.getElementsByClassName(buttonClass)).find(b => b.closest('.bit-flm') === root) : null;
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

// bit-lazy: teardown FileManager.dispose FileManager.revokeUrl FileManager.abortSend
