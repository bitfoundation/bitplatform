namespace BitBlazorUI {
    // The script of BitBlockEditor (BL-49 §5, option B). Blazor renders the blocks; this owns the text inside each one: a
    // text host (`[data-bke-host]`) is filled once with the block's text and edited by the browser from then on, and
    // what the user types reaches .NET as the host's markup, which .NET puts into the model's vocabulary. Structure edits
    // (Enter, Backspace at a start, Delete at an end, a Markdown shortcut, a paste of blocks) are sent to .NET as what
    // the host holds on either side of the caret, and .NET renders the result and hands the caret back through sync.
    //
    // A host's content is written again only when .NET says so: when its data-bke-rev differs from the one it was last
    // written for, from its data-bke-text. Everything else - typing, IME, spell-check, the caret - stays the browser's.
    //
    // Offsets count a host's characters with a line break as one, as .NET counts a block's text. A line break is a <br>;
    // the last <br> of a host only holds its last line open (as in any HTML block) and is not part of the text.
    //
    // Whole blocks (BL-49 §6, §8, §11) are .NET's: the keys of a text that act on its block (Escape, Tab, Alt+Shift and the
    // arrows, Ctrl+/) go there with the text, and while blocks are selected the document holds the focus and its keys go
    // there as names (OnBlockKey). Only a copy of the selected blocks is written here, from what .NET handed over.
    //
    // A slash typed in a text opens .NET's slash menu (BL-49 §12), and image files pasted or dropped go to .NET as streams,
    // one image block each.
    //
    // The pointer drags a block by its handle on BitSortable's browser layer (BL-49 §11, BL-51): the document and its lists
    // of children are registered with it as a handle is pressed, and its calls about them go to .NET's OnBlockDrag*.

    type BlockEditorKind = 'insert' | 'delete' | 'compose' | 'other';

    interface BlockEditorState {
        dotnet: DotNetObject;
        listeners: [string, EventListener][];
        timers: Map<HTMLElement, number>;
        // The hosts whose typing was reported without being made a step yet.
        uncommitted: Set<HTMLElement>;
        runKind: BlockEditorKind | null;
        // The caret in that text when the edit was asked: put back as Blazor focuses the moved text again, so a key pressed
        // before .NET hands the caret back goes where the caret was, not at the start of the text.
        movedOffset: number;
        lastInputAt: number;
        composing: boolean;
        // The block whose text last held the focus: the one Tab comes back to, and the one a command acts on.
        active: string | null;
        // Counts the moves of the focus into a host, and the count when the last edit went to .NET: a caret the edit hands
        // back is placed only when the focus has not moved on since.
        focusGen: number;
        requestGen: number;
        // A split sent to .NET and not yet rendered: what is typed meanwhile belongs to the new block, so it is held and
        // put into that block once it is there.
        pending: BlockEditorPending | null;
        // The editor's root, which holds the document, the inline toolbar and the link panel.
        root: HTMLElement;
        rootListeners: [string, EventListener][];
        onSelection: EventListener;
        // The last selection in a text host, by text offsets: a command from the toolbar, the link panel or the app puts
        // it back before it acts, since the focus may have gone to them in between.
        saved: BlockEditorSaved | null;
        // What the inline toolbar was last told, so the selection is reported only when that changes.
        shown: string;
        frame: number;
        // A mark an inline Markdown shortcut just made: the next character typed goes after it, not into it.
        leaveMark: Element | null;
        // The no-break space the editor itself just wrote behind a mark (typeMarked): the one settleSpace may turn back
        // into an ordinary space once a word follows it. A no-break space the author wrote is never touched.
        typedSpace: { node: Text, offset: number } | null;
        // Keeps the inline toolbar and the link panel inside the root as Blazor places and re-places them.
        placer: MutationObserver | null;
        // A press in a text that may become a drag across blocks, which selects them (BL-49 §6).
        drag: { from: string, to: string, host: HTMLElement, started: boolean } | null;
        // A selection of blocks asked of .NET and not rendered yet: the document already has the focus, and its keys go to
        // .NET as the keys of a selection, which .NET takes after the selection it asked for.
        selecting: boolean;
        // The text a move or a nesting of its block was asked from: the edit moves it in the page, which keeps its focus but
        // not its caret, so the caret .NET hands back is put in it even though it has the focus.
        moved: string | null;
        // A slash that opened the slash menu, which .NET has not rendered yet: what is typed meanwhile is held, and goes into
        // the menu's filter box as it appears (BL-49 §12).
        slash: BlockEditorPending | null;
        // The lists registered with BitSortable's browser layer, and the press listener that registers them.
        lists: Set<HTMLElement>;
        onPress: EventListener;
        onSubmit: EventListener;
    }

    interface BlockEditorSaved {
        id: string;
        start: number;
        end: number;
        // The selection itself, a live range the DOM keeps up to date: put back as it was while it still covers the same
        // text, so a caret right behind a mark stays outside it, which the text offsets cannot tell apart.
        range: Range;
    }

    interface BlockEditorPending {
        host: HTMLElement;
        text: string;
        // Whether typing is still held: the focus moving to another host gives the typing back to the browser.
        holding: boolean;
        timer: number;
    }

    export class BlockEditor {
        // How long typing waits before it is reported: the value follows the text without a call per character.
        public static readonly DEBOUNCE_MS = 400;
        // How long typing after Enter is held for the new block before it goes into the old one after all (a split .NET
        // never answered).
        public static readonly PENDING_MS = 3000;
        // A pause longer than this ends a run of typing, so the next one is a step of its own (BitRichTextEditorHistory).
        public static readonly TYPING_PAUSE_MS = 600;
        // How long the blocks slide aside as a dragged one passes them, before the motion tokens pace it.
        public static readonly SLIDE_MS = 150;
        // Characters that end an undo "word": the step closes after them.
        public static readonly WORD_BOUNDARY = /[\s.,;:!?()\[\]{}'" ]/;

        // The marks of the model's vocabulary (BL-49 §3) that the formatting commands toggle.
        public static readonly MARKS: BitRichTextEditorMark[] =
            ['bold', 'italic', 'underline', 'strikeThrough', 'inlineCode', 'highlight', 'subscript', 'superscript'];

        // The browser's own formatting inputs (a context menu, the macOS Touch Bar), run as the editor's commands.
        public static readonly FORMAT_INPUTS: { [inputType: string]: string } = {
            formatBold: 'bold', formatItalic: 'italic', formatUnderline: 'underline', formatStrikeThrough: 'strikeThrough',
            formatSubscript: 'subscript', formatSuperscript: 'superscript', formatRemove: 'removeFormat'
        };

        // The inline Markdown shortcuts: the delimiter just typed closes a run that becomes a mark. The longest delimiters
        // come first, so ** is never read as two * runs. They are the RichTextEditor's.
        public static readonly INLINE_RULES: { rx: RegExp, mark: BitRichTextEditorMark }[] = [
            { rx: /\*\*([^\s*][^*]*?)\*\*$/, mark: 'bold' },
            { rx: /__([^\s_][^_]*?)__$/, mark: 'bold' },
            { rx: /~~([^\s~][^~]*?)~~$/, mark: 'strikeThrough' },
            { rx: /(?<![\w*])\*([^\s*][^*]*?)\*$/, mark: 'italic' },
            { rx: /(?<![\w_])_([^\s_][^_]*?)_$/, mark: 'italic' },
            { rx: /(?<!`)`([^`]+)`$/, mark: 'inlineCode' }
        ];

        // The forms whose submission waits for what was typed last, and the one being submitted again after that wait.
        private static readonly heldForms = new Set<HTMLFormElement>();
        private static releasedForm: HTMLFormElement | null = null;

        public static setup(doc: HTMLElement, dotnet: DotNetObject) {
            BlockEditor.dispose(doc);

            const state: BlockEditorState = {
                dotnet,
                listeners: [],
                timers: new Map(),
                uncommitted: new Set(),
                runKind: null,
                lastInputAt: 0,
                composing: false,
                active: null,
                focusGen: 0,
                requestGen: 0,
                pending: null,
                root: doc.parentElement || doc,
                rootListeners: [],
                onSelection: () => BlockEditor.scheduleSelection(doc, state),
                saved: null,
                shown: '',
                frame: 0,
                leaveMark: null,
                typedSpace: null,
                placer: null,
                drag: null,
                selecting: false,
                moved: null,
                movedOffset: 0,
                slash: null,
                lists: new Set(),
                onPress: (e: Event) => BlockEditor.onHandlePress(doc, state, e as PointerEvent),
                onSubmit: (e: Event) => { BlockEditor.onFormSubmit(state, e as SubmitEvent); }
            };

            // On the window in the capture phase, so the lists are registered before BitSortable's own listener on the
            // document takes the press.
            window.addEventListener('pointerdown', state.onPress, true);

            // On the window in the capture phase as well, ahead of Blazor's and the page's own handlers of the submission.
            window.addEventListener('submit', state.onSubmit, true);

            const on = (type: string, handler: (e: any) => void) => {
                doc.addEventListener(type, handler);
                state.listeners.push([type, handler]);
            };

            // The inline toolbar and the link panel sit beside the document, inside the root.
            const onRoot = (type: string, handler: (e: any) => void) => {
                state.root.addEventListener(type, handler);
                state.rootListeners.push([type, handler]);
            };

            onRoot('keydown', (e: KeyboardEvent) => BlockEditor.onToolbarKeyDown(doc, state, e));
            onRoot('focusout', (e: FocusEvent) => {
                const to = e.relatedTarget as Node | null;
                const leaving = e.target as Element | null;

                // An element that is no longer in the page lost the focus to a render of .NET's that took it out (the
                // menu or the panel closing), which .NET knows of; and on WebAssembly .NET cannot be called from inside
                // its own render.
                if (leaving && !leaving.isConnected) return;

                const fromPanel = !!leaving?.closest?.('.bit-bke-lnk');
                const fromMenu = !!leaving?.closest?.('.bit-bke-mnu');
                const fromSlash = !!leaving?.closest?.('.bit-bke-sls');
                const fromImage = !!leaving?.closest?.('.bit-bke-ipn');

                // The focus going from the link panel, a menu or the image panel into the document (a click in another
                // block, say) dismisses it too: each acts on the block or the text it was opened for.
                if (to && state.root.contains(to) && !((fromPanel || fromMenu || fromSlash || fromImage) && doc.contains(to))) return;

                // The focus left the editor from the link panel, a menu or the image panel, which goes with it. A press on
                // one of their buttons keeps the focus where it is (WebKit focuses no button it clicks), so it never reads as
                // leaving.
                if (fromPanel) Utils.notifyDotNet(state.dotnet, 'OnLinkDismissed');
                // After the task, in case a render of .NET's is what moves the focus on.
                const alive = () => (doc as any)._bke === state;
                if (fromMenu) setTimeout(() => alive() && Utils.notifyDotNet(state.dotnet, 'OnBlockKey', 'dismiss'));
                if (fromSlash) setTimeout(() => alive() && Utils.notifyDotNet(state.dotnet, 'OnSlashDismissed'));
                // The file picker the panel opens takes the window's focus while it is open, which is not the panel's
                // focus going anywhere: it comes back to the panel's file field.
                if (fromImage) {
                    setTimeout(() => alive() && document.hasFocus()
                        && !state.root.querySelector('.bit-bke-ipn')?.contains(document.activeElement)
                        && Utils.notifyDotNet(state.dotnet, 'OnImageDismissed'));
                }
                BlockEditor.scheduleSelection(doc, state);
            });
            document.addEventListener('selectionchange', state.onSelection);

            // Blazor writes where the toolbar and the link panel go; their rendered width decides whether that still fits.
            if (typeof MutationObserver !== 'undefined') {
                const placer = new MutationObserver(() => BlockEditor.placePopups(state));
                placer.observe(state.root, { childList: true });
                state.placer = placer;
                BlockEditor.placePopups(state);
            }

            on('beforeinput', (e: InputEvent) => BlockEditor.onBeforeInput(doc, state, e));
            on('input', (e: InputEvent) => BlockEditor.onInput(doc, state, e));
            on('keydown', (e: KeyboardEvent) => BlockEditor.onKeyDown(doc, state, e));
            on('paste', (e: ClipboardEvent) => BlockEditor.onPaste(doc, state, e));
            on('focusin', (e: FocusEvent) => BlockEditor.onFocusIn(doc, state, e));
            on('focusout', (e: FocusEvent) => BlockEditor.onFocusOut(doc, state, e));
            on('compositionstart', (e: CompositionEvent) => BlockEditor.onCompositionStart(doc, state, e));
            on('compositionend', (e: CompositionEvent) => BlockEditor.onCompositionEnd(doc, state, e));
            on('pointerdown', (e: PointerEvent) => BlockEditor.onPointerDown(doc, state, e));
            on('pointermove', (e: PointerEvent) => BlockEditor.onPointerMove(doc, state, e));
            on('pointerup', () => { state.drag = null; });
            on('dragover', (e: DragEvent) => BlockEditor.onDragOver(doc, e));
            on('drop', (e: DragEvent) => BlockEditor.onDrop(doc, state, e));

            (doc as any)._bke = state;
        }

        // After a render: writes every host .NET rewrote (and every host rendered for the first time), keeps one host in
        // the tab order, and puts the caret where .NET said - or the focus on the document while blocks are selected, or
        // on the block menu.
        public static sync(doc: HTMLElement, caretId: string | null, caretOffset: number, focus?: string | null) {
            const state = (doc as any)._bke as BlockEditorState | undefined;
            if (!state) return;

            state.selecting = false;

            const pending = state.pending;
            BlockEditor.endPending(state);

            const written = new Set<HTMLElement>();
            for (const host of BlockEditor.hosts(doc)) {
                const rev = host.getAttribute('data-bke-rev');
                if ((host as any)._bkeRev === rev) continue;

                BlockEditor.cancel(state, host);
                BlockEditor.fill(host);
                (host as any)._bkeRev = rev;
                written.add(host);
            }

            // The focus moved to another block while the edit made its round trip: the caret it hands back would take the
            // focus away from where the user went.
            const superseded = state.focusGen !== state.requestGen;

            if (caretId && !superseded) state.active = caretId;
            BlockEditor.rove(doc, state);

            if (caretId) {
                // A block that has the focus and was not written again keeps its caret: the user may have typed on in it
                // while the edit made its round trip (after a shortcut, say), and the caret is already after that. One the
                // edit moved keeps the focus but not the caret, which the move took out of it.
                const host = BlockEditor.hostById(doc, caretId);
                const moved = state.moved === caretId;
                if (host && !superseded && (written.has(host) || moved || document.activeElement !== host || !BlockEditor.range(host))) {
                    BlockEditor.placeCaret(host, caretOffset);
                }

                // What was typed after Enter goes into the block Enter made, after the split .NET applied.
                if (host && pending && pending.text) BlockEditor.insertHeld(state, host, pending.text, superseded ? caretOffset : null);
            } else if (pending && pending.text && pending.host.isConnected) {
                BlockEditor.insertHeld(state, pending.host, pending.text, null);
            }

            if (focus === 'doc') {
                doc.focus({ preventScroll: true });
                BlockEditor.cursorIntoView(doc);
            } else if (focus === 'menu') {
                state.root.querySelector<HTMLElement>('.bit-bke-mnu [role="menuitem"]')?.focus({ preventScroll: true });
            }

            state.moved = null;
            state.requestGen = state.focusGen;
            BlockEditor.scheduleSelection(doc, state);
        }

        public static focus(doc: HTMLElement, preventScroll: boolean) {
            const state = (doc as any)._bke as BlockEditorState | undefined;
            if (BlockEditor.selecting(doc)) {
                doc.focus({ preventScroll });
                return;
            }

            const host = (state?.active && BlockEditor.hostById(doc, state.active)) || BlockEditor.hosts(doc)[0];
            if (!host) return;

            host.focus({ preventScroll });
            const selection = getSelection();
            if (selection && host.isContentEditable && !host.contains(selection.anchorNode)) {
                BlockEditor.placeCaret(host, BlockEditor.plain(host).length, !preventScroll);
            }
        }

        // The block holding the caret, or the one that last did: its id, the caret's offset in it and its text as typed.
        public static caret(doc: HTMLElement): string[] | null {
            const state = (doc as any)._bke as BlockEditorState | undefined;
            if (!state) return null;

            const focused = BlockEditor.hostOf(doc, document.activeElement);
            const host = focused || (state.active ? BlockEditor.hostById(doc, state.active) : null);
            if (!host) return null;

            BlockEditor.cancel(state, host);
            state.requestGen = state.focusGen;
            return [host.getAttribute('data-bke-host')!, String(BlockEditor.caretOffset(host)), BlockEditor.read(host)];
        }

        // Runs a formatting command (a mark, removeFormat, link with its address, unlink) on the selection in a text host:
        // the one in it now, or the last one a host held, put back first. Returns whether anything changed.
        public static format(doc: HTMLElement, command: string, value: string | null): boolean {
            const state = (doc as any)._bke as BlockEditorState | undefined;
            if (!state) return false;

            const host = BlockEditor.restore(doc);
            return !!host && BlockEditor.applyFormat(doc, state, host, command, value);
        }

        // Puts the focus back in the text host that last held a selection, with that selection. Returns the host.
        public static restore(doc: HTMLElement): HTMLElement | null {
            const state = (doc as any)._bke as BlockEditorState | undefined;
            if (!state) return null;

            const focused = BlockEditor.hostOf(doc, document.activeElement);
            if (focused && BlockEditor.range(focused)) return focused;

            const saved = state.saved;
            const host = (saved && BlockEditor.hostById(doc, saved.id)) || (state.active ? BlockEditor.hostById(doc, state.active) : null);
            if (!host) return null;

            host.focus({ preventScroll: true });
            const own = !!saved && saved.id === BlockEditor.id(host);

            // The selection as it was, while it is still in the host over the same text; the offsets otherwise.
            const live = own ? saved!.range : null;
            if (live && host.contains(live.startContainer) && host.contains(live.endContainer)
                && BlockEditor.offsetOf(host, live.startContainer, live.startOffset) === saved!.start
                && BlockEditor.offsetOf(host, live.endContainer, live.endOffset) === saved!.end) {
                BlockEditor.select(live.cloneRange());
                return host;
            }

            const length = BlockEditor.plain(host).length;
            const start = own ? Math.min(saved!.start, length) : length;
            const end = own ? Math.min(saved!.end, length) : length;
            BlockEditor.select(BlockEditor.rangeBetween(host, start, end));
            return host;
        }

        public static dispose(doc: HTMLElement) {
            const state = (doc as any)?._bke as BlockEditorState | undefined;
            if (!state) return;

            state.listeners.forEach(([type, handler]) => doc.removeEventListener(type, handler));
            state.rootListeners.forEach(([type, handler]) => state.root.removeEventListener(type, handler));
            document.removeEventListener('selectionchange', state.onSelection);
            state.placer?.disconnect();
            cancelAnimationFrame(state.frame);
            state.timers.forEach(timer => clearTimeout(timer));
            state.timers.clear();
            BlockEditor.endPending(state);
            BlockEditor.endSlash(state);
            window.removeEventListener('pointerdown', state.onPress, true);
            window.removeEventListener('submit', state.onSubmit, true);
            state.lists.forEach(list => Sortable.unregister(list));
            state.lists.clear();
            delete (doc as any)._bke;
        }

        // A press on a block's handle may become a drag (BL-49 §11): the lists of the document are registered with
        // BitSortable's browser layer first, as they are now. A list rendered since is registered, one gone is let go of.
        private static onHandlePress(doc: HTMLElement, state: BlockEditorState, e: PointerEvent) {
            const handle = (e.target as Element | null)?.closest?.('.bit-bke-hdl');
            if (!handle || handle.closest('.bit-bke-doc') !== doc) return;

            for (const list of Array.from(state.lists)) {
                if (list.isConnected) continue;
                Sortable.unregister(list);
                state.lists.delete(list);
            }

            const lists = [doc, ...Array.from(doc.querySelectorAll<HTMLElement>('.bit-bke-chd'))]
                .filter(list => list.hasAttribute('data-bit-srt-list') && list.closest('.bit-bke-doc') === doc);
            // The picture that follows the pointer is drawn on the document's own background.
            const background = getComputedStyle(doc).backgroundColor;
            for (const list of lists) {
                const opts = {
                    id: list.getAttribute('data-bit-srt-list')!,
                    handle: '.bit-bke-hdl',
                    // The side of the block under the pointer decides: before it in its upper half, after it in its lower one.
                    swapThreshold: 1,
                    invertSwap: true,
                    invertedSwapThreshold: 1,
                    direction: 'vertical' as const,
                    animation: BlockEditor.SLIDE_MS,
                    swap: false,
                    multiDrag: false,
                    // The keyboard moves blocks with Alt+Shift and the arrows (§11), which is the drag's alternative.
                    keyboard: false,
                    delay: 0,
                    touchDelay: 0,
                    delayTolerance: 5,
                    // A picture of the block follows every pointer, the mouse's too: a native drag would carry the text of
                    // the block into the text it is dropped on.
                    forceFallback: true,
                    dragClass: 'bit-bke-prv',
                    dragStyle: `background-color: ${background}`,
                    scroll: true,
                    scrollSensitivity: 40,
                    scrollSpeed: 16
                };

                if (state.lists.has(list)) {
                    Sortable.configure(list, opts);
                } else {
                    Sortable.register(list, BlockEditor.sortBridge(state, list), opts);
                    state.lists.add(list);
                }
            }
        }

        // What BitSortable's browser layer calls a list's component through: the editor's own calls, named by the block
        // whose children the list holds (null for the document).
        private static sortBridge(state: BlockEditorState, list: HTMLElement): DotNetObject {
            const parent = list.getAttribute('data-bke-parent');
            const methods: { [method: string]: string } = { OnDragStart: 'OnBlockDragStart', OnDragOver: 'OnBlockDragOver', OnDragEnd: 'OnBlockDragEnd' };
            return {
                invokeMethod<T>(): T {
                    throw new Error('BitBlockEditor: a list of blocks takes no synchronous calls.');
                },
                invokeMethodAsync<T>(method: string, ...args: any[]): Promise<T> {
                    const own = methods[method];
                    return own
                        ? state.dotnet.invokeMethodAsync<T>(own, parent, ...args)
                        : Promise.reject(new Error(`BitBlockEditor: a list of blocks takes no ${method}.`));
                },
                dispose() { }
            };
        }

        // ---- events ----

        private static onBeforeInput(doc: HTMLElement, state: BlockEditorState, e: InputEvent) {
            const host = BlockEditor.hostOf(doc, e.target);
            if (!host || !host.isContentEditable) return;

            const type = e.inputType;

            // The history is the editor's: the browser's own stack knows nothing of what .NET rewrote.
            if (type === 'historyUndo' || type === 'historyRedo') {
                e.preventDefault();
                BlockEditor.history(state, host, type === 'historyUndo');
                return;
            }

            // Formatting is the editor's too, in the vocabulary: the browser's would write markup the model does not know.
            if (type.startsWith('format')) {
                e.preventDefault();
                const command = BlockEditor.FORMAT_INPUTS[type];
                if (command) BlockEditor.applyFormat(doc, state, host, command, null);
                return;
            }

            if (Utils.isComposingKey(e) || state.composing) return;

            // Typing after a slash, while .NET opens the slash menu, is held for the menu's filter box.
            if (state.slash?.host === host) {
                e.preventDefault();
                if (type === 'insertText' && e.data) state.slash.text += e.data;
                else if (type === 'deleteContentBackward') state.slash.text = state.slash.text.slice(0, -1);
                return;
            }

            // Typing after Enter, while .NET makes the new block, is held for that block.
            if (state.pending?.holding) {
                e.preventDefault();
                if (type === 'insertText' && e.data) state.pending.text += e.data;
                else if (type === 'deleteContentBackward') state.pending.text = state.pending.text.slice(0, -1);
                return;
            }

            // A character typed right behind a mark an inline shortcut made, or where marks are set for the text typed
            // next, is written by the editor: the browser would type it into the mark, or without the marks.
            if ((type === 'insertText' || type === 'insertReplacementText') && e.data && BlockEditor.typeMarked(state, host, e)) return;

            if (type === 'insertParagraph') {
                e.preventDefault();
                BlockEditor.enter(doc, state, host);
                return;
            }

            if (type === 'insertLineBreak') {
                e.preventDefault();
                BlockEditor.commitBefore(state, host, 'other');
                BlockEditor.insertBreak(host);
                BlockEditor.report(state, host, true);
                return;
            }

            if (type === 'insertFromDrop') {
                e.preventDefault();
                BlockEditor.drop(state, host, e);
                return;
            }

            // The keys are handled as they go down (onKeyDown); this is for an input with no key behind it, such as a
            // virtual keyboard's.
            if (type.startsWith('delete') && BlockEditor.mergeAtEdge(state, host, type.endsWith('Backward'))) {
                e.preventDefault();
                return;
            }

            BlockEditor.commitBefore(state, host, BlockEditor.kindOf(type));
        }

        // Backspace at the start of a block, or Delete at its end, joins it to its neighbour. Returns whether it did: a
        // caret anywhere else, or a selection, is the browser's to delete in.
        private static mergeAtEdge(state: BlockEditorState, host: HTMLElement, backward: boolean): boolean {
            const range = BlockEditor.range(host);
            if (!range || !range.collapsed) return false;

            const offset = BlockEditor.offsetOf(host, range.startContainer, range.startOffset);
            const length = BlockEditor.plain(host).length;

            if (backward ? offset !== 0 : offset < length) return false;

            BlockEditor.structure(state, host);
            if (backward) {
                Utils.notifyDotNet(state.dotnet, 'OnMergeBackward', BlockEditor.id(host), BlockEditor.read(host));
            } else {
                Utils.notifyDotNet(state.dotnet, 'OnMergeForward', BlockEditor.id(host), BlockEditor.read(host), length);
            }
            return true;
        }

        private static onInput(doc: HTMLElement, state: BlockEditorState, e: InputEvent) {
            const host = BlockEditor.hostOf(doc, e.target);
            if (!host) return;

            if (Utils.isComposingKey(e) || state.composing) {
                BlockEditor.schedule(state, host);
                return;
            }

            BlockEditor.tidy(host);
            BlockEditor.typed(state, host, e.inputType, e.data);
        }

        // What follows an input in a host: a Markdown shortcut it completes, else the text reported as typing.
        private static typed(state: BlockEditorState, host: HTMLElement, inputType: string, data: string | null) {
            // Only the input right after the editor wrote a no-break space can settle it.
            const space = state.typedSpace;
            state.typedSpace = null;

            if (inputType === 'insertText' && data && (BlockEditor.rule(state, host, data) || BlockEditor.inlineRule(state, host, data))) return;

            if (inputType === 'insertText' && data === '/' && BlockEditor.slash(state, host)) return;

            if (inputType === 'insertText' && data && /\S$/.test(data) && space) BlockEditor.settleSpace(host, data.length, space);

            const kind = BlockEditor.kindOf(inputType);
            const closes = kind === 'other'
                || (kind === 'insert' && !!data && BlockEditor.WORD_BOUNDARY.test(data[data.length - 1]));

            if (closes) {
                BlockEditor.report(state, host, true);
            } else {
                state.runKind = kind;
                BlockEditor.schedule(state, host);
            }
        }

        private static onCompositionStart(doc: HTMLElement, state: BlockEditorState, e: CompositionEvent) {
            // What was typed before the composition is a step of its own.
            const host = BlockEditor.hostOf(doc, e.target);
            if (host && (state.timers.has(host) || state.uncommitted.has(host))) BlockEditor.report(state, host, true);

            // The marks set at the caret go with the composition, and onto what it writes when it ends.
            if (host) BitRichTextEditorPendingMarks.startComposition(host, BlockEditor.range(host));
            state.composing = true;
        }

        private static onCompositionEnd(doc: HTMLElement, state: BlockEditorState, e: CompositionEvent) {
            state.composing = false;
            const host = BlockEditor.hostOf(doc, e.target);
            if (!host) return;

            const caret = BitRichTextEditorPendingMarks.endComposition(host, BlockEditor.range(host));
            if (caret) BlockEditor.select(caret);

            // A composition is a step of its own.
            BlockEditor.tidy(host);
            BlockEditor.report(state, host, true);
        }

        private static onKeyDown(doc: HTMLElement, state: BlockEditorState, e: KeyboardEvent) {
            if (Utils.isComposingKey(e)) return;

            if (e.target === doc) {
                BlockEditor.onDocKeyDown(doc, state, e);
                return;
            }

            const host = BlockEditor.hostOf(doc, e.target);
            if (!host) return;

            const mod = e.ctrlKey || e.metaKey;
            const key = e.key.length === 1 ? e.key.toLowerCase() : e.key;

            if (host.isContentEditable && mod && !e.altKey) {
                if (key === 'z' || (key === 'y' && !e.shiftKey)) {
                    e.preventDefault();
                    BlockEditor.history(state, host, key === 'z' && !e.shiftKey);
                    return;
                }

                // Ctrl+A selects the text of the block first, and every block once all of it is selected (BL-49 §6).
                if (key === 'a' && !e.shiftKey && BlockEditor.wholeTextSelected(host)) {
                    e.preventDefault();
                    BlockEditor.blockCommand(state, host, 'all');
                    return;
                }

                // Ctrl+/ opens the block menu on the block.
                if (key === '/' || e.code === 'Slash') {
                    e.preventDefault();
                    BlockEditor.blockCommand(state, host, 'menu');
                    return;
                }

                if (key === 'Enter' && host.getAttribute('data-bke-kind') === 'code') {
                    e.preventDefault();
                    BlockEditor.structure(state, host);
                    Utils.notifyDotNet(state.dotnet, 'OnExitCode', BlockEditor.id(host), BlockEditor.read(host));
                    return;
                }

                // The formatting shortcuts are the RichTextEditor's. Code has no formatting, but the keys are still the
                // editor's there: the browser would open its bookmarks or its address bar.
                const command = BlockEditor.shortcut(key, e.shiftKey);
                if (command) {
                    e.preventDefault();
                    if (host.getAttribute('data-bke-kind') === 'code') return;

                    if (command === 'link') BlockEditor.requestLink(doc, state, host);
                    else BlockEditor.applyFormat(doc, state, host, command, null);
                    return;
                }
            }

            // Alt+F10 goes to the inline toolbar while it is shown, as it goes to an editor's toolbar.
            if (e.altKey && !mod && e.key === 'F10') {
                const button = BlockEditor.toolbarButtons(state)[0];
                if (button) {
                    e.preventDefault();
                    (BlockEditor.toolbarButtons(state).find(b => b.tabIndex === 0) || button).focus();
                }
                return;
            }

            // While a split is on its way, these keys would act on the old block: Backspace takes back held typing, and the
            // others wait for the new block.
            if (state.pending?.holding && host.isContentEditable && !mod && !e.altKey
                && (e.key === 'Enter' || e.key === 'Backspace' || e.key === 'Delete')) {
                e.preventDefault();
                if (e.key === 'Backspace') state.pending.text = state.pending.text.slice(0, -1);
                return;
            }

            // While the slash menu is on its way, the keys that would act on the text or leave it wait for the menu, which
            // is what they are meant for.
            if (state.slash?.host === host && !mod
                && (e.key === 'Enter' || e.key === 'Tab' || e.key === 'Escape' || e.key.startsWith('Arrow'))) {
                e.preventDefault();
                return;
            }

            // Enter, Shift+Enter, and Backspace and Delete at an edge are taken as the key goes down, the same in every
            // engine: WebKit fires no beforeinput for a deletion that has nothing to delete.
            if (host.isContentEditable && !mod && !e.altKey && e.key === 'Enter') {
                e.preventDefault();
                if (e.shiftKey) {
                    BlockEditor.commitBefore(state, host, 'other');
                    BlockEditor.insertBreak(host);
                    BlockEditor.report(state, host, true);
                } else {
                    BlockEditor.enter(doc, state, host);
                }
                return;
            }

            if (host.isContentEditable && !e.shiftKey && (e.key === 'Backspace' || e.key === 'Delete')
                && BlockEditor.mergeAtEdge(state, host, e.key === 'Backspace')) {
                e.preventDefault();
                return;
            }

            if (host.isContentEditable && !mod && !state.pending?.holding && BlockEditor.blockKey(doc, state, host, e)) return;

            if (mod || e.altKey || e.shiftKey) return;

            if (e.key === 'ArrowUp' || e.key === 'ArrowDown' || e.key === 'ArrowLeft' || e.key === 'ArrowRight') {
                BlockEditor.arrow(doc, host, e);
            }
        }

        private static onPaste(doc: HTMLElement, state: BlockEditorState, e: ClipboardEvent) {
            // A paste while blocks are selected (or asked for) goes after them, as blocks.
            if (e.target === doc && (BlockEditor.selecting(doc) || state.selecting) && e.clipboardData) {
                e.preventDefault();
                Utils.notifyDotNet(state.dotnet, 'OnPasteBlocks', e.clipboardData.getData('text/html') || null, e.clipboardData.getData('text/plain') || null);
                return;
            }

            const host = BlockEditor.hostOf(doc, e.target);
            if (!host || !host.isContentEditable || !e.clipboardData) return;

            e.preventDefault();

            // Images pasted on their own (a screenshot, a copied file) go in as image blocks after the text. An image copied
            // from a page comes with its markup, which is read into blocks below with its address.
            const files = BlockEditor.imageFiles(e.clipboardData);
            if (files.length > 0 && !e.clipboardData.getData('text/html') && !state.pending?.holding) {
                BlockEditor.images(doc, state, BlockEditor.id(host), host, files);
                return;
            }

            const html = e.clipboardData.getData('text/html');
            const text = e.clipboardData.getData('text/plain');

            // A paste after Enter, while .NET makes the new block, is held for that block as the text it reads as.
            if (state.pending?.holding) {
                state.pending.text += text.replace(/\s*[\r\n]+\s*/g, ' ');
                return;
            }

            const range = BlockEditor.range(host);
            if (!range) return;
            const code = host.getAttribute('data-bke-kind') === 'code';

            BlockEditor.commitBefore(state, host, 'other');

            // Code takes the text as it is; formatted text takes a line of plain text as it is, without a round trip.
            if (code || (!html && !/[\r\n]/.test(text))) {
                range.deleteContents();
                BlockEditor.insertPlain(host, range, code ? text.replace(/\r\n?/g, '\n') : text);
                BlockEditor.tidy(host);
                BlockEditor.report(state, host, true);
                return;
            }

            // Anything else may be blocks: .NET reads it into blocks and pastes them between the two halves of the text.
            // What the host held before, the selection still in it, is what undoing the paste gives back.
            const original = BlockEditor.read(host);
            const offset = BlockEditor.caretOffset(host);
            range.deleteContents();
            const before = BlockEditor.half(host, range, true);
            const after = BlockEditor.half(host, range, false);
            BlockEditor.structure(state, host);
            Utils.notifyDotNet(state.dotnet, 'OnPaste', BlockEditor.id(host), original, offset, before, after, html || null, text || null);
        }

        private static onFocusIn(doc: HTMLElement, state: BlockEditorState, e: FocusEvent) {
            const host = BlockEditor.hostOf(doc, e.target);
            if (!host) return;

            // Blazor focuses a text again when it moves its block in the page, which is the edit's own doing: the caret the
            // edit hands back still goes in, and the one it had goes back in now, since the move took it out.
            if (state.moved !== BlockEditor.id(host)) state.focusGen++;
            else BlockEditor.placeCaret(host, state.movedOffset, false);
            state.selecting = false;
            // The user went to another block before the split came back: what they type now is that block's.
            if (state.pending && state.pending.host !== host) state.pending.holding = false;
            // ...or before the slash menu came: what was typed after the slash goes into its text after all.
            if (state.slash && state.slash.host !== host) BlockEditor.releaseSlash(state);

            state.active = BlockEditor.id(host);
            BlockEditor.rove(doc, state);
        }

        private static onFocusOut(doc: HTMLElement, state: BlockEditorState, e: FocusEvent) {
            const host = BlockEditor.hostOf(doc, e.target);
            if (!host) return;

            // What was typed is a step once the focus leaves it.
            if (state.timers.has(host) || state.uncommitted.has(host)) BlockEditor.report(state, host, true);
        }

        // ---- structure ----

        private static enter(doc: HTMLElement, state: BlockEditorState, host: HTMLElement) {
            const range = BlockEditor.range(host);
            if (!range) return;

            const id = BlockEditor.id(host);

            if (host.getAttribute('data-bke-kind') === 'code') {
                // Enter on an empty last line leaves the block; anywhere else it is a new line.
                const text = BlockEditor.plain(host);
                if (range.collapsed && text.endsWith('\n') && BlockEditor.offsetOf(host, range.startContainer, range.startOffset) >= text.length) {
                    BlockEditor.structure(state, host);
                    Utils.notifyDotNet(state.dotnet, 'OnExitCode', id, text);
                    return;
                }

                BlockEditor.commitBefore(state, host, 'other');
                BlockEditor.insertBreak(host);
                BlockEditor.report(state, host, true);
                return;
            }

            // ``` and a language, then Enter, starts a code block, as ``` and a space does.
            if (BlockEditor.typeOf(host) === 'paragraph' && range.collapsed) {
                const typed = BlockEditor.textBefore(host, range);
                const fence = /^```([\w+#.-]*)$/.exec(typed);
                if (fence && BlockEditor.plain(host).length === typed.length) {
                    BlockEditor.applyRule(state, host, range, fence[1] ? `code:${fence[1]}` : 'code');
                    return;
                }
            }

            // What the host held before, the selection still in it, is what undoing the split gives back.
            const original = BlockEditor.read(host);
            const offset = BlockEditor.caretOffset(host);

            range.deleteContents();
            const before = BlockEditor.half(host, range, true);
            const after = BlockEditor.half(host, range, false);

            // The first half stays at once, so it never waits for the round trip that makes the second.
            const tail = document.createRange();
            tail.setStart(range.startContainer, range.startOffset);
            tail.setEnd(host, host.childNodes.length);
            tail.deleteContents();
            BlockEditor.tidy(host);

            BlockEditor.structure(state, host);

            // Until the new block is there, typing is held for it rather than going into this one. It is held before .NET
            // is told: on WebAssembly .NET can render and sync before the call returns, and sync ends what is held.
            BlockEditor.endPending(state);
            const pending: BlockEditorPending = { host, text: '', holding: true, timer: 0 };
            pending.timer = setTimeout(() => {
                if (state.pending !== pending) return;

                // .NET never answered: the typing goes where the caret is after all.
                BlockEditor.endPending(state);
                if (pending.text && host.isConnected) BlockEditor.insertHeld(state, host, pending.text, null);
            }, BlockEditor.PENDING_MS) as unknown as number;
            state.pending = pending;

            Utils.notifyDotNet(state.dotnet, 'OnSplit', id, original, offset, before, after);
        }

        private static endPending(state: BlockEditorState) {
            if (state.pending) clearTimeout(state.pending.timer);
            state.pending = null;
        }

        // Puts held typing into a host: at the caret when the host holds it (offset null), or at an offset without moving
        // the focus, and reports it as typing.
        private static insertHeld(state: BlockEditorState, host: HTMLElement, text: string, offset: number | null) {
            const range = offset === null
                ? (BlockEditor.range(host) || BlockEditor.rangeAt(host, BlockEditor.plain(host).length))
                : BlockEditor.rangeAt(host, offset);

            range.deleteContents();
            BlockEditor.insertPlain(host, range, text, offset === null && document.activeElement === host);
            BlockEditor.tidy(host);
            state.runKind = 'insert';
            BlockEditor.schedule(state, host);
        }

        // A Markdown shortcut typed at the start of a block: `# `..`###### `, `- `, `* `, `+ `, `1. `, `[] `, `[x] `, `> `,
        // ``` ``` ``` and a language and a space, and `---`. Returns whether one was applied.
        private static rule(state: BlockEditorState, host: HTMLElement, data: string): boolean {
            const type = BlockEditor.typeOf(host);
            if (type !== 'paragraph' && type !== 'listItem') return false;

            const range = BlockEditor.range(host);
            if (!range || !range.collapsed) return false;

            const typed = BlockEditor.textBefore(host, range);
            let target: string | null = null;

            if (type === 'listItem') {
                // A bullet item turns into a task with the task's own shortcut.
                const task = data === ' ' && host.closest('.bit-bke-bullet') ? /^\[( |x|X)?\] $/.exec(typed) : null;
                if (task) target = task[1] === 'x' || task[1] === 'X' ? 'listItem:task-checked' : 'listItem:task';
            } else if (data === ' ') {
                let m: RegExpExecArray | null;
                if ((m = /^(#{1,6}) $/.exec(typed))) target = `heading:${m[1].length}`;
                else if (/^[-*+] $/.test(typed)) target = 'listItem';
                else if (/^\d{1,9}[.)] $/.test(typed)) target = 'listItem:ordered';
                else if ((m = /^\[( |x|X)?\] $/.exec(typed))) target = m[1] === 'x' || m[1] === 'X' ? 'listItem:task-checked' : 'listItem:task';
                else if (typed === '> ') target = 'quote';
                else if ((m = /^```([\w+#.-]*) $/.exec(typed))) target = m[1] ? `code:${m[1]}` : 'code';
            } else if (data === '-' && typed === '---') {
                target = 'divider';
            }

            if (!target) return false;

            BlockEditor.applyRule(state, host, range, target);
            return true;
        }

        private static applyRule(state: BlockEditorState, host: HTMLElement, range: Range, target: string) {
            const html = BlockEditor.read(host);
            const offset = BlockEditor.offsetOf(host, range.startContainer, range.startOffset);
            const code = target === 'code' || target.startsWith('code:');
            let rest = BlockEditor.half(host, range, false);

            // The shortcut goes at once, and .NET turns the block keeping the rest of its text without writing the host
            // again, so what is typed while it does stays. Code keeps the rest as the plain text it reads as.
            const head = document.createRange();
            head.setStart(host, 0);
            head.setEnd(range.startContainer, range.startOffset);
            head.deleteContents();
            if (code) {
                rest = BlockEditor.plain(host);
                host.textContent = rest;
                host.setAttribute('data-bke-kind', 'code');
            }
            BlockEditor.tidy(host);

            BlockEditor.structure(state, host);
            Utils.notifyDotNet(state.dotnet, 'OnRule', BlockEditor.id(host), html, offset, target, rest);
        }

        // Undo and redo take the host's text with them only when it holds typing not yet made a step: after an undo the host
        // may still show the text .NET is about to write over, which would otherwise come back as an edit of its own.
        private static history(state: BlockEditorState, host: HTMLElement, undo: boolean) {
            const typed = state.timers.has(host) || state.uncommitted.has(host);
            BlockEditor.structure(state, host);
            Utils.notifyDotNet(state.dotnet, undo ? 'OnUndo' : 'OnRedo',
                typed ? BlockEditor.id(host) : null, typed ? BlockEditor.read(host) : null, BlockEditor.caretOffset(host));
        }

        // A structure edit is sent with the host's text, so what was typed and not yet reported goes with it.
        private static structure(state: BlockEditorState, host: HTMLElement) {
            state.requestGen = state.focusGen;
            BlockEditor.cancel(state, host);
            state.uncommitted.delete(host);
            state.runKind = null;
        }

        private static drop(state: BlockEditorState, host: HTMLElement, e: InputEvent) {
            const text = e.dataTransfer?.getData('text/plain');
            const target = e.getTargetRanges()[0];
            if (!text || !target) return;

            BlockEditor.commitBefore(state, host, 'other');

            const range = document.createRange();
            range.setStart(target.startContainer, target.startOffset);
            range.setEnd(target.endContainer, target.endOffset);
            range.deleteContents();

            const code = host.getAttribute('data-bke-kind') === 'code';
            BlockEditor.insertPlain(host, range, code ? text.replace(/\r\n?/g, '\n') : text.replace(/\s*[\r\n]+\s*/g, ' '));
            BlockEditor.tidy(host);
            BlockEditor.report(state, host, true);
        }

        // ---- the slash menu ----

        // A slash typed in a text, at its start or after a space, opens the slash menu (BL-49 §12): .NET is sent the text
        // with the slash and without it, and where the caret is, and what is typed until the menu is there is held for its
        // filter box. Returns whether it did.
        private static slash(state: BlockEditorState, host: HTMLElement): boolean {
            if (host.getAttribute('data-bke-kind') === 'code' || state.pending?.holding) return false;

            const range = BlockEditor.range(host);
            if (!range || !range.collapsed) return false;

            const typed = BlockEditor.textBefore(host, range);
            if (!typed.endsWith('/') || (typed.length > 1 && !/\s/.test(typed[typed.length - 2]))) return false;

            const offset = BlockEditor.offsetOf(host, range.startContainer, range.startOffset);
            const mark = BlockEditor.rangeBetween(host, offset - 1, offset);
            const without = BlockEditor.half(host, mark, true) + BlockEditor.half(host, mark, false);
            const box = BlockEditor.caretBox(state, host, range);

            BlockEditor.structure(state, host);

            BlockEditor.endSlash(state);
            const slash: BlockEditorPending = { host, text: '', holding: true, timer: 0 };
            slash.timer = setTimeout(() => {
                // .NET never opened the menu: the typing goes into the text after all.
                if (state.slash === slash) BlockEditor.releaseSlash(state);
            }, BlockEditor.PENDING_MS) as unknown as number;
            state.slash = slash;

            Utils.notifyDotNet(state.dotnet, 'OnSlash', BlockEditor.id(host), BlockEditor.read(host), offset, without, box.left, box.bottom);
            return true;
        }

        // Gives what was typed after the slash back to its text, which the menu never came for.
        private static releaseSlash(state: BlockEditorState) {
            const slash = state.slash;
            BlockEditor.endSlash(state);
            if (slash && slash.text && slash.host.isConnected) BlockEditor.insertHeld(state, slash.host, slash.text, null);
        }

        private static endSlash(state: BlockEditorState) {
            if (state.slash) clearTimeout(state.slash.timer);
            state.slash = null;
        }

        // The slash menu appeared: its filter box takes the focus, with what was typed since the slash, which Blazor hears
        // as typed into it.
        private static slashShown(state: BlockEditorState, menu: HTMLElement) {
            const input = menu.querySelector<HTMLInputElement>('input');
            const text = state.slash?.text || '';
            BlockEditor.endSlash(state);
            if (!input) return;

            input.focus({ preventScroll: true });
            if (text) {
                input.value = text;
                input.dispatchEvent(new Event('input', { bubbles: true }));
            }
        }

        // Where a collapsed caret is, from the top-left corner of the root: an engine gives a caret no box of its own at the
        // edge of some nodes, and then the text's box stands in for it.
        private static caretBox(state: BlockEditorState, host: HTMLElement, range: Range): { left: number, bottom: number } {
            const rects = range.getClientRects();
            const rect = rects.length > 0 && (rects[0].height > 0 || rects[0].left > 0) ? rects[0] : host.getBoundingClientRect();
            const root = state.root.getBoundingClientRect();
            return { left: Math.round(rect.left - root.left), bottom: Math.round(rect.bottom - root.top) };
        }

        // ---- images ----

        // The image files a paste or a drop holds; .NET decides which of them it takes.
        private static imageFiles(data: DataTransfer | null): File[] {
            return data ? Array.from(data.files || []).filter(f => /^image\//i.test(f.type)) : [];
        }

        private static carriesFiles(e: DragEvent): boolean {
            return !!e.dataTransfer && Array.from(e.dataTransfer.types || []).includes('Files');
        }

        // Whether the document takes anything: a read-only or disabled editor's texts say so.
        private static editable(doc: HTMLElement): boolean {
            return BlockEditor.hosts(doc).some(h => h.getAttribute('aria-readonly') !== 'true' && h.getAttribute('aria-disabled') !== 'true');
        }

        // Files dragged over the document are the editor's to take, or the page would open them in their place.
        private static onDragOver(doc: HTMLElement, e: DragEvent) {
            if (!BlockEditor.carriesFiles(e) || !BlockEditor.editable(doc)) return;

            e.preventDefault();
            e.dataTransfer!.dropEffect = 'copy';
        }

        // Image files dropped on the document go in after the block they were dropped on; text dropped on a text is its
        // own (onBeforeInput).
        private static onDrop(doc: HTMLElement, state: BlockEditorState, e: DragEvent) {
            if (!BlockEditor.carriesFiles(e) || !BlockEditor.editable(doc)) return;

            e.preventDefault();
            const files = BlockEditor.imageFiles(e.dataTransfer);
            if (files.length === 0) return;

            const target = (e.target as Element | null)?.closest?.('[data-block-id]') as HTMLElement | null;
            const shell = target && target.closest('.bit-bke-doc') === doc ? target : null;
            const host = shell ? BlockEditor.hosts(doc).find(h => BlockEditor.shellOf(h) === shell) || null : null;
            // A text the drop lands in takes its typing with it when it has the focus; any other one has reported it.
            BlockEditor.images(doc, state, shell ? BlockEditor.shellId(shell) : null, host && document.activeElement === host ? host : null, files);
        }

        // Sends image files to .NET one after another, each after the image the one before made, with the text of the host
        // they came from (its typing taken in first). A file reaches .NET as a stream, which it reads up to its limit.
        private static async images(doc: HTMLElement, state: BlockEditorState, after: string | null, host: HTMLElement | null, files: File[]) {
            let html = host ? BlockEditor.read(host) : null;
            const offset = host ? BlockEditor.caretOffset(host) : 0;
            if (host) BlockEditor.structure(state, host);

            for (const file of files) {
                if ((doc as any)._bke !== state) return;

                try {
                    const made = await state.dotnet.invokeMethodAsync<string | null>('OnImageFile', after, html, offset,
                        file.name || 'image', file.type, file.size, (window as any).DotNet.createJSStreamReference(file));
                    if (made) after = made;
                } catch {
                    // The editor went, or the call failed: nothing more goes in.
                    return;
                }

                html = null;
            }
        }

        // ---- reporting the text ----

        // Ends the run of typing in progress when this input does not belong to it: another kind, an input that does
        // not group, or a pause. What was typed so far is then a step of its own, before this input changes it.
        private static commitBefore(state: BlockEditorState, host: HTMLElement, kind: BlockEditorKind) {
            const now = Date.now();
            const paused = now - state.lastInputAt > BlockEditor.TYPING_PAUSE_MS;
            state.lastInputAt = now;

            const breaks = state.runKind !== null && (kind !== state.runKind || kind === 'other' || (paused && kind !== 'compose'));
            if (breaks || kind === 'other') {
                if (state.timers.has(host) || state.uncommitted.has(host)) BlockEditor.report(state, host, true);
                state.runKind = null;
            }
        }

        private static schedule(state: BlockEditorState, host: HTMLElement) {
            BlockEditor.cancel(state, host);
            state.timers.set(host, setTimeout(() => {
                state.timers.delete(host);
                BlockEditor.report(state, host, false);
            }, BlockEditor.DEBOUNCE_MS) as unknown as number);
        }

        private static cancel(state: BlockEditorState, host: HTMLElement) {
            const timer = state.timers.get(host);
            if (timer !== undefined) clearTimeout(timer);
            state.timers.delete(host);
        }

        private static report(state: BlockEditorState, host: HTMLElement, commit: boolean) {
            BlockEditor.cancel(state, host);
            if (!host.isConnected) return;

            if (commit) {
                state.uncommitted.delete(host);
                state.runKind = null;
            } else {
                state.uncommitted.add(host);
            }

            Utils.notifyDotNet(state.dotnet, 'OnText', BlockEditor.id(host), BlockEditor.read(host), BlockEditor.caretOffset(host), commit);
        }

        // The hidden input a form posts the document from, rendered only with a Name.
        private static formField(state: BlockEditorState): HTMLInputElement | null {
            return state.root.querySelector<HTMLInputElement>(':scope > input[type="hidden"][name]');
        }

        // The field follows the text a round trip behind, and a form is submitted without waiting for it. So the submission
        // is held until .NET has taken in what was typed and answered with the document, and is then made again, by the same
        // button. The first editor of a form to hear it does so for every editor in the form.
        private static async onFormSubmit(state: BlockEditorState, e: SubmitEvent) {
            const form = e.target as HTMLFormElement;
            if (e.defaultPrevented || BlockEditor.releasedForm === form || typeof form.requestSubmit !== 'function') return;
            if (BlockEditor.formField(state)?.form !== form) return;

            e.preventDefault();
            e.stopImmediatePropagation();
            if (BlockEditor.heldForms.has(form)) return;

            BlockEditor.heldForms.add(form);
            const submitter = e.submitter as HTMLButtonElement | null;
            try {
                const editors = Array.from(form.querySelectorAll<HTMLElement>('.bit-bke-doc'))
                    .map(doc => (doc as any)._bke as BlockEditorState | undefined)
                    .filter((editor): editor is BlockEditorState => !!editor);

                // A circuit that never answers does not keep the form from being submitted.
                await Promise.race([
                    Promise.all(editors.map(editor => BlockEditor.settleField(editor))),
                    new Promise(resolve => setTimeout(resolve, BlockEditor.PENDING_MS))
                ]);
            } finally {
                BlockEditor.heldForms.delete(form);
            }

            // Submitted as it is asked for, so the flag stands for this submission alone.
            BlockEditor.releasedForm = form;
            try {
                form.requestSubmit(submitter?.form === form ? submitter : undefined);
            } finally {
                BlockEditor.releasedForm = null;
            }
        }

        // Reports the typing .NET has not heard of, then writes the document .NET holds after it into the field: .NET takes
        // the calls in the order they are made, so the answer comes after every edit sent before it.
        private static async settleField(state: BlockEditorState) {
            // What was typed right after Enter is held for the block Enter makes, and is reported as typing once it is there.
            while (state.pending?.text) await new Promise(resolve => setTimeout(resolve, 10));

            for (const host of new Set([...state.timers.keys(), ...state.uncommitted])) BlockEditor.report(state, host, true);

            try {
                const value = await Utils.invokeDotNet<string | null>(state.dotnet, 'OnSubmit');
                const field = BlockEditor.formField(state);
                if (field) field.value = value ?? '';
            } catch {
                // The circuit or the editor is gone: the form posts what the field last held.
            }
        }

        private static kindOf(inputType: string | null | undefined): BlockEditorKind {
            switch (inputType) {
                case 'insertText':
                case 'insertReplacementText':
                    return 'insert';
                case 'insertCompositionText':
                    return 'compose';
                default:
                    return inputType && inputType.startsWith('delete') && inputType !== 'deleteByDrag' && inputType !== 'deleteByCut'
                        ? 'delete'
                        : 'other';
            }
        }

        // ---- inline formatting ----

        private static shortcut(key: string, shift: boolean): string | null {
            if (shift) {
                if (key === 'x') return 'strikeThrough';
                if (key === 'k') return 'unlink';
                return null;
            }

            switch (key) {
                case 'b': return 'bold';
                case 'i': return 'italic';
                case 'u': return 'underline';
                case 'e': return 'inlineCode';
                case 'k': return 'link';
                case '\\': return 'removeFormat';
                default: return null;
            }
        }

        // Runs a formatting command on the selection of a text host. A mark toggled at a caret changes no markup: it is set
        // for the text typed there next. Anything that changes the text is a step of the history of its own.
        private static applyFormat(doc: HTMLElement, state: BlockEditorState, host: HTMLElement, command: string, value: string | null): boolean {
            const range = BlockEditor.range(host);
            if (!range || !host.isContentEditable || host.getAttribute('data-bke-kind') === 'code') return false;

            const mark = BitRichTextEditorMarks.isMark(command) ? command : null;

            if (range.collapsed && (mark || command === 'removeFormat')) {
                if (mark) BitRichTextEditorPendingMarks.set(host, range, mark, !BitRichTextEditorPendingMarks.isActive(host, range, mark));
                else BitRichTextEditorPendingMarks.clearAt(host, range);
                BlockEditor.reportSelection(doc, state);
                return true;
            }

            if (range.collapsed) {
                // At a caret, unlink takes the link the caret is in, as the toolbar and the panel read it (linkOf): never
                // the one the caret is right behind.
                if (command === 'unlink' && BlockEditor.linkOf(host, range) === null) return false;

                // A link typed at a caret in inline code would go into the code, which holds no link (BL-49 §3).
                if (command === 'link' && BlockEditor.linkOf(host, range) === null
                    && BitRichTextEditorMarks.markOf(host, range.startContainer, 'inlineCode')) return false;
            }

            BlockEditor.commitBefore(state, host, 'other');
            state.leaveMark = null;

            let next: Range | null = null;
            if (mark) {
                next = BitRichTextEditorMarks.apply(host, range, mark, !BitRichTextEditorPendingMarks.isActive(host, range, mark));
            } else if (command === 'removeFormat') {
                next = BitRichTextEditorMarks.removeFormat(host, range);
            } else if (command === 'unlink') {
                next = BitRichTextEditorMarks.unlink(host, range);
            } else if (command === 'link' && value) {
                next = range.collapsed ? BlockEditor.linkAtCaret(host, range, value) : BitRichTextEditorMarks.link(host, range, value);
            }

            if (!next) return false;

            // Clearing the marks inside code can take away the element the range covers, which would collapse it: the
            // selection then goes back over the same text.
            const start = BlockEditor.offsetOf(host, next.startContainer, next.startOffset);
            const end = BlockEditor.offsetOf(host, next.endContainer, next.endOffset);
            if (BlockEditor.clearInsideCode(host)) next = BlockEditor.rangeBetween(host, start, end);
            BlockEditor.select(next);
            BlockEditor.tidy(host);
            BlockEditor.report(state, host, true);
            BlockEditor.reportSelection(doc, state);
            return true;
        }

        // A link at a caret: the address of the link the caret is in changes, and anywhere else the address goes in as the
        // text it links.
        private static linkAtCaret(host: HTMLElement, range: Range, href: string): Range {
            const container = range.startContainer;
            const anchor = (container.nodeType === Node.ELEMENT_NODE ? container as Element : container.parentElement)?.closest('a');
            if (anchor && host.contains(anchor)) {
                anchor.setAttribute('href', href);
                const over = document.createRange();
                over.selectNodeContents(anchor);
                return over;
            }

            const a = document.createElement('a');
            a.setAttribute('href', href);
            a.textContent = href;
            range.insertNode(a);
            const caret = document.createRange();
            caret.setStartAfter(a);
            caret.collapse(true);
            return caret;
        }

        // The model keeps no mark inside inline code (BL-49 §3), so none is left there to show what the model does not hold.
        // Returns whether it took any away.
        private static clearInsideCode(host: HTMLElement): boolean {
            let cleared = false;
            host.querySelectorAll('code *').forEach(el => {
                if (el.nodeName !== 'BR' && el.isConnected) {
                    el.replaceWith(...Array.from(el.childNodes));
                    cleared = true;
                }
            });
            return cleared;
        }

        // Ctrl+K: .NET opens the link panel, with the address of the link the selection is in, and where to show it.
        private static requestLink(doc: HTMLElement, state: BlockEditorState, host: HTMLElement) {
            const range = BlockEditor.range(host);
            if (!range || !host.isContentEditable) return;

            BlockEditor.save(state, host, range);
            const box = BlockEditor.box(state, range);
            Utils.notifyDotNet(state.dotnet, 'OnLinkRequested', BlockEditor.linkOf(host, range), box.top, box.left, box.bottom);
        }

        // Writes a typed character where the browser would put it wrong: right behind a mark an inline shortcut made (the
        // browser types into the mark), or where marks are set for the text typed next. Returns whether it did.
        private static typeMarked(state: BlockEditorState, host: HTMLElement, e: InputEvent): boolean {
            const range = BlockEditor.range(host);
            const mark = state.leaveMark;
            state.leaveMark = null;

            let caret: Range | null | undefined = undefined;
            if (mark && mark.isConnected && host.contains(mark) && range && range.collapsed && BlockEditor.behind(mark, range)) {
                e.preventDefault();
                BlockEditor.commitBefore(state, host, 'insert');
                // A lone trailing space collapses away unless it is non-breaking, which is also what the engines write.
                const text = document.createTextNode(e.data === ' ' ? ' ' : e.data!);
                mark.after(text);
                caret = document.createRange();
                caret.setStart(text, text.length);
                caret.collapse(true);
            } else if (BitRichTextEditorPendingMarks.at(host, range)) {
                BlockEditor.commitBefore(state, host, 'insert');
                caret = BitRichTextEditorPendingMarks.type(host, range, e);
            }

            if (caret === undefined) return false;

            if (caret) BlockEditor.select(caret);
            BlockEditor.tidy(host);
            BlockEditor.typed(state, host, 'insertText', e.data);

            // The space just written is a no-break one in a text of its own, which the browser never settles itself.
            if (e.data === ' ' && caret && caret.startContainer.nodeType === Node.TEXT_NODE && caret.startOffset > 0
                && caret.startContainer.isConnected) {
                state.typedSpace = { node: caret.startContainer as Text, offset: caret.startOffset - 1 };
            }
            return true;
        }

        // A space typed at the end of a text is written as a no-break one, so it shows (the browser's, and typeMarked's).
        // Once a word follows it, it is an ordinary space between two words again - the browser does that only within
        // one text node, and not for the one typeMarked wrote (space), which is the only one settled here: a no-break
        // space the author wrote (10 kg) stays one whatever is typed after it.
        private static settleSpace(host: HTMLElement, typed: number, space: { node: Text, offset: number }) {
            const range = BlockEditor.range(host);
            if (!range || !range.collapsed || range.startContainer !== space.node) return;

            const node = range.startContainer as Text;
            const at = range.startOffset - typed - 1;
            if (at !== space.offset) return;
            if (at < 0 || node.data[at] !== ' ') return;

            const probe = document.createRange();
            probe.setStart(host, 0);
            probe.setEnd(node, at);
            const before = probe.toString();
            if (before.length === 0 || /[\s ]$/.test(before)) return;

            node.replaceData(at, 1, ' ');
        }

        // Whether a caret is right behind an element, or at the end of its last text.
        private static behind(el: Element, range: Range): boolean {
            const parent = el.parentNode;
            if (range.startContainer === parent) return range.startOffset === Array.prototype.indexOf.call(parent!.childNodes, el) + 1;

            if (!el.contains(range.startContainer) || range.startContainer.nodeType !== Node.TEXT_NODE) return false;
            const after = document.createRange();
            after.setStart(range.startContainer, range.startOffset);
            after.setEnd(el, el.childNodes.length);
            return after.toString().length === 0;
        }

        // Whether nothing with text, and no line break or image, comes after a node inside an element.
        private static endsWith(el: Element, node: Node): boolean {
            const after = document.createRange();
            after.setStartAfter(node);
            after.setEnd(el, el.childNodes.length);
            const fragment = after.cloneContents();
            return (fragment.textContent || '').length === 0 && fragment.querySelector('br,img') === null;
        }

        // An inline Markdown shortcut the character just typed completes: **bold**, __bold__, *italic*, _italic_,
        // ~~strike~~ or `code`. The run with its delimiters is a step of its own first, so one undo brings them back.
        private static inlineRule(state: BlockEditorState, host: HTMLElement, data: string): boolean {
            if (!'*_~`'.includes(data) || host.getAttribute('data-bke-kind') === 'code') return false;

            const range = BlockEditor.range(host);
            if (!range || !range.collapsed || range.startContainer.nodeType !== Node.TEXT_NODE) return false;

            const node = range.startContainer as Text;
            if (BitRichTextEditorMarks.markOf(host, node, 'inlineCode')) return false;

            const end = range.startOffset;
            const before = node.data.slice(0, end);
            for (const rule of BlockEditor.INLINE_RULES) {
                const match = rule.rx.exec(before);
                if (!match) continue;

                BlockEditor.report(state, host, true);

                node.splitText(end);
                const run = node.splitText(match.index);
                run.data = match[1];
                const over = document.createRange();
                over.selectNodeContents(run);
                BitRichTextEditorMarks.apply(host, over, rule.mark, true);
                BlockEditor.clearInsideCode(host);

                // The mark is finished: what is typed next goes after it (typeMarked) - when the run ends where the mark
                // does. A run inside a mark that was already there, with more of it after the run, keeps the caret right
                // after the run, in that mark.
                const mark = BitRichTextEditorMarks.markOf(host, run, rule.mark);
                const caret = document.createRange();
                const atEdge = !!mark && run.isConnected && BlockEditor.endsWith(mark, run);
                if (atEdge) caret.setStartAfter(mark!);
                else caret.setStart(run, run.length);
                caret.collapse(true);
                BlockEditor.select(caret);
                state.leaveMark = atEdge ? mark : null;

                BlockEditor.tidy(host);
                BlockEditor.report(state, host, true);
                return true;
            }

            return false;
        }

        // ---- whole blocks ----

        // The keys of a text that act on its block (BL-49 §6, §8, §11): Escape selects it; Shift and Up or Down at the edge
        // of its text select it and the block beside it; Tab nests it and Shift+Tab brings it out, when it can be; Alt+Shift
        // and Up or Down move it. Returns whether the key was one of them.
        private static blockKey(doc: HTMLElement, state: BlockEditorState, host: HTMLElement, e: KeyboardEvent): boolean {
            const shell = BlockEditor.shellOf(host);
            if (!shell) return false;

            if (e.key === 'Escape' && !e.altKey && !e.shiftKey) {
                e.preventDefault();
                const id = BlockEditor.id(host);
                BlockEditor.askSelection(doc, state, host, id, id);
                return true;
            }

            if (e.key === 'Tab' && !e.altKey) {
                // Tab leaves the document where there is nothing to nest the block under, so the keyboard is never held.
                if (!BlockEditor.canNest([shell], !e.shiftKey)) return false;

                e.preventDefault();
                BlockEditor.blockCommand(state, host, e.shiftKey ? 'outdent' : 'indent');
                return true;
            }

            if (e.key !== 'ArrowUp' && e.key !== 'ArrowDown') return false;
            const up = e.key === 'ArrowUp';

            if (e.altKey && e.shiftKey) {
                e.preventDefault();
                BlockEditor.blockCommand(state, host, up ? 'moveUp' : 'moveDown');
                return true;
            }

            if (!e.shiftKey || e.altKey) return false;

            // Shift and an arrow go on past the edge of the text into a selection of blocks: where the selection's moving
            // end is at the start (up) or the end (down) of the text, and a block is there to take.
            const selection = getSelection();
            if (!selection || !selection.focusNode || !host.contains(selection.focusNode)) return false;

            const at = BlockEditor.offsetOf(host, selection.focusNode, selection.focusOffset);
            if (up ? at !== 0 : at < BlockEditor.plain(host).length) return false;

            const shells = BlockEditor.shells(doc);
            const next = shells[shells.indexOf(shell) + (up ? -1 : 1)];
            if (!next) return false;

            e.preventDefault();
            BlockEditor.askSelection(doc, state, host, BlockEditor.shellId(shell), BlockEditor.shellId(next));
            return true;
        }

        // Asks .NET to select blocks from a text, with what the text holds and the caret, and gives the document the focus at
        // once: the keys pressed before .NET renders the selection are the selection's, never the text's.
        private static askSelection(doc: HTMLElement, state: BlockEditorState, host: HTMLElement | null, anchor: string, cursor: string) {
            const id = host ? BlockEditor.id(host) : null;
            const html = host ? BlockEditor.read(host) : null;
            const offset = host ? BlockEditor.caretOffset(host) : 0;
            if (host) BlockEditor.structure(state, host);

            state.selecting = true;
            getSelection()?.removeAllRanges();
            doc.focus({ preventScroll: true });
            Utils.notifyDotNet(state.dotnet, 'OnSelectBlocks', id, html, offset, anchor, cursor);
        }

        // Sends a block command of a text to .NET, with what the text holds and the caret.
        private static blockCommand(state: BlockEditorState, host: HTMLElement, command: string) {
            const html = BlockEditor.read(host);
            const offset = BlockEditor.caretOffset(host);
            BlockEditor.structure(state, host);

            if (command === 'moveUp' || command === 'moveDown' || command === 'indent' || command === 'outdent') {
                state.moved = BlockEditor.id(host);
                state.movedOffset = offset;
            }

            // Every block gets selected: the document takes the keys from here, as for any selection.
            if (command === 'all') {
                const doc = host.closest<HTMLElement>('.bit-bke-doc');
                state.selecting = true;
                getSelection()?.removeAllRanges();
                doc?.focus({ preventScroll: true });
            }

            Utils.notifyDotNet(state.dotnet, 'OnBlockCommand', BlockEditor.id(host), html, offset, command);
        }

        // The keys pressed on the document itself: while blocks are selected, the ones acting on them; otherwise Enter goes
        // back into the text that last had the focus.
        private static onDocKeyDown(doc: HTMLElement, state: BlockEditorState, e: KeyboardEvent) {
            const mod = e.ctrlKey || e.metaKey;
            const key = e.key.length === 1 ? e.key.toLowerCase() : e.key;

            if (!BlockEditor.selecting(doc) && !state.selecting) {
                if (e.key === 'Enter' && !mod && !e.altKey && !e.shiftKey) {
                    e.preventDefault();
                    BlockEditor.focus(doc, false);
                }
                return;
            }

            let command: string | null = null;
            if (e.key === 'Escape') {
                if (!mod && !e.altKey && !e.shiftKey) command = 'clear';
            } else if ((e.key === 'ArrowUp' || e.key === 'ArrowDown') && !mod) {
                const up = e.key === 'ArrowUp';
                if (e.altKey) command = e.shiftKey ? (up ? 'moveUp' : 'moveDown') : null;
                else command = e.shiftKey ? (up ? 'extendUp' : 'extendDown') : (up ? 'up' : 'down');
            } else if ((e.key === 'Home' || e.key === 'End') && !mod && !e.altKey) {
                // As in a tree: the first and the last block, and with Shift the selection reaches them.
                const first = e.key === 'Home';
                command = e.shiftKey ? (first ? 'extendFirst' : 'extendLast') : (first ? 'first' : 'last');
            } else if ((e.key === 'ArrowLeft' || e.key === 'ArrowRight') && !mod && !e.altKey && !e.shiftKey) {
                // As in a tree: the arrow that reads forward goes to the block's first child, the other to its parent.
                command = (e.key === 'ArrowRight') !== Utils.isRtl(doc) ? 'child' : 'parent';
            } else if (e.key === 'Enter') {
                if (!mod && !e.altKey && !e.shiftKey) command = 'edit';
            } else if (e.key === 'Delete' || e.key === 'Backspace') {
                if (!mod && !e.altKey) command = 'delete';
            } else if (e.key === 'Tab') {
                // As in a text, Tab leaves the document where the selection cannot be nested.
                if (!mod && !e.altKey && BlockEditor.canNest(BlockEditor.selectedRoots(doc), !e.shiftKey)) command = e.shiftKey ? 'outdent' : 'indent';
            } else if (mod && !e.altKey) {
                if (key === 'a' && !e.shiftKey) command = 'all';
                else if (key === '/' || e.code === 'Slash') command = 'menu';
                else if (key === 'z' || (key === 'y' && !e.shiftKey)) command = key === 'z' && !e.shiftKey ? 'undo' : 'redo';
                else if ((key === 'c' || key === 'x') && !e.shiftKey) {
                    e.preventDefault();
                    // A cut deletes only what it could copy: until the selection is rendered there is nothing to keep.
                    if (!BlockEditor.copy(doc)) return;

                    if (key === 'x') Utils.notifyDotNet(state.dotnet, 'OnBlockKey', 'delete');
                    return;
                } else if (key === 'v' && !e.shiftKey) {
                    BlockEditor.catchPaste(doc, state);
                    return;
                }
            }

            if (!command) return;

            e.preventDefault();
            Utils.notifyDotNet(state.dotnet, 'OnBlockKey', command);
        }

        // Writes the selected blocks to the clipboard, as Markdown and HTML, which the document carries while they are
        // selected: through a copy the editor runs itself on a field holding the Markdown selected (an engine copies nothing
        // with no text selected, and fires no copy event then), whose event writes both; the field's own text is what is
        // copied where the event is not heard. Returns whether there was anything to copy.
        private static copy(doc: HTMLElement): boolean {
            const text = doc.getAttribute('data-bke-clip-text');
            if (text === null) return false;

            const clip = { text, html: doc.getAttribute('data-bke-clip-html') || '' };
            const back = document.activeElement as HTMLElement | null;
            const field = BlockEditor.field();
            field.value = clip.text;
            field.focus({ preventScroll: true });
            field.select();

            const write = (e: ClipboardEvent) => {
                if (!e.clipboardData) return;

                e.preventDefault();
                e.clipboardData.setData('text/plain', clip.text);
                e.clipboardData.setData('text/html', clip.html);
            };

            document.addEventListener('copy', write, true);
            try {
                document.execCommand('copy');
            } catch {
                // Refused: nothing is copied.
            } finally {
                document.removeEventListener('copy', write, true);
                field.remove();
                back?.focus({ preventScroll: true });
            }

            return true;
        }

        // Ctrl+V on selected blocks: an engine fires no paste on what is not editable, so the press goes to a field for the
        // moment it takes, whose paste event hands the clipboard to .NET; then back to the document.
        private static catchPaste(doc: HTMLElement, state: BlockEditorState) {
            const field = BlockEditor.field();
            field.addEventListener('paste', (e: ClipboardEvent) => {
                e.preventDefault();
                const data = e.clipboardData;
                if (data) Utils.notifyDotNet(state.dotnet, 'OnPasteBlocks', data.getData('text/html') || null, data.getData('text/plain') || null);
            }, { once: true });

            field.focus({ preventScroll: true });
            setTimeout(() => {
                field.remove();
                if ((doc as any)._bke === state && (document.activeElement === document.body || document.activeElement === null)) doc.focus({ preventScroll: true });
            });
        }

        // A field out of sight and out of the accessibility tree, for a copy or a paste of blocks, removed once it is done.
        private static field(): HTMLTextAreaElement {
            const field = document.createElement('textarea');
            field.setAttribute('aria-hidden', 'true');
            field.tabIndex = -1;
            field.style.cssText = 'position:fixed;top:0;left:-10000px;width:1px;height:1px;opacity:0;pointer-events:none';
            document.body.appendChild(field);
            return field;
        }

        private static onPointerDown(doc: HTMLElement, state: BlockEditorState, e: PointerEvent) {
            state.drag = null;
            if (e.button !== 0) return;

            const target = e.target as Element | null;
            // The handle is Blazor's: it selects its block and opens the menu.
            if (!target || target.closest?.('.bit-bke-hdl')) return;

            const shell = target.closest?.('[data-block-id]') as HTMLElement | null;
            if (!shell || shell.closest('.bit-bke-doc') !== doc) return;

            const host = BlockEditor.hostOf(doc, target);

            if (BlockEditor.selecting(doc)) {
                // Shift and a press extend the selection to the block pressed.
                if (e.shiftKey) {
                    e.preventDefault();
                    Utils.notifyDotNet(state.dotnet, 'OnSelectBlocks', null, null, 0, null, BlockEditor.shellId(shell));
                    return;
                }

                // Any other press ends the selection. One in a text goes back to editing it, with the caret where it was
                // pressed: the text takes the press as editable already, before .NET renders it so.
                if (host && host.getAttribute('aria-readonly') !== 'true' && host.getAttribute('aria-disabled') !== 'true') host.contentEditable = 'true';
                Utils.notifyDotNet(state.dotnet, 'OnBlockKey', 'release');
                return;
            }

            if (host && host.isContentEditable && !e.shiftKey) {
                const id = BlockEditor.id(host);
                state.drag = { from: id, to: id, host, started: false };
            }
        }

        // A press in a text dragged on into another block selects the blocks from the one it started in to the one under
        // the pointer, as a block selection: a text selection never spans blocks (BL-49 §14, decision 4).
        private static onPointerMove(doc: HTMLElement, state: BlockEditorState, e: PointerEvent) {
            const drag = state.drag;
            if (!drag) return;

            if ((e.buttons & 1) === 0 || !drag.host.isConnected) {
                state.drag = null;
                return;
            }

            // The block under the pointer, read off where it is: while a text selection is dragged an engine may send the
            // moves to the element the press started in.
            const under = document.elementFromPoint(e.clientX, e.clientY);
            const shell = under?.closest?.('[data-block-id]') as HTMLElement | null;
            if (!shell || shell.closest('.bit-bke-doc') !== doc) return;

            const id = BlockEditor.shellId(shell);
            if (id === drag.to || (!drag.started && id === drag.from)) return;

            const first = !drag.started;
            drag.to = id;
            drag.started = true;

            if (first) {
                BlockEditor.askSelection(doc, state, drag.host, drag.from, id);
            } else {
                getSelection()?.removeAllRanges();
                Utils.notifyDotNet(state.dotnet, 'OnSelectBlocks', null, null, 0, drag.from, id);
            }
        }

        private static selecting(doc: HTMLElement): boolean {
            return doc.hasAttribute('data-bke-selecting');
        }

        // Every block of the document in document order: a block, the blocks nested in it, then the next one.
        private static shells(doc: HTMLElement): HTMLElement[] {
            return Array.from(doc.querySelectorAll<HTMLElement>('[data-block-id]')).filter(s => s.closest('.bit-bke-doc') === doc);
        }

        private static shellOf(host: HTMLElement): HTMLElement | null {
            return host.closest<HTMLElement>('[data-block-id]');
        }

        private static shellId(shell: HTMLElement): string {
            return shell.getAttribute('data-block-id')!;
        }

        // The selected blocks no other selected block holds, in document order.
        private static selectedRoots(doc: HTMLElement): HTMLElement[] {
            return BlockEditor.shells(doc).filter(s => s.getAttribute('aria-selected') === 'true'
                && s.parentElement?.closest('[data-block-id][aria-selected="true"]') == null);
        }

        // Whether blocks can be nested under the block before them (that one nests) or brought out of their parent: they
        // have to be a run of siblings, as .NET's Indent and Outdent take them.
        private static canNest(blocks: HTMLElement[], indent: boolean): boolean {
            if (blocks.length === 0) return false;

            for (let i = 1; i < blocks.length; i++) {
                if (blocks[i].previousElementSibling !== blocks[i - 1]) return false;
            }

            return indent
                ? !!blocks[0].previousElementSibling?.hasAttribute('data-nests')
                : !!blocks[0].parentElement?.classList.contains('bit-bke-chd');
        }

        // Whether all of a text is selected (or it has none), so that Ctrl+A goes on to every block.
        private static wholeTextSelected(host: HTMLElement): boolean {
            const length = BlockEditor.plain(host).length;
            if (length === 0) return true;

            const range = BlockEditor.range(host);
            return !!range && BlockEditor.offsetOf(host, range.startContainer, range.startOffset) === 0
                && BlockEditor.offsetOf(host, range.endContainer, range.endOffset) >= length;
        }

        // Keeps the cursor of a block selection in view as it moves.
        private static cursorIntoView(doc: HTMLElement) {
            const id = doc.getAttribute('aria-activedescendant');
            const cursor = id ? document.getElementById(id) : null;
            cursor?.scrollIntoView?.({ block: 'nearest' });
        }

        // The block menu goes under the handle of the block it is for, and the image panel under its image, inside the root.
        private static placeMenu(state: BlockEditorState, menu: HTMLElement) {
            const id = menu.getAttribute('data-bke-for');
            const shell = Array.from(state.root.querySelectorAll<HTMLElement>('[data-block-id]')).find(s => s.getAttribute('data-block-id') === id);
            if (!shell) return;

            const part = menu.matches('.bit-bke-mnu') ? ':scope > .bit-bke-hdl' : ':scope > .bit-bke-img';
            const anchor = (shell.querySelector(part) as HTMLElement | null) || shell;
            const box = anchor.getBoundingClientRect();
            const root = state.root.getBoundingClientRect();
            const width = state.root.clientWidth;

            const start = Utils.isRtl(state.root) ? box.right - root.left - menu.offsetWidth : box.left - root.left;
            const left = `${Math.round(Math.max(0, Math.min(start, width - menu.offsetWidth)))}px`;
            const top = `${Math.round(box.bottom - root.top + 4)}px`;

            // Written only when it moves: the placer watches the style, and a write of the same value is a change to it.
            if (menu.style.left !== left) menu.style.left = left;
            if (menu.style.top !== top) menu.style.top = top;
        }

        // The block menu's keyboard (the menu pattern): the arrows, Home and End move along its items, and Tab leaves it,
        // which closes it.
        private static onMenuKeyDown(state: BlockEditorState, menu: Element, e: KeyboardEvent) {
            if (e.key === 'Tab') {
                Utils.notifyDotNet(state.dotnet, 'OnBlockKey', 'dismiss');
                return;
            }

            const items = Array.from(menu.querySelectorAll<HTMLElement>('[role="menuitem"]'));
            let index = items.indexOf(document.activeElement as HTMLElement);

            if (e.key === 'ArrowDown') index = (index + 1) % items.length;
            else if (e.key === 'ArrowUp') index = index <= 0 ? items.length - 1 : index - 1;
            else if (e.key === 'Home') index = 0;
            else if (e.key === 'End') index = items.length - 1;
            else return;

            e.preventDefault();
            items[index]?.focus();
        }

        // ---- the inline toolbar ----

        // Reports the selection to .NET once a frame at most, and only when what the toolbar shows changes: whether a
        // non-empty selection of formatted text is there, its marks, its link, and where it is.
        private static scheduleSelection(doc: HTMLElement, state: BlockEditorState) {
            if (state.frame) return;
            state.frame = requestAnimationFrame(() => {
                state.frame = 0;
                if ((doc as any)._bke === state) BlockEditor.reportSelection(doc, state);
            });
        }

        private static reportSelection(doc: HTMLElement, state: BlockEditorState) {
            const active = document.activeElement;
            // The focus is in the toolbar or the link panel: what they act on is the selection they were opened for.
            if (active && state.root.contains(active) && !doc.contains(active)) return;

            const host = BlockEditor.hostOf(doc, active);
            const range = host ? BlockEditor.range(host) : null;
            if (host && range) {
                BlockEditor.save(state, host, range);
                BitRichTextEditorPendingMarks.follow(host, range);
            }

            const visible = !!host && !!range && !range.collapsed && host.isContentEditable && host.getAttribute('data-bke-kind') !== 'code';
            let marks = '';
            let href: string | null = null;
            let box = { top: 0, left: 0, bottom: 0 };
            if (visible) {
                // A selection, so nothing is pending at a caret: the marks are the markup's, its text read once for all.
                marks = BitRichTextEditorMarks.activeOf(host!, range!, BlockEditor.MARKS).join(',');
                href = BlockEditor.linkOf(host!, range!);
                box = BlockEditor.box(state, range!);
            }

            const shown = visible ? `${marks}|${href ?? ''}|${box.top}|${box.left}|${box.bottom}` : '';
            if (shown === state.shown) return;

            state.shown = shown;
            Utils.notifyDotNet(state.dotnet, 'OnSelection', visible, marks, href, box.top, box.left, box.bottom);
        }

        // Where a range is, in pixels from the top-left corner of the editor's root.
        private static box(state: BlockEditorState, range: Range): { top: number, left: number, bottom: number } {
            const rects = range.getClientRects();
            const rect = rects.length > 0 ? rects[0] : range.getBoundingClientRect();
            const whole = range.getBoundingClientRect();
            const root = state.root.getBoundingClientRect();
            return {
                top: Math.round(whole.top - root.top),
                left: Math.round(rect.left - root.left),
                bottom: Math.round(whole.bottom - root.top)
            };
        }

        // The address of the link the selection starts in, or null.
        private static linkOf(host: HTMLElement, range: Range): string | null {
            const container = range.startContainer;
            const anchor = (container.nodeType === Node.ELEMENT_NODE ? container as Element : container.parentElement)?.closest('a');
            return anchor && host.contains(anchor) ? anchor.getAttribute('href') : null;
        }

        private static save(state: BlockEditorState, host: HTMLElement, range: Range) {
            state.saved = {
                id: BlockEditor.id(host),
                start: BlockEditor.offsetOf(host, range.startContainer, range.startOffset),
                end: BlockEditor.offsetOf(host, range.endContainer, range.endOffset),
                range: range.cloneRange()
            };
        }

        // Keeps the toolbar and the link panel inside the root: Blazor puts each at the start of the selection, and one
        // that would then run past the root's end edge is moved back by what it overhangs, by its rendered width, never
        // past the start edge. Blazor writes a style that changed, so each is watched for it.
        private static placePopups(state: BlockEditorState) {
            const width = state.root.clientWidth;
            for (const popup of Array.from(state.root.children) as HTMLElement[]) {
                if (!popup.matches('.bit-bke-tbr, .bit-bke-lnk, .bit-bke-mnu, .bit-bke-sls, .bit-bke-ipn')) continue;

                const appeared = !(popup as any)._bkePlaced;
                if (appeared) {
                    (popup as any)._bkePlaced = true;
                    state.placer?.observe(popup, { attributes: true, attributeFilter: ['style', 'data-bke-for'] });
                }

                if (popup.matches('.bit-bke-mnu')) {
                    BlockEditor.placeMenu(state, popup);
                    // The menu takes the focus as it appears, ahead of the sync that says so: a key pressed before that
                    // would otherwise go to where the menu was opened from.
                    if (appeared) popup.querySelector<HTMLElement>('[role="menuitem"]')?.focus({ preventScroll: true });
                    continue;
                }

                // The image panel goes under its image, and takes the focus as it appears, as the menu does.
                if (popup.matches('.bit-bke-ipn')) {
                    BlockEditor.placeMenu(state, popup);
                    if (appeared) popup.querySelector<HTMLElement>('input')?.focus({ preventScroll: true });
                    continue;
                }

                if (appeared && popup.matches('.bit-bke-sls')) BlockEditor.slashShown(state, popup);

                const left = parseFloat(popup.style.left);
                if (isNaN(left)) continue;

                const fitted = Math.max(0, Math.min(left, width - popup.offsetWidth));
                if (fitted !== left) popup.style.left = `${fitted}px`;
            }
        }

        private static toolbarButtons(state: BlockEditorState): HTMLElement[] {
            const toolbar = state.root.querySelector('.bit-bke-tbr');
            return toolbar ? Array.from(toolbar.querySelectorAll<HTMLElement>('button')) : [];
        }

        // The toolbar is one tab stop: the arrows, Home and End move along it, and Escape goes back to the text with its
        // selection.
        private static onToolbarKeyDown(doc: HTMLElement, state: BlockEditorState, e: KeyboardEvent) {
            const target = e.target as HTMLElement | null;

            // Enter in the link panel's field links the text, which puts the focus back in it: on WebAssembly that happens
            // before the key's default, which would then be an Enter in the text.
            // The image panel's fields apply it the same way.
            if (e.key === 'Enter' && target?.closest?.('.bit-bke-lnk, .bit-bke-ipn') && target.nodeName === 'INPUT' && (target as HTMLInputElement).type !== 'file') {
                e.preventDefault();
                return;
            }

            const menu = target?.closest?.('.bit-bke-mnu');
            if (menu && state.root.contains(menu) && !Utils.isComposingKey(e)) {
                BlockEditor.onMenuKeyDown(state, menu, e);
                return;
            }

            const toolbar = target?.closest?.('.bit-bke-tbr');
            if (!toolbar || !state.root.contains(toolbar) || Utils.isComposingKey(e)) return;

            if (e.key === 'Escape') {
                e.preventDefault();
                BlockEditor.restore(doc);
                return;
            }

            const buttons = BlockEditor.toolbarButtons(state);
            let index = buttons.indexOf(target as HTMLElement);
            if (index < 0) return;

            const rtl = Utils.isRtl(toolbar as HTMLElement);
            const next = rtl ? 'ArrowLeft' : 'ArrowRight';
            const previous = rtl ? 'ArrowRight' : 'ArrowLeft';
            if (e.key === next) index = (index + 1) % buttons.length;
            else if (e.key === previous) index = (index - 1 + buttons.length) % buttons.length;
            else if (e.key === 'Home') index = 0;
            else if (e.key === 'End') index = buttons.length - 1;
            else return;

            e.preventDefault();
            buttons.forEach((b, i) => b.tabIndex = i === index ? 0 : -1);
            buttons[index].focus();
        }

        // ---- the caret between blocks ----

        // An arrow key at the first or last line of a block (Up, Down), or at its start or end (Left, Right, read in the
        // block's direction), goes on into the block before or after it.
        private static arrow(doc: HTMLElement, host: HTMLElement, e: KeyboardEvent) {
            const range = BlockEditor.range(host);
            if (!range || !range.collapsed) return;

            const offset = BlockEditor.offsetOf(host, range.startContainer, range.startOffset);
            const length = BlockEditor.plain(host).length;

            let backward: boolean;
            let leaves: boolean;
            if (e.key === 'ArrowUp' || e.key === 'ArrowDown') {
                backward = e.key === 'ArrowUp';
                leaves = BlockEditor.onEdgeLine(host, range, backward, offset, length);
            } else {
                backward = (e.key === 'ArrowLeft') !== Utils.isRtl(host);
                leaves = backward ? offset === 0 : offset >= length;
            }

            if (!leaves) return;

            const hosts = BlockEditor.hosts(doc);
            const next = hosts[hosts.indexOf(host) + (backward ? -1 : 1)];
            if (!next) return;

            e.preventDefault();
            BlockEditor.placeCaret(next, backward ? BlockEditor.plain(next).length : 0);
        }

        private static onEdgeLine(host: HTMLElement, range: Range, up: boolean, offset: number, length: number): boolean {
            if (length === 0) return true;

            const rects = range.getClientRects();
            const rect = rects.length > 0 ? rects[0] : range.getBoundingClientRect();
            // A caret the browser gives no box for (at a boundary between nodes) is read by its offset alone.
            if (!rect || rect.height === 0) return up ? offset === 0 : offset >= length;

            const box = host.getBoundingClientRect();
            const style = getComputedStyle(host);
            if (up) {
                const top = box.top + parseFloat(style.paddingTop) + parseFloat(style.borderTopWidth);
                return rect.top - top < rect.height / 2;
            }

            const bottom = box.bottom - parseFloat(style.paddingBottom) - parseFloat(style.borderBottomWidth);
            return bottom - rect.bottom < rect.height / 2;
        }

        // ---- reading and writing a host ----

        private static hosts(doc: HTMLElement): HTMLElement[] {
            return Array.from(doc.querySelectorAll<HTMLElement>('[data-bke-host]')).filter(h => h.closest('.bit-bke-doc') === doc);
        }

        private static hostById(doc: HTMLElement, id: string): HTMLElement | null {
            return BlockEditor.hosts(doc).find(h => h.getAttribute('data-bke-host') === id) || null;
        }

        private static hostOf(doc: HTMLElement, target: EventTarget | Element | null): HTMLElement | null {
            const node = target as Node | null;
            const element = node && (node.nodeType === Node.ELEMENT_NODE ? node as Element : node.parentElement);
            const host = element?.closest<HTMLElement>('[data-bke-host]');
            return host && host.closest('.bit-bke-doc') === doc ? host : null;
        }

        private static id(host: HTMLElement): string {
            return host.getAttribute('data-bke-host')!;
        }

        private static typeOf(host: HTMLElement): string | null {
            return host.closest('[data-block-id]')?.getAttribute('data-type') ?? null;
        }

        // Keeps one host in the tab order - the block last in focus, or the first - so Tab enters the document once and
        // leaves it with the next press. A disabled editor's hosts take no focus, and neither do the hosts while blocks are
        // selected: the document holds the focus then, as the tree of the blocks.
        private static rove(doc: HTMLElement, state: BlockEditorState) {
            const hosts = BlockEditor.hosts(doc);
            const current = hosts.find(h => BlockEditor.id(h) === state.active) || hosts[0];
            const selecting = BlockEditor.selecting(doc);
            for (const host of hosts) {
                if (host.getAttribute('aria-disabled') === 'true' || selecting) {
                    host.removeAttribute('tabindex');
                } else {
                    host.tabIndex = host === current ? 0 : -1;
                }
            }
        }

        private static fill(host: HTMLElement) {
            BitRichTextEditorPendingMarks.clear(host);
            const text = host.getAttribute('data-bke-text') || '';
            if (host.getAttribute('data-bke-kind') === 'code') {
                host.textContent = '';
                text.split('\n').forEach((line, i) => {
                    if (i > 0) host.appendChild(document.createElement('br'));
                    if (line) host.appendChild(document.createTextNode(line));
                });
                // A last line break holds an empty last line open.
                if (text.endsWith('\n')) host.appendChild(document.createElement('br'));
            } else {
                host.innerHTML = text;
            }
        }

        // What a host holds, as .NET reads it: its markup for formatted text, its text for code.
        private static read(host: HTMLElement): string {
            return host.getAttribute('data-bke-kind') === 'code' ? BlockEditor.plain(host) : host.innerHTML;
        }

        // The text of a node with a line break as a newline, less the last line break, which only holds the last line open.
        private static plain(root: Node): string {
            let text = '';
            let lastIsBreak = false;
            const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT);
            for (let n = walker.nextNode(); n; n = walker.nextNode()) {
                if (n.nodeType === Node.TEXT_NODE) {
                    const value = (n as Text).data;
                    if (value.length > 0) {
                        text += value;
                        lastIsBreak = false;
                    }
                } else if (n.nodeName === 'BR') {
                    text += '\n';
                    lastIsBreak = true;
                }
            }

            return lastIsBreak ? text.slice(0, -1) : text;
        }

        // The text from the start of the host to the caret, with a no-break space read as a space.
        private static textBefore(host: HTMLElement, range: Range): string {
            const probe = document.createRange();
            probe.setStart(host, 0);
            probe.setEnd(range.startContainer, range.startOffset);
            return probe.toString().replace(/ /g, ' ');
        }

        // The markup (the text, for code) of the part of the host before or after the caret.
        private static half(host: HTMLElement, range: Range, before: boolean): string {
            const part = document.createRange();
            if (before) {
                part.setStart(host, 0);
                part.setEnd(range.startContainer, range.startOffset);
            } else {
                part.setStart(range.endContainer, range.endOffset);
                part.setEnd(host, host.childNodes.length);
            }

            const holder = document.createElement('div');
            holder.appendChild(part.cloneContents());
            return host.getAttribute('data-bke-kind') === 'code' ? BlockEditor.plain(holder) : holder.innerHTML;
        }

        private static range(host: HTMLElement): Range | null {
            const selection = getSelection();
            if (!selection || selection.rangeCount === 0) return null;

            const range = selection.getRangeAt(0);
            return host.contains(range.startContainer) && host.contains(range.endContainer) ? range : null;
        }

        private static offsetOf(host: HTMLElement, container: Node, offset: number): number {
            const probe = document.createRange();
            probe.setStart(host, 0);
            try { probe.setEnd(container, offset); } catch { return 0; }

            const fragment = probe.cloneContents();
            return (fragment.textContent || '').length + fragment.querySelectorAll('br').length;
        }

        private static caretOffset(host: HTMLElement): number {
            const range = BlockEditor.range(host);
            return range ? BlockEditor.offsetOf(host, range.startContainer, range.startOffset) : BlockEditor.plain(host).length;
        }

        // Puts the caret at an offset of a host, and scrolls it into view unless told not to.
        private static placeCaret(host: HTMLElement, offset: number, scroll: boolean = true) {
            host.focus({ preventScroll: true });

            const selection = getSelection();
            if (!selection) return;

            const range = BlockEditor.rangeAt(host, offset);
            selection.removeAllRanges();
            selection.addRange(range);
            if (!scroll) return;

            (range.startContainer.nodeType === Node.ELEMENT_NODE ? range.startContainer as Element : range.startContainer.parentElement)
                ?.scrollIntoView?.({ block: 'nearest' });
        }

        // A collapsed range at an offset of a host.
        private static rangeAt(host: HTMLElement, offset: number): Range {
            const range = document.createRange();
            let seen = 0;
            let placed = false;
            const walker = document.createTreeWalker(host, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT);
            for (let n = walker.nextNode(); n && !placed; n = walker.nextNode()) {
                if (n.nodeType === Node.TEXT_NODE) {
                    const length = (n as Text).length;
                    if (offset <= seen + length) {
                        range.setStart(n, Math.max(0, offset - seen));
                        placed = true;
                    }
                    seen += length;
                } else if (n.nodeName === 'BR') {
                    if (offset <= seen) {
                        range.setStartBefore(n);
                        placed = true;
                    }
                    seen += 1;
                }
            }

            if (!placed) {
                range.selectNodeContents(host);
                range.collapse(false);
            }

            range.collapse(true);
            return range;
        }

        // The range between two offsets of a host.
        private static rangeBetween(host: HTMLElement, start: number, end: number): Range {
            const range = BlockEditor.rangeAt(host, start);
            if (end > start) {
                const last = BlockEditor.rangeAt(host, end);
                range.setEnd(last.startContainer, last.startOffset);
            }
            return range;
        }

        private static select(range: Range) {
            const selection = getSelection();
            if (!selection) return;

            selection.removeAllRanges();
            selection.addRange(range);
        }

        // A line break at the caret. At the end of the host a second one holds the new, empty last line open.
        private static insertBreak(host: HTMLElement) {
            const range = BlockEditor.range(host);
            if (!range) return;

            range.deleteContents();
            const br = document.createElement('br');
            range.insertNode(br);

            if (BlockEditor.isLast(host, br)) br.after(document.createElement('br'));

            const caret = document.createRange();
            caret.setStartAfter(br);
            caret.collapse(true);
            const selection = getSelection()!;
            selection.removeAllRanges();
            selection.addRange(caret);
        }

        private static insertPlain(host: HTMLElement, range: Range, text: string, select: boolean = true) {
            const fragment = document.createDocumentFragment();
            let last: Node | null = null;
            const lines = text.split('\n');
            for (let i = 0; i < lines.length; i++) {
                if (i > 0) fragment.appendChild(last = document.createElement('br'));
                if (lines[i]) fragment.appendChild(last = document.createTextNode(lines[i]));
            }
            if (!last) return;

            range.insertNode(fragment);
            if (last.nodeName === 'BR' && BlockEditor.isLast(host, last)) (last as Element).after(document.createElement('br'));
            if (!select) return;

            const caret = document.createRange();
            caret.setStartAfter(last);
            caret.collapse(true);
            const selection = getSelection()!;
            selection.removeAllRanges();
            selection.addRange(caret);
        }

        // Whether nothing with text, and no line break, comes after a node in the host.
        private static isLast(host: HTMLElement, node: Node): boolean {
            const after = document.createRange();
            after.setStartAfter(node);
            after.setEnd(host, host.childNodes.length);
            const fragment = after.cloneContents();
            return (fragment.textContent || '').length === 0 && fragment.querySelector('br') === null;
        }

        // A host left with no text loses the line break the browser keeps in it, so its placeholder shows.
        private static tidy(host: HTMLElement) {
            if ((host.textContent || '').length === 0 && host.querySelector('img') === null && host.childNodes.length > 0
                && host.querySelectorAll('br').length <= 1) {
                host.innerHTML = '';
            }
        }
    }
}

// bit-lazy: teardown BlockEditor.dispose
