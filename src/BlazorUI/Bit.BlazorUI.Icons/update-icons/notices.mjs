// THIRD-PARTY-NOTICES.txt of Bit.BlazorUI.Icons: one section per icon set whose glyphs the package ships beside Fabric
// MDL2, each written by that set's update script, which replaces its own section and leaves the others as they are.

import fs from 'node:fs';
import path from 'node:path';

const BOM = '﻿';

// The sets in the order their sections appear, whichever script runs first.
export const SETS = ['fluent', 'material', 'phosphor', 'fontawesome', 'bootstrap'];

const HEADER = `Bit.BlazorUI.Icons ships, beside the Fabric MDL2 glyphs, the glyphs of the icon sets below, each in a font and a
stylesheet of its own (wwwroot/fonts, styles/bit.blazorui.icons.<set>.css) and each under its own license.
`;

const begin = id => `==== BEGIN ${id} ====`;
const end = id => `==== END ${id} ====`;

// Each set's section, as written; a set with no section is absent from the map. Markers that do not pair up - an END with no
// BEGIN, a BEGIN with no END or inside another section, a second section of one set, a set the package has none of - fail
// here, before anything is written: rewriting the file from what was read would drop another set's license without a word.
export function readNotices(packageDir) {
    const file = path.join(packageDir, 'THIRD-PARTY-NOTICES.txt');
    const text = fs.existsSync(file) ? fs.readFileSync(file, 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n') : '';
    const sections = new Map();
    let open = null;
    let start = 0;
    for (const marker of text.matchAll(/^==== (BEGIN|END) (.*) ====$/gm)) {
        const [line, kind, id] = marker;
        if (!SETS.includes(id)) throw new Error(`${file}: '${line}' names no icon set of Bit.BlazorUI.Icons (${SETS.join(', ')}).`);
        if (kind === 'BEGIN') {
            if (open) throw new Error(`${file}: '${line}' inside the ${open} section, which has no END marker before it.`);
            if (sections.has(id)) throw new Error(`${file}: a second ${id} section.`);
            open = id;
            start = marker.index + line.length + 1;
        } else {
            if (open !== id) throw new Error(`${file}: '${line}' closes no open ${id} section.`);
            sections.set(id, text.substring(start, marker.index).replace(/\n$/, ''));
            open = null;
        }
    }
    if (open) throw new Error(`${file}: the ${open} section has no END marker.`);
    return sections;
}

export function writeNotice(packageDir, id, notice) {
    if (!SETS.includes(id)) throw new Error(`'${id}' is not an icon set of Bit.BlazorUI.Icons (${SETS.join(', ')}).`);

    const sections = readNotices(packageDir);
    sections.set(id, notice.replace(/\r\n/g, '\n').trim());

    const body = SETS.filter(s => sections.has(s)).map(s => `${begin(s)}\n${sections.get(s)}\n${end(s)}\n`).join('\n');
    fs.writeFileSync(path.join(packageDir, 'THIRD-PARTY-NOTICES.txt'), BOM + `${HEADER}\n${body}`);
}
