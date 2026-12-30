// Writes this package's fontawesome icon set from a release of Font Awesome Free (https://github.com/FortAwesome/Font-Awesome): the rules that
// re-draw BitIconName's icons with its glyphs (Styles/fontawesome.free.scss), the font cut down to those glyphs and the
// set's license notice (its section of THIRD-PARTY-NOTICES.txt).
//
//   node update-icons/fontawesome.mjs <release tag, e.g. 7.3.1>
//
// Free has one style that draws every icon, Solid, and a Regular one that draws some 170, so Solid draws every icon and
// one screen never puts the two side by side. Regular draws only where the outline is what the name says: the off state of
// a toggle whose on state is its Fill or Solid name (a rating's FavoriteStar, the AI feedback's Like), and a name for an
// empty shape (CircleRing, Checkbox); those take their Solid glyph under bit-icon-filled, which changes nothing else. Brand
// logos come from the Brands style, only for a name that is that logo (WindowsLogo). No glyph of Font Awesome Pro is used:
// only the Free fonts are read, and only icons whose metadata lists the style as free.
//
// The glyphs go into one static TrueType font, which either engine of the publish-time cut handles: Solid's and Brands' at
// their codepoints in the private use area, Regular's at the same codepoint in plane 16 (U+F005 -> U+10F005). Each is
// scaled by 0.8 and centred in a 1em square, as Font Awesome's own fixed width (1.25em) sets it, so it sits where a Fabric
// MDL2 glyph sits. The font is a Modified Version of Font Awesome Free under the SIL OFL 1.1, so it does not carry the
// Reserved Font Name "Font Awesome": it is named bit FA Free.
//
// A Fabric MDL2 name is mapped where the match is sure: the same name or one of Font Awesome's earlier names for the icon
// (Calendar = calendar, Home = home, now house), the base's Solid glyph for a Fill or Solid name (HeartFill), and the names
// in the table below - which covers every glyph bit BlazorUI's own components draw. Any other name keeps its MDL2 glyph.

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createRequire } from 'node:module';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { componentIcons } from './component-icons.mjs';
import { writeFont } from './fonts.mjs';
import { writeNotice } from './notices.mjs';

const tag = process.argv[2];
if (!/^\d+\.\d+\.\d+$/.test(tag ?? '')) {
    console.error('Usage: node update-icons/fontawesome.mjs <release tag, e.g. 7.3.1>');
    process.exit(1);
}

const packageDir = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const blazorUIDir = path.dirname(packageDir);
const source = `https://raw.githubusercontent.com/FortAwesome/Font-Awesome/${tag}`;
const fontFiles = { solid: 'fa-solid-900.woff2', regular: 'fa-regular-400.woff2', brands: 'fa-brands-400.woff2' };
const BOM = '﻿';

// The MDL2 names whose Font Awesome icon has another name, or whose same-named icon is another one (Forward is a media
// fast-forward, Diamond a rhombus): 'name' draws its Solid glyph, 'name:regular' its Regular one (and the Solid one under bit-icon-filled),
// 'name:brands' a brand logo.
const named = {
    // The core's own glyphs (Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss).
    Accept: 'check', CalendarMirrored: 'calendar', Cancel: 'xmark', ChevronDownSmall: 'chevron-down',
    ChromeBackMirrored: 'arrow-right', Completed: 'circle-check', Delete: 'trash-can', DoubleChevronUp: 'angles-up',
    ErrorBadge: 'circle-xmark', FavoriteStar: 'star:regular', GotoToday: 'calendar-day', Hide3: 'eye-slash',
    Info: 'circle-info', More: 'ellipsis', Sort: 'arrows-up-down', Up: 'arrow-up', View: 'eye',
    // The Extras', and those of the packages split out of it (fabric.mdl2.bit.blazoui.extras*.scss).
    ChevronLeftEnd6: 'angles-left', ChevronLeftSmall: 'chevron-left', ClearFilter: 'filter-circle-xmark',
    ColumnOptions: 'table-columns', ColumnRightTwoThirds: 'table-columns', ExcelDocument: 'file-excel',
    TextDocument: 'file-lines',
    // The AI package's (fabric.mdl2.bit.blazoui.ai.scss).
    Attach: 'paperclip', AutoEnhanceOn: 'wand-magic-sparkles', BackToWindow: 'compress', Dislike: 'thumbs-down:regular',
    Down: 'arrow-down', FullScreen: 'expand', Glimmer: 'wand-sparkles', Like: 'thumbs-up:regular', MapLayers: 'layer-group',
    Page: 'file', Photo2: 'image', ReadOutLoud: 'volume-high', Repair: 'wrench', Send: 'paper-plane',
    // The other icons the components draw on their own (component-icons.mjs).
    Airplane: 'plane', ChevronRightEnd6: 'angles-right', GripperBarVertical: 'grip-vertical', MusicInCollection: 'music',
    PowerPointDocument: 'file-powerpoint', StatusCircleInner: 'circle', WordDocument: 'file-word', ZipFolder: 'file-zipper',
    // Common ones an app names.
    AddFriend: 'user-plus', Back: 'arrow-left', CheckMark: 'check', Checkbox: 'square:regular',
    CheckboxComposite: 'square-check', ChevronDownMed: 'chevron-down', ChevronLeftMed: 'chevron-left',
    ChevronRightMed: 'chevron-right', ChevronRightSmall: 'chevron-right', ChevronUpMed: 'chevron-up',
    ChevronUpSmall: 'chevron-up', Clear: 'xmark', Contact: 'user', Diamond: 'gem', Emoji2: 'face-smile',
    Equalizer: 'sliders', Error: 'circle-exclamation', Forward: 'arrow-right', GlobalNavButton: 'bars',
    Help: 'question', Hide: 'eye-slash', Light: 'sun', Mail: 'envelope', OpenInNewWindow: 'up-right-from-square',
    People: 'user-group', Pin: 'thumbtack', Ringer: 'bell', Settings: 'gear', Share: 'share-from-square',
    Unknown: 'circle-question', World: 'globe', ZoomIn: 'magnifying-glass-plus', ZoomOut: 'magnifying-glass-minus',
    // The ones bit Boilerplate names, in the projects made from it (src/Boilerplate of bitfoundation/bitfabric).
    Admin: 'user-shield', BarChartVertical: 'chart-column', Blocked: 'ban', Blocked2: 'circle-minus',
    BlockedSite: 'ban', BoxAdditionSolid: 'square-plus', BranchFork: 'code-branch', BranchFork2: 'code-fork',
    Breadcrumb: 'arrow-down-wide-short', Breakfast: 'bread-slice', Build: 'hammer', BuildQueue: 'list-ol',
    BulletedList: 'list-ul', CalculatorPercentage: 'percent', CellPhone: 'mobile-screen-button', Chat: 'comments',
    ChatBot: 'robot', CheckList: 'list-check', CheckListCheck: 'clipboard-check', ChromeBack: 'arrow-left',
    ChromeClose: 'xmark', CircleHalfFull: 'circle-half-stroke', CircleRing: 'circle:regular', ClearNight: 'moon',
    ClosePane: 'indent', ClosePaneMirrored: 'outdent', CollapseMenu: 'bars', Color: 'palette',
    Contrast: 'circle-half-stroke', Cycling: 'person-biking', DatabaseSync: 'database', DeclineCall: 'phone-slash',
    DeliveryTruck: 'truck', Deploy: 'rocket', Design: 'pen-ruler', DeveloperTools: 'screwdriver-wrench',
    Devices2: 'computer', Devices3: 'computer', Diagnostic: 'stethoscope', DiagnosticDataViewerApp: 'chart-line',
    DocumentApproval: 'file-circle-check', Drop: 'droplet', EditNote: 'file-pen', Encryption: 'lock',
    EntityExtraction: 'file-contract', EventDate: 'calendar-check', FabricFolder: 'folder', Feedback: 'comment-dots',
    FabricNewFolder: 'folder-plus', MoveToFolder: 'folder-open', Rename: 'pen-to-square',
    FileHTML: 'file-code', FileSass: 'file-code', FlameSolid: 'fire', Flow: 'diagram-project',
    FullHistory: 'clock-rotate-left', FunnelChart: 'filter', GripperDotsVertical: 'grip-vertical', Group: 'users',
    Health: 'heart-pulse', Invoice: 'file-invoice', JavaScriptLanguage: 'js:brands', KeyboardClassic: 'keyboard',
    LaptopSelected: 'laptop', Leave: 'right-from-bracket', Library: 'book', LightningBolt: 'bolt',
    LocaleLanguage: 'language', MailReminder: 'bell', Megaphone: 'bullhorn',
    MiniExpand: 'up-right-and-down-left-from-center', MobileSelected: 'mobile-screen-button', Money: 'money-bill',
    NavigateForward: 'circle-arrow-right', Next: 'forward-step', NumberSymbol: 'hashtag',
    OpenInNewTab: 'up-right-from-square', OpenPane: 'outdent', OpenPaneMirrored: 'indent', Org: 'sitemap',
    Package: 'box', PageLock: 'file-shield', PartlyCloudyDay: 'cloud-sun', PasswordField: 'key',
    PaymentCard: 'credit-card', PDF: 'file-pdf', Permissions: 'key', PhotoCollection: 'images', Pinned: 'thumbtack',
    PlugConnected: 'plug-circle-check', PlugDisconnected: 'plug-circle-xmark', PowerButton: 'power-off',
    Previous: 'backward-step', Processing: 'gears', ProcessingRun: 'gears', Product: 'cube',
    ProductCatalog: 'book-open', ProgressRingDots: 'spinner', Puzzle: 'puzzle-piece', RainShowersDay: 'cloud-sun-rain',
    ReadingMode: 'book-open-reader', RecurringTask: 'repeat', RecycleBin: 'trash-can', Remove: 'minus',
    RemoveFrom: 'circle-minus', ReportDocument: 'clipboard-list', Reset: 'arrow-rotate-left',
    ReturnToSession: 'arrow-rotate-left', RingerOff: 'bell-slash', Rotate90Clockwise: 'rotate-right',
    Rotate90CounterClockwise: 'rotate-left', SearchData: 'magnifying-glass-chart', SearchIssue: 'magnifying-glass',
    SecurityGroup: 'users', SettingsAdd: 'gear', SettingsSecure: 'shield-halved', Shop: 'bag-shopping',
    SkypeCircleCheck: 'circle-check', SkypeCircleMinus: 'circle-minus', SortDown: 'arrow-down-wide-short',
    SortUp: 'arrow-up-wide-short', SpeedHigh: 'gauge-high', Split: 'table-columns', Squalls: 'wind',
    Stack: 'layer-group', Starburst: 'certificate', StatusCircleBlock: 'ban',
    StatusCircleQuestionMark: 'circle-question', StockDown: 'arrow-trend-down', StockUp: 'arrow-trend-up', Sunny: 'sun',
    Switch: 'arrow-right-arrow-left', SyncFolder: 'arrows-rotate', TaskList: 'list-check', TestBeaker: 'flask',
    TextDocumentSettings: 'file-lines', Tiles: 'table-cells-large', TimelineProgress: 'bars-progress',
    ToDoLogoInverse: 'square-check', ToDoLogoOutline: 'list-check', ToggleRight: 'toggle-on',
    Touch: 'hand-pointer', TouchPointer: 'hand-point-up', Translate: 'language', TVMonitor: 'tv',
    UpdateRestore: 'clock-rotate-left', UserWarning: 'person-circle-exclamation', UserWindow: 'circle-user',
    VideoOff: 'video-slash', ViewAll: 'table-cells-large', ViewAll2: 'table-cells', ViewDashboard: 'gauge-high',
    Volume3: 'volume-high', VolumeDisabled: 'volume-xmark', WebComponents: 'window-restore', WebEnvironment: 'globe',
    Website: 'window-maximize', WindowsLogo: 'windows:brands', WorkforceManagement: 'users-gear', WorldClock: 'clock',
    // The brand logos Free has, each for the name of that logo.
    EdgeLogo: 'edge:brands', EdgeLogo16: 'edge:brands', LinkedInLogo: 'linkedin:brands',
    MarkDownLanguage: 'markdown:brands', PythonLanguage: 'python:brands', SkypeLogo: 'skype:brands',
    SkypeLogo16: 'skype:brands', TypeScriptLanguage: 'typescript:brands', USB: 'usb:brands',
    YammerLogo: 'yammer:brands',
};

// The MDL2 names whose same-named icon, or the icon an earlier Font Awesome name now draws, is another icon, and that have
// no other: Location and LocationDot are a pin and a dot, Section a shape rather than §, and R a letter.
const none = new Set(['Location', 'LocationDot', 'R', 'Section']);

async function download(file) {
    const response = await fetch(`${source}/${file}`);
    if (!response.ok) throw new Error(`${source}/${file}: ${response.status} ${response.statusText}`);
    return Buffer.from(await response.arrayBuffer());
}

const glyphNames = (file, prefix) => [...fs.readFileSync(path.join(blazorUIDir, file), 'utf8').matchAll(new RegExp(`\\.${prefix}([A-Za-z0-9_]+)::before`, 'g'))].map(m => m[1]);

// Each glyph of the library's own subsets, with the classes that draw it besides .bit-icon--Name.
const mdl2 = glyphNames('Bit.BlazorUI.Icons/Styles/fabric.mdl2.icons.scss', 'bit-icon--');
const own = new Map();
const ownSubsets = [
    ['Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss', 'bit-icon--'],
    ['Bit.BlazorUI.Extras/Styles/fabric.mdl2.bit.blazoui.extras.scss', 'bit-icon-ex--'],
    ['Bit.BlazorUI.Extras.DataGrid/Styles/fabric.mdl2.bit.blazoui.extras.datagrid.scss', 'bit-icon-ex--'],
    ['Bit.BlazorUI.Extras.FileManager/Styles/fabric.mdl2.bit.blazoui.extras.filemanager.scss', 'bit-icon-ex--'],
    ['Bit.BlazorUI.AI/Bit.BlazorUI.AI/Styles/fabric.mdl2.bit.blazoui.ai.scss', 'bit-icon-ai--'],
];
for (const [file, prefix] of ownSubsets) {
    for (const name of glyphNames(file, prefix)) {
        if (!own.has(name)) own.set(name, new Set(['bit-icon--']));
        own.get(name).add(prefix);
    }
}

// The metadata lists each icon's styles in Free and its codepoints: the primary one, and its earlier ones as aliases.
const icons = JSON.parse((await download('metadata/icons.json')).toString('utf8'));
const fonts = Object.fromEntries(await Promise.all(Object.entries(fontFiles).map(async ([style, file]) => [style, await download(`webfonts/${file}`)])));
const license = (await download('LICENSE.txt')).toString('utf8').replace(/\r\n/g, '\n').trim();
const year = /Copyright (?:\(c\) )?(\d{4}) Fonticons/.exec(license)?.[1];
if (!year) throw new Error(`Font Awesome ${tag}: LICENSE.txt names no year of its copyright.`);

const isFree = (icon, style) => icons[icon]?.free?.includes(style) === true;

// The icon's codepoint in the private use area, where a screen reader reads nothing: its own, or an earlier one where
// its own is a character of text (plus is U+002B, and U+F067 as well).
const privateUse = codepoint => codepoint >= 0xE000 && codepoint <= 0xF8FF;
function codepointOf(icon) {
    const { unicode, aliases } = icons[icon];
    return [unicode, ...(aliases?.unicodes?.primary ?? [])].map(u => parseInt(u, 16)).find(privateUse);
}

// The Solid icons by their name and by their earlier names, without dashes: an MDL2 name matches one where it reads the
// same (CloudDownload = cloud-arrow-down, once cloud-download).
const solidBy = (names) => {
    const map = new Map();
    for (const [icon, value] of Object.entries(icons)) {
        if (!isFree(icon, 'solid') || codepointOf(icon) === undefined) continue;
        for (const name of names(icon, value)) {
            const key = name.replaceAll('-', '');
            map.set(key, map.has(key) && map.get(key) !== icon ? null : icon);
        }
    }
    return map;
};
const byName = solidBy(icon => [icon]);
const byEarlierName = solidBy((_, value) => value.aliases?.names ?? []);

// The Font Awesome icon of an MDL2 name and the style that draws it.
function glyphOf(name) {
    if (none.has(name)) return null;
    if (named[name]) {
        const [icon, style = 'solid'] = named[name].split(':');
        if (!isFree(icon, style)) throw new Error(`${name}: Font Awesome Free ${tag} has no ${style} ${icon}.`);
        if (style === 'regular' && !isFree(icon, 'solid')) throw new Error(`${name}: ${icon} has no Solid glyph for bit-icon-filled.`);
        if (codepointOf(icon) === undefined) throw new Error(`${name}: ${icon} has no codepoint in the private use area.`);
        return { icon, style };
    }
    const key = name.toLowerCase();
    const same = byName.get(key) ?? byEarlierName.get(key);
    if (same) return { icon: same, style: 'solid' };
    const fill = /^(.+?)(?:Fill|Solid)$/.exec(name);
    const base = fill && glyphOf(fill[1]);
    return base && base.style !== 'brands' ? { icon: base.icon, style: 'solid' } : null;
}

const mapped = mdl2.map(name => ({ name, ...glyphOf(name) })).filter(m => m.icon);
const unmapped = [...new Set([...own.keys(), ...componentIcons])].filter(name => !mapped.some(m => m.name === name));
if (unmapped.length) throw new Error(`No Font Awesome glyph for ${unmapped.join(', ')}, which bit BlazorUI's components draw: add them to the table.`);
const unused = Object.keys(named).filter(name => !mdl2.includes(name));
if (unused.length) throw new Error(`${unused.join(', ')}: no BitIconName.`);

// Each rule's codepoints: the glyph it draws, and for a Regular one its Solid glyph under bit-icon-filled.
const filledPlane = 0x100000;
for (const m of mapped) {
    const codepoint = codepointOf(m.icon);
    m.codepoints = m.style === 'regular' ? [filledPlane | codepoint, codepoint] : [codepoint];
}

// What the font holds: each codepoint the rules draw, from the style's font, at the icon's own codepoint there.
const glyphs = new Map();
for (const m of mapped) {
    m.codepoints.forEach((codepoint, i) => {
        const style = i === 0 ? m.style : 'solid';
        const glyph = { style, codepoint: codepointOf(m.icon), icon: m.icon };
        const other = glyphs.get(codepoint);
        if (other && (other.style !== style || other.icon !== m.icon)) throw new Error(`U+${codepoint.toString(16).toUpperCase()} would draw both ${other.style} ${other.icon} and ${style} ${m.icon}.`);
        glyphs.set(codepoint, glyph);
    });
}
const drawn = [...glyphs.keys()].sort((a, b) => a - b);

// The fonttools a publish cuts the font with (Bit.BlazorUI.Build/fonttools), installed from its lockfile into a folder of
// its own, runs the Python below on Pyodide: each glyph drawn out of its style's CFF font into TrueType outlines.
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'bit-fontawesome-icons-'));
// Removed however the script ends - a failed download, install or cut included - and a failure to remove it only warns,
// never taking the place of the error that ended the script.
const removeWork = () => {
    try { fs.rmSync(work, { recursive: true, force: true }); } catch (e) { console.warn(`Could not remove ${work}: ${e.message}`); }
};
process.on('exit', removeWork);
for (const file of ['package.json', 'package-lock.json']) fs.copyFileSync(path.join(blazorUIDir, 'Bit.BlazorUI.Build', 'fonttools', file), path.join(work, file));
const install = spawnSync('npm ci --ignore-scripts --no-audit --no-fund', { cwd: work, shell: true, stdio: 'inherit' });
if (install.status !== 0) throw new Error(`npm ci exited with ${install.status}.`);
const { preparePyodide } = createRequire(path.join(work, 'package.json'))('@web-alchemy/fonttools/src/pyodide.js');
const pyodide = await preparePyodide();

for (const [style, bytes] of Object.entries(fonts)) pyodide.FS.writeFile(`${style}.woff2`, bytes);
pyodide.globals.set('glyphs', pyodide.toPy(drawn.map(c => [c, glyphs.get(c).style, glyphs.get(c).codepoint])));
pyodide.globals.set('version', tag);
const report = JSON.parse(pyodide.runPython(`
import io, json
from fontTools.ttLib import TTFont, newTable
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.boundsPen import BoundsPen
from fontTools.ttLib.tables._c_m_a_p import CmapSubtable

sources = {style: TTFont(style + '.woff2') for style in ('solid', 'regular', 'brands')}
glyphSets = {style: font.getGlyphSet() for style, font in sources.items()}
cmaps = {style: font.getBestCmap() for style, font in sources.items()}
for style, font in sources.items():
    if 'CFF ' not in font or font['head'].unitsPerEm != 512 or font['hhea'].ascent != 448 or font['hhea'].descent != -64:
        raise Exception(style + ': not the CFF font on a 512 unit em, from 448 to -64, that this script was written for.')

# Each glyph scaled by 0.8 around the middle of Font Awesome's em (y = 192) and of its own advance, into a square of
# 1024 units, the way Font Awesome's fixed width of 1.25em sets it: the widest icons (640 units) fill it, and the tallest
# (576) leave a twentieth of it above and below. A glyph that reaches past its advance is scaled down until it fits.
upem = 1024
scale, lowest, highest = 0.8 * upem / 512, upem, 0
order, outlines = ['.notdef'], {'.notdef': TTGlyphPen(None).glyph()}
cmap = {}
for codepoint, style, source in glyphs:
    font = sources[style]
    name = cmaps[style][source]
    advance = font['hmtx'][name][0]
    ink = BoundsPen(None)
    glyphSets[style][name].draw(ink)
    if ink.bounds is None: raise Exception(f'U+{codepoint:X} ({style} U+{source:X}) draws nothing.')
    x0, y0, x1, y1 = ink.bounds
    s = min(scale, upem / 2 / max(advance / 2 - x0, x1 - advance / 2, 192 - y0, y1 - 192))
    transform = (s, 0, 0, s, upem / 2 - s * advance / 2, upem / 2 - s * 192)
    pen, bounds = TTGlyphPen(None), BoundsPen(None)
    glyphSets[style][name].draw(TransformPen(Cu2QuPen(pen, 1.0, reverse_direction=True), transform))
    glyphSets[style][name].draw(TransformPen(bounds, transform))
    glyph = pen.glyph()
    glyph.recalcBounds(None)
    if glyph.numberOfContours == 0: raise Exception(f'U+{codepoint:X} ({style} U+{source:X}) draws nothing.')
    xMin, yMin, xMax, yMax = bounds.bounds
    lowest, highest = min(lowest, round(yMin)), max(highest, round(yMax))
    if xMin < -0.5 or yMin < -0.5 or xMax > upem + 0.5 or yMax > upem + 0.5: raise Exception(f'U+{codepoint:X} ({style} U+{source:X}) runs out of its square.')
    glyphName = f'{style}{codepoint:X}'
    order.append(glyphName)
    outlines[glyphName] = glyph
    cmap[codepoint] = glyphName

copyright = sources['solid']['name'].getDebugName(0)
builder = FontBuilder(upem, isTTF=True)
builder.setupGlyphOrder(order)
builder.setupCharacterMap({c: g for c, g in cmap.items() if c <= 0xFFFF})
builder.setupGlyf(outlines)
builder.setupHorizontalMetrics({g: (0, 0) if g == '.notdef' else (upem, outlines[g].xMin) for g in order})
builder.setupHorizontalHeader(ascent=upem, descent=0)
builder.setupNameTable({
    'copyright': copyright,
    'familyName': 'bit FA Free',
    'styleName': 'Regular',
    'uniqueFontIdentifier': 'bit FA Free ' + version,
    'fullName': 'bit FA Free',
    'version': 'Version ' + version,
    'psName': 'bitFAFree',
    'licenseDescription': 'This Font Software is licensed under the SIL Open Font License, Version 1.1. It is a Modified Version of Font Awesome Free ' + version + ' (https://fontawesome.com).',
    'licenseInfoURL': 'https://openfontlicense.org',
}, mac=False)
builder.setupOS2(sTypoAscender=upem, sTypoDescender=0, sTypoLineGap=0, usWinAscent=upem, usWinDescent=0, fsType=0, achVendID='    ', usWeightClass=400)
builder.setupPost(keepGlyphNames=False)
builder.setupMaxp()

# The codepoints of the Basic Multilingual Plane in a format 4 subtable, and all of them, plane 16's too, in a format 12 one.
font = builder.font
bmp = CmapSubtable.newSubtable(4)
bmp.platformID, bmp.platEncID, bmp.language, bmp.cmap = 3, 1, 0, {c: g for c, g in cmap.items() if c <= 0xFFFF}
full = CmapSubtable.newSubtable(12)
full.platformID, full.platEncID, full.language, full.cmap = 3, 10, 0, cmap
font['cmap'].tables = [bmp, full]

# A fixed date, so a run writes the same bytes again.
font['head'].created = font['head'].modified = sources['solid']['head'].modified
font.flavor = 'woff2'
data = io.BytesIO()
font.save(data)
with open('cut.woff2', 'wb') as f:
    f.write(data.getvalue())
json.dumps({'lowest': lowest, 'highest': highest})
`));
const cutFont = Buffer.from(pyodide.FS.readFile('cut.woff2'));
removeWork();

const fontFile = writeFont(packageDir, 'FAFree', tag, cutFont);

const hex = codepoint => `"\\${codepoint.toString(16).toUpperCase()}"`;
const scope = '[bit-icons="fontawesome"]';
const family = 'bit FA Free';
const rules = mapped.map(({ name, codepoints: [first, filled] }) => {
    const classes = [...(own.get(name) ?? ['bit-icon--'])].map(prefix => `.${prefix}${name}`);
    const rule = `${classes.map(c => `${scope} ${c}::before`).join(', ')} { font-family: '${family}'; content: ${hex(first)}; }`;
    if (!filled) return rule;
    return `${rule}\n${classes.map(c => `${scope} :is(.bit-icon-filled, .bit-icon-filled *)${c}::before`).join(', ')} { content: ${hex(filled)}; }`;
});

const generated = `Written by update-icons/fontawesome.mjs from Font Awesome Free ${tag} (FortAwesome/Font-Awesome ${tag}); run it again rather than edit this file.`;

fs.writeFileSync(path.join(packageDir, 'Styles', 'fontawesome.free.scss'), BOM + `// ${generated}

/*! Font Awesome Free ${tag} by @fontawesome - https://fontawesome.com
    License - https://fontawesome.com/license/free (Icons: CC BY 4.0, Fonts: SIL OFL 1.1, Code: MIT License)
    Copyright ${year} Fonticons, Inc. Changed: its glyphs re-drawn as BitIconName icons, scaled, centred, renamed bit FA Free
    and cut down; see the package's THIRD-PARTY-NOTICES.txt. */

// Icons draw nothing until their font loads, rather than another font's character of the private use area.
@font-face {
    font-style: normal;
    font-display: block;
    font-weight: normal;
    font-family: '${family}';
    src: url('../fonts/${fontFile}') format("woff2");
}

// Inside bit-icons="fontawesome", each BitIconName below is drawn by its Font Awesome Free glyph - Solid, or Regular and
// the Solid one where the icon or an element around it has the bit-icon-filled class; a name not listed keeps its Fabric
// MDL2 glyph.
${rules.join('\n')}
`);

writeNotice(packageDir, 'fontawesome', `This package ships glyphs of Font Awesome Free ${tag} by Fonticons, Inc. (https://fontawesome.com), from
https://github.com/FortAwesome/Font-Awesome, release ${tag}, in wwwroot/fonts/${fontFile}, under the licenses below:
the icons under the Creative Commons Attribution 4.0 International license
(https://creativecommons.org/licenses/by/4.0/), the font under the SIL Open Font License 1.1.

They are changed: the Solid, Regular and Brands fonts' glyphs that the stylesheet draws are merged into one TrueType
font, each Regular glyph at its Solid one's codepoint in plane 16, scaled by 0.8 and centred in a 1em square. The font is
a Modified Version under the SIL Open Font License, so it does not use the Reserved Font Name "Font Awesome": it is named
bit FA Free. Brand icons are trademarks of their respective owners, and each is used only for the name of that brand's
logo.

${license}
`);

const styles = s => mapped.filter(m => m.style === s).length;
console.log(`Font Awesome Free ${tag}: ${mapped.length} of ${mdl2.length} BitIconName icons mapped (${styles('solid')} Solid, ${styles('regular')} Regular with a Solid filled glyph, ${styles('brands')} brand logos), every one of the ${new Set([...own.keys(), ...componentIcons]).size} bit BlazorUI's components draw; ${fontFile}: ${drawn.length} glyphs, ${cutFont.length.toLocaleString('en-US')} of ${Object.values(fonts).map(f => f.length.toLocaleString('en-US')).join(' + ')} bytes; ink from ${report.lowest} to ${report.highest} of 1024.`);
