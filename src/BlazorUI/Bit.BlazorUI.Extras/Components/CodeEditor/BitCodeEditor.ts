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
        // The selection as the edit under way began: read in beforeinput, ahead of the change.
        before: [number, number] | null;
        composing: boolean;
        // The edits not sent to .NET yet: start and removed length in pairs, and the inserted texts.
        ranges: number[];
        texts: string[];
        timer: number;
        // Which value of .NET's the edits build on: a value .NET sets moves it, and .NET drops a batch built on another.
        epoch: number;
        current: number;
        listeners: [EventTarget, string, EventListener][];
        resize: ResizeObserver | null;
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
                composing: false,
                ranges: [],
                texts: [],
                timer: 0,
                epoch: options.epoch ?? 0,
                current: -1,
                listeners: [],
                resize: null
            };
            (root as any)._bitCde = state;

            const on = (target: EventTarget, type: string, handler: EventListener) => {
                target.addEventListener(type, handler);
                state.listeners.push([target, type, handler]);
            };

            on(ta, 'beforeinput', e => CodeEditor.onBeforeInput(state, e as InputEvent));
            on(ta, 'input', () => CodeEditor.onInput(state));
            on(ta, 'keydown', e => CodeEditor.onKeyDown(state, e as KeyboardEvent));
            on(ta, 'scroll', () => CodeEditor.onScroll(state));
            on(ta, 'compositionstart', () => { state.composing = true; });
            on(ta, 'compositionend', () => { state.composing = false; CodeEditor.closeStep(state); });
            on(ta, 'blur', () => { CodeEditor.closeStep(state); CodeEditor.flush(state); });
            on(document, 'selectionchange', () => { if (document.activeElement === ta) CodeEditor.markCurrent(state); });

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
            CodeEditor.load(state, state.text);
        }

        // A value .NET sets: one step of the history (none while there is no history yet, where it is where the history
        // starts), keeping the caret where it can. The edits not sent yet are dropped - .NET's value is the text now.
        public static setValue(root: HTMLElement, value: string | null, epoch: number) {
            const state = CodeEditor.state(root);
            if (!state) return;

            state.epoch = epoch;
            state.ranges = [];
            state.texts = [];
            clearTimeout(state.timer);

            const text = (value ?? '').replace(/\r\n?/g, '\n');
            if (text === state.text) return;

            const edit = CodeEditor.diff(state.text, text);
            const before: [number, number] = [state.ta.selectionStart, state.ta.selectionEnd];
            CodeEditor.replace(state, edit.start, edit.removed.length, edit.inserted, false);

            if (state.undo.length || state.redo.length) {
                state.undo.push({ edits: [edit], before, after: [state.ta.selectionStart, state.ta.selectionEnd], kind: 'set', at: Date.now(), closed: true });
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
            return new TextEncoder().encode(state ? state.text : '');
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

            state.listeners.forEach(([target, type, handler]) => target.removeEventListener(type, handler));
            state.resize?.disconnect();
            clearTimeout(state.timer);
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

            CodeEditor.paint(state, 0, state.lines.length);
            state.current = -1;
            CodeEditor.measure(state);
            CodeEditor.onScroll(state);
            CodeEditor.markCurrent(state);
        }

        private static lineElement() {
            const div = document.createElement('div');
            div.className = 'bit-cde-ln';
            return div;
        }

        // Keeps one number per line in the gutter.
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
            state.root.style.setProperty('--bit-cde-dig', String(String(count).length));
        }

        // Tokenizes and draws lines from first on: every line up to minEnd, and after it for as long as a line ends in
        // another state than it did before, since the lines after it start from that state.
        private static paint(state: CodeEditorState, first: number, minEnd: number) {
            const lines = state.lines;
            const children = state.layer.children;
            const kinds = CodeEditorTokenizer.KINDS;

            for (let k = first; k < lines.length; k++) {
                const start = k === 0 ? '' : (state.ends[k - 1] ?? '');
                const out: number[] = [];
                const end = state.plain ? '' : CodeEditorTokenizer.line(state.language, lines[k], start, out);

                const line = lines[k];
                let html = '';
                let at = 0;
                for (let t = 0; t < out.length; t += 3) {
                    if (out[t] > at) html += CodeEditor.escape(line.slice(at, out[t]));
                    html += `<span class="bit-cde-${kinds[out[t + 2]]}">${CodeEditor.escape(line.slice(out[t], out[t + 1]))}</span>`;
                    at = out[t + 1];
                }
                if (at < line.length) html += CodeEditor.escape(line.slice(at));
                (children[k] as HTMLElement).innerHTML = html;

                const previous = state.ends[k];
                state.ends[k] = end;
                if (k >= minEnd - 1 && previous === end) break;
            }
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
        private static apply(state: CodeEditorState, start: number, removed: number, inserted: string) {
            const [first, firstStart] = CodeEditor.lineAt(state, start);
            const [last, lastStart] = CodeEditor.lineAt(state, start + removed);

            const before = state.lines[first].slice(0, start - firstStart);
            const after = state.lines[last].slice(start + removed - lastStart);
            const lines = (before + inserted + after).split('\n');

            state.lines.splice(first, last - first + 1, ...lines);
            state.ends.splice(first, last - first + 1, ...new Array(lines.length).fill(null));

            const children = state.layer.children;
            for (let k = last; k >= first; k--) children[k].remove();
            const fragment = document.createDocumentFragment();
            for (let k = 0; k < lines.length; k++) fragment.appendChild(CodeEditor.lineElement());
            state.layer.insertBefore(fragment, children[first] ?? null);

            if (state.gutter && lines.length !== last - first + 1) CodeEditor.numberLines(state);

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
            CodeEditor.markCurrent(state);
        }

        // Writes an edit into the textarea itself (undo, redo, a value from .NET) and applies it.
        private static replace(state: CodeEditorState, start: number, removed: number, inserted: string, report: boolean) {
            state.ta.setRangeText(inserted, start, start + removed, 'preserve');
            state.text = state.text.slice(0, start) + inserted + state.text.slice(start + removed);
            CodeEditor.apply(state, start, removed, inserted);
            if (report) CodeEditor.queue(state, start, removed, inserted);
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

            state.before = [state.ta.selectionStart, state.ta.selectionEnd];
        }

        private static onInput(state: CodeEditorState) {
            const ta = state.ta;
            const text = ta.value;
            if (text === state.text) return;

            const edit = CodeEditor.diff(state.text, text);
            const before = state.before ?? [edit.start, edit.start + edit.removed.length];
            state.before = null;

            state.text = text;
            CodeEditor.apply(state, edit.start, edit.removed.length, edit.inserted);
            CodeEditor.record(state, edit, before, [ta.selectionStart, ta.selectionEnd]);
            CodeEditor.queue(state, edit.start, edit.removed.length, edit.inserted);
        }

        private static onKeyDown(state: CodeEditorState, e: KeyboardEvent) {
            if (Utils.isComposingKey(e)) return;

            // AltGr reaches the page as Ctrl+Alt: never read as a shortcut.
            const mod = (e.ctrlKey || e.metaKey) && !e.altKey;
            if (!mod) return;

            const key = e.key.toLowerCase();
            if (key === 'z' && !e.shiftKey) {
                e.preventDefault();
                CodeEditor.undoStep(state);
            } else if (key === 'y' || (key === 'z' && e.shiftKey)) {
                e.preventDefault();
                CodeEditor.redoStep(state);
            }
        }

        private static onScroll(state: CodeEditorState) {
            const ta = state.ta;
            state.layer.style.transform = `translate(${-ta.scrollLeft}px, ${-ta.scrollTop}px)`;
            if (state.gutter) state.gutter.style.transform = `translateY(${-ta.scrollTop}px)`;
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

            for (let k = step.edits.length - 1; k >= 0; k--) {
                const e = step.edits[k];
                CodeEditor.replace(state, e.start, e.inserted.length, e.removed, true);
            }
            step.closed = true;
            state.redo.push(step);
            state.ta.setSelectionRange(step.before[0], step.before[1]);
            CodeEditor.flush(state);
        }

        private static redoStep(state: CodeEditorState) {
            if (state.ta.readOnly || state.ta.disabled) return;
            const step = state.redo.pop();
            if (!step) return;

            for (const e of step.edits) CodeEditor.replace(state, e.start, e.removed.length, e.inserted, true);
            state.undo.push(step);
            state.ta.setSelectionRange(step.after[0], step.after[1]);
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

            if (size > CodeEditor.MAX_EDIT_CHARS) {
                const stream = (window as any).DotNet.createJSStreamReference(new TextEncoder().encode(state.text));
                Utils.notifyDotNet(state.dotnet, 'OnText', state.epoch, stream, canUndo, canRedo);
            } else {
                Utils.notifyDotNet(state.dotnet, 'OnEdits', state.epoch, ranges, texts, state.text.length, canUndo, canRedo);
            }
        }
    }
}

// bit-lazy: teardown CodeEditor.dispose
