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

export function readNotices(packageDir) {
    const file = path.join(packageDir, 'THIRD-PARTY-NOTICES.txt');
    const text = fs.existsSync(file) ? fs.readFileSync(file, 'utf8').replace(/^﻿/, '').replace(/\r\n/g, '\n') : '';
    const sections = new Map();
    for (const id of SETS) {
        const from = text.indexOf(begin(id) + '\n');
        const to = text.indexOf('\n' + end(id));
        if (from >= 0 && to > from) sections.set(id, text.substring(from + begin(id).length + 1, to));
    }
    return sections;
}

export function writeNotice(packageDir, id, notice) {
    if (!SETS.includes(id)) throw new Error(`'${id}' is not an icon set of Bit.BlazorUI.Icons (${SETS.join(', ')}).`);

    const sections = readNotices(packageDir);
    sections.set(id, notice.replace(/\r\n/g, '\n').trim());

    const body = SETS.filter(s => sections.has(s)).map(s => `${begin(s)}\n${sections.get(s)}\n${end(s)}\n`).join('\n');
    fs.writeFileSync(path.join(packageDir, 'THIRD-PARTY-NOTICES.txt'), BOM + `${HEADER}\n${body}`);
}
