namespace BitBlazorUI {
    // The script of BitCodeEditor (BL-50 §3, §5). The textarea is the editor: it holds the text, takes every key, and owns
    // the caret, the selection, the scroll and the clipboard. This draws the same text in color in the layer under it
    // (one div per line, tokenized by CodeEditorTokenizer), keeps the gutter's line numbers beside it, owns the undo
    // history (setting a textarea's value wipes the browser's), and sends each change to .NET as an edit - where it
    // started, how much it removed, what it inserted - rather than the whole value: a Blazor Server circuit takes no
    // message past 32 KB, and an edit is small. A change too large for that goes as a stream of the whole text.
    //
    // Offsets are the textarea's: UTF-16 code units, with a line break as one.

    interface CodeEditorEdit {
        start: number;
        removed: string;
        inserted: string;
    }

    interface CodeEditorStep {
        edits: CodeEditorEdit[];
        before: [number, number];
        after: [number, number];
        kind: string;
        at: number;
        closed: boolean;
    }

    export interface CodeEditorOptions {
        language?: string | null;
        languages?: CodeEditorLanguageData[] | null;
        wordWrap?: boolean;
        maxHighlightLength?: number;
        epoch?: number;
        // The width of a tab in spaces, when the app sets one; otherwise the text area's own tab-size is read.
        tabSize?: number | null;
        insertSpaces?: boolean;
        tabIndents?: boolean;
        autoClosePairs?: boolean;
        // Completions (BL-50 §11): whether they are offered, whether .NET has a provider to ask, how long typing waits
        // before asking it, and the characters that ask it at once.
        completions?: boolean;
        completionProvider?: boolean;
        completionDelay?: number;
        completionTriggers?: string | null;
        // Folding (BL-50 §9): whether it is offered, and the app's own ranges, as start and end lines (from 1) in pairs.
        folding?: boolean;
        foldRanges?: number[] | null;
    }

    // A folded range of the document, from its start to its end (offsets of the document, not of the text area): the
    // text area holds one placeholder character in its place.
    interface CodeEditorFold {
        start: number;
        end: number;
    }

    // A suggestion, as .NET's provider sends it or as the editor makes it of a keyword or a word of the code.
    interface CodeEditorCompletionItem {
        label: string;
        insert?: string | null;
        kind?: string | null;
        detail?: string | null;
        doc?: string | null;
    }

    // The completions of an editor: whether the list is open, or a request for it is on its way (pending), the offset of
    // the word it completes, what asked for it (0 typing, 1 a trigger character, 2 Ctrl+Space), the suggestions and the
    // ones the word typed so far matches, the active one, the number of the latest request (an answer to an earlier one
    // is dropped) and the timer of the pause typing waits before asking.
    interface CodeEditorCompletion {
        open: boolean;
        pending: boolean;
        from: number;
        trigger: number;
        items: CodeEditorCompletionItem[];
        shown: CodeEditorCompletionItem[];
        active: number;
        request: number;
        timer: number;
    }

    export interface CodeEditorSearchOptions {
        matchCase?: boolean;
        wholeWord?: boolean;
        regex?: boolean;
    }

    // Where a search stands, as .NET reads it (BitCodeEditorSearchResult).
    export interface CodeEditorSearchResult {
        count: number;
        index: number;
        start: number;
        length: number;
        invalidPattern: boolean;
    }

    // A diagnostic as .NET sends it (BL-50 §10): a range of the value .NET holds, its severity (0 for an error, 1 a
    // warning, 2 an info, 3 a hint), its message and its code.
    export interface CodeEditorDiagnosticData {
        start: number;
        end: number;
        severity: number;
        message?: string | null;
        code?: string | null;
    }

    // A diagnostic as the script keeps it: a range of the text the textarea holds, moved with every edit.
    interface CodeEditorDiagnostic {
        start: number;
        end: number;
        severity: number;
        message: string;
        code: string | null;
    }

    // A batch of edits sent to .NET and not known to be applied there yet: start, removed length and inserted length, in
    // threes. The diagnostics .NET sends for an earlier batch are moved on through it.
    interface CodeEditorBatch {
        batch: number;
        edits: number[];
    }

    // The one search of an editor (BL-50 §8), which the panel and the .NET methods both drive.
    interface CodeEditorSearch {
        query: string;
        matchCase: boolean;
        wholeWord: boolean;
        regex: boolean;
        // The expression the query is read as (global), or null for no query or one that is not valid.
        re: RegExp | null;
        invalid: boolean;
        // Where each match starts and ends, in pairs, in the order of the text; capped at MAX_MATCHES.
        matches: number[];
        capped: boolean;
        // The selected match, or -1.
        index: number;
        // Where a search typed into the panel starts from: the caret as the panel opened.
        origin: number;
    }

    interface CodeEditorState {
        root: HTMLElement;
        ta: HTMLTextAreaElement;
        layer: HTMLElement;
        gutter: HTMLElement | null;
        dotnet: DotNetObject;
        text: string;
        lines: string[];
        // The state each line ends in (CodeEditorTokenizer.line), or null for a line not tokenized yet.
        ends: (string | null)[];
        language: CodeEditorLanguage;
        own: Map<string, CodeEditorLanguage> | null;
        plain: boolean;
        wrap: boolean;
        maxHighlightLength: number;
        undo: CodeEditorStep[];
        redo: CodeEditorStep[];
        // The selection as the edit under way began, and its inputType: read in beforeinput, ahead of the change.
        before: [number, number] | null;
        inputType: string;
        composing: boolean;
        // The edits not sent to .NET yet: start and removed length in pairs, and the inserted texts.
        ranges: number[];
        texts: string[];
        timer: number;
        // Which value of .NET's the edits build on: a value .NET sets moves it, and .NET drops a batch built on another.
        epoch: number;
        current: number;
        listeners: [EventTarget, string, EventListener, boolean][];
        resize: ResizeObserver | null;
        tabSize: number | null;
        insertSpaces: boolean;
        tabIndents: boolean;
        autoClose: boolean;
        // An Escape was just pressed: the Tab after it moves the focus on rather than indent (BL-50 §6).
        tabEscape: boolean;
        // The brackets marked as a matching pair, by line and column, and the offset of the partner of the one at the
        // caret (-1 for none), which Ctrl+Shift+\ goes to.
        marks: Map<number, number[]>;
        partner: number;
        search: CodeEditorSearch;
        // The matches of the search drawn in the layer, by line: start, end and whether it is the selected one (1 or 0),
        // in threes.
        found: Map<number, number[]>;
        // The batches of edits sent to .NET in the epoch (the last one's number) and the ones not known to be applied
        // there yet.
        batch: number;
        log: CodeEditorBatch[];
        // The app's diagnostics, in the order of their starts, and as drawn in the layer, by line: start, end, severity
        // and the diagnostic's index, in fours.
        diagnostics: CodeEditorDiagnostic[];
        dgn: Map<number, number[]>;
        // How many line numbers carry a diagnostic's marker.
        gutterMarks: number;
        // The diagnostic whose tooltip is shown, and whether F8 showed it (the caret leaving it hides it) rather than the
        // pointer.
        tip: CodeEditorDiagnostic | null;
        tipKeyboard: boolean;
        completions: boolean;
        provider: boolean;
        completionDelay: number;
        triggers: string;
        cmp: CodeEditorCompletion;
        // Folding: whether it is on, the app's ranges, the folds (in the order of the document, none inside another) and
        // the document itself while there is one (the text area, and text, then hold its projection); the ranges that can
        // be folded, by the line of the projection they start on, with their start and end in the projection; the timer
        // that finds them again after typing; whether a Fold All is under way (the ranges and the markers are found once,
        // after its last fold); whether the gutter's numbers are the document's rather than the projection's; and whether
        // an edit found a fold in its way, unfolded it and asks for the command to run again.
        folding: boolean;
        foldRanges: number[];
        folds: CodeEditorFold[];
        doc: string;
        candidates: Map<number, [number, number]>;
        candidateTimer: number;
        foldingAll: boolean;
        renumbered: boolean;
        retry: boolean;
        // The columns of the placeholders, by the line of the projection they are on, and how many line numbers carry a
        // fold marker.
        fph: Map<number, number[]>;
        foldMarks: number;
    }

    export class CodeEditor {
        // How long a run of typing waits before it is reported: the value follows the text without a call per key.
        public static readonly DEBOUNCE_MS = 300;
        // A pause longer than this ends a run of typing, so the next one is a step of its own.
        public static readonly TYPING_PAUSE_MS = 600;
        // Characters that end an undo "word": the step closes after them.
        public static readonly WORD_BOUNDARY = /[\s.,;:!?()\[\]{}'"<>=+\-*/]/;
        // The most inserted text a batch of edits carries; past it, the whole text goes as a stream.
        public static readonly MAX_EDIT_CHARS = 8000;
        public static readonly MAX_STEPS = 500;
        // How far the partner of a bracket is looked for, in lines, before the search gives up.
        public static readonly MAX_MATCH_LINES = 2000;
        // The keys that only modify another: pressing one keeps an Escape's way out armed.
        public static readonly MODIFIER_KEYS = ['Shift', 'Control', 'Alt', 'Meta', 'AltGraph', 'CapsLock'];
        // The HTML elements that have no closing tag, so Enter after one adds no level.
        public static readonly VOID_TAGS = ['area', 'base', 'br', 'col', 'embed', 'hr', 'img', 'input', 'link', 'meta', 'source', 'track', 'wbr'];
        // The most matches a search marks and counts; past it, the count reads as that many and more.
        public static readonly MAX_MATCHES = 10000;
        // What a whole word may not have next to it.
        public static readonly WORD_CHAR = /[\p{L}\p{N}_]/u;
        // The batches of edits kept to move the diagnostics .NET sends on through them; .NET is never further behind.
        public static readonly MAX_BATCHES = 100;
        // The severities of a diagnostic, by its number, as its classes, attributes and words name them.
        public static readonly SEVERITIES = ['error', 'warning', 'info', 'hint'];
        // The most suggestions the list shows at once, and how far Page Up and Page Down move in it.
        public static readonly MAX_SHOWN = 100;
        public static readonly COMPLETION_PAGE = 8;
        // How much of the code the built-in completions read words from, and the most words they keep.
        public static readonly MAX_WORD_SCAN = 1000000;
        public static readonly MAX_WORDS = 5000;
        // The character a fold puts in place of its range, how long after typing the ranges that can be folded are found
        // again, and the most lines they are found in (a larger file is folded through the app's FoldRanges only).
        public static readonly PLACEHOLDER = '⋯';
        public static readonly FOLD_DELAY_MS = 250;
        public static readonly MAX_FOLD_LINES = 20000;

        public static setup(root: HTMLElement, dotnet: DotNetObject, options: CodeEditorOptions) {
            CodeEditor.dispose(root);

            const ta = root.querySelector<HTMLTextAreaElement>('.bit-cde-inp');
            const layer = root.querySelector<HTMLElement>('.bit-cde-lay');
            if (!ta || !layer) return;

            const own = CodeEditorTokenizer.register(options.languages);
            const state: CodeEditorState = {
                root, ta, layer,
                gutter: root.querySelector<HTMLElement>('.bit-cde-gin'),
                dotnet,
                text: '',
                lines: [],
                ends: [],
                language: CodeEditorTokenizer.find(options.language, own),
                own,
                plain: false,
                wrap: !!options.wordWrap,
                maxHighlightLength: options.maxHighlightLength ?? 0,
                undo: [],
                redo: [],
                before: null,
                inputType: '',
                composing: false,
                ranges: [],
                texts: [],
                timer: 0,
                epoch: options.epoch ?? 0,
                current: -1,
                listeners: [],
                resize: null,
                tabSize: null,
                insertSpaces: true,
                tabIndents: true,
                autoClose: true,
                tabEscape: false,
                marks: new Map(),
                partner: -1,
                search: { query: '', matchCase: false, wholeWord: false, regex: false, re: null, invalid: false, matches: [], capped: false, index: -1, origin: 0 },
                found: new Map(),
                batch: 0,
                log: [],
                diagnostics: [],
                dgn: new Map(),
                gutterMarks: 0,
                tip: null,
                tipKeyboard: false,
                completions: true,
                provider: false,
                completionDelay: 200,
                triggers: '',
                cmp: { open: false, pending: false, from: 0, trigger: 0, items: [], shown: [], active: 0, request: 0, timer: 0 },
                folding: true,
                foldRanges: [],
                folds: [],
                doc: '',
                candidates: new Map(),
                candidateTimer: 0,
                foldingAll: false,
                renumbered: false,
                retry: false,
                fph: new Map(),
                foldMarks: 0
            };
            CodeEditor.applyOptions(state, options);
            (root as any)._bitCde = state;

            const on = (target: EventTarget, type: string, handler: EventListener, capture: boolean = false) => {
                target.addEventListener(type, handler, capture);
                state.listeners.push([target, type, handler, capture]);
            };

            on(ta, 'beforeinput', e => CodeEditor.onBeforeInput(state, e as InputEvent));
            on(ta, 'input', () => CodeEditor.onInput(state));
            on(ta, 'keydown', e => CodeEditor.onKeyDown(state, e as KeyboardEvent));
            on(ta, 'scroll', () => CodeEditor.onScroll(state));
            on(ta, 'compositionstart', () => { state.composing = true; });
            on(ta, 'compositionend', () => { state.composing = false; CodeEditor.closeStep(state); });
            on(ta, 'blur', () => { CodeEditor.closeStep(state); CodeEditor.flush(state); CodeEditor.closeCompletions(state); });
            on(document, 'selectionchange', () => { if (document.activeElement === ta) CodeEditor.onCaret(state); });
            // The search panel's parts, read on the root: the markup may render them again (its replace row comes and goes
            // with ReadOnly), and the listeners stay.
            on(root, 'click', e => CodeEditor.onPanelClick(state, e as MouseEvent));
            on(root, 'input', e => CodeEditor.onPanelInput(state, e));
            on(root, 'keydown', e => CodeEditor.onPanelKeyDown(state, e as KeyboardEvent));
            // The tooltip of a diagnostic follows the pointer over the text area, and Escape hides it wherever the focus is.
            on(root, 'mousemove', e => CodeEditor.onHover(state, e as MouseEvent));
            on(root, 'mouseleave', () => { if (state.tip && !state.tipKeyboard) CodeEditor.hideTip(state); });
            on(document, 'keydown', e => CodeEditor.onDocumentKeyDown(state, e as KeyboardEvent));
            // The list of completions keeps the focus in the text area when it is pressed, and follows the page's scroll,
            // being placed in the page's coordinates.
            on(root, 'mousedown', e => CodeEditor.onCompletionMouseDown(state, e as MouseEvent));
            on(root, 'click', e => CodeEditor.onCompletionClick(state, e as MouseEvent));
            on(window, 'scroll', () => { if (state.cmp.open) CodeEditor.placeCompletions(state); }, true);
            on(window, 'resize', () => { if (state.cmp.open) CodeEditor.placeCompletions(state); });
            // Folding: the gutter's markers and the placeholder fold and unfold under the pointer, and a copy, a cut or a
            // drag of a selection across a fold carries the document's text.
            on(root, 'mousedown', e => CodeEditor.onGutterMouseDown(state, e as MouseEvent));
            on(root, 'click', e => CodeEditor.onGutterClick(state, e as MouseEvent));
            on(ta, 'click', e => CodeEditor.onPlaceholderClick(state, e as MouseEvent));
            on(ta, 'copy', e => CodeEditor.onCopy(state, e as ClipboardEvent, false));
            on(ta, 'cut', e => CodeEditor.onCopy(state, e as ClipboardEvent, true));
            on(ta, 'dragstart', e => { if (CodeEditor.selectionFolds(state).length) e.preventDefault(); });
            // A form the text area is in submits the document, never the projection: heard on the document, since the form
            // the text area belongs to may change, and in the capture phase, since the event does not bubble.
            on(document, 'formdata', e => CodeEditor.onFormData(state, e as FormDataEvent), true);

            if (typeof ResizeObserver !== 'undefined') {
                state.resize = new ResizeObserver(() => CodeEditor.measure(state));
                state.resize.observe(ta);
            }

            CodeEditor.load(state, ta.value);
        }

        // What changed of the parameters: the language, an app's languages, the wrapping, the limit.
        public static update(root: HTMLElement, options: CodeEditorOptions) {
            const state = CodeEditor.state(root);
            if (!state) return;

            // The gutter is rendered again, or gone, when LineNumbers changes.
            state.gutter = root.querySelector<HTMLElement>('.bit-cde-gin');
            state.own = CodeEditorTokenizer.register(options.languages);
            state.language = CodeEditorTokenizer.find(options.language, state.own);
            state.wrap = !!options.wordWrap;
            state.maxHighlightLength = options.maxHighlightLength ?? 0;
            CodeEditor.applyOptions(state, options);
            // A panel rendered again (or taken away) is a closed one, and the tooltip goes: the text area no longer claims
            // the Escape that closed either.
            CodeEditor.hideTip(state);
            CodeEditor.load(state, state.text);
        }

        private static applyOptions(state: CodeEditorState, options: CodeEditorOptions) {
            state.tabSize = options.tabSize && options.tabSize > 0 ? options.tabSize : null;
            state.insertSpaces = options.insertSpaces ?? true;
            state.tabIndents = options.tabIndents ?? true;
            state.autoClose = options.autoClosePairs ?? true;
            state.completions = options.completions ?? true;
            state.provider = !!options.completionProvider;
            state.completionDelay = Math.max(0, options.completionDelay ?? 200);
            state.triggers = options.completionTriggers || '';
            // A list open across a change of how completions work is one of the old ones.
            if (state.cmp) CodeEditor.closeCompletions(state);
            state.folding = options.folding ?? true;
            state.foldRanges = Array.isArray(options.foldRanges) ? options.foldRanges : [];
            // With folding turned off, nothing stays folded.
            if (!state.folding && state.folds?.length) CodeEditor.unfoldEverything(state);
        }

        // A value .NET sets: one step of the history (none while there is no history yet, where it is where the history
        // starts), keeping the caret where it can. The edits not sent yet are dropped - .NET's value is the text now.
        public static setValue(root: HTMLElement, value: string | null, epoch: number) {
            const state = CodeEditor.state(root);
            if (!state) return;

            state.epoch = epoch;
            state.ranges = [];
            state.texts = [];
            state.batch = 0;
            state.log = [];
            clearTimeout(state.timer);

            // .NET's value is the document's; a fold the change reaches into is unfolded first.
            const text = (value ?? '').replace(/\r\n?/g, '\n');
            const doc = CodeEditor.docText(state);
            if (text === doc) return;

            const edit = CodeEditor.diff(doc, text);
            const before = CodeEditor.docSelection(state);
            CodeEditor.replaceDoc(state, edit.start, edit.removed.length, edit.inserted, false);

            if (state.undo.length || state.redo.length) {
                state.undo.push({ edits: [edit], before, after: CodeEditor.docSelection(state), kind: 'set', at: Date.now(), closed: true });
                state.redo = [];
            }
        }

        public static undo(root: HTMLElement) {
            const state = CodeEditor.state(root);
            if (state) CodeEditor.undoStep(state);
        }

        public static redo(root: HTMLElement) {
            const state = CodeEditor.state(root);
            if (state) CodeEditor.redoStep(state);
        }

        // The whole text as UTF-8, which .NET reads as a stream when a batch of edits did not add up to what it holds.
        public static text(root: HTMLElement): Uint8Array {
            const state = CodeEditor.state(root);
            return new TextEncoder().encode(state ? CodeEditor.docText(state) : '');
        }

        // The tokens of a text, as "kind:text" (test support: what the layer draws, without a layer).
        public static highlight(code: string, language: string): string[] {
            const lang = CodeEditorTokenizer.find(language);
            const result: string[] = [];
            let st = '';
            for (const line of (code || '').split('\n')) {
                const out: number[] = [];
                st = CodeEditorTokenizer.line(lang, line, st, out);
                for (let k = 0; k < out.length; k += 3) {
                    result.push(`${CodeEditorTokenizer.KINDS[out[k + 2]]}:${line.slice(out[k], out[k + 1])}`);
                }
            }
            return result;
        }

        public static dispose(root: HTMLElement) {
            const state = CodeEditor.state(root);
            if (!state) return;

            state.listeners.forEach(([target, type, handler, capture]) => target.removeEventListener(type, handler, capture));
            state.resize?.disconnect();
            clearTimeout(state.timer);
            clearTimeout(state.cmp.timer);
            clearTimeout(state.candidateTimer);
            delete (root as any)._bitCde;
        }

        private static state(root: HTMLElement | null | undefined): CodeEditorState | undefined {
            return (root as any)?._bitCde as CodeEditorState | undefined;
        }

        // Draws a whole text: on setup, and when the language or the wrapping changes.
        private static load(state: CodeEditorState, text: string) {
            state.text = text.replace(/\r\n?/g, '\n');
            if (state.ta.value !== state.text) state.ta.value = state.text;

            state.lines = state.text.split('\n');
            state.ends = new Array(state.lines.length).fill(null);
            state.plain = state.language.mode === 'plain'
                || (state.maxHighlightLength > 0 && state.text.length > state.maxHighlightLength);
            state.root.classList.toggle('bit-cde-pln', state.plain);
            state.root.classList.toggle('bit-cde-wrp', state.wrap);

            state.layer.replaceChildren(...state.lines.map(() => CodeEditor.lineElement()));
            if (state.gutter) {
                state.gutter.replaceChildren();
                CodeEditor.numberLines(state);
            }

            state.marks = new Map();
            state.partner = -1;
            state.found = new Map();
            state.dgn = new Map();
            CodeEditor.paint(state, 0, state.lines.length);
            state.current = -1;
            CodeEditor.measure(state);
            CodeEditor.onScroll(state);
            CodeEditor.onCaret(state);
            if (state.search.re) CodeEditor.research(state, -1);
            if (state.diagnostics.length) CodeEditor.drawDiagnostics(state);
            CodeEditor.findCandidates(state);
        }

        private static lineElement() {
            const div = document.createElement('div');
            div.className = 'bit-cde-ln';
            return div;
        }

        // Keeps one number per line in the gutter: the document's line numbers, which skip the lines a fold hides.
        private static numberLines(state: CodeEditorState) {
            const gutter = state.gutter;
            if (!gutter) return;

            const count = state.lines.length;
            while (gutter.childElementCount > count) gutter.lastElementChild!.remove();
            if (gutter.childElementCount < count) {
                const fragment = document.createDocumentFragment();
                for (let k = gutter.childElementCount; k < count; k++) {
                    const div = document.createElement('div');
                    div.className = 'bit-cde-lno';
                    div.textContent = String(k + 1);
                    fragment.appendChild(div);
                }
                gutter.appendChild(fragment);
            }

            let last = count;
            if (state.folds.length || state.renumbered) {
                // Each line after a fold's placeholder is as many lines on as the fold hides.
                const hidden = new Map<number, number>();
                const lines = CodeEditor.foldLines(state);
                for (let i = 0; i < state.folds.length; i++) {
                    const f = state.folds[i];
                    const line = lines[i][0];
                    let n = 0;
                    for (let k = f.start; k < f.end; k++) if (state.doc.charCodeAt(k) === 10) n++;
                    hidden.set(line, (hidden.get(line) ?? 0) + n);
                }
                let skipped = 0;
                for (let k = 0; k < count; k++) {
                    const text = String(k + 1 + skipped);
                    const child = gutter.children[k];
                    if (child.textContent !== text) child.textContent = text;
                    skipped += hidden.get(k) ?? 0;
                }
                last = count + skipped;
                state.renumbered = state.folds.length > 0;
            }
            state.root.style.setProperty('--bit-cde-dig', String(String(last).length));
        }

        // Tokenizes and draws lines from first on: every line up to minEnd, and after it for as long as a line ends in
        // another state than it did before, since the lines after it start from that state.
        private static paint(state: CodeEditorState, first: number, minEnd: number) {
            const lines = state.lines;
            const children = state.layer.children;

            // The offset of each line in the projection, which a line holding a placeholder is tokenized from.
            let offset = 0;
            if (state.folds.length) for (let k = 0; k < first; k++) offset += lines[k].length + 1;

            for (let k = first; k < lines.length; k++) {
                const start = k === 0 ? '' : (state.ends[k - 1] ?? '');
                const out: number[] = [];
                const end = state.plain ? '' : CodeEditor.tokenizeLine(state, k, start, out, offset);
                (children[k] as HTMLElement).innerHTML = CodeEditor.lineHtml(lines[k], out, state.marks.get(k), state.found.get(k), state.dgn.get(k), state.fph.get(k));
                offset += lines[k].length + 1;

                const previous = state.ends[k];
                state.ends[k] = end;
                if (k >= minEnd - 1 && previous === end) break;
            }
        }

        // Tokenizes a line of the projection from the state the line before it ends in, and returns the state it ends in.
        // A line holding a fold's placeholder is tokenized as the lines of the document it stands for, so the state after
        // it is the document's (a comment whose end a fold hides still ends there), and only the tokens of its visible text
        // are kept, at their columns of the projection. lineStart is the line's offset in the projection, when known.
        private static tokenizeLine(state: CodeEditorState, k: number, start: string, out: number[], lineStart?: number): string {
            const line = state.lines[k];
            const columns = state.folds.length ? state.fph.get(k) : undefined;
            if (!columns || !columns.length) return CodeEditorTokenizer.line(state.language, line, start, out);

            if (lineStart === undefined) {
                lineStart = 0;
                for (let j = 0; j < k; j++) lineStart += state.lines[j].length + 1;
            }

            // The line as the document has it, and each visible piece of it: its offset there, its column and its length.
            const pieces: [number, number, number][] = [];
            let text = '';
            let column = 0;
            for (const c of columns) {
                const fold = CodeEditor.foldAtPlaceholder(state, lineStart + c);
                if (!fold) continue;
                pieces.push([text.length, column, c - column]);
                text += line.slice(column, c) + state.doc.slice(fold.start, fold.end);
                column = c + 1;
            }
            pieces.push([text.length, column, line.length - column]);
            text += line.slice(column);

            let st = start;
            let at = 0;
            for (const docLine of text.split('\n')) {
                const tokens: number[] = [];
                st = CodeEditorTokenizer.line(state.language, docLine, st, tokens);
                for (let t = 0; t < tokens.length; t += 3) {
                    for (const [piece, col, length] of pieces) {
                        const from = Math.max(at + tokens[t], piece);
                        const to = Math.min(at + tokens[t + 1], piece + length);
                        if (from < to) out.push(col + from - piece, col + to - piece, tokens[t + 2]);
                    }
                }
                at += docLine.length + 1;
            }
            return st;
        }

        // Draws one line again, its text unchanged: a bracket mark, a match or a diagnostic came or went.
        private static repaint(state: CodeEditorState, k: number) {
            const child = state.layer.children[k] as HTMLElement | undefined;
            if (!child || k >= state.lines.length) return;

            const out: number[] = [];
            if (!state.plain) CodeEditor.tokenize(state, k, out);
            child.innerHTML = CodeEditor.lineHtml(state.lines[k], out, state.marks.get(k), state.found.get(k), state.dgn.get(k), state.fph.get(k));
        }

        private static tokenize(state: CodeEditorState, k: number, out: number[]) {
            const start = k === 0 ? '' : (state.ends[k - 1] ?? '');
            CodeEditor.tokenizeLine(state, k, start, out);
        }

        // The markup of a line: its tokens as spans, each marked column (a bracket of the matching pair) as a span of its
        // own carrying bit-cde-brk, and each stretch of a search match carrying bit-cde-smt (bit-cde-scm too for the
        // selected one), and each stretch of a diagnostic carrying bit-cde-dgn and its severity's class (the most severe
        // one's where several overlap, whose index the span names in data-dgn), and the placeholder of each fold carrying
        // bit-cde-fph, all inside the color of their token.
        private static lineHtml(line: string, out: number[], marks: number[] | undefined, found?: number[], diags?: number[], folds?: number[]) {
            const kinds = CodeEditorTokenizer.KINDS;
            let html = '';

            if ((!marks || !marks.length) && (!found || !found.length) && (!diags || !diags.length) && (!folds || !folds.length)) {
                let at = 0;
                for (let t = 0; t < out.length; t += 3) {
                    if (out[t] > at) html += CodeEditor.escape(line.slice(at, out[t]));
                    html += `<span class="bit-cde-${kinds[out[t + 2]]}">${CodeEditor.escape(line.slice(out[t], out[t + 1]))}</span>`;
                    at = out[t + 1];
                }
                if (at < line.length) html += CodeEditor.escape(line.slice(at));
                return html;
            }

            const brackets = marks || [];
            const matches = found || [];
            const problems = diags || [];
            const placeholders = folds || [];
            const points = new Set<number>([0, line.length]);
            for (let t = 0; t < out.length; t += 3) { points.add(out[t]); points.add(out[t + 1]); }
            for (const m of brackets) { if (m < line.length) { points.add(m); points.add(m + 1); } }
            for (let f = 0; f < matches.length; f += 3) { points.add(matches[f]); points.add(matches[f + 1]); }
            for (let d = 0; d < problems.length; d += 4) { points.add(problems[d]); points.add(problems[d + 1]); }
            for (const c of placeholders) { if (c < line.length) { points.add(c); points.add(c + 1); } }
            const sorted = Array.from(points).filter(p => p <= line.length).sort((a, b) => a - b);

            let t = 0;
            let f = 0;
            for (let p = 0; p < sorted.length - 1; p++) {
                const a = sorted[p];
                const b = sorted[p + 1];
                if (b <= a) continue;
                while (t < out.length && out[t + 1] <= a) t += 3;
                while (f < matches.length && matches[f + 1] <= a) f += 3;
                const kind = t < out.length && out[t] <= a ? `bit-cde-${kinds[out[t + 2]]}` : '';
                const marked = brackets.indexOf(a) >= 0 && b === a + 1 ? 'bit-cde-brk' : '';
                const match = f < matches.length && matches[f] <= a ? (matches[f + 2] ? 'bit-cde-smt bit-cde-scm' : 'bit-cde-smt') : '';
                let severity = 4;
                let index = -1;
                for (let d = 0; d < problems.length; d += 4) {
                    if (problems[d] <= a && problems[d + 1] >= b && problems[d + 2] < severity) {
                        severity = problems[d + 2];
                        index = problems[d + 3];
                    }
                }
                const problem = index >= 0 ? `bit-cde-dgn bit-cde-dg${'ewih'[severity]}` : '';
                const text = CodeEditor.escape(line.slice(a, b));
                const placeholder = placeholders.indexOf(a) >= 0 && b === a + 1 ? 'bit-cde-fph' : '';
                const cls = [kind, match, marked, problem, placeholder].filter(c => c).join(' ');
                const data = index >= 0 ? ` data-dgn="${index}"` : '';
                html += cls ? `<span class="${cls}"${data}>${text}</span>` : text;
            }
            return html;
        }

        private static escape(text: string) {
            return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
        }

        // The line an offset is on, and where that line starts.
        private static lineAt(state: CodeEditorState, offset: number): [number, number] {
            let start = 0;
            const lines = state.lines;
            for (let k = 0; k < lines.length; k++) {
                const next = start + lines[k].length + 1;
                if (offset < next || k === lines.length - 1) return [k, start];
                start = next;
            }
            return [0, 0];
        }

        // Applies an edit the textarea already holds to the lines, the layer and the gutter.
        // The edit is the text area's (the projection's); docEdit is the document's edit it is, or null for a fold or an
        // unfold, which changes the projection alone.
        private static apply(state: CodeEditorState, start: number, removed: number, inserted: string, docEdit: CodeEditorEdit | null) {
            // The marks are drawn on lines the edit may move: taken off first, and found again for the caret after it.
            CodeEditor.setMarks(state, new Map(), -1);

            // The diagnostics move with the document's edit (BL-50 §10), and the tooltip of one goes.
            if (docEdit && state.diagnostics.length) {
                state.diagnostics = CodeEditor.shiftDiagnostics(state.diagnostics, docEdit.start, docEdit.removed.length, docEdit.inserted.length);
            }
            if (state.tip) CodeEditor.hideTip(state);

            const [first, firstStart] = CodeEditor.lineAt(state, start);
            const [last, lastStart] = CodeEditor.lineAt(state, start + removed);

            const before = state.lines[first].slice(0, start - firstStart);
            const after = state.lines[last].slice(start + removed - lastStart);
            const lines = (before + inserted + after).split('\n');

            // The matches drawn on the lines the edit replaces go with them; those after it move with their lines, and
            // the search below finds them all again.
            // So do the diagnostics drawn, which are drawn again below.
            const shift = (map: Map<number, number[]>) => {
                const shifted = new Map<number, number[]>();
                map.forEach((value, k) => {
                    if (k < first) shifted.set(k, value);
                    else if (k > last) shifted.set(k + lines.length - (last - first + 1), value);
                });
                return shifted;
            };
            state.found = shift(state.found);
            state.dgn = shift(state.dgn);

            // The ranges that can be folded move with their lines too, until they are found again.
            const moved = new Map<number, [number, number]>();
            const delta = inserted.length - removed;
            const lineDelta = lines.length - (last - first + 1);
            state.candidates.forEach((range, k) => {
                if (range[1] <= start) moved.set(k, range);
                else if (range[0] >= start + removed && k > last) moved.set(k + lineDelta, [range[0] + delta, range[1] + delta]);
            });
            state.candidates = moved;

            state.lines.splice(first, last - first + 1, ...lines);
            state.ends.splice(first, last - first + 1, ...new Array(lines.length).fill(null));
            if (state.folds.length || state.fph.size) state.fph = CodeEditor.placeholderColumns(state);

            const children = state.layer.children;
            for (let k = last; k >= first; k--) children[k].remove();
            const fragment = document.createDocumentFragment();
            for (let k = 0; k < lines.length; k++) fragment.appendChild(CodeEditor.lineElement());
            state.layer.insertBefore(fragment, children[first] ?? null);

            if (state.gutter && lines.length !== last - first + 1) CodeEditor.numberLines(state);
            if (!state.foldingAll) CodeEditor.markFolds(state);

            const wasPlain = state.plain;
            state.plain = state.language.mode === 'plain'
                || (state.maxHighlightLength > 0 && state.text.length > state.maxHighlightLength);
            if (wasPlain !== state.plain) {
                state.root.classList.toggle('bit-cde-pln', state.plain);
                state.ends.fill(null);
                CodeEditor.paint(state, 0, state.lines.length);
            } else {
                CodeEditor.paint(state, first, first + lines.length);
            }

            if (state.wrap) CodeEditor.measure(state);
            state.current = -1;
            CodeEditor.onCaret(state);

            // The selected match stays selected where the document's edit leaves it, or the one after it does; a fold or an
            // unfold leaves the matches as they are, drawn again where they now are.
            const search = state.search;
            if (search.re && docEdit) {
                const at = search.index >= 0 ? search.matches[2 * search.index] : -1;
                const s = docEdit.start;
                const r = docEdit.removed.length;
                CodeEditor.research(state, at < 0 ? -1 : at >= s + r ? at + docEdit.inserted.length - r : Math.min(at, s));
            } else if (search.re) {
                CodeEditor.drawFound(state);
            }

            if (state.diagnostics.length || state.dgn.size || state.gutterMarks) CodeEditor.drawDiagnostics(state);
            if (docEdit) CodeEditor.scheduleCandidates(state);
        }

        // Writes an edit into the text area itself (an edit the editor makes, undo, redo, a value from .NET) and applies
        // it, as the document's edit it is (a placeholder it removes takes the folded text with it); returns that edit.
        private static replace(state: CodeEditorState, start: number, removed: number, inserted: string, report: boolean): CodeEditorEdit {
            // An edit the editor makes itself is no typing of the word a list of completions completes.
            CodeEditor.closeCompletions(state);
            const docEdit = CodeEditor.docEditOf(state, start, removed, inserted);
            state.ta.setRangeText(inserted, start, start + removed, 'preserve');
            state.text = state.text.slice(0, start) + inserted + state.text.slice(start + removed);
            CodeEditor.applyDocEdit(state, docEdit);
            CodeEditor.apply(state, start, removed, inserted, docEdit);
            if (report) CodeEditor.queue(state, docEdit.start, docEdit.removed.length, docEdit.inserted);
            return docEdit;
        }

        // An edit of the document (undo, redo, a value from .NET, a replace of the search): the folds it reaches into are
        // unfolded first, so it is an edit of the projection too.
        private static replaceDoc(state: CodeEditorState, start: number, removed: number, inserted: string, report: boolean) {
            CodeEditor.unfoldRange(state, start, start + removed);
            const from = CodeEditor.toProj(state, start);
            const to = CodeEditor.toProj(state, start + removed);
            return CodeEditor.replace(state, from, to - from, inserted, report);
        }

        // A change of the projection alone (a fold, an unfold): the document, its history and .NET's value stay as they are,
        // and so does the selection in the document.
        private static viewReplace(state: CodeEditorState, start: number, removed: number, inserted: string, selection: [number, number]) {
            CodeEditor.closeCompletions(state);
            state.ta.setRangeText(inserted, start, start + removed, 'preserve');
            state.text = state.text.slice(0, start) + inserted + state.text.slice(start + removed);
            CodeEditor.apply(state, start, removed, inserted, null);
            state.ta.setSelectionRange(CodeEditor.toProj(state, selection[0]), CodeEditor.toProj(state, selection[1]));
            CodeEditor.onCaret(state);
        }

        // The one edit that turns a text into another: what they share at the start and at the end stays.
        private static diff(from: string, to: string): CodeEditorEdit {
            let start = 0;
            const min = Math.min(from.length, to.length);
            while (start < min && from.charCodeAt(start) === to.charCodeAt(start)) start++;

            let end = 0;
            while (end < min - start && from.charCodeAt(from.length - 1 - end) === to.charCodeAt(to.length - 1 - end)) end++;

            return { start, removed: from.slice(start, from.length - end), inserted: to.slice(start, to.length - end) };
        }

        private static onBeforeInput(state: CodeEditorState, e: InputEvent) {
            if (e.inputType === 'historyUndo' || e.inputType === 'historyRedo') {
                // The browser's own history knows nothing of the edits written here; the editor's is the one.
                e.preventDefault();
                if (e.inputType === 'historyUndo') CodeEditor.undoStep(state);
                else CodeEditor.redoStep(state);
                return;
            }

            // A character typed (AltGr's included, an IME's not): the pairs and the closing brackets act on it first.
            if (e.inputType === 'insertText' && !Utils.isComposingKey(e) && !state.composing && CodeEditor.editable(state)
                && e.data && e.data.length === 1 && CodeEditor.run(state, () => CodeEditor.onType(state, e.data!))) {
                e.preventDefault();
                return;
            }

            state.before = [state.ta.selectionStart, state.ta.selectionEnd];
            state.inputType = e.inputType;
        }

        private static onInput(state: CodeEditorState) {
            const ta = state.ta;
            const text = ta.value;
            if (text === state.text) return;

            // The change in the text area, and the document's change it is: typing over or deleting a placeholder takes the
            // folded text with it, as cutting it does.
            const edit = CodeEditor.inputEdit(state, text);
            const selected = state.before ?? [edit.start, edit.start + edit.removed.length];
            const before: [number, number] = [CodeEditor.toDoc(state, selected[0]), CodeEditor.toDoc(state, selected[1])];
            state.before = null;
            const docEdit = CodeEditor.docEditOf(state, edit.start, edit.removed.length, edit.inserted);

            state.text = text;
            CodeEditor.applyDocEdit(state, docEdit);
            CodeEditor.apply(state, edit.start, edit.removed.length, edit.inserted, docEdit);
            CodeEditor.record(state, docEdit, before, CodeEditor.docSelection(state));
            CodeEditor.queue(state, docEdit.start, docEdit.removed.length, docEdit.inserted);
            CodeEditor.afterInput(state, edit);
        }

        // The edit that turned the text area's text into its new value. The shortest diff cannot tell which of two equal
        // characters went (a literal ⋯ beside a placeholder), and a placeholder taking its fold's text with it makes the
        // difference, so while something is folded the selection the edit began with decides: an edit of it - or, with a
        // caret, a deletion before or after it as the input says - is taken when it gives the new value.
        private static inputEdit(state: CodeEditorState, text: string): CodeEditorEdit {
            const old = state.text;
            const selected = state.before;
            if (state.folds.length && selected) {
                const [s, e] = selected;
                const shrink = old.length - text.length;
                const ranges: [number, number][] = [[s, e]];
                if (s === e && shrink > 0) ranges.push(/Backward/.test(state.inputType) ? [s - shrink, s] : [s, s + shrink]);
                for (const [from, to] of ranges) {
                    const length = text.length - (old.length - (to - from));
                    if (from < 0 || to > old.length || length < 0) continue;
                    if (text.startsWith(old.slice(0, from)) && text.endsWith(old.slice(to))) {
                        return { start: from, removed: old.slice(from, to), inserted: text.slice(from, from + length) };
                    }
                }
            }
            return CodeEditor.diff(old, text);
        }

        private static onKeyDown(state: CodeEditorState, e: KeyboardEvent) {
            if (Utils.isComposingKey(e)) return;

            // The open list of completions takes its keys first, Escape among them; Ctrl+Space opens it.
            if (CodeEditor.completionKey(state, e)) return;

            // With the search panel open, a plain Escape closes it, and with a diagnostic's tooltip shown it hides that -
            // one press, one thing: the text area claims it while either is shown (data-bit-esc, see syncClaim).
            // Otherwise Escape arms the way out: the Tab right after it moves the focus on. Escape itself does nothing
            // then, so it is not claimed and goes on to a dialog the editor sits in. Shift (of a Shift+Tab) and the other
            // modifiers alone keep it armed.
            if (e.key === 'Escape') {
                const plainEscape = !e.shiftKey && !e.ctrlKey && !e.altKey && !e.metaKey;
                if (CodeEditor.panelOpen(state) && plainEscape) {
                    e.preventDefault();
                    CodeEditor.closePanel(state, false);
                    return;
                }
                if (state.tip && plainEscape) {
                    e.preventDefault();
                    CodeEditor.hideTip(state);
                    return;
                }
                state.tabEscape = true;
                return;
            }
            if (e.key !== 'Tab' && CodeEditor.MODIFIER_KEYS.indexOf(e.key) < 0) state.tabEscape = false;

            // AltGr reaches the page as Ctrl+Alt: never read as a shortcut.
            const mod = (e.ctrlKey || e.metaKey) && !e.altKey;
            const plain = !e.ctrlKey && !e.metaKey && !e.altKey;
            const key = e.key.toLowerCase();

            if (CodeEditor.searchKey(state, e)) return;

            // F8 and Shift+F8 go to the next and the previous diagnostic, which changes nothing, so a read-only editor
            // does it too. With none, the key is left alone.
            if (e.key === 'F8' && !e.ctrlKey && !e.metaKey && !e.altKey && state.diagnostics.length) {
                e.preventDefault();
                CodeEditor.goToDiagnostic(state, e.shiftKey);
                return;
            }

            if (mod && key === 'z' && !e.shiftKey) {
                e.preventDefault();
                CodeEditor.undoStep(state);
                return;
            }
            if (mod && (key === 'y' || (key === 'z' && e.shiftKey))) {
                e.preventDefault();
                CodeEditor.redoStep(state);
                return;
            }

            // Going to the matching bracket changes nothing, so a read-only editor does it too.
            if (mod && e.shiftKey && (e.code === 'Backslash' || e.key === '|' || e.key === '\\')) {
                e.preventDefault();
                CodeEditor.goToBracket(state);
                return;
            }

            if (e.key === 'Tab' && !e.ctrlKey && !e.metaKey && !e.altKey) {
                const escaped = state.tabEscape;
                state.tabEscape = false;
                // Never a keyboard trap: read-only, TabIndents off and an Escape just before all let the browser move the
                // focus on.
                if (!CodeEditor.editable(state) || !state.tabIndents || escaped) return;
                e.preventDefault();
                if (e.shiftKey) CodeEditor.run(state, () => CodeEditor.indentLines(state, true));
                else CodeEditor.run(state, () => CodeEditor.tab(state));
                return;
            }

            // Ctrl+Shift+[ folds the innermost range at the caret, Ctrl+Shift+] unfolds the fold on its line. Folding
            // changes no text, so a read-only editor folds too.
            if (mod && e.shiftKey && (e.code === 'BracketLeft' || e.code === 'BracketRight')) {
                if (!state.folding) return;
                e.preventDefault();
                if (e.code === 'BracketLeft') CodeEditor.foldAtCaret(state);
                else CodeEditor.unfoldAtCaret(state);
                return;
            }

            if (!CodeEditor.editable(state)) return;

            if (mod && !e.shiftKey && (e.code === 'BracketRight' || e.code === 'BracketLeft')) {
                e.preventDefault();
                CodeEditor.run(state, () => CodeEditor.indentLines(state, e.code === 'BracketLeft'));
                return;
            }

            if (mod && !e.shiftKey && (e.code === 'Slash' || e.key === '/')) {
                e.preventDefault();
                CodeEditor.run(state, () => CodeEditor.toggleComment(state));
                return;
            }

            if (e.altKey && !e.ctrlKey && !e.metaKey && (e.key === 'ArrowUp' || e.key === 'ArrowDown')) {
                e.preventDefault();
                if (e.shiftKey) CodeEditor.run(state, () => CodeEditor.copyLines(state, e.key === 'ArrowUp'));
                else CodeEditor.run(state, () => CodeEditor.moveLines(state, e.key === 'ArrowUp'));
                return;
            }

            // Backspace just after a placeholder, or Delete just before it, unfolds its fold rather than delete it.
            if ((e.key === 'Backspace' || e.key === 'Delete') && plain && !e.shiftKey && state.folds.length) {
                const ta = state.ta;
                const fold = ta.selectionStart === ta.selectionEnd
                    ? CodeEditor.foldAtPlaceholder(state, e.key === 'Backspace' ? ta.selectionStart - 1 : ta.selectionStart)
                    : null;
                if (fold) {
                    e.preventDefault();
                    CodeEditor.unfold(state, fold, true);
                    return;
                }
            }

            if (e.key === 'Enter' && !e.ctrlKey && !e.metaKey && !e.altKey) {
                if (CodeEditor.run(state, () => CodeEditor.enter(state))) e.preventDefault();
                return;
            }

            if (e.key === 'Backspace' && plain && CodeEditor.run(state, () => CodeEditor.backspace(state))) {
                e.preventDefault();
            }
        }

        // Runs a command that edits through edit(), and once more when that edit unfolded a fold in its way (state.retry),
        // which the command then acts on whole.
        private static run<T>(state: CodeEditorState, command: () => T): T {
            state.retry = false;
            let result = command();
            if (state.retry) {
                state.retry = false;
                result = command();
            }
            return result;
        }

        private static onScroll(state: CodeEditorState) {
            const ta = state.ta;
            state.layer.style.transform = `translate(${-ta.scrollLeft}px, ${-ta.scrollTop}px)`;
            if (state.gutter) state.gutter.style.transform = `translateY(${-ta.scrollTop}px)`;
            if (state.tip) CodeEditor.placeTip(state);
            if (state.cmp.open) CodeEditor.placeCompletions(state);
        }

        // While wrapping, a line is as tall as it wraps: the layer is as wide as the textarea's text, and each number in the
        // gutter as tall as its line.
        private static measure(state: CodeEditorState) {
            const ta = state.ta;
            state.layer.style.width = state.wrap ? `${ta.clientWidth}px` : '';

            const gutter = state.gutter;
            if (!gutter) return;

            const numbers = gutter.children;
            const lines = state.layer.children;
            for (let k = 0; k < numbers.length; k++) {
                (numbers[k] as HTMLElement).style.height = state.wrap ? `${(lines[k] as HTMLElement).offsetHeight}px` : '';
            }
        }

        // The line of the caret is marked in the layer and the gutter.
        private static markCurrent(state: CodeEditorState) {
            const [line] = CodeEditor.lineAt(state, state.ta.selectionStart);
            if (line === state.current) return;

            state.layer.querySelector('.bit-cde-cur')?.classList.remove('bit-cde-cur');
            state.gutter?.querySelector('.bit-cde-cur')?.classList.remove('bit-cde-cur');
            state.layer.children[line]?.classList.add('bit-cde-cur');
            state.gutter?.children[line]?.classList.add('bit-cde-cur');
            state.current = line;
        }

        // The caret moved, or the text under it changed: its line and the brackets around it are marked again, the
        // description says the diagnostic at it, and the tooltip F8 showed goes once the caret leaves its diagnostic.
        private static onCaret(state: CodeEditorState) {
            CodeEditor.markCurrent(state);
            CodeEditor.matchBrackets(state);
            if (state.diagnostics.length || state.gutterMarks) CodeEditor.describe(state);

            const tip = state.tip;
            const caret = CodeEditor.toDoc(state, state.ta.selectionStart);
            if (tip && state.tipKeyboard && (caret < tip.start || caret > tip.end)) CodeEditor.hideTip(state);

            // The caret leaving the word the list completes (or a selection made) closes it.
            const cmp = state.cmp;
            if ((cmp.open || cmp.pending) && !CodeEditor.inCompletedWord(state)) CodeEditor.closeCompletions(state);
        }

        private static editable(state: CodeEditorState) {
            return !state.ta.readOnly && !state.ta.disabled;
        }

        // Puts new marks in place of the old ones, drawing again only the lines either is on.
        private static setMarks(state: CodeEditorState, marks: Map<number, number[]>, partner: number) {
            const old = state.marks;
            state.marks = marks;
            state.partner = partner;

            const lines = new Set<number>([...old.keys(), ...marks.keys()]);
            for (const k of lines) {
                const a = (old.get(k) || []).join();
                const b = (marks.get(k) || []).join();
                if (a !== b) CodeEditor.repaint(state, k);
            }
        }

        // The spans of a line that are no code - strings and comments - where a bracket is text, not a bracket.
        private static textRanges(state: CodeEditorState, k: number): number[] {
            const out: number[] = [];
            if (!state.plain) CodeEditor.tokenize(state, k, out);
            const ranges: number[] = [];
            const str = CodeEditorTokenizer.KINDS.indexOf('str');
            const cmt = CodeEditorTokenizer.KINDS.indexOf('cmt');
            for (let t = 0; t < out.length; t += 3) {
                if (out[t + 2] === str || out[t + 2] === cmt) ranges.push(out[t], out[t + 1]);
            }
            return ranges;
        }

        private static inRanges(ranges: number[], col: number) {
            for (let r = 0; r < ranges.length; r += 2) if (col >= ranges[r] && col < ranges[r + 1]) return true;
            return false;
        }

        // The bracket at the caret (the one before it, else the one after it) and its partner are marked (BL-50 §7).
        // Brackets in strings and comments do not count. The search for the partner gives up past MAX_MATCH_LINES.
        private static matchBrackets(state: CodeEditorState) {
            const ta = state.ta;
            const brackets = state.language.br;
            const none = new Map<number, number[]>();

            if (state.plain || !brackets || ta.selectionStart !== ta.selectionEnd || document.activeElement !== ta) {
                if (state.marks.size || state.partner >= 0) CodeEditor.setMarks(state, none, -1);
                return;
            }

            const text = state.text;
            const caret = ta.selectionStart;

            for (const at of [caret - 1, caret]) {
                if (at < 0 || at >= text.length) continue;
                const index = brackets.indexOf(text[at]);
                if (index < 0) continue;

                const [line, lineStart] = CodeEditor.lineAt(state, at);
                if (CodeEditor.inRanges(CodeEditor.textRanges(state, line), at - lineStart)) continue;

                const open = index % 2 === 0;
                const self = text[at];
                const other = brackets[open ? index + 1 : index - 1];
                const partner = CodeEditor.findPartner(state, line, at - lineStart, open, self, other);

                const marks = new Map<number, number[]>();
                const add = (k: number, col: number) => marks.set(k, [...(marks.get(k) || []), col].sort((a, b) => a - b));
                add(line, at - lineStart);
                let offset = -1;
                if (partner) {
                    add(partner[0], partner[1]);
                    offset = CodeEditor.offsetOf(state, partner[0]) + partner[1];
                }
                CodeEditor.setMarks(state, marks, offset);
                return;
            }

            if (state.marks.size || state.partner >= 0) CodeEditor.setMarks(state, none, -1);
        }

        // The line and column of the bracket that closes (or opens) the one at a line and column, skipping strings,
        // comments and the nested pairs between them.
        private static findPartner(state: CodeEditorState, line: number, col: number, forward: boolean, self: string, other: string): [number, number] | null {
            let depth = 0;
            const lines = state.lines;
            const last = forward ? Math.min(lines.length - 1, line + CodeEditor.MAX_MATCH_LINES) : Math.max(0, line - CodeEditor.MAX_MATCH_LINES);

            for (let k = line; forward ? k <= last : k >= last; k += forward ? 1 : -1) {
                const text = lines[k];
                const ranges = CodeEditor.textRanges(state, k);
                const from = k === line ? col + (forward ? 1 : -1) : (forward ? 0 : text.length - 1);
                for (let c = from; forward ? c < text.length : c >= 0; c += forward ? 1 : -1) {
                    const ch = text[c];
                    if (ch !== self && ch !== other) continue;
                    if (CodeEditor.inRanges(ranges, c)) continue;
                    if (ch === self) depth++;
                    else if (depth === 0) return [k, c];
                    else depth--;
                }
            }
            return null;
        }

        private static offsetOf(state: CodeEditorState, line: number) {
            let offset = 0;
            for (let k = 0; k < line; k++) offset += state.lines[k].length + 1;
            return offset;
        }

        // Ctrl+Shift+\: the caret goes to the matching bracket, before an opening one and after a closing one.
        private static goToBracket(state: CodeEditorState) {
            if (state.partner < 0) return;
            const brackets = state.language.br;
            const opening = brackets.indexOf(state.text[state.partner]) % 2 === 0;
            const at = opening ? state.partner : state.partner + 1;
            state.ta.setSelectionRange(at, at);
            CodeEditor.onCaret(state);
        }

        // One edit the editor makes itself: written into the text area, one closed step of the history, sent to .NET, and
        // the selection put where it belongs after it.
        //
        // The offsets are the text area's. A command whose edit would take a fold's placeholder away (and with it the text
        // it hides) unfolds that fold instead and asks to be run again (state.retry, see run), so it acts on the whole text
        // - unless takeFolds says the folded text goes with it (a cut). The history keeps the document's edit.
        private static edit(state: CodeEditorState, start: number, end: number, text: string, selStart: number, selEnd: number = selStart, takeFolds: boolean = false) {
            const ta = state.ta;
            if (!takeFolds && CodeEditor.unfoldForRetry(state, start, end)) return;

            const before = CodeEditor.docSelection(state);
            const removed = state.text.slice(start, end);
            if (removed === text) {
                ta.setSelectionRange(selStart, selEnd);
                CodeEditor.onCaret(state);
                return;
            }

            CodeEditor.closeStep(state);
            const docEdit = CodeEditor.replace(state, start, end - start, text, true);
            ta.setSelectionRange(selStart, selEnd);
            state.undo.push({ edits: [docEdit], before, after: CodeEditor.docSelection(state), kind: 'other', at: Date.now(), closed: true });
            if (state.undo.length > CodeEditor.MAX_STEPS) state.undo.shift();
            state.redo = [];
            CodeEditor.onCaret(state);
        }

        // Unfolds the folds whose placeholders are in a range of the text area, the selection staying where it is in the
        // document, and asks the command to run again on the whole text (state.retry, see run); says whether there were any.
        private static unfoldForRetry(state: CodeEditorState, start: number, end: number) {
            if (!state.folds.length) return false;
            const inWay = CodeEditor.foldsIn(state, start, end);
            if (!inWay.length) return false;

            const selection = CodeEditor.docSelection(state);
            inWay.forEach(f => CodeEditor.unfold(state, f, false));
            CodeEditor.setDocSelection(state, selection);
            state.retry = true;
            return true;
        }

        // The width of a tab: the TabSize the app set, else the text area's own tab-size (the CSS variable's).
        private static tabWidth(state: CodeEditorState) {
            if (state.tabSize) return state.tabSize;
            const size = parseInt(getComputedStyle(state.ta).tabSize || '', 10);
            return size > 0 ? size : 4;
        }

        private static unit(state: CodeEditorState) {
            return state.insertSpaces ? ' '.repeat(CodeEditor.tabWidth(state)) : '\t';
        }

        private static lineStartOf(text: string, offset: number) {
            return text.lastIndexOf('\n', offset - 1) + 1;
        }

        private static lineEndOf(text: string, offset: number) {
            const at = text.indexOf('\n', offset);
            return at < 0 ? text.length : at;
        }

        // The whole lines a selection touches: a selection ending at the start of a line leaves that line out.
        private static selectedLines(state: CodeEditorState): [number, number] {
            const ta = state.ta;
            const text = state.text;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const first = CodeEditor.lineStartOf(text, s);
            const end = CodeEditor.lineEndOf(text, e > s && text[e - 1] === '\n' ? e - 1 : e);
            return [first, end];
        }

        // Tab: a selection over several lines indents them; otherwise the selection is replaced by the space to the next
        // tab stop (or a tab character).
        private static tab(state: CodeEditorState) {
            const ta = state.ta;
            const text = state.text;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            if (text.slice(s, e).indexOf('\n') >= 0) {
                CodeEditor.indentLines(state, false);
                return;
            }

            let insert = '\t';
            if (state.insertSpaces) {
                const width = CodeEditor.tabWidth(state);
                let column = 0;
                for (let k = CodeEditor.lineStartOf(text, s); k < s; k++) column = text[k] === '\t' ? column + width - (column % width) : column + 1;
                insert = ' '.repeat(width - (column % width));
            }
            CodeEditor.edit(state, s, e, insert, s + insert.length);
        }

        // Indents (or outdents) every line the selection touches by one level, keeping what was selected selected. An
        // empty line is left as it is.
        private static indentLines(state: CodeEditorState, outdent: boolean) {
            const ta = state.ta;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const [first, end] = CodeEditor.selectedLines(state);
            const unit = CodeEditor.unit(state);
            const width = CodeEditor.tabWidth(state);

            const lines = state.text.slice(first, end).split('\n');
            const deltas: number[] = [];
            const changed = lines.map(line => {
                if (!outdent) {
                    if (!line.length) { deltas.push(0); return line; }
                    deltas.push(unit.length);
                    return unit + line;
                }
                let cut = 0;
                if (line[0] === '\t') cut = 1;
                else while (cut < width && line[cut] === ' ') cut++;
                deltas.push(-cut);
                return line.slice(cut);
            });

            const total = deltas.reduce((a, b) => a + b, 0);
            if (total === 0 && outdent) return;

            const newStart = Math.max(first, s + deltas[0]);
            const newEnd = s === e ? newStart : Math.max(newStart, e + total);
            CodeEditor.edit(state, first, end, changed.join('\n'), newStart, newEnd);
        }

        // Enter keeps the line's indentation, and adds a level after an opening bracket, an opened tag or (in a language
        // that indents so) a colon. Between a bracket and its partner, the closing one goes on a line of its own. Nothing
        // to indent leaves the key to the browser.
        private static enter(state: CodeEditorState): boolean {
            const ta = state.ta;
            const text = state.text;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const lineStart = CodeEditor.lineStartOf(text, s);
            const head = text.slice(lineStart, s);
            const indent = /^[ \t]*/.exec(head)![0];
            const before = head.replace(/[ \t]+$/, '');
            const last = before[before.length - 1] || '';
            const next = text[e] || '';
            const language = state.language;
            const brackets = language.br;

            let extra = '';
            let split = false;
            // Nothing before the caret is no bracket: indexOf('') would find the first one.
            const index = last ? brackets.indexOf(last) : -1;
            if (index >= 0 && index % 2 === 0) {
                extra = CodeEditor.unit(state);
                split = next === brackets[index + 1];
            } else if (language.colonIndent && last === ':') {
                extra = CodeEditor.unit(state);
            } else if (language.mode === 'markup') {
                const tag = /<([A-Za-z][\w:.\-]*)(?:\s[^<>]*)?>$/.exec(before);
                if (tag && !before.endsWith('/>') && CodeEditor.VOID_TAGS.indexOf(tag[1].toLowerCase()) < 0) {
                    extra = CodeEditor.unit(state);
                    split = text.startsWith(`</${tag[1]}`, e);
                }
            }

            if (!indent && !extra) return false;

            if (split) {
                const insert = '\n' + indent + extra + '\n' + indent;
                const caret = s + 1 + indent.length + extra.length;
                CodeEditor.edit(state, s, e, insert, caret);
            } else {
                const insert = '\n' + indent + extra;
                CodeEditor.edit(state, s, e, insert, s + insert.length);
            }
            return true;
        }

        // Backspace between an empty pair takes both away; in the spaces that indent a line it goes back to the previous
        // tab stop.
        private static backspace(state: CodeEditorState): boolean {
            const ta = state.ta;
            const text = state.text;
            const s = ta.selectionStart;
            if (s !== ta.selectionEnd || s === 0) return false;

            if (state.autoClose) {
                const closer = CodeEditor.closerOf(state, text[s - 1]);
                if (closer && text[s] === closer) {
                    CodeEditor.edit(state, s - 1, s + 1, '', s - 1);
                    return true;
                }
            }

            if (state.insertSpaces) {
                const lineStart = CodeEditor.lineStartOf(text, s);
                const head = text.slice(lineStart, s);
                if (head.length > 1 && /^ +$/.test(head)) {
                    const width = CodeEditor.tabWidth(state);
                    const cut = head.length % width || width;
                    if (cut > 1) {
                        CodeEditor.edit(state, s - cut, s, '', s - cut);
                        return true;
                    }
                }
            }
            return false;
        }

        // The closing character of a pair the editor closes by itself: a bracket's partner, or the quote itself.
        private static closerOf(state: CodeEditorState, ch: string | undefined): string | null {
            if (!ch) return null;
            const brackets = state.language.br;
            const index = brackets.indexOf(ch);
            if (index >= 0 && index % 2 === 0) return brackets[index + 1];
            if (CodeEditor.quotesOf(state).indexOf(ch) >= 0) return ch;
            return null;
        }

        private static quotesOf(state: CodeEditorState) {
            const language = state.language;
            return language.mode === 'markup' ? '"\'' : language.sd;
        }

        // A character typed (BL-50 §7): stepping over the closer the editor put there, closing a pair, wrapping the
        // selection in it, and taking a level off a closing bracket typed first on its line. Returns whether it acted.
        private static onType(state: CodeEditorState, ch: string): boolean {
            const ta = state.ta;
            const text = state.text;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const brackets = state.language.br;
            const index = brackets.indexOf(ch);
            const quote = CodeEditor.quotesOf(state).indexOf(ch) >= 0;
            const closing = (index >= 0 && index % 2 === 1) || quote;

            if (state.autoClose && s === e && closing && text[s] === ch) {
                ta.setSelectionRange(s + 1, s + 1);
                CodeEditor.closeStep(state);
                CodeEditor.onCaret(state);
                return true;
            }

            const closer = state.autoClose ? CodeEditor.closerOf(state, ch) : null;
            if (closer) {
                if (s !== e) {
                    CodeEditor.edit(state, s, e, ch + text.slice(s, e) + closer, s + 1, e + 1);
                    return true;
                }

                const next = text[s] || '';
                const prev = text[s - 1] || '';
                const free = next === '' || /[\s)\]};,>]/.test(next);
                const afterWord = /[\w$]/.test(prev);
                if (free && !(quote && (afterWord || prev === ch))) {
                    CodeEditor.edit(state, s, s, ch + closer, s + 1);
                    return true;
                }
                return false;
            }

            if (index >= 0 && index % 2 === 1) {
                const lineStart = CodeEditor.lineStartOf(text, s);
                const head = text.slice(lineStart, s);
                if (head.length && /^[ \t]+$/.test(head)) {
                    const width = CodeEditor.tabWidth(state);
                    let cut = 0;
                    if (head.endsWith('\t')) cut = 1;
                    else while (cut < width && head[head.length - 1 - cut] === ' ') cut++;
                    const indent = head.slice(0, head.length - cut);
                    CodeEditor.edit(state, lineStart, e, indent + ch, lineStart + indent.length + 1);
                    return true;
                }
            }

            return false;
        }

        // Alt+Up / Down: the lines the selection touches swap places with the line above or below them.
        private static moveLines(state: CodeEditorState, up: boolean) {
            const ta = state.ta;
            const text = state.text;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const [first, end] = CodeEditor.selectedLines(state);
            const block = text.slice(first, end);

            if (up) {
                if (first === 0) return;
                const prevStart = CodeEditor.lineStartOf(text, first - 1);
                const prev = text.slice(prevStart, first - 1);
                CodeEditor.edit(state, prevStart, end, block + '\n' + prev, s - prev.length - 1, e - prev.length - 1);
            } else {
                if (end >= text.length) return;
                const nextEnd = CodeEditor.lineEndOf(text, end + 1);
                const next = text.slice(end + 1, nextEnd);
                CodeEditor.edit(state, first, nextEnd, next + '\n' + block, s + next.length + 1, e + next.length + 1);
            }
        }

        // Shift+Alt+Up / Down: a copy of the lines the selection touches goes above or below them, and the selection
        // follows the copy.
        private static copyLines(state: CodeEditorState, up: boolean) {
            const ta = state.ta;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const [first, end] = CodeEditor.selectedLines(state);
            // The copy is of the document's lines: a fold among them is unfolded, and the lines found again, first.
            if (CodeEditor.unfoldForRetry(state, first, end)) return;
            const block = state.text.slice(first, end);

            if (up) CodeEditor.edit(state, first, first, block + '\n', s, e);
            else CodeEditor.edit(state, end, end, '\n' + block, s + block.length + 1, e + block.length + 1);
        }

        // Ctrl+/: the lines the selection touches are commented with the language's line comment, at the indentation of
        // the least indented one, or uncommented when all of them already are. A language with block comments only (HTML)
        // wraps them in one instead.
        private static toggleComment(state: CodeEditorState) {
            const ta = state.ta;
            const s = ta.selectionStart;
            const e = ta.selectionEnd;
            const language = state.language;
            const [first, end] = CodeEditor.selectedLines(state);
            const block = state.text.slice(first, end);
            const lines = block.split('\n');
            const marker = language.lc[0];

            if (marker) {
                const filled = lines.filter(l => l.trim().length);
                if (!filled.length) return;
                const commented = filled.every(l => l.trimStart().startsWith(marker));
                const deltas: number[] = [];
                let changed: string[];

                if (commented) {
                    changed = lines.map(l => {
                        const at = l.indexOf(marker);
                        if (!l.trim().length || at < 0) { deltas.push(0); return l; }
                        const cut = marker.length + (l[at + marker.length] === ' ' ? 1 : 0);
                        deltas.push(-cut);
                        return l.slice(0, at) + l.slice(at + cut);
                    });
                } else {
                    const indent = Math.min(...filled.map(l => /^[ \t]*/.exec(l)![0].length));
                    changed = lines.map(l => {
                        if (!l.trim().length) { deltas.push(0); return l; }
                        deltas.push(marker.length + 1);
                        return l.slice(0, indent) + marker + ' ' + l.slice(indent);
                    });
                }

                const total = deltas.reduce((a, b) => a + b, 0);
                const newStart = Math.max(first, s + deltas[0]);
                CodeEditor.edit(state, first, end, changed.join('\n'), newStart, s === e ? newStart : Math.max(newStart, e + total));
                return;
            }

            const open = language.bs;
            const close = language.be;
            if (!open || !close) return;

            const indent = /^[ \t]*/.exec(block)![0];
            const inner = block.slice(indent.length);
            if (inner.startsWith(open) && inner.endsWith(close)) {
                let body = inner.slice(open.length, inner.length - close.length);
                if (body.startsWith(' ')) body = body.slice(1);
                if (body.endsWith(' ')) body = body.slice(0, -1);
                const cut = inner.length - body.length;
                CodeEditor.edit(state, first, end, indent + body, Math.max(first, s - open.length - 1), Math.max(first, e - cut));
            } else {
                CodeEditor.edit(state, first, end, indent + open + ' ' + inner + ' ' + close, s + open.length + 1, e + open.length + 1);
            }
        }

        // ---- Search and replace (BL-50 §8) ----
        //
        // One search per editor: a query read as text or as an expression, its matches (marked in the layer, the selected
        // one more strongly) and the selected one. The panel drives it as it is typed into, the .NET methods drive it for
        // an app's own search, and every edit finds the matches again. Nothing of it waits on .NET.

        // Selects the next (or the previous) match of a query; the same call again goes on to the following one.
        public static find(root: HTMLElement, query: string | null, options: CodeEditorSearchOptions | null, backwards: boolean): CodeEditorSearchResult {
            const state = CodeEditor.state(root);
            if (!state) return CodeEditor.noResult();

            CodeEditor.setSearch(state, query || '', options);
            CodeEditor.syncPanel(state);
            if (state.search.re) {
                CodeEditor.select(state, CodeEditor.stepFrom(state, backwards));
            } else {
                state.search.index = -1;
                CodeEditor.drawFound(state);
            }
            return CodeEditor.result(state);
        }

        // Replaces the selected match (or the next one after the caret) and selects the one after it.
        public static replaceOne(root: HTMLElement, query: string, replacement: string, options: CodeEditorSearchOptions | null): CodeEditorSearchResult {
            const state = CodeEditor.state(root);
            if (!state) return CodeEditor.noResult();

            CodeEditor.setSearch(state, query || '', options);
            CodeEditor.syncPanel(state);
            CodeEditor.replaceCurrent(state, replacement ?? '');
            return CodeEditor.result(state);
        }

        // Replaces every match, as one step of the history, and gives how many there were.
        public static replaceAll(root: HTMLElement, query: string, replacement: string, options: CodeEditorSearchOptions | null): number {
            const state = CodeEditor.state(root);
            if (!state) return 0;

            CodeEditor.setSearch(state, query || '', options);
            CodeEditor.syncPanel(state);
            return CodeEditor.replaceEvery(state, replacement ?? '');
        }

        private static noResult(): CodeEditorSearchResult {
            return { count: 0, index: 0, start: -1, length: 0, invalidPattern: false };
        }

        private static result(state: CodeEditorState): CodeEditorSearchResult {
            const search = state.search;
            const k = search.index;
            const m = search.matches;
            return {
                count: m.length / 2,
                index: k + 1,
                start: k >= 0 ? m[2 * k] : -1,
                length: k >= 0 ? m[2 * k + 1] - m[2 * k] : 0,
                invalidPattern: search.invalid
            };
        }

        private static escapeRegex(text: string) {
            return text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
        }

        // Takes a query and its options; a change reads it again and finds its matches, none selected. Returns whether
        // anything changed. An expression that is not valid finds nothing, and never throws.
        private static setSearch(state: CodeEditorState, query: string, options: CodeEditorSearchOptions | null | undefined) {
            const search = state.search;
            const matchCase = !!options?.matchCase;
            const wholeWord = !!options?.wholeWord;
            const regex = !!options?.regex;
            if (query === search.query && matchCase === search.matchCase && wholeWord === search.wholeWord && regex === search.regex
                && (!query || search.re || search.invalid)) return false;

            search.query = query;
            search.matchCase = matchCase;
            search.wholeWord = wholeWord;
            search.regex = regex;
            search.re = null;
            search.invalid = false;
            if (query) {
                const source = regex ? query : CodeEditor.escapeRegex(query);
                try {
                    search.re = new RegExp(source, 'g' + (regex ? 'm' : '') + (matchCase ? '' : 'i'));
                } catch {
                    search.invalid = true;
                }
            }
            CodeEditor.collect(state);
            search.index = -1;
            return true;
        }

        // Runs the expression over the text, handing each match a search counts to visit until it says to stop: an empty
        // match is none, and with WholeWord neither end may be next to a letter, a digit or an underscore.
        private static scan(state: CodeEditorState, visit: (m: RegExpExecArray) => boolean) {
            const search = state.search;
            const re = search.re;
            if (!re) return;

            const text = CodeEditor.docText(state);
            re.lastIndex = 0;
            let m: RegExpExecArray | null;
            while ((m = re.exec(text)) !== null) {
                const s = m.index;
                const e = s + m[0].length;
                if (e === s || (search.wholeWord && !CodeEditor.isWhole(text, s, e))) {
                    re.lastIndex = s + 1;
                    continue;
                }
                if (!visit(m)) break;
            }
        }

        private static isWhole(text: string, start: number, end: number) {
            return !(start > 0 && CodeEditor.WORD_CHAR.test(text[start - 1]))
                && !(end < text.length && CodeEditor.WORD_CHAR.test(text[end]));
        }

        private static collect(state: CodeEditorState) {
            const search = state.search;
            const matches: number[] = [];
            search.capped = false;
            CodeEditor.scan(state, m => {
                matches.push(m.index, m.index + m[0].length);
                if (matches.length < 2 * CodeEditor.MAX_MATCHES) return true;
                search.capped = true;
                return false;
            });
            search.matches = matches;
        }

        // Finds the matches again after the text changed, selecting the first at or after an offset (none for -1).
        private static research(state: CodeEditorState, near: number) {
            CodeEditor.collect(state);
            state.search.index = near >= 0 ? CodeEditor.nearest(state.search, near) : -1;
            CodeEditor.drawFound(state);
        }

        // The first match starting at or after an offset, else the first of all (the search goes round); -1 for none.
        private static nearest(search: CodeEditorSearch, from: number) {
            const m = search.matches;
            for (let k = 0; k < m.length; k += 2) if (m[k] >= from) return k / 2;
            return m.length ? 0 : -1;
        }

        private static matchAt(search: CodeEditorSearch, start: number, end: number) {
            const m = search.matches;
            for (let k = 0; k < m.length; k += 2) {
                if (m[k] === start && m[k + 1] === end) return k / 2;
                if (m[k] > start) break;
            }
            return -1;
        }

        // The match after the selection (or before it), going round past either end: the one after the selected match
        // when the selection is one, else the first one after the caret.
        private static stepFrom(state: CodeEditorState, backwards: boolean) {
            const search = state.search;
            const m = search.matches;
            const n = m.length / 2;
            if (!n) return -1;

            const [s, e] = CodeEditor.docSelection(state);
            const at = CodeEditor.matchAt(search, s, e);
            if (at >= 0) return backwards ? (at - 1 + n) % n : (at + 1) % n;

            if (!backwards) {
                for (let k = 0; k < n; k++) if (m[2 * k] >= e) return k;
                return 0;
            }
            for (let k = n - 1; k >= 0; k--) if (m[2 * k + 1] <= s) return k;
            return n - 1;
        }

        // Selects a match in the text area (where the focus may not be: the panel's box keeps it), unfolding the fold it
        // is in, and scrolls it into view; the layer marks it as the selected one.
        private static select(state: CodeEditorState, k: number) {
            const search = state.search;
            search.index = k;
            if (k >= 0) CodeEditor.setDocSelection(state, [search.matches[2 * k], search.matches[2 * k + 1]]);
            CodeEditor.drawFound(state);
            if (k >= 0) CodeEditor.reveal(state);
        }

        // The marks of the matches, by line, drawn again on the lines whose marks changed; and the panel's count. The
        // matches are the document's: drawn where the projection shows them, and not at all inside a fold.
        private static drawFound(state: CodeEditorState) {
            const search = state.search;
            const m = state.folds.length ? CodeEditor.projectRanges(state, search.matches, 2) : search.matches;
            const lines = state.lines;
            const map = new Map<number, number[]>();

            let line = 0;
            let lineStart = 0;
            for (let k = 0; k < m.length; k += 2) {
                const current = k / 2 === search.index ? 1 : 0;
                let s = m[k];
                const e = m[k + 1];
                if (s < 0) continue;
                for (; ;) {
                    while (line < lines.length - 1 && s > lineStart + lines[line].length) {
                        lineStart += lines[line].length + 1;
                        line++;
                    }
                    const lineEnd = lineStart + lines[line].length;
                    const to = Math.min(e, lineEnd);
                    if (to > s) {
                        const list = map.get(line) || [];
                        list.push(s - lineStart, to - lineStart, current);
                        map.set(line, list);
                    }
                    // A match running on past the line break goes on at the start of the next line.
                    if (e <= lineEnd + 1 || line >= lines.length - 1) break;
                    s = lineEnd + 1;
                }
            }

            const old = state.found;
            state.found = map;
            const changed = new Set<number>([...old.keys(), ...map.keys()]);
            for (const k of changed) {
                if ((old.get(k) || []).join() !== (map.get(k) || []).join()) CodeEditor.repaint(state, k);
            }

            CodeEditor.updateCount(state);
        }

        // Scrolls the text area so the selected match is in view, a line clear of the edges and of the open panel.
        private static reveal(state: CodeEditorState) {
            const mark = state.layer.querySelector<HTMLElement>('.bit-cde-scm');
            if (mark) CodeEditor.revealBox(state, mark.getBoundingClientRect());
        }

        // Scrolls the text area so a box of the layer (in the page's coordinates) is in view.
        private static revealBox(state: CodeEditorState, box: DOMRect) {
            const ta = state.ta;
            const base = state.layer.getBoundingClientRect();
            const top = box.top - base.top;
            const left = box.left - base.left;
            const margin = box.height;
            const panel = CodeEditor.panelOf(state);
            const inset = panel && !panel.hidden ? panel.offsetHeight : 0;

            if (top - margin - inset < ta.scrollTop) ta.scrollTop = Math.max(0, top - margin - inset);
            else if (top + box.height + margin > ta.scrollTop + ta.clientHeight) ta.scrollTop = top + box.height + margin - ta.clientHeight;

            if (left - margin < ta.scrollLeft) ta.scrollLeft = Math.max(0, left - margin);
            else if (left + box.width + margin > ta.scrollLeft + ta.clientWidth) ta.scrollLeft = left + box.width + margin - ta.clientWidth;

            CodeEditor.onScroll(state);
        }

        // The text a match is replaced with: the replacement as it is, or, for an expression, with what it captured in
        // place of $1, $<name>, $& and the rest.
        private static substitute(state: CodeEditorState, start: number, replacement: string) {
            const search = state.search;
            if (!search.regex || !search.re) return replacement;

            const sticky = new RegExp(search.re.source, search.re.flags.replace('g', '') + 'y');
            sticky.lastIndex = start;
            const m = sticky.exec(CodeEditor.docText(state));
            return m ? CodeEditor.expand(replacement, m, CodeEditor.docText(state)) : replacement;
        }

        // The replacement patterns of String.prototype.replace, read for one match.
        private static expand(replacement: string, m: RegExpExecArray, text: string) {
            return replacement.replace(/\$([$&`']|\d{1,2}|<([^>]*)>)/g, (all: string, token: string, name: string | undefined) => {
                if (token === '$') return '$';
                if (token === '&') return m[0];
                if (token === '`') return text.slice(0, m.index);
                if (token === '\'') return text.slice(m.index + m[0].length);
                if (name !== undefined) return m.groups ? (m.groups[name] ?? '') : all;

                const two = parseInt(token, 10);
                if (token.length === 2 && two >= 1 && two < m.length) return m[two] ?? '';
                const one = parseInt(token[0], 10);
                if (one >= 1 && one < m.length) return (m[one] ?? '') + token.slice(1);
                return all;
            });
        }

        // Replaces the selected match, or the next one after the caret when the selection is none, and selects the match
        // after it.
        private static replaceCurrent(state: CodeEditorState, replacement: string) {
            const search = state.search;
            if (!search.re || !CodeEditor.editable(state) || !search.matches.length) {
                CodeEditor.drawFound(state);
                return;
            }

            let k = CodeEditor.matchAt(search, ...CodeEditor.docSelection(state));
            if (k < 0) k = CodeEditor.stepFrom(state, false);
            const start = search.matches[2 * k];
            const end = search.matches[2 * k + 1];
            const insert = CodeEditor.substitute(state, start, replacement);

            CodeEditor.editDoc(state, start, end, insert, start + insert.length);
            CodeEditor.select(state, CodeEditor.nearest(search, start + insert.length));
        }

        // Replaces every match (past MAX_MATCHES too) in one edit, one step of the history; the caret goes after the last.
        private static replaceEvery(state: CodeEditorState, replacement: string) {
            const search = state.search;
            if (!search.re || !CodeEditor.editable(state)) return 0;

            const text = CodeEditor.docText(state);
            let out = '';
            let first = -1;
            let at = 0;
            let count = 0;
            CodeEditor.scan(state, m => {
                if (first < 0) first = at = m.index;
                out += text.slice(at, m.index) + (search.regex ? CodeEditor.expand(replacement, m, text) : replacement);
                at = m.index + m[0].length;
                count++;
                return true;
            });
            if (!count) return 0;

            CodeEditor.editDoc(state, first, at, out, first + out.length);
            return count;
        }

        // ---- The search panel ----

        private static panelOf(state: CodeEditorState) {
            return state.root.querySelector<HTMLElement>('.bit-cde-srp');
        }

        private static panelOpen(state: CodeEditorState) {
            const panel = CodeEditor.panelOf(state);
            return !!panel && !panel.hidden;
        }

        private static panelOptions(panel: HTMLElement): CodeEditorSearchOptions {
            const pressed = (option: string) => panel.querySelector(`[data-option="${option}"]`)?.getAttribute('aria-pressed') === 'true';
            return { matchCase: pressed('matchCase'), wholeWord: pressed('wholeWord'), regex: pressed('regex') };
        }

        // The panel shows the search a .NET method set, so the two never disagree.
        private static syncPanel(state: CodeEditorState) {
            const panel = CodeEditor.panelOf(state);
            if (!panel) return;

            const search = state.search;
            const box = panel.querySelector<HTMLInputElement>('.bit-cde-sfi');
            if (box && box.value !== search.query) box.value = search.query;
            const set = (option: string, on: boolean) => panel.querySelector(`[data-option="${option}"]`)?.setAttribute('aria-pressed', String(on));
            set('matchCase', search.matchCase);
            set('wholeWord', search.wholeWord);
            set('regex', search.regex);
        }

        private static showReplace(panel: HTMLElement, shown: boolean) {
            const row = panel.querySelector<HTMLElement>('.bit-cde-srr');
            if (!row) return false;
            row.hidden = !shown;
            panel.querySelector('[data-action="toggle"]')?.setAttribute('aria-expanded', String(shown));
            return shown;
        }

        // Ctrl+F opens the panel (Ctrl+H with its replace box), filled with the selection when it is on one line, and
        // finds from the caret. While it is open the text area claims the Escape that closes it.
        private static openPanel(state: CodeEditorState, replace: boolean) {
            const panel = CodeEditor.panelOf(state);
            if (!panel) return false;

            const ta = state.ta;
            const box = panel.querySelector<HTMLInputElement>('.bit-cde-sfi');
            if (!box) return false;

            const selection = CodeEditor.docSelection(state);
            const selected = CodeEditor.docText(state).slice(selection[0], selection[1]);
            if (selected && selected.indexOf('\n') < 0) box.value = CodeEditor.panelOptions(panel).regex ? CodeEditor.escapeRegex(selected) : selected;

            panel.hidden = false;
            CodeEditor.closeCompletions(state);
            CodeEditor.syncClaim(state);
            const replacing = CodeEditor.showReplace(panel, replace && CodeEditor.editable(state));

            state.search.origin = selection[0];
            CodeEditor.panelSearch(state, selection[0]);

            const into = replacing && box.value ? panel.querySelector<HTMLInputElement>('.bit-cde-sri') ?? box : box;
            into.focus();
            into.select();
            return true;
        }

        // Closes the panel and takes the marks away, the selected match staying selected in the text area; the focus goes
        // back to the text area when it was in the panel.
        private static closePanel(state: CodeEditorState, focus: boolean) {
            const panel = CodeEditor.panelOf(state);
            if (panel) panel.hidden = true;
            CodeEditor.syncClaim(state);

            CodeEditor.setSearch(state, '', null);
            CodeEditor.drawFound(state);
            if (focus) state.ta.focus();
        }

        // The search as the panel says it: the text in its box and its toggles, selecting the first match from an offset.
        private static panelSearch(state: CodeEditorState, from: number) {
            const panel = CodeEditor.panelOf(state);
            const box = panel?.querySelector<HTMLInputElement>('.bit-cde-sfi');
            if (!panel || !box) return;

            CodeEditor.setSearch(state, box.value, CodeEditor.panelOptions(panel));
            if (state.search.re) CodeEditor.select(state, CodeEditor.nearest(state.search, from));
            else CodeEditor.drawFound(state);
        }

        private static step(state: CodeEditorState, backwards: boolean) {
            if (state.search.re) CodeEditor.select(state, CodeEditor.stepFrom(state, backwards));
        }

        // The keys of the search, in the text area and in the panel alike: Ctrl+F, Ctrl+H (Cmd+Option+F on a Mac too) and
        // F3 / Shift+F3. In the panel, Ctrl+F and Ctrl+H only move to its boxes, never filling them again.
        private static searchKey(state: CodeEditorState, e: KeyboardEvent, inPanel: boolean = false) {
            const panel = CodeEditor.panelOf(state);
            const key = e.key.toLowerCase();
            const mod = (e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey;
            const find = mod && (key === 'f' || e.code === 'KeyF');
            const replace = (mod && (key === 'h' || e.code === 'KeyH')) || (e.metaKey && e.altKey && !e.ctrlKey && !e.shiftKey && e.code === 'KeyF');

            if (panel && (find || replace)) {
                e.preventDefault();
                if (!inPanel) {
                    CodeEditor.openPanel(state, replace);
                    return true;
                }
                const into = replace && CodeEditor.showReplace(panel, true)
                    ? panel.querySelector<HTMLInputElement>('.bit-cde-sri')
                    : panel.querySelector<HTMLInputElement>('.bit-cde-sfi');
                into?.focus();
                into?.select();
                return true;
            }

            if (e.key === 'F3' && !e.ctrlKey && !e.metaKey && !e.altKey) {
                if (state.search.re) {
                    e.preventDefault();
                    CodeEditor.step(state, e.shiftKey);
                    return true;
                }
                if (panel && !inPanel) {
                    e.preventDefault();
                    CodeEditor.openPanel(state, false);
                    return true;
                }
            }
            return false;
        }

        private static inPanel(state: CodeEditorState, target: EventTarget | null) {
            const panel = CodeEditor.panelOf(state);
            return !!panel && target instanceof Element && panel.contains(target) ? panel : null;
        }

        private static onPanelClick(state: CodeEditorState, e: MouseEvent) {
            const panel = CodeEditor.inPanel(state, e.target);
            const button = panel && (e.target as Element).closest<HTMLButtonElement>('button');
            if (!panel || !button) return;

            const option = button.getAttribute('data-option');
            if (option) {
                button.setAttribute('aria-pressed', String(button.getAttribute('aria-pressed') !== 'true'));
                CodeEditor.panelSearch(state, CodeEditor.docSelection(state)[0]);
                return;
            }

            switch (button.getAttribute('data-action')) {
                case 'toggle': {
                    const row = panel.querySelector<HTMLElement>('.bit-cde-srr');
                    if (row) CodeEditor.showReplace(panel, row.hidden);
                    break;
                }
                case 'previous': CodeEditor.step(state, true); break;
                case 'next': CodeEditor.step(state, false); break;
                case 'close': CodeEditor.closePanel(state, true); break;
                case 'replace': CodeEditor.replaceCurrent(state, panel.querySelector<HTMLInputElement>('.bit-cde-sri')?.value ?? ''); break;
                case 'replaceAll': CodeEditor.replaceEvery(state, panel.querySelector<HTMLInputElement>('.bit-cde-sri')?.value ?? ''); break;
            }
        }

        // Typing into the find box searches as it goes, from where the caret was as the panel opened.
        private static onPanelInput(state: CodeEditorState, e: Event) {
            const target = e.target as Element | null;
            if (!CodeEditor.inPanel(state, target) || !target?.classList.contains('bit-cde-sfi')) return;
            CodeEditor.panelSearch(state, state.search.origin);
        }

        // In the panel: Escape closes it (claimed by its data-bit-esc), Enter and Shift+Enter in the find box go to the
        // next and the previous match, and Enter in the replace box replaces the selected one.
        private static onPanelKeyDown(state: CodeEditorState, e: KeyboardEvent) {
            const panel = CodeEditor.inPanel(state, e.target);
            if (!panel || Utils.isComposingKey(e)) return;

            const target = e.target as Element;
            const plain = !e.ctrlKey && !e.metaKey && !e.altKey;
            if (e.key === 'Escape' && plain && !e.shiftKey) {
                e.preventDefault();
                CodeEditor.closePanel(state, true);
                return;
            }

            if (CodeEditor.searchKey(state, e, true)) return;

            if (e.key === 'Enter' && plain) {
                if (target.classList.contains('bit-cde-sfi')) {
                    e.preventDefault();
                    CodeEditor.step(state, e.shiftKey);
                } else if (target.classList.contains('bit-cde-sri') && !e.shiftKey) {
                    e.preventDefault();
                    CodeEditor.replaceCurrent(state, (target as HTMLInputElement).value);
                }
            }
        }

        // The panel's count: "3 of 17", that nothing matches, or that the expression is not valid (which marks the box
        // invalid too).
        private static updateCount(state: CodeEditorState) {
            const panel = CodeEditor.panelOf(state);
            if (!panel) return;

            const search = state.search;
            const box = panel.querySelector('.bit-cde-sfi');
            if (search.invalid) box?.setAttribute('aria-invalid', 'true');
            else box?.removeAttribute('aria-invalid');

            const label = panel.querySelector<HTMLElement>('.bit-cde-scn');
            if (!label) return;

            let text = '';
            const n = search.matches.length / 2;
            if (search.invalid) text = label.getAttribute('data-invalid') || '';
            else if (search.re && !n) text = label.getAttribute('data-none') || '';
            else if (search.re) {
                text = (label.getAttribute('data-format') || '{0} / {1}')
                    .replace('{0}', search.index >= 0 ? String(search.index + 1) : '?')
                    .replace('{1}', search.capped ? `${n}+` : String(n));
            }
            if (label.textContent !== text) label.textContent = text;
        }

        // ---- Diagnostics (BL-50 §10) ----
        //
        // The app's problems with the code: underlined in the layer, marked in the gutter, read out at the caret (the
        // description) and with F8 (the live region), and shown in a tooltip under the pointer. .NET sends them as ranges
        // of the text it holds, which is the text after the batch of edits it names; they are moved on through the edits
        // made since, and from then on through every edit, until .NET sends another list.

        public static setDiagnostics(root: HTMLElement, list: CodeEditorDiagnosticData[] | null, epoch: number, batch: number) {
            const state = CodeEditor.state(root);
            if (!state || epoch !== state.epoch) return;

            let diagnostics: CodeEditorDiagnostic[] = (list || []).map(d => ({
                start: Math.max(0, d.start | 0),
                end: Math.max(0, d.end | 0),
                severity: Math.min(3, Math.max(0, d.severity | 0)),
                message: d.message || '',
                code: d.code || null
            }));

            // The edits .NET has not applied yet: the batches after the one it named, then the ones not sent.
            state.log = state.log.filter(entry => entry.batch > batch);
            for (const entry of state.log) {
                for (let k = 0; k < entry.edits.length; k += 3) {
                    diagnostics = CodeEditor.shiftDiagnostics(diagnostics, entry.edits[k], entry.edits[k + 1], entry.edits[k + 2]);
                }
            }
            for (let k = 0; k < state.texts.length; k++) {
                diagnostics = CodeEditor.shiftDiagnostics(diagnostics, state.ranges[2 * k], state.ranges[2 * k + 1], state.texts[k].length);
            }

            const length = CodeEditor.docText(state).length;
            for (const d of diagnostics) {
                d.start = Math.min(d.start, length);
                d.end = Math.min(Math.max(d.end, d.start), length);
            }
            diagnostics.sort((a, b) => a.start - b.start || a.severity - b.severity);

            state.diagnostics = diagnostics;
            CodeEditor.hideTip(state);
            CodeEditor.drawDiagnostics(state);
        }

        // The diagnostics after an edit: the ones after it move by what it changed in length, the ones before it stay, and
        // one it overlaps loses what it deleted - or goes, when the whole of it is deleted.
        private static shiftDiagnostics(list: CodeEditorDiagnostic[], start: number, removed: number, inserted: number) {
            const end = start + removed;
            const delta = inserted - removed;
            const result: CodeEditorDiagnostic[] = [];

            for (const d of list) {
                if (d.start >= end) {
                    result.push({ ...d, start: d.start + delta, end: d.end + delta });
                } else if (d.end <= start) {
                    result.push(d);
                } else if (removed > 0 && d.start >= start && d.end <= end) {
                    continue;
                } else {
                    const s = d.start < start ? d.start : start + inserted;
                    const e = d.end > end ? d.end + delta : start;
                    if (e > s) result.push({ ...d, start: s, end: e });
                }
            }

            result.sort((a, b) => a.start - b.start || a.severity - b.severity);
            return result;
        }

        // The marks of the diagnostics, by line, drawn again on the lines whose marks changed: an underline over each
        // stretch of one (one character for an empty one), and a marker on the number of the line each starts on (none
        // for a hint).
        private static drawDiagnostics(state: CodeEditorState) {
            const list = state.diagnostics;
            const lines = state.lines;
            const map = new Map<number, number[]>();
            const markers = new Map<number, number>();

            // The diagnostics are the document's: drawn where the projection shows them; one inside a fold is marked in
            // the gutter on the fold's line alone.
            const ranges: number[] = [];
            for (const d of list) ranges.push(d.start, d.end);
            const shown = state.folds.length ? CodeEditor.projectRanges(state, ranges, 2) : ranges;

            let line = 0;
            let lineStart = 0;
            for (let i = 0; i < list.length; i++) {
                const d = list[i];
                const empty = d.end === d.start;
                const hidden = shown[2 * i] < 0;
                const ds = hidden ? CodeEditor.toProj(state, d.start) : shown[2 * i];
                const de = hidden ? ds : shown[2 * i + 1];
                while (line < lines.length - 1 && ds > lineStart + lines[line].length) {
                    lineStart += lines[line].length + 1;
                    line++;
                }
                if (d.severity < 3) {
                    const marked = markers.get(line);
                    if (marked === undefined || d.severity < marked) markers.set(line, d.severity);
                }
                if (hidden) continue;

                let k = line;
                let ks = lineStart;
                let s = ds;
                for (; ;) {
                    const length = lines[k].length;
                    const ke = ks + length;
                    let from = s - ks;
                    let to = Math.min(de, ke) - ks;
                    if (empty) {
                        if (from < length) to = from + 1;
                        else if (from > 0) from--;
                    }
                    if (to > from) {
                        const marks = map.get(k) || [];
                        marks.push(from, to, d.severity, i);
                        map.set(k, marks);
                    }
                    if (de <= ke + 1 || k >= lines.length - 1) break;
                    ks = ke + 1;
                    s = ks;
                    k++;
                }
            }

            const old = state.dgn;
            state.dgn = map;
            const changed = new Set<number>([...old.keys(), ...map.keys()]);
            for (const k of changed) {
                if ((old.get(k) || []).join() !== (map.get(k) || []).join()) CodeEditor.repaint(state, k);
            }

            const gutter = state.gutter;
            if (gutter) {
                if (state.gutterMarks) {
                    Array.from(gutter.querySelectorAll('[data-diagnostic]')).forEach(el => el.removeAttribute('data-diagnostic'));
                }
                markers.forEach((severity, k) => gutter.children[k]?.setAttribute('data-diagnostic', CodeEditor.SEVERITIES[severity]));
            }
            state.gutterMarks = gutter ? markers.size : 0;

            CodeEditor.describe(state);
        }

        // The element the words of the diagnostics are read from, which also holds their part of the description.
        private static wordsOf(state: CodeEditorState) {
            return state.root.querySelector<HTMLElement>('.bit-cde-dgd');
        }

        private static messageOf(d: CodeEditorDiagnostic) {
            return d.code ? `${d.message} (${d.code})` : d.message;
        }

        private static severityName(words: HTMLElement | null, d: CodeEditorDiagnostic) {
            const name = CodeEditor.SEVERITIES[d.severity];
            return words?.getAttribute(`data-${name}`) || name;
        }

        // "Error on line 3: Unexpected token (JSON001)", as screen readers hear a diagnostic.
        private static announcement(state: CodeEditorState, d: CodeEditorDiagnostic) {
            const words = CodeEditor.wordsOf(state);
            const line = CodeEditor.docLine(state, d.start);
            return (words?.getAttribute('data-format') || '{0} on line {1}: {2}')
                .replace('{0}', () => CodeEditor.severityName(words, d))
                .replace('{1}', () => String(line))
                .replace('{2}', () => CodeEditor.messageOf(d));
        }

        // The most severe diagnostic the caret is in (or at either end of), or null.
        private static diagnosticAt(state: CodeEditorState, offset: number) {
            let found: CodeEditorDiagnostic | null = null;
            for (const d of state.diagnostics) {
                if (d.start > offset) break;
                if (offset <= d.end && (!found || d.severity < found.severity)) found = d;
            }
            return found;
        }

        // The diagnostics' part of the text area's description: the one at the caret, and how many errors and warnings
        // there are.
        private static describe(state: CodeEditorState) {
            const words = CodeEditor.wordsOf(state);
            if (!words) return;

            let errors = 0;
            let warnings = 0;
            for (const d of state.diagnostics) {
                if (d.severity === 0) errors++;
                else if (d.severity === 1) warnings++;
            }

            const parts: string[] = [];
            const at = CodeEditor.diagnosticAt(state, CodeEditor.toDoc(state, state.ta.selectionStart));
            if (at) parts.push(CodeEditor.announcement(state, at));

            const count = (n: number, one: string, many: string) =>
                n === 1 ? (words.getAttribute(one) || '') : (words.getAttribute(many) || '').replace('{0}', String(n));
            const counts: string[] = [];
            if (errors) counts.push(count(errors, 'data-error-one', 'data-errors'));
            if (warnings) counts.push(count(warnings, 'data-warning-one', 'data-warnings'));
            if (counts.length) parts.push(counts.join(', '));

            const text = parts.join('. ');
            if (words.textContent !== text) words.textContent = text;
        }

        // Says something in the editor's live region; the same words again are told apart, so they are said again.
        private static announce(state: CodeEditorState, text: string) {
            const live = state.root.querySelector<HTMLElement>('.bit-cde-ann');
            if (!live) return;
            live.textContent = live.textContent === text ? `${text} ` : text;
        }

        // F8 / Shift+F8: the caret goes to the start of the next (or the previous) diagnostic, going round past either
        // end; it is scrolled into view, its tooltip shown and its message said.
        private static goToDiagnostic(state: CodeEditorState, backwards: boolean) {
            const list = state.diagnostics;
            const n = list.length;
            if (!n) return;

            const caret = CodeEditor.toDoc(state, state.ta.selectionStart);
            let k = state.tip ? list.indexOf(state.tip) : -1;
            if (k >= 0 && list[k].start === caret) {
                k = backwards ? (k - 1 + n) % n : (k + 1) % n;
            } else if (!backwards) {
                k = list.findIndex(d => d.start > caret);
                if (k < 0) k = 0;
            } else {
                k = n - 1;
                for (let i = n - 1; i >= 0; i--) {
                    if (list[i].start < caret) { k = i; break; }
                }
            }

            // A diagnostic inside a fold unfolds it.
            const d = list[k];
            CodeEditor.setDocSelection(state, [d.start, d.start]);
            CodeEditor.onCaret(state);
            const at = CodeEditor.toProj(state, d.start);
            const [line, lineStart] = CodeEditor.lineAt(state, at);
            const element = state.layer.children[line];
            if (element) CodeEditor.revealBox(state, CodeEditor.boxAt(element, at - lineStart));
            CodeEditor.showTip(state, d, true);
            CodeEditor.announce(state, CodeEditor.announcement(state, d));
        }

        // The box of the character at a column of a line of the layer, in the page's coordinates: the end of the line
        // past its last character, the start of the line when it is empty.
        private static boxAt(element: Element, column: number): DOMRect {
            const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
            let last: Text | null = null;
            let at = column;
            for (let node = walker.nextNode() as Text | null; node; node = walker.nextNode() as Text | null) {
                const length = node.data.length;
                if (at < length) {
                    const range = document.createRange();
                    range.setStart(node, at);
                    range.setEnd(node, at + 1);
                    return range.getBoundingClientRect();
                }
                at -= length;
                if (length) last = node;
            }

            if (last) {
                const range = document.createRange();
                range.setStart(last, last.data.length - 1);
                range.setEnd(last, last.data.length);
                const box = range.getBoundingClientRect();
                return new DOMRect(box.right, box.top, 0, box.height);
            }
            const box = element.getBoundingClientRect();
            return new DOMRect(box.left, box.top, 0, box.height);
        }

        private static tipOf(state: CodeEditorState) {
            return state.root.querySelector<HTMLElement>('.bit-cde-dtp');
        }

        // Shows the tooltip of a diagnostic under its start (over it where there is no room below).
        private static showTip(state: CodeEditorState, d: CodeEditorDiagnostic, keyboard: boolean) {
            const tip = CodeEditor.tipOf(state);
            if (!tip) return;

            tip.textContent = `${CodeEditor.severityName(CodeEditor.wordsOf(state), d)}: ${CodeEditor.messageOf(d)}`;
            tip.setAttribute('data-severity', CodeEditor.SEVERITIES[d.severity]);
            tip.hidden = false;
            state.tip = d;
            state.tipKeyboard = keyboard;
            CodeEditor.placeTip(state);
            CodeEditor.syncClaim(state);
        }

        // Places the tooltip by its diagnostic, in the coordinates of the box of code; one scrolled out of view goes.
        private static placeTip(state: CodeEditorState) {
            const tip = CodeEditor.tipOf(state);
            const d = state.tip;
            const body = tip?.parentElement;
            if (!tip || !d || !body) return;

            const at = CodeEditor.toProj(state, d.start);
            const [line, lineStart] = CodeEditor.lineAt(state, at);
            const element = state.layer.children[line];
            if (!element) { CodeEditor.hideTip(state); return; }

            const box = CodeEditor.boxAt(element, at - lineStart);
            const area = state.ta.getBoundingClientRect();
            if (box.bottom <= area.top || box.top >= area.bottom || box.right < area.left || box.left > area.right) {
                CodeEditor.hideTip(state);
                return;
            }

            const frame = body.getBoundingClientRect();
            const gap = 2;
            const height = tip.offsetHeight;
            let top = box.bottom - frame.top - body.clientTop + gap;
            const above = box.top - frame.top - body.clientTop - gap - height;
            if (top + height > body.clientHeight && above >= 0) top = above;
            const left = Math.max(0, Math.min(box.left - frame.left - body.clientLeft, body.clientWidth - tip.offsetWidth));
            tip.style.top = `${top}px`;
            tip.style.left = `${left}px`;
        }

        private static hideTip(state: CodeEditorState) {
            const tip = CodeEditor.tipOf(state);
            if (tip) tip.hidden = true;
            state.tip = null;
            state.tipKeyboard = false;
            CodeEditor.syncClaim(state);
        }

        // The text area claims Escape while it closes something: the search panel, the tooltip of a diagnostic, or the
        // list of completions.
        private static syncClaim(state: CodeEditorState) {
            if (CodeEditor.panelOpen(state) || state.tip || state.cmp.open) state.ta.setAttribute('data-bit-esc', 'claim');
            else state.ta.removeAttribute('data-bit-esc');
        }

        // The diagnostic whose underline is under a point of the page, or null.
        private static hitTest(state: CodeEditorState, x: number, y: number) {
            const spans = Array.from(state.layer.querySelectorAll<HTMLElement>('.bit-cde-dgn'));
            for (const span of spans) {
                const boxes = Array.from(span.getClientRects());
                for (const box of boxes) {
                    if (x >= box.left && x <= box.right && y >= box.top && y <= box.bottom) {
                        return state.diagnostics[Number(span.getAttribute('data-dgn'))] ?? null;
                    }
                }
            }
            return null;
        }

        // The pointer over the text area shows the tooltip of the diagnostic under it, and hides the one it showed when it
        // moves off; on the tooltip itself, it stays, so its text can be read and selected.
        private static onHover(state: CodeEditorState, e: MouseEvent) {
            if (!state.diagnostics.length && !state.tip) return;

            const target = e.target as Element | null;
            const tip = CodeEditor.tipOf(state);
            if (tip && target && tip.contains(target)) return;

            const d = target === state.ta ? CodeEditor.hitTest(state, e.clientX, e.clientY) : null;
            if (d) {
                if (d !== state.tip) CodeEditor.showTip(state, d, false);
            } else if (state.tip && !state.tipKeyboard) {
                CodeEditor.hideTip(state);
            }
        }

        // Escape hides the tooltip wherever the focus is (WCAG 1.4.13); in the text area that is its keydown's, which
        // claims the press.
        private static onDocumentKeyDown(state: CodeEditorState, e: KeyboardEvent) {
            if (e.key !== 'Escape' || !state.tip || document.activeElement === state.ta || Utils.isComposingKey(e)) return;
            CodeEditor.hideTip(state);
        }

        // ---- Completions (BL-50 §11) ----
        //
        // A list of suggestions for the word at the caret: .NET's provider's, asked for after a pause in typing, a trigger
        // character or Ctrl+Space, or - with none - the language's keywords and the code's own words, made here with no
        // call to .NET. Typing on in the word filters the list, and an answer the typing has moved past is dropped. The
        // focus stays in the text area, whose aria-activedescendant names the active option.

        // The start of the word that ends at an offset: letters, digits and underscores, on its line.
        private static wordStartAt(text: string, offset: number) {
            let start = offset;
            while (start > 0 && text[start - 1] !== '\n' && CodeEditor.WORD_CHAR.test(text[start - 1])) start--;
            return start;
        }

        // Whether the caret, with no selection, is still in the word the list completes: after its start, with nothing
        // but word characters between.
        private static inCompletedWord(state: CodeEditorState) {
            const ta = state.ta;
            const caret = ta.selectionStart;
            const from = state.cmp.from;
            if (ta.selectionEnd !== caret || caret < from) return false;
            for (let k = from; k < caret; k++) if (!CodeEditor.WORD_CHAR.test(state.text[k])) return false;
            return true;
        }

        private static completionsOf(state: CodeEditorState) {
            return state.root.querySelector<HTMLElement>('.bit-cde-cmp');
        }

        // After a change typed into the text area: the open list follows the word, or closes once the change leaves it;
        // a letter typed opens one (after the pause, for a provider), and a trigger character asks the provider at once.
        private static afterInput(state: CodeEditorState, edit: CodeEditorEdit) {
            if (!state.completions || state.composing || !CodeEditor.editable(state)) return;

            const cmp = state.cmp;
            if (cmp.open || cmp.pending) {
                const typedOn = /^[\p{L}\p{N}_]*$/u.test(edit.inserted) && edit.start >= cmp.from;
                const emptied = cmp.trigger === 0 && state.ta.selectionStart === cmp.from;
                if (typedOn && !emptied && CodeEditor.inCompletedWord(state)) {
                    if (cmp.open) CodeEditor.showCompletions(state);
                    else if (cmp.timer) CodeEditor.scheduleRequest(state);
                    return;
                }
                CodeEditor.closeCompletions(state);
            }

            const ch = edit.inserted;
            if (ch.length !== 1 || edit.removed || state.ta.selectionStart !== state.ta.selectionEnd) return;

            if (state.provider && state.triggers.indexOf(ch) >= 0) {
                CodeEditor.requestCompletions(state, 1, ch);
                return;
            }
            if (!CodeEditor.WORD_CHAR.test(ch)) return;

            if (state.provider) {
                cmp.from = CodeEditor.wordStartAt(state.text, state.ta.selectionStart);
                cmp.trigger = 0;
                cmp.pending = true;
                CodeEditor.scheduleRequest(state);
            } else if (CodeEditor.offersWhileTyping(state)) {
                CodeEditor.openBuiltIn(state, 0);
            }
        }

        // The built-in words open as a word is typed in a language with keywords, outside its strings and comments.
        private static offersWhileTyping(state: CodeEditorState) {
            if (state.plain || !state.language.kw.size) return false;
            const caret = state.ta.selectionStart;
            const [line, lineStart] = CodeEditor.lineAt(state, caret);
            return !CodeEditor.inRanges(CodeEditor.textRanges(state, line), caret - 1 - lineStart);
        }

        // Waits the pause after the last letter typed before asking the provider.
        private static scheduleRequest(state: CodeEditorState) {
            const cmp = state.cmp;
            clearTimeout(cmp.timer);
            cmp.timer = setTimeout(() => {
                cmp.timer = 0;
                if (cmp.pending && CodeEditor.inCompletedWord(state)) CodeEditor.requestCompletions(state, 0, null);
            }, state.completionDelay) as unknown as number;
        }

        // Asks .NET's provider, after sending it every edit, so its text is the script's; only the answer to the latest
        // request is shown, and only while the caret is still in the word.
        private static requestCompletions(state: CodeEditorState, trigger: number, ch: string | null) {
            const cmp = state.cmp;
            clearTimeout(cmp.timer);
            cmp.timer = 0;

            const caret = state.ta.selectionStart;
            cmp.from = trigger === 1 ? caret : CodeEditor.wordStartAt(state.text, caret);
            cmp.trigger = trigger;
            cmp.pending = true;
            const id = ++cmp.request;

            CodeEditor.flush(state);
            // .NET's text is the document: the caret goes as its offset there.
            Utils.invokeDotNet<string | null>(state.dotnet, 'OnCompletions', state.epoch, state.batch, CodeEditor.toDoc(state, caret), trigger, ch).then(json => {
                if (id !== cmp.request || !cmp.pending) return;
                cmp.pending = false;
                let items: CodeEditorCompletionItem[] = [];
                try {
                    items = json ? JSON.parse(json) : [];
                } catch { /* an answer that is not JSON offers nothing */ }
                cmp.items = Array.isArray(items) ? items.filter(i => i && typeof i.label === 'string' && i.label) : [];
                if (CodeEditor.inCompletedWord(state)) CodeEditor.showCompletions(state);
                else CodeEditor.closeCompletions(state);
            }, () => {
                if (id === cmp.request) CodeEditor.closeCompletions(state);
            });
        }

        // Ctrl+Space: the provider is asked at once, or the built-in words are offered.
        private static invokeCompletions(state: CodeEditorState) {
            if (state.provider) CodeEditor.requestCompletions(state, 2, null);
            else CodeEditor.openBuiltIn(state, 2);
        }

        // The language's keywords, types and constants and the code's own words (but the one being typed), with no call
        // to .NET. A language that ignores case offers its keywords in the case of what is typed.
        private static openBuiltIn(state: CodeEditorState, trigger: number) {
            const cmp = state.cmp;
            const text = state.text;
            const caret = state.ta.selectionStart;
            const from = CodeEditor.wordStartAt(text, caret);
            const typed = text.slice(from, caret);
            const language = state.language;
            const upper = language.ic && /[A-Z]/.test(typed) && typed === typed.toUpperCase();

            const items = new Map<string, CodeEditorCompletionItem>();
            const add = (words: Set<string>, kind: string) => words.forEach(w => {
                const label = language.ic ? (upper ? w.toUpperCase() : w.toLowerCase()) : w;
                if (!items.has(label)) items.set(label, { label, kind });
            });
            add(language.kw, 'keyword');
            add(language.ty, 'type');
            add(language.co, 'constant');

            const re = /[\p{L}_][\p{L}\p{N}_]*/gu;
            const end = Math.min(text.length, CodeEditor.MAX_WORD_SCAN);
            re.lastIndex = 0;
            let m: RegExpExecArray | null;
            while ((m = re.exec(text)) !== null && m.index < end && items.size < CodeEditor.MAX_WORDS) {
                const word = m[0];
                // The word the caret is in is the one being typed, not one to offer.
                if (word.length < 2 || (m.index <= caret && m.index + word.length >= caret)) continue;
                if (!items.has(word)) items.set(word, { label: word, kind: 'text' });
            }

            cmp.items = Array.from(items.values()).sort((a, b) => a.label.localeCompare(b.label, undefined, { sensitivity: 'base' }));
            cmp.from = from;
            cmp.trigger = trigger;
            cmp.pending = false;
            CodeEditor.showCompletions(state);
        }

        // The suggestions the word typed so far matches: the ones starting with it, in its case first. Typing alone does
        // not offer the word itself.
        private static filterCompletions(items: CodeEditorCompletionItem[], word: string, trigger: number) {
            if (!word) return items.slice(0, CodeEditor.MAX_SHOWN);

            const lower = word.toLowerCase();
            const ranked: [number, number, CodeEditorCompletionItem][] = [];
            items.forEach((item, k) => {
                const label = item.label;
                if (trigger === 0 && label === word) return;
                const l = label.toLowerCase();
                const rank = label.startsWith(word) ? 0 : l.startsWith(lower) ? 1 : -1;
                if (rank >= 0) ranked.push([rank, k, item]);
            });
            ranked.sort((a, b) => a[0] - b[0] || a[1] - b[1]);
            return ranked.slice(0, CodeEditor.MAX_SHOWN).map(r => r[2]);
        }

        // Shows the suggestions the word typed so far matches, or closes the list when none does.
        private static showCompletions(state: CodeEditorState) {
            const cmp = state.cmp;
            const popup = CodeEditor.completionsOf(state);
            const list = popup?.querySelector<HTMLElement>('.bit-cde-cml');
            if (!popup || !list) { CodeEditor.closeCompletions(state); return; }

            const word = state.text.slice(cmp.from, state.ta.selectionStart);
            const shown = CodeEditor.filterCompletions(cmp.items, word, cmp.trigger);
            if (!shown.length) { CodeEditor.closeCompletions(state); return; }

            const previous = cmp.open ? cmp.shown[cmp.active] : null;
            cmp.shown = shown;
            cmp.active = previous ? Math.max(0, shown.indexOf(previous)) : 0;
            cmp.open = true;

            const lower = word.toLowerCase();
            list.innerHTML = shown.map((item, k) => {
                const kind = /^[a-z]+$/.test(item.kind || '') ? item.kind : 'text';
                const label = item.label;
                const name = word && label.toLowerCase().startsWith(lower)
                    ? `<b class="bit-cde-cmh">${CodeEditor.escape(label.slice(0, word.length))}</b>${CodeEditor.escape(label.slice(word.length))}`
                    : CodeEditor.escape(label);
                const detail = item.detail ? `<span class="bit-cde-cdt">${CodeEditor.escape(item.detail)}</span>` : '';
                return `<div role="option" id="${list.id}-${k}" class="bit-cde-cop" aria-selected="false" data-index="${k}">`
                    + `<span class="bit-cde-cki" data-kind="${kind}" aria-hidden="true"></span><span class="bit-cde-clb">${name}</span>${detail}</div>`;
            }).join('');

            popup.hidden = false;
            state.ta.setAttribute('aria-controls', list.id);
            CodeEditor.setActiveCompletion(state, cmp.active);
            CodeEditor.placeCompletions(state);
            CodeEditor.syncClaim(state);
        }

        // Makes a suggestion the active one: selected, named by the text area's aria-activedescendant, scrolled into the
        // list's view, and its documentation in the note under the list.
        private static setActiveCompletion(state: CodeEditorState, k: number) {
            const cmp = state.cmp;
            const popup = CodeEditor.completionsOf(state);
            const list = popup?.querySelector<HTMLElement>('.bit-cde-cml');
            const note = popup?.querySelector<HTMLElement>('.bit-cde-cdc');
            if (!list) return;

            cmp.active = k;
            const options = list.children;
            for (let i = 0; i < options.length; i++) {
                const option = options[i] as HTMLElement;
                option.setAttribute('aria-selected', String(i === k));
                option.removeAttribute('aria-describedby');
            }

            const option = options[k] as HTMLElement | undefined;
            if (!option) return;
            state.ta.setAttribute('aria-activedescendant', option.id);

            if (option.offsetTop < list.scrollTop) list.scrollTop = option.offsetTop;
            else if (option.offsetTop + option.offsetHeight > list.scrollTop + list.clientHeight) list.scrollTop = option.offsetTop + option.offsetHeight - list.clientHeight;

            const doc = cmp.shown[k]?.doc;
            if (note) {
                note.textContent = doc || '';
                note.hidden = !doc;
                if (doc) option.setAttribute('aria-describedby', note.id);
            }
        }

        // Places the list under the start of the word (over it where the window has no room below), in the coordinates of
        // its containing block, so no box of the editor clips it; one whose word scrolled out of view closes.
        private static placeCompletions(state: CodeEditorState) {
            const cmp = state.cmp;
            const popup = CodeEditor.completionsOf(state);
            if (!popup || !cmp.open) return;

            const [line, lineStart] = CodeEditor.lineAt(state, cmp.from);
            const element = state.layer.children[line];
            if (!element) { CodeEditor.closeCompletions(state); return; }

            const box = CodeEditor.boxAt(element, cmp.from - lineStart);
            const area = state.ta.getBoundingClientRect();
            if (box.bottom <= area.top || box.top >= area.bottom) { CodeEditor.closeCompletions(state); return; }

            popup.style.left = '0px';
            popup.style.top = '0px';
            const origin = popup.getBoundingClientRect();
            const width = popup.offsetWidth;
            const height = popup.offsetHeight;
            const gap = 2;

            let top = box.bottom + gap;
            if (top + height > window.innerHeight && box.top - gap - height >= 0) top = box.top - gap - height;
            const left = Math.max(0, Math.min(box.left, document.documentElement.clientWidth - width));
            popup.style.left = `${left - origin.left}px`;
            popup.style.top = `${top - origin.top}px`;
        }

        // Closes the list (and drops a request on its way), the text area no longer pointing at it.
        private static closeCompletions(state: CodeEditorState) {
            const cmp = state.cmp;
            clearTimeout(cmp.timer);
            cmp.timer = 0;
            const wasOpen = cmp.open;
            if (cmp.pending) cmp.request++;
            cmp.open = false;
            cmp.pending = false;
            cmp.items = [];
            cmp.shown = [];

            const popup = CodeEditor.completionsOf(state);
            if (popup && !popup.hidden) popup.hidden = true;
            state.ta.removeAttribute('aria-activedescendant');
            state.ta.removeAttribute('aria-controls');
            if (wasOpen) CodeEditor.syncClaim(state);
        }

        // Puts the active suggestion in place of the word typed so far, as one step of the history.
        private static acceptCompletion(state: CodeEditorState) {
            const cmp = state.cmp;
            const item = cmp.shown[cmp.active];
            if (!item) return;

            const insert = item.insert || item.label;
            const from = cmp.from;
            const caret = state.ta.selectionStart;
            CodeEditor.closeCompletions(state);
            CodeEditor.edit(state, from, caret, insert, from + insert.length);
        }

        // The keys of the open list: Up and Down (Page Up and Page Down by a page) move, Enter and Tab accept, Escape
        // closes it (claimed); and Ctrl+Space opens it.
        private static completionKey(state: CodeEditorState, e: KeyboardEvent) {
            const cmp = state.cmp;
            if (e.ctrlKey && !e.altKey && !e.metaKey && !e.shiftKey && (e.code === 'Space' || e.key === ' ')) {
                if (!state.completions || !CodeEditor.editable(state)) return false;
                e.preventDefault();
                CodeEditor.invokeCompletions(state);
                return true;
            }
            if (!cmp.open) return false;

            const plain = !e.ctrlKey && !e.metaKey && !e.altKey && !e.shiftKey;
            const n = cmp.shown.length;
            const move = (to: number) => {
                e.preventDefault();
                CodeEditor.setActiveCompletion(state, to);
                return true;
            };
            if (!plain) return false;
            switch (e.key) {
                case 'ArrowDown': return move((cmp.active + 1) % n);
                case 'ArrowUp': return move((cmp.active - 1 + n) % n);
                case 'PageDown': return move(Math.min(n - 1, cmp.active + CodeEditor.COMPLETION_PAGE));
                case 'PageUp': return move(Math.max(0, cmp.active - CodeEditor.COMPLETION_PAGE));
                case 'Enter':
                case 'Tab':
                    e.preventDefault();
                    CodeEditor.acceptCompletion(state);
                    return true;
                case 'Escape':
                    e.preventDefault();
                    CodeEditor.closeCompletions(state);
                    return true;
            }
            return false;
        }

        // Pressing the list keeps the focus (and the caret) in the text area.
        private static onCompletionMouseDown(state: CodeEditorState, e: MouseEvent) {
            const popup = CodeEditor.completionsOf(state);
            if (popup && e.target instanceof Node && popup.contains(e.target)) e.preventDefault();
        }

        // A suggestion clicked is accepted.
        private static onCompletionClick(state: CodeEditorState, e: MouseEvent) {
            const popup = CodeEditor.completionsOf(state);
            if (!popup || !state.cmp.open || !(e.target instanceof Element) || !popup.contains(e.target)) return;

            const option = e.target.closest<HTMLElement>('.bit-cde-cop');
            if (!option) return;
            CodeEditor.setActiveCompletion(state, Number(option.getAttribute('data-index')));
            CodeEditor.acceptCompletion(state);
        }

        // ---- Folding (BL-50 §9) ----
        //
        // A text area cannot hide a line, so a fold changes what it holds: the script keeps the document (state.doc) and
        // the text area a projection of it (state.text), each fold's range replaced by one placeholder character. Drawing,
        // the brackets, the indentation and the line commands work on the projection as before; the value, the history,
        // the edits sent to .NET, the search, the diagnostics and the completions' caret are the document's, mapped
        // through the folds. Folds never overlap: folding a range holding folds takes them into it.

        // The document: its own copy while something is folded, else the text area's text, which is the same.
        private static docText(state: CodeEditorState) {
            return state.folds.length ? state.doc : state.text;
        }

        // The document's offset of an offset of the projection: the end of a fold's range just after its placeholder.
        private static toDoc(state: CodeEditorState, p: number) {
            let delta = 0;
            for (const f of state.folds) {
                if (p <= f.start - delta) break;
                delta += f.end - f.start - 1;
            }
            return p + delta;
        }

        // The projection's offset of an offset of the document: the placeholder's for one inside a fold.
        private static toProj(state: CodeEditorState, d: number) {
            let delta = 0;
            for (const f of state.folds) {
                if (d <= f.start) break;
                if (d < f.end) return f.start - delta;
                delta += f.end - f.start - 1;
            }
            return d - delta;
        }

        private static insideFold(state: CodeEditorState, d: number) {
            return state.folds.some(f => f.start < d && d < f.end);
        }

        // The selection as offsets of the document.
        private static docSelection(state: CodeEditorState): [number, number] {
            return [CodeEditor.toDoc(state, state.ta.selectionStart), CodeEditor.toDoc(state, state.ta.selectionEnd)];
        }

        // Selects a range of the document, unfolding the folds its ends are in.
        private static setDocSelection(state: CodeEditorState, selection: [number, number]) {
            CodeEditor.unfoldRange(state, selection[0], selection[0]);
            CodeEditor.unfoldRange(state, selection[1], selection[1]);
            state.ta.setSelectionRange(CodeEditor.toProj(state, selection[0]), CodeEditor.toProj(state, selection[1]));
        }

        // The document's edit an edit of the projection is: a placeholder it removes takes its fold's range with it.
        private static docEditOf(state: CodeEditorState, start: number, removed: number, inserted: string): CodeEditorEdit {
            if (!state.folds.length) return { start, removed: state.text.slice(start, start + removed), inserted };

            const from = CodeEditor.toDoc(state, start);
            const to = removed ? CodeEditor.toDoc(state, start + removed) : from;
            return { start: from, removed: state.doc.slice(from, to), inserted };
        }

        // Applies an edit of the document to its copy and to the folds: the ones after it move, the ones it removes go.
        private static applyDocEdit(state: CodeEditorState, edit: CodeEditorEdit) {
            if (!state.folds.length) return;

            const end = edit.start + edit.removed.length;
            const delta = edit.inserted.length - edit.removed.length;
            const folds: CodeEditorFold[] = [];
            for (const f of state.folds) {
                if (f.start >= end) folds.push({ start: f.start + delta, end: f.end + delta });
                else if (f.end <= edit.start) folds.push(f);
            }
            state.folds = folds;
            state.doc = folds.length ? state.doc.slice(0, edit.start) + edit.inserted + state.doc.slice(end) : '';
        }

        // The line and column of each fold's placeholder in the projection, in the order of the folds.
        private static foldLines(state: CodeEditorState): [number, number][] {
            const result: [number, number][] = [];
            const lines = state.lines;
            let line = 0;
            let lineStart = 0;
            let delta = 0;
            for (const f of state.folds) {
                const p = f.start - delta;
                while (line < lines.length - 1 && p > lineStart + lines[line].length) {
                    lineStart += lines[line].length + 1;
                    line++;
                }
                result.push([line, p - lineStart]);
                delta += f.end - f.start - 1;
            }
            return result;
        }

        private static placeholderColumns(state: CodeEditorState) {
            const map = new Map<number, number[]>();
            for (const [line, column] of CodeEditor.foldLines(state)) map.set(line, [...(map.get(line) || []), column]);
            return map;
        }

        // The folds whose placeholders are in a range of the projection.
        private static foldsIn(state: CodeEditorState, start: number, end: number) {
            const result: CodeEditorFold[] = [];
            let delta = 0;
            for (const f of state.folds) {
                const p = f.start - delta;
                if (p >= end) break;
                if (p >= start) result.push(f);
                delta += f.end - f.start - 1;
            }
            return result;
        }

        private static selectionFolds(state: CodeEditorState) {
            return state.folds.length ? CodeEditor.foldsIn(state, state.ta.selectionStart, state.ta.selectionEnd) : [];
        }

        private static foldAtPlaceholder(state: CodeEditorState, p: number) {
            return p < 0 ? null : CodeEditor.foldsIn(state, p, p + 1)[0] ?? null;
        }

        // Ranges of the document (start and end, then stride - 2 more numbers) as ranges of the projection; one an end of
        // which is inside a fold is hidden, as -1.
        private static projectRanges(state: CodeEditorState, ranges: number[], stride: number) {
            const result = ranges.slice();
            for (let k = 0; k < ranges.length; k += stride) {
                if (CodeEditor.insideFold(state, ranges[k]) || CodeEditor.insideFold(state, ranges[k + 1])) {
                    result[k] = result[k + 1] = -1;
                } else {
                    result[k] = CodeEditor.toProj(state, ranges[k]);
                    result[k + 1] = CodeEditor.toProj(state, ranges[k + 1]);
                }
            }
            return result;
        }

        // The line of the document (from 1) an offset of the document is on.
        private static docLine(state: CodeEditorState, offset: number) {
            if (!state.folds.length) return CodeEditor.lineAt(state, offset)[0] + 1;

            const doc = state.doc;
            const count = (from: number, to: number) => {
                let n = 0;
                for (let k = from; k < to; k++) if (doc.charCodeAt(k) === 10) n++;
                return n;
            };
            let line = CodeEditor.lineAt(state, CodeEditor.toProj(state, offset))[0] + 1;
            for (const f of state.folds) {
                if (f.start >= offset) break;
                line += count(f.start, Math.min(f.end, offset));
            }
            return line;
        }

        // An edit of a range of the document the editor makes (a replace of the search): the folds it reaches into are
        // unfolded, and the caret goes to an offset of the document inside the new text.
        private static editDoc(state: CodeEditorState, start: number, end: number, text: string, caret: number) {
            CodeEditor.unfoldRange(state, start, end);
            const from = CodeEditor.toProj(state, start);
            const to = CodeEditor.toProj(state, end);
            const at = from + (caret - start);
            CodeEditor.edit(state, from, to, text, at, at);
        }

        // Folds a range of the projection (its start and end), taking the folds inside it into it.
        private static fold(state: CodeEditorState, start: number, end: number, announce: boolean) {
            if (end <= start) return;

            const from = CodeEditor.toDoc(state, start);
            const to = CodeEditor.toDoc(state, end);
            const selection = CodeEditor.docSelection(state);
            if (!state.folds.length) state.doc = state.text;

            const folds = state.folds.filter(f => !(f.start >= from && f.end <= to));
            let at = 0;
            while (at < folds.length && folds[at].start < from) at++;
            folds.splice(at, 0, { start: from, end: to });
            state.folds = folds;

            CodeEditor.viewReplace(state, start, end - start, CodeEditor.PLACEHOLDER, selection);
            if (!state.foldingAll) CodeEditor.findCandidates(state);
            if (announce) CodeEditor.announceFold(state, 'data-folded', from, to);
        }

        // Unfolds a fold: its range takes the placeholder's place again.
        private static unfold(state: CodeEditorState, fold: CodeEditorFold, announce: boolean) {
            const index = state.folds.indexOf(fold);
            if (index < 0) return;

            const selection = CodeEditor.docSelection(state);
            const at = CodeEditor.toProj(state, fold.start);
            const body = state.doc.slice(fold.start, fold.end);
            if (announce) CodeEditor.announceFold(state, 'data-unfolded', fold.start, fold.end);

            state.folds.splice(index, 1);
            if (!state.folds.length) state.doc = '';
            CodeEditor.viewReplace(state, at, 1, body, selection);
            CodeEditor.scheduleCandidates(state);
        }

        // Unfolds the folds a range of the document reaches into (or, empty, the fold it is inside).
        private static unfoldRange(state: CodeEditorState, start: number, end: number) {
            if (!state.folds.length) return;
            const reached = state.folds.filter(f => end > start ? f.start < end && f.end > start : f.start < start && start < f.end);
            reached.forEach(f => CodeEditor.unfold(state, f, false));
        }

        private static unfoldEverything(state: CodeEditorState) {
            if (!state.folds.length) return;
            const selection = CodeEditor.docSelection(state);
            const doc = state.doc;
            state.folds = [];
            state.doc = '';
            CodeEditor.viewReplace(state, 0, state.text.length, doc, selection);
            CodeEditor.findCandidates(state);
        }

        // Says which lines of the document a fold or an unfold took in the editor's live region.
        private static announceFold(state: CodeEditorState, words: string, start: number, end: number) {
            const live = state.root.querySelector<HTMLElement>('.bit-cde-ann');
            const format = live?.getAttribute(words);
            if (!format) return;
            const first = CodeEditor.docLine(state, start);
            const last = CodeEditor.docLine(state, end);
            CodeEditor.announce(state, format.replace('{0}', String(first)).replace('{1}', String(last)));
        }

        // Ctrl+Shift+[: folds the innermost range the caret's line is in.
        private static foldAtCaret(state: CodeEditorState) {
            CodeEditor.findCandidates(state);
            const [line, lineStart] = CodeEditor.lineAt(state, state.ta.selectionStart);
            let best = -1;
            state.candidates.forEach((range, k) => {
                if (k <= line && range[1] >= lineStart && k > best) best = k;
            });
            const range = state.candidates.get(best);
            if (range) CodeEditor.fold(state, range[0], range[1], true);
        }

        // Ctrl+Shift+]: unfolds the folds on the caret's line.
        private static unfoldAtCaret(state: CodeEditorState) {
            const line = CodeEditor.lineAt(state, state.ta.selectionStart)[0];
            const lines = CodeEditor.foldLines(state);
            const folds = state.folds.filter((_, k) => lines[k][0] === line);
            folds.forEach(f => CodeEditor.unfold(state, f, true));
        }

        // Folds every outermost range (FoldAllAsync), the last first, so the ranges before it stay where they are; the
        // ranges that can be folded and the gutter's markers are found once, after the last fold.
        public static foldAll(root: HTMLElement) {
            const state = CodeEditor.state(root);
            if (!state || !state.folding) return;

            const ranges = Array.from(CodeEditor.findCandidates(state).values()).sort((a, b) => a[0] - b[0]);
            const outer: [number, number][] = [];
            for (const range of ranges) {
                if (!outer.length || range[0] >= outer[outer.length - 1][1]) outer.push(range);
            }
            if (!outer.length) return;

            state.foldingAll = true;
            try {
                for (let k = outer.length - 1; k >= 0; k--) CodeEditor.fold(state, outer[k][0], outer[k][1], false);
            } finally {
                state.foldingAll = false;
            }
            CodeEditor.findCandidates(state);
        }

        public static unfoldAll(root: HTMLElement) {
            const state = CodeEditor.state(root);
            if (state) CodeEditor.unfoldEverything(state);
        }

        // Finds the ranges that can be folded again a moment after typing stops.
        private static scheduleCandidates(state: CodeEditorState) {
            if (!state.folding) return;
            clearTimeout(state.candidateTimer);
            state.candidateTimer = setTimeout(() => CodeEditor.findCandidates(state), CodeEditor.FOLD_DELAY_MS) as unknown as number;
        }

        // The ranges of the projection that can be folded, by the line each starts on: between a bracket and its partner on
        // a later line; the lines indented under one (YAML, the markup languages, a language with no brackets); the
        // sections under a Markdown heading (in a file of up to MAX_FOLD_LINES lines); and the app's own ranges, in a file of
        // any size. A line's range is the first one found for it, which a marker folds; the widest one found for each line
        // is returned, which Fold All folds.
        private static findCandidates(state: CodeEditorState) {
            clearTimeout(state.candidateTimer);
            state.candidateTimer = 0;

            const map = new Map<number, [number, number]>();
            const widest = new Map<number, [number, number]>();
            const lines = state.lines;
            if (state.folding) {
                const add = (k: number, start: number, end: number) => {
                    if (end <= start) return;
                    if (!map.has(k)) map.set(k, [start, end]);
                    const wide = widest.get(k);
                    if (!wide || end - start > wide[1] - wide[0]) widest.set(k, [start, end]);
                };

                if (lines.length <= CodeEditor.MAX_FOLD_LINES) {
                    const starts: number[] = [];
                    let offset = 0;
                    for (const l of lines) { starts.push(offset); offset += l.length + 1; }
                    const lineEnd = (k: number) => starts[k] + lines[k].length;

                    const language = state.language;
                    if (language.name === 'markdown') CodeEditor.headingRanges(lines, lineEnd, add);
                    else if (language.colonIndent || language.mode === 'markup' || !language.br) CodeEditor.indentRanges(state, lines, lineEnd, add);
                    else CodeEditor.bracketRanges(state, lines, starts, add);
                }

                // The app's ranges are lines of the document.
                if (state.foldRanges.length) {
                    const doc = CodeEditor.docText(state);
                    const docStarts = [0];
                    for (let k = 0; k < doc.length; k++) if (doc.charCodeAt(k) === 10) docStarts.push(k + 1);
                    const docLineEnd = (n: number) => {
                        const k = Math.min(Math.max(n, 1), docStarts.length) - 1;
                        return k + 1 < docStarts.length ? docStarts[k + 1] - 1 : doc.length;
                    };
                    for (let k = 0; k + 1 < state.foldRanges.length; k += 2) {
                        const from = docLineEnd(state.foldRanges[k]);
                        const to = docLineEnd(state.foldRanges[k + 1]);
                        if (to <= from || CodeEditor.insideFold(state, from) || CodeEditor.insideFold(state, to)) continue;
                        const start = CodeEditor.toProj(state, from);
                        add(CodeEditor.lineAt(state, start)[0], start, CodeEditor.toProj(state, to));
                    }
                }
            }

            state.candidates = map;
            CodeEditor.markFolds(state);
            return widest;
        }

        // From after a bracket to before its partner on a later line, skipping strings and comments; the first to close
        // of the ones a line opens.
        private static bracketRanges(state: CodeEditorState, lines: string[], starts: number[], add: (k: number, s: number, e: number) => void) {
            const brackets = state.language.br;
            const stack: [number, number, string][] = [];
            for (let k = 0; k < lines.length; k++) {
                const text = lines[k];
                const ranges = CodeEditor.textRanges(state, k);
                for (let c = 0; c < text.length; c++) {
                    const index = brackets.indexOf(text[c]);
                    if (index < 0 || CodeEditor.inRanges(ranges, c)) continue;
                    if (index % 2 === 0) {
                        stack.push([k, c, text[c]]);
                    } else if (stack.length && stack[stack.length - 1][2] === brackets[index - 1]) {
                        const [line, column] = stack.pop()!;
                        if (line < k) add(line, starts[line] + column + 1, starts[k] + c);
                    }
                }
            }
        }

        // From the end of a line to the end of the last line indented deeper under it.
        private static indentRanges(state: CodeEditorState, lines: string[], lineEnd: (k: number) => number, add: (k: number, s: number, e: number) => void) {
            const width = CodeEditor.tabWidth(state);
            const indentOf = (text: string) => {
                let n = 0;
                for (const ch of text) {
                    if (ch === ' ') n++;
                    else if (ch === '\t') n += width - (n % width);
                    else break;
                }
                return n;
            };

            const stack: [number, number][] = [];
            let last = -1;
            const close = (indent: number) => {
                while (stack.length && indent <= stack[stack.length - 1][1]) {
                    const [line] = stack.pop()!;
                    if (last > line) add(line, lineEnd(line), lineEnd(last));
                }
            };
            for (let k = 0; k < lines.length; k++) {
                if (!lines[k].trim()) continue;
                const indent = indentOf(lines[k]);
                close(indent);
                stack.push([k, indent]);
                last = k;
            }
            close(-1);
        }

        // From the end of a Markdown heading to the end of the last line before the next heading of its level or above,
        // outside fenced code. A fence closes on a line of the opening one's character, at least as long, and nothing else;
        // a shorter one, or one of the other character, is a line of the code.
        private static headingRanges(lines: string[], lineEnd: (k: number) => number, add: (k: number, s: number, e: number) => void) {
            const stack: [number, number][] = [];
            let last = -1;
            // The opening fence of the code the line is in, or none.
            let fence = '';
            const close = (level: number) => {
                while (stack.length && level <= stack[stack.length - 1][1]) {
                    const [line] = stack.pop()!;
                    if (last > line) add(line, lineEnd(line), lineEnd(last));
                }
            };
            for (let k = 0; k < lines.length; k++) {
                const text = lines[k];
                const marker = /^\s*(`{3,}|~{3,})(.*)$/.exec(text);
                let heading: RegExpExecArray | null = null;
                if (fence) {
                    if (marker && marker[1][0] === fence[0] && marker[1].length >= fence.length && !marker[2].trim()) fence = '';
                } else if (marker && !(marker[1][0] === '`' && marker[2].includes('`'))) {
                    // A backtick fence's info string holds no backtick.
                    fence = marker[1];
                } else {
                    heading = /^(#{1,6})\s/.exec(text);
                }
                if (heading) {
                    close(heading[1].length);
                    stack.push([k, heading[1].length]);
                }
                if (text.trim()) last = k;
            }
            close(0);
        }

        // Marks the line numbers of the ranges that can be folded (shown under the pointer) and of the folds.
        private static markFolds(state: CodeEditorState) {
            const gutter = state.gutter;
            if (!gutter) return;
            if (!state.foldMarks && !state.candidates.size && !state.folds.length) return;

            Array.from(gutter.querySelectorAll('[data-fold]')).forEach(el => el.removeAttribute('data-fold'));
            let marks = 0;
            if (state.folding) {
                state.candidates.forEach((_, k) => { gutter.children[k]?.setAttribute('data-fold', 'open'); marks++; });
                for (const [line] of CodeEditor.foldLines(state)) { gutter.children[line]?.setAttribute('data-fold', 'closed'); marks++; }
            }
            state.foldMarks = marks;
        }

        private static gutterMarkOf(state: CodeEditorState, target: EventTarget | null) {
            const gutter = state.gutter;
            if (!gutter || !(target instanceof Element) || !gutter.contains(target)) return null;
            return target.closest<HTMLElement>('.bit-cde-lno[data-fold]');
        }

        // Pressing a marker keeps the focus where it is.
        private static onGutterMouseDown(state: CodeEditorState, e: MouseEvent) {
            if (CodeEditor.gutterMarkOf(state, e.target)) e.preventDefault();
        }

        // A marker clicked folds its line's range, or unfolds its line's folds - in a read-only editor too, but not in a
        // disabled one.
        private static onGutterClick(state: CodeEditorState, e: MouseEvent) {
            const mark = CodeEditor.gutterMarkOf(state, e.target);
            if (!mark || !state.gutter || state.ta.disabled) return;

            const line = Array.prototype.indexOf.call(state.gutter.children, mark) as number;
            if (mark.getAttribute('data-fold') === 'closed') {
                const lines = CodeEditor.foldLines(state);
                state.folds.filter((_, k) => lines[k][0] === line).forEach(f => CodeEditor.unfold(state, f, true));
            } else {
                const range = state.candidates.get(line);
                if (range) CodeEditor.fold(state, range[0], range[1], true);
            }
        }

        // A click on a placeholder unfolds its fold.
        private static onPlaceholderClick(state: CodeEditorState, e: MouseEvent) {
            if (!state.folds.length) return;

            const hit = Array.from(state.layer.querySelectorAll<HTMLElement>('.bit-cde-fph')).some(span =>
                Array.from(span.getClientRects()).some(box => e.clientX >= box.left && e.clientX <= box.right && e.clientY >= box.top && e.clientY <= box.bottom));
            if (!hit) return;

            const caret = state.ta.selectionStart;
            const fold = CodeEditor.foldAtPlaceholder(state, caret) ?? CodeEditor.foldAtPlaceholder(state, caret - 1);
            if (fold) CodeEditor.unfold(state, fold, true);
        }

        // A copy or a cut of a selection across a fold carries the document's text; a cut takes the folded text away too.
        private static onCopy(state: CodeEditorState, e: ClipboardEvent, cut: boolean) {
            if (!CodeEditor.selectionFolds(state).length || !e.clipboardData) return;

            e.preventDefault();
            const [from, to] = CodeEditor.docSelection(state);
            e.clipboardData.setData('text/plain', state.doc.slice(from, to));
            if (cut && CodeEditor.editable(state)) {
                const start = state.ta.selectionStart;
                CodeEditor.edit(state, start, state.ta.selectionEnd, '', start, start, true);
            }
        }

        // While something is folded, the text area's entry of a form's data (a native submission, a new FormData) is the
        // document rather than the projection with its placeholders. A disabled text area, or one with no name, has no
        // entry, and the entries keep their order.
        private static onFormData(state: CodeEditorState, e: FormDataEvent) {
            const ta = state.ta;
            if (!state.folds.length || !ta.name || ta.disabled || !ta.form || e.target !== ta.form) return;

            const entries: [string, FormDataEntryValue][] = [];
            e.formData.forEach((value, name) => { entries.push([name, value]); });
            const at = entries.findIndex(([name, value]) => name === ta.name && typeof value === 'string' && value.replace(/\r\n?/g, '\n') === state.text);
            if (at < 0) return;

            entries[at] = [ta.name, state.doc];
            new Set(entries.map(([name]) => name)).forEach(name => e.formData.delete(name));
            entries.forEach(([name, value]) => e.formData.append(name, value));
        }

        private static kindOf(edit: CodeEditorEdit) {
            if (edit.inserted && !edit.removed) return 'insert';
            if (edit.removed && !edit.inserted) return 'delete';
            return 'other';
        }

        // Adds an edit to the history: typing goes on in the open step while it is the same kind of edit, right after the
        // last one, within the pause, and short of a word boundary.
        private static record(state: CodeEditorState, edit: CodeEditorEdit, before: [number, number], after: [number, number]) {
            const kind = state.composing ? 'compose' : CodeEditor.kindOf(edit);
            const now = Date.now();
            const top = state.undo[state.undo.length - 1];
            const last = top?.edits[top.edits.length - 1];

            const follows = !!last && (
                kind === 'compose' ||
                (kind === 'insert' && edit.start === last.start + last.inserted.length) ||
                (kind === 'delete' && (edit.start + edit.removed.length === last.start || edit.start === last.start)));

            if (top && !top.closed && top.kind === kind && kind !== 'other' && now - top.at < CodeEditor.TYPING_PAUSE_MS && follows) {
                top.edits.push(edit);
                top.after = after;
                top.at = now;
            } else {
                state.undo.push({ edits: [edit], before, after, kind, at: now, closed: kind === 'other' });
                if (state.undo.length > CodeEditor.MAX_STEPS) state.undo.shift();
            }
            state.redo = [];

            if (kind === 'insert' && CodeEditor.WORD_BOUNDARY.test(edit.inserted.slice(-1))) CodeEditor.closeStep(state);
        }

        private static closeStep(state: CodeEditorState) {
            const top = state.undo[state.undo.length - 1];
            if (top) top.closed = true;
        }

        private static undoStep(state: CodeEditorState) {
            if (state.ta.readOnly || state.ta.disabled) return;
            const step = state.undo.pop();
            if (!step) return;

            // The history is the document's: a step reaching into a fold unfolds it.
            for (let k = step.edits.length - 1; k >= 0; k--) {
                const e = step.edits[k];
                CodeEditor.replaceDoc(state, e.start, e.inserted.length, e.removed, true);
            }
            step.closed = true;
            state.redo.push(step);
            CodeEditor.setDocSelection(state, step.before);
            CodeEditor.onCaret(state);
            CodeEditor.flush(state);
        }

        private static redoStep(state: CodeEditorState) {
            if (state.ta.readOnly || state.ta.disabled) return;
            const step = state.redo.pop();
            if (!step) return;

            for (const e of step.edits) CodeEditor.replaceDoc(state, e.start, e.removed.length, e.inserted, true);
            state.undo.push(step);
            CodeEditor.setDocSelection(state, step.after);
            CodeEditor.onCaret(state);
            CodeEditor.flush(state);
        }

        private static queue(state: CodeEditorState, start: number, removed: number, inserted: string) {
            state.ranges.push(start, removed);
            state.texts.push(inserted);
            clearTimeout(state.timer);
            state.timer = setTimeout(() => CodeEditor.flush(state), CodeEditor.DEBOUNCE_MS) as unknown as number;
        }

        // Sends the edits not sent yet, or the whole text as a stream when they insert more than a message should carry.
        private static flush(state: CodeEditorState) {
            clearTimeout(state.timer);
            if (!state.texts.length) return;

            const ranges = state.ranges;
            const texts = state.texts;
            state.ranges = [];
            state.texts = [];

            const canUndo = state.undo.length > 0;
            const canRedo = state.redo.length > 0;
            const size = texts.reduce((sum, t) => sum + t.length, 0);

            // Numbered, and kept until .NET says (with the diagnostics it sends) that it holds the text after it.
            const batch = ++state.batch;
            const edits: number[] = [];
            for (let k = 0; k < texts.length; k++) edits.push(ranges[2 * k], ranges[2 * k + 1], texts[k].length);
            state.log.push({ batch, edits });
            if (state.log.length > CodeEditor.MAX_BATCHES) state.log.shift();

            // .NET holds the document, never the projection.
            const doc = CodeEditor.docText(state);
            if (size > CodeEditor.MAX_EDIT_CHARS) {
                const stream = (window as any).DotNet.createJSStreamReference(new TextEncoder().encode(doc));
                Utils.notifyDotNet(state.dotnet, 'OnText', state.epoch, batch, stream, canUndo, canRedo);
            } else {
                Utils.notifyDotNet(state.dotnet, 'OnEdits', state.epoch, batch, ranges, texts, doc.length, canUndo, canRedo);
            }
        }
    }
}

// bit-lazy: teardown CodeEditor.dispose
