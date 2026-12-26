namespace BitBlazorUI {
    export class FileInput {
        private static readonly IMAGE_SIZE_CONCURRENCY = 8;

        private static _fileInputs: BitFileInputItem[] = [];

        // a File handed over by the file dialog carries its path inside the picked folder in
        // webkitRelativePath, but one read out of a dropped directory entry does not - the path is only
        // known while walking the entries. It is remembered here against the File itself, so the walk can
        // hand it to the selection that the synthesized change event delivers a moment later.
        private static _relativePaths = new WeakMap<File, string>();

        // the key a hosting component marked the drop or the paste of a file with (__bitFilesKey on its event), which
        // the selection the files are delivered in hands back, however long a dropped folder took to walk.
        private static _dropKeys = new WeakMap<File, number>();

        // the elements the drag state is painted on. Several file inputs can share a zone, so each element keeps the
        // one style it had before any of them painted it, and what every one of them paints: one leaving takes only
        // its own off, and the last one gives the element its own style back.
        private static _painted = new WeakMap<HTMLElement, { style: string | null, owners: Map<object, { classes: string[], style: string | null }> }>();

        public static async setup(
            id: string,
            inputElement: HTMLInputElement,
            append: boolean,
            showPreview: boolean,
            readImageDimensions: boolean) {

            if (!append) {
                FileInput.clear(id);
            }

            const existingItems = append ? FileInput._fileInputs.filter(f => f.id === id) : [];
            // a reduce instead of a spread into Math.max, since a folder selection can carry
            // more items than the argument limit of a function call.
            const lastIndex = existingItems.reduce((max, f) => f.index + 1 > max ? f.index + 1 : max, 0);
            const files = Array.from(inputElement.files!).map((file, index) => ({
                name: file.name,
                size: file.size,
                type: file.type,
                lastModified: file.lastModified,
                relativePath: file.webkitRelativePath || FileInput._relativePaths.get(file) || '',
                dropKey: FileInput._dropKeys.get(file) || 0,
                previewUrl: (showPreview && file.type.startsWith('image/')) ? URL.createObjectURL(file) : null,
                fileId: Utils.uuidv4(),
                file: file,
                index: (index + lastIndex),
                width: null as number | null,
                height: null as number | null
            }));

            files.forEach((f) => {
                const inputItem = new BitFileInputItem(id, f.fileId, f.file, f.index, f.previewUrl);
                FileInput._fileInputs.push(inputItem);
            });

            // the input has to be emptied before awaiting anything, otherwise selecting the same file
            // right after would not raise a change event.
            inputElement.value = '';

            if (readImageDimensions) {
                await FileInput.readImageSizes(files.filter(f => f.type.startsWith('image/')));
            }

            // the File itself is only of use on this side, so it is left out of the interop payload.
            return files.map(({ file, ...info }) => info);
        }

        public static setupDragDrop(
            dropZoneElement: HTMLElement,
            inputElement: HTMLInputElement,
            dragClass: string,
            dragStyle: string | null,
            allowDrop: boolean,
            allowPaste: boolean,
            expandDirectories: boolean,
            dropZoneSelector: string | null = null) {

            let dragCounter = 0;
            let dragClasses = dragClass.split(' ').filter(c => c.length > 0);
            // what this file input paints a zone as (see _painted).
            const owner = {};

            // two file inputs can well be pointed at one shared zone, so a drop or a paste landing in it is
            // claimed by the first of them to see it rather than handed to every one of them.
            const handledFlag = '__bitFinHandled';

            // and a drag over it is accepted when any of them accepts it.
            const acceptedFlag = '__bitFinAccepted';

            function claim(e: Event) {
                if ((e as any)[handledFlag]) return false;

                (e as any)[handledFlag] = true;

                return true;
            }

            // the root is always a drop zone; the selector adds whatever else the app nominates. The listeners
            // sit on the document and ask this rather than being attached to the zones themselves, so an element
            // rendered after this component - or replaced later on - is a drop zone from the moment it matches.
            function isInZone(target: EventTarget | null): boolean {
                if (!(target instanceof Node)) return false;

                if (dropZoneElement.contains(target)) return true;

                if (!dropZoneSelector) return false;

                const element = target instanceof Element ? target : target.parentElement;

                try {
                    return element?.closest(dropZoneSelector) != null;
                } catch {
                    // an invalid selector leaves the component with its own root as the only zone.
                    return false;
                }
            }

            function resolveZones(): HTMLElement[] {
                const list: HTMLElement[] = [dropZoneElement];

                if (!dropZoneSelector) return list;

                try {
                    document.querySelectorAll(dropZoneSelector).forEach(e => {
                        if (e !== dropZoneElement && e instanceof HTMLElement) list.push(e);
                    });
                } catch { /* see isInZone */ }

                return list;
            }

            // the zones the drag state is painted on, captured when it was applied so that it comes off exactly
            // the elements it went on, whatever the DOM does in between.
            let zones: HTMLElement[] = [];

            function hasFiles(e: DragEvent) {
                return !!e.dataTransfer && Array.prototype.includes.call(e.dataTransfer.types, 'Files');
            }

            function canAcceptDrop(e: DragEvent) {
                return allowDrop && !inputElement.disabled && hasFiles(e);
            }

            function paintZone(zone: HTMLElement) {
                FileInput.paint(zone, owner, dragClasses, dragStyle);
            }

            function applyDragStyling() {
                zones = resolveZones();

                zones.forEach(zone => paintZone(zone));
            }

            // a zone can start matching the selector while the drag is in flight; the ones already painted are
            // left alone, so the style each had before the drag is remembered once. They are asked by
            // containment rather than by running the selector again, which costs nothing on a dragover.
            function isPainted(target: EventTarget | null) {
                return target instanceof Node && zones.some(zone => zone.contains(target));
            }

            function syncDragStyling() {
                resolveZones().forEach(zone => {
                    if (zones.indexOf(zone) >= 0) return;

                    zones.push(zone);
                    paintZone(zone);
                });
            }

            function clearDragStyling() {
                zones.forEach(zone => FileInput.unpaint(zone, owner));

                zones = [];
            }

            function addDragState() {
                dragCounter++;
                if (dragCounter > 1) {
                    syncDragStyling();
                    return;
                }

                applyDragStyling();
            }

            function removeDragState(force: boolean) {
                if (dragCounter === 0) return;

                dragCounter = force ? 0 : dragCounter - 1;
                if (dragCounter > 0) return;

                clearDragStyling();
            }

            // a drag of something other than files that an element inside a zone has answered already (a list
            // whose items are dragged to reorder or move them) is that element's: its drop effect is kept.
            function isAnsweredElsewhere(e: DragEvent) {
                return e.defaultPrevented && !hasFiles(e);
            }

            function onDragEnter(e: DragEvent) {
                if (!isInZone(e.target) || isAnsweredElsewhere(e)) return;

                e.preventDefault();
                if (!canAcceptDrop(e)) return;

                addDragState();
            }

            function onDragOver(e: DragEvent) {
                if (!isInZone(e.target) || isAnsweredElsewhere(e)) return;

                // the default must always be prevented, otherwise the browser navigates away
                // to the dropped file and the app state gets lost.
                e.preventDefault();

                if (!e.dataTransfer) return;

                const accepts = canAcceptDrop(e);

                // gives the OS the correct drag cursor (a copy badge or a no-drop sign); another file input of the same
                // zone that takes the drag is not overruled by this one.
                if (accepts) {
                    (e as any)[acceptedFlag] = true;
                    e.dataTransfer.dropEffect = 'copy';
                } else if (!(e as any)[acceptedFlag]) {
                    e.dataTransfer.dropEffect = 'none';
                }

                // a zone can also come up underneath a pointer that is already over it, which leaves no
                // dragenter of its own for it to be noticed by.
                if (accepts && dragCounter > 0 && !isPainted(e.target)) {
                    syncDragStyling();
                }
            }

            function onDragLeave(e: DragEvent) {
                if (!isInZone(e.target)) return;

                e.preventDefault();
                if (!hasFiles(e)) return;

                removeDragState(false);
            }

            // a drag that ends without a matching dragleave (cancelled with Escape, released outside the
            // window, or dropped on something else) would otherwise leave the counter above zero and
            // the drag classes and inline style stuck on the drop zone.
            function onDragCancel() {
                removeDragState(true);
            }

            function setFiles(files: File[] | FileList, key?: number) {
                const list = Array.from(files as ArrayLike<File>);
                if (list.length === 0) return;

                if (key) list.forEach(f => FileInput._dropKeys.set(f, key));

                // a directory input always hands over many files through the dialog,
                // so a dropped folder must not be trimmed down to a single file either.
                const acceptsMany = inputElement.multiple || inputElement.webkitdirectory;

                if (!acceptsMany && list.length > 1) {
                    const dataTransfer = new DataTransfer();
                    dataTransfer.items.add(list[0]);
                    inputElement.files = dataTransfer.files;
                } else if (files instanceof FileList) {
                    inputElement.files = files;
                } else {
                    const dataTransfer = new DataTransfer();
                    list.forEach(f => dataTransfer.items.add(f));
                    inputElement.files = dataTransfer.files;
                }

                const event = new Event('change', { bubbles: true });
                inputElement.dispatchEvent(event);
            }

            function onDrop(e: DragEvent) {
                if (!isInZone(e.target) || isAnsweredElsewhere(e)) return;

                e.preventDefault();
                removeDragState(true);

                if (!allowDrop || inputElement.disabled || !e.dataTransfer) return;

                if (!hasFiles(e) || !claim(e)) return;

                const key = (e as any).__bitFilesKey;

                if (!expandDirectories) {
                    setFiles(e.dataTransfer.files, key);
                    return;
                }

                // the entries of a DataTransfer are only readable synchronously inside the event handler,
                // so they get collected first and walked afterwards.
                const entries = FileInput.readDroppedEntries(e.dataTransfer);
                const fallback = Array.from(e.dataTransfer.files);

                FileInput.collectEntries(entries)
                    .then(files => setFiles(files.length ? files : fallback, key))
                    .catch(() => setFiles(fallback, key));
            }

            // a paste is delivered to whatever holds the focus, so one is taken while the focus is inside a zone.
            function onPaste(e: ClipboardEvent) {
                if (!allowPaste || inputElement.disabled) return;
                if (!isInZone(e.target)) return;
                if (!e.clipboardData || e.clipboardData.files.length === 0) return;
                if (!claim(e)) return;

                setFiles(e.clipboardData.files, (e as any).__bitFilesKey);
            }

            document.addEventListener('dragenter', onDragEnter);
            document.addEventListener('dragover', onDragOver);
            document.addEventListener('dragleave', onDragLeave);
            document.addEventListener('drop', onDrop);
            document.addEventListener('paste', onPaste);
            document.addEventListener('dragend', onDragCancel);
            // the window listener only cleans the state up, it never prevents the default,
            // so a drop landing anywhere else on the page keeps behaving as it did.
            window.addEventListener('dragend', onDragCancel);
            window.addEventListener('drop', onDragCancel);

            return {
                update: (
                    newAllowDrop: boolean,
                    newAllowPaste: boolean,
                    newExpandDirectories: boolean,
                    newDragClass: string,
                    newDragStyle: string | null,
                    newDropZoneSelector: string | null = null) => {

                    allowDrop = newAllowDrop;
                    allowPaste = newAllowPaste;
                    expandDirectories = newExpandDirectories;

                    if (newDragClass !== dragClass || newDragStyle !== dragStyle || newDropZoneSelector !== dropZoneSelector) {
                        // an ongoing drag is already showing the old class and style on the old zones, which have
                        // to come off before they get replaced, otherwise nothing would ever take them off again.
                        const isDragging = dragCounter > 0;
                        if (isDragging) {
                            clearDragStyling();
                        }

                        dragClass = newDragClass;
                        dragClasses = dragClass.split(' ').filter(c => c.length > 0);
                        dragStyle = newDragStyle;
                        dropZoneSelector = newDropZoneSelector;

                        if (isDragging) {
                            applyDragStyling();
                        }
                    }

                    if (!allowDrop) {
                        removeDragState(true);
                    }
                },
                dispose: () => {
                    // a zone the app owns outlives this component, so anything painted on it while a drag was still
                    // in flight has to come off before the listeners that would have done it go.
                    removeDragState(true);

                    document.removeEventListener('dragenter', onDragEnter);
                    document.removeEventListener('dragover', onDragOver);
                    document.removeEventListener('dragleave', onDragLeave);
                    document.removeEventListener('drop', onDrop);
                    document.removeEventListener('paste', onPaste);
                    document.removeEventListener('dragend', onDragCancel);
                    window.removeEventListener('dragend', onDragCancel);
                    window.removeEventListener('drop', onDragCancel);
                }
            }

        }

        // A reset asked for goes in the same call as the click, so nothing stands between the user's click and the dialog
        // opening: a browser opens a file dialog only while that click still counts as the user's (Firefox).
        public static browse(inputElement: HTMLInputElement, resetId?: string | null) {
            if (resetId) FileInput.reset(resetId, inputElement);

            inputElement.click();
        }

        public static removeFile(id: string, fileId: string) {
            const item = FileInput._fileInputs.find(f => f.id === id && f.fileId === fileId);
            if (!item) return;

            if (item.previewUrl) {
                URL.revokeObjectURL(item.previewUrl);
            }

            FileInput._fileInputs = FileInput._fileInputs.filter(f => f !== item);
        }

        public static clear(id: string) {
            FileInput._fileInputs.filter(f => f.id === id && f.previewUrl).forEach(f => URL.revokeObjectURL(f.previewUrl!));

            FileInput._fileInputs = FileInput._fileInputs.filter(f => f.id !== id);
        }

        public static async readContent(id: string, fileId: string): Promise<Uint8Array> {
            const item = FileInput._fileInputs.find(f => f.id === id && f.fileId === fileId);
            if (!item) {
                throw new Error(`File not found: ${fileId}`);
            }

            const buffer = await item.file.arrayBuffer();
            return new Uint8Array(buffer);
        }

        public static openReadStream(id: string, fileId: string) {
            const item = FileInput._fileInputs.find(f => f.id === id && f.fileId === fileId);
            if (!item) {
                throw new Error(`File not found: ${fileId}`);
            }

            // the File is handed back as it is: the runtime wraps whatever a call typed as an
            // IJSStreamReference returns, and wrapping it here as well would hand that wrapper - which is
            // neither a blob nor a typed array - to the runtime's own wrapping and throw.
            // As a Blob it is then read in chunks straight off the disk, nothing of it ever held in the
            // page, which is what makes a file larger than the tab's memory readable at all.
            return item.file;
        }

        public static reset(id: string, inputElement: HTMLInputElement) {
            FileInput.clear(id);
            inputElement.value = '';
        }

        private static paint(zone: HTMLElement, owner: object, classes: string[], style: string | null) {
            let painted = FileInput._painted.get(zone);
            if (!painted) {
                painted = { style: null, owners: new Map() };
                FileInput._painted.set(zone, painted);
            }

            const styled = Array.from(painted.owners.values()).some(o => o.style);
            painted.owners.set(owner, { classes, style });
            zone.classList.add(...classes);

            if (!style) return;
            if (!styled) painted.style = zone.getAttribute('style');
            FileInput.restyle(zone);
        }

        private static unpaint(zone: HTMLElement, owner: object) {
            const painted = FileInput._painted.get(zone);
            const mine = painted?.owners.get(owner);
            if (!painted || !mine) return;

            painted.owners.delete(owner);
            const others = Array.from(painted.owners.values());
            zone.classList.remove(...mine.classes.filter(c => !others.some(o => o.classes.indexOf(c) >= 0)));

            if (mine.style) FileInput.restyle(zone);
            if (others.length === 0) FileInput._painted.delete(zone);
        }

        // the element's own style, with what the file inputs that paint it add to it.
        private static restyle(zone: HTMLElement) {
            const painted = FileInput._painted.get(zone)!;
            const style = [painted.style, ...Array.from(painted.owners.values()).map(o => o.style)].filter(s => s).join(';');

            if (style) {
                zone.setAttribute('style', style);
            } else {
                zone.removeAttribute('style');
            }
        }

        private static async readImageSizes(images: { file: File, width: number | null, height: number | null }[]): Promise<void> {
            // a directory selection can carry thousands of images, and decoding them all at once would
            // spike the memory and stall the tab, so a fixed window of workers walks the list instead.
            let next = 0;

            const worker = async () => {
                while (next < images.length) {
                    const image = images[next++];
                    const size = await FileInput.readImageSize(image.file);
                    image.width = size.width;
                    image.height = size.height;
                }
            };

            await Promise.all(Array.from({ length: Math.min(FileInput.IMAGE_SIZE_CONCURRENCY, images.length) }, worker));
        }

        private static async readImageSize(file: File): Promise<{ width: number | null, height: number | null }> {
            // createImageBitmap decodes off the main thread and needs no DOM, so it is the fast path.
            if (typeof createImageBitmap === 'function') {
                try {
                    const bitmap = await createImageBitmap(file);
                    const size = { width: bitmap.width, height: bitmap.height };
                    bitmap.close();
                    return size;
                } catch { /* falls back to the image element below (e.g. for SVG on some browsers) */ }
            }

            return new Promise(resolve => {
                const url = URL.createObjectURL(file);
                const image = new Image();

                const finish = (width: number | null, height: number | null) => {
                    URL.revokeObjectURL(url);
                    resolve({ width, height });
                };

                image.onload = () => finish(image.naturalWidth, image.naturalHeight);
                image.onerror = () => finish(null, null);
                image.src = url;
            });
        }

        private static readDroppedEntries(dataTransfer: DataTransfer): any[] {
            const items = dataTransfer.items;
            if (!items || items.length === 0) return [];

            const entries: any[] = [];
            for (let i = 0; i < items.length; i++) {
                const item = items[i] as any;
                if (item.kind !== 'file') continue;

                entries.push(item.webkitGetAsEntry ? item.webkitGetAsEntry() : item.getAsFile());
            }

            return entries.filter(e => !!e);
        }

        private static async collectEntries(entries: any[]): Promise<File[]> {
            const files: File[] = [];

            for (const entry of entries) {
                await FileInput.collectEntry(entry, files);
            }

            return files;
        }

        private static async collectEntry(entry: any, files: File[]): Promise<void> {
            if (entry instanceof File) {
                files.push(entry);
                return;
            }

            if (entry.isFile) {
                return new Promise<void>(resolve => entry.file(
                    (file: File) => {
                        // fullPath is rooted at the drop ("/folder/sub/a.txt"); the leading slash is dropped
                        // so it reads the same as the webkitRelativePath of a folder picked through the dialog.
                        // A file dropped on its own is rooted at the drop too ("/a.txt"), which is just its name
                        // and not a relative path, so it is left empty the way the dialog reports it.
                        const path: string = (entry.fullPath || '').replace(/^\//, '');
                        if (path.includes('/')) {
                            FileInput._relativePaths.set(file, path);
                        }
                        files.push(file);
                        resolve();
                    },
                    () => resolve()));
            }

            if (entry.isDirectory) {
                const reader = entry.createReader();

                // readEntries only returns a batch at a time, so it must be called until it comes back empty.
                while (true) {
                    const batch: any[] = await new Promise(resolve => reader.readEntries(
                        (result: any[]) => resolve(result),
                        () => resolve([])));

                    if (batch.length === 0) break;

                    for (const child of batch) {
                        await FileInput.collectEntry(child, files);
                    }
                }
            }
        }
    }

    class BitFileInputItem {
        id: string;
        fileId: string;
        file: File;
        index: number;
        previewUrl: string | null;

        constructor(id: string, fileId: string, file: File, index: number, previewUrl: string | null) {
            this.id = id;
            this.fileId = fileId;
            this.file = file;
            this.index = index;
            this.previewUrl = previewUrl;
        }
    }
}
