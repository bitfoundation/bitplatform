// Tokenizes code with BitCodeEditor's tokenizer (BitCodeEditorTokenizer.ts), the compiled lazy ES module of the Extras
// package (Bit.BlazorUI.Extras/wwwroot/scripts/modules/BitCodeEditorTokenizer.js), for BitCodeHighlightersTests, which
// holds what it prints against what the .NET highlighter makes of the same code.
//
// Reads a JSON file - an array of { language, data, code }, data being the built-in language as the editor hands it to its
// script - and prints, for each case, its tokens as "line:kind:text", a line at a time from the state the line before ended
// in, the way the editor draws them. The module adds its class to the global BitBlazorUI namespace it finds on `window`, so
// that is put in place first and the class is read off it. The modules are taken from the folder BIT_CDE_MODULES names, or
// the Extras' wwwroot beside this test project.

import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const MODULE_DIR = process.env.BIT_CDE_MODULES
    ? pathToFileURL(path.resolve(process.env.BIT_CDE_MODULES) + path.sep)
    : new URL('../../../../../../Bit.BlazorUI.Extras/wwwroot/scripts/modules/', import.meta.url);

// The module sits under the Extras project's package.json, which declares no "type"; Node says so once per file.
const warningListeners = process.listeners('warning');
process.removeAllListeners('warning');
process.on('warning', (warning) => {
    if (warning && warning.code === 'MODULE_TYPELESS_PACKAGE_JSON') return;
    for (const listener of warningListeners) listener.call(process, warning);
});

if (typeof globalThis.window === 'undefined') globalThis.window = globalThis;
const BitBlazorUI = globalThis.BitBlazorUI || (globalThis.BitBlazorUI = {});

await import(new URL('BitCodeEditorTokenizer.js', MODULE_DIR).href);

const T = BitBlazorUI.CodeEditorTokenizer;
if (typeof T !== 'function') throw new Error(`BitBlazorUI.CodeEditorTokenizer was not defined by the module in ${MODULE_DIR}`);

const cases = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
const result = cases.map(({ language, data, code }) => {
    T.learn(data);
    const lang = T.find(language);
    const tokens = [];
    let state = '';
    code.split('\n').forEach((line, index) => {
        const out = [];
        state = T.line(lang, line, state, out);
        for (let k = 0; k < out.length; k += 3) tokens.push(`${index}:${T.KINDS[out[k + 2]]}:${line.slice(out[k], out[k + 1])}`);
    });
    return tokens;
});

process.stdout.write(JSON.stringify(result));
