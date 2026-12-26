// The font of an icon set in wwwroot/fonts, written by that set's update script.

import fs from 'node:fs';
import path from 'node:path';
import { createHash } from 'node:crypto';

// Writes a set's font in place of the one it had, and hands back its file name: <name>.<version>.<revision>.woff2. The
// revision is a hash of the content, as a script's mapping changes the glyphs without a new upstream release, and a browser
// that cached the font under an unchanged URL would draw nothing for the ones added since.
export function writeFont(packageDir, name, version, bytes) {
    const fontsDir = path.join(packageDir, 'wwwroot', 'fonts');
    fs.mkdirSync(fontsDir, { recursive: true });
    for (const old of fs.readdirSync(fontsDir).filter(f => f.startsWith(`${name}.`))) fs.rmSync(path.join(fontsDir, old));

    const revision = createHash('sha256').update(bytes).digest('hex').slice(0, 8);
    const fontFile = `${name}.${version}.${revision}.woff2`;
    fs.writeFileSync(path.join(fontsDir, fontFile), bytes);
    return fontFile;
}
