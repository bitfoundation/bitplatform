// The reports a change of the text sends to .NET (BitMarkdownEditor.ts, notifyChange), run by BitMarkdownEditorScriptTests
// against the lazy ES module the Editors build compiles, with a textarea that is no more than its value and its events.
// The .NET side is played by the few lines of BitMarkdownEditor._OnChange and _OnChangeEdit.

import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const modules = process.env.BIT_MDE_MODULES
    ? pathToFileURL(path.resolve(process.env.BIT_MDE_MODULES) + path.sep)
    : new URL('../../../../../../Bit.BlazorUI.Extras.Editors/wwwroot/scripts/modules/', import.meta.url);

globalThis.window = globalThis;
globalThis.document = Object.assign(new EventTarget(), { activeElement: null });
const calls = [];
globalThis.BitBlazorUI = { Utils: { notifyDotNet: (_, method, ...args) => { calls.push([method, ...args]); return Promise.resolve(); } } };
await import(new URL('BitMarkdownEditor.js', modules).href);
const { MarkdownEditor } = globalThis.BitBlazorUI;

const config = { reportSelection: false, changeDebounceMs: 0, maxLength: 0, autoSaveKey: null, autoHeight: false, syncScroll: false };

function open(text) {
    const area = Object.assign(new EventTarget(), {
        value: '', selectionStart: 0, selectionEnd: 0, focus() { }, setSelectionRange(s, e) { this.selectionStart = s; this.selectionEnd = e; }
    });
    MarkdownEditor.init('e', area, null, {}, text, config);
    calls.length = 0;
    let reported = null;
    return {
        area,
        /** Changes the text as typing does, and returns the report it made and the text .NET puts together from it. */
        change(value) {
            area.value = value;
            area.dispatchEvent(new Event('input'));
            const [method, ...args] = calls.filter(c => c[0].startsWith('OnChange')).at(-1);
            if (method === 'OnChange') {
                reported = args[0];
            } else {
                const [, start, removed, inserted, length] = args;
                reported = reported.slice(0, start) + inserted + reported.slice(start + removed);
                assert.equal(reported.length, length);
                assert.equal(inserted.isWellFormed(), true, 'half a surrogate pair cannot cross as JSON');
            }
            assert.equal(reported, value);
            return { method, args, size: JSON.stringify(args).length };
        }
    };
}

const long = 'The quick brown fox.\n'.repeat(5000);

test('a key pressed in a long text sends the key, not the text', () => {
    const editor = open(long);
    assert.equal(editor.change(long + 'a').method, 'OnChange', 'the first report is the whole text');

    const report = editor.change(long.slice(0, 50) + 'b' + long.slice(50) + 'a');
    assert.equal(report.method, 'OnChangeEdit');
    assert.deepEqual(report.args.slice(1, 4), [50, 0, 'b']);
    assert.ok(report.size < 50, `${report.size} characters`);
});

test('any edit is put together again', () => {
    const editor = open(long);
    let text = long;
    editor.change(text);
    let seed = 7;
    const next = n => (seed = (seed * 48271) % 2147483647) % n;
    const pieces = ['', 'x', 'xx', '\n', '\u{1F600}', '\u{1F601}', '\u{1F600}\u{1F601}', 'aaaa', '| a | b |'];
    for (let i = 0; i < 400; i++) {
        let start = next(text.length), end = Math.min(text.length, start + next(6));
        // Whole characters are what a textarea edits.
        if ((text.charCodeAt(start) & 0xFC00) === 0xDC00) start--;
        if ((text.charCodeAt(end) & 0xFC00) === 0xDC00) end++;
        text = text.slice(0, start) + pieces[next(pieces.length)] + text.slice(end);
        assert.equal(editor.change(text).method, 'OnChangeEdit');
    }
});

test('an emoji replaced by one that shares half of it is sent whole', () => {
    const editor = open(long);
    editor.change('\u{1F600}' + long);
    assert.deepEqual(editor.change('\u{1F601}' + long).args.slice(1, 4), [0, 2, '\u{1F601}']);
    assert.deepEqual(editor.change('\u{1FA01}' + long).args.slice(1, 4), [0, 2, '\u{1FA01}']);
});

test('a short text, and one replaced for the most part, are sent whole', () => {
    const editor = open('short');
    editor.change('short a');
    assert.equal(editor.change('short ab').method, 'OnChange');
    assert.equal(editor.change(long).method, 'OnChange');
});

test('every report has the next number, and a missed one is made up for by the whole text', () => {
    const editor = open(long);
    const versions = [long + 'a', long + 'ab', 'short'].map(t => { const r = editor.change(t); return r.method === 'OnChange' ? r.args[1] : r.args[0]; });
    assert.deepEqual(versions, [1, 2, 3]);

    editor.change(long);
    calls.length = 0;
    MarkdownEditor.reportValue('e');
    assert.deepEqual(calls, [['OnChange', long, 5]]);
});
