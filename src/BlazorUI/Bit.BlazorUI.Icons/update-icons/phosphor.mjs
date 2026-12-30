// Writes this package's phosphor icon set from a release of Phosphor Icons' web font (https://github.com/phosphor-icons/web): the rules that
// re-draw BitIconName's icons with its glyphs (Styles/phosphor.icons.scss), the font cut down to those glyphs and the
// set's license notice (its section of THIRD-PARTY-NOTICES.txt).
//
//   node update-icons/phosphor.mjs <release tag, e.g. 2.1.2>
//
// The glyphs come from the Regular weight, whose strokes sit closest to SF Symbols' regular weight beside text, and the
// filled ones from the Fill weight, which goes in the same static font at the icon's codepoint in plane 16
// (U+E4A6 -> U+10E4A6): one static TrueType font, which either engine of the publish-time cut handles. An icon has a
// filled glyph only where its regular one encloses an area and the fill keeps its bounds: Phosphor fills a line icon (x,
// check, a caret) or a symbol (#, %) by setting it in a solid square or drawing it anew, which no selected item should draw.
// A Fabric MDL2 name is mapped where the match is sure: the same name (Calendar = calendar, Lock = lock), the filled glyph
// of one for a Fill or Solid name (HeartFill), and the names in the table below - which covers every glyph bit BlazorUI's
// own components draw. Any other name keeps its MDL2 glyph.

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
    console.error('Usage: node update-icons/phosphor.mjs <release tag, e.g. 2.1.2>');
    process.exit(1);
}

const packageDir = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const blazorUIDir = path.dirname(packageDir);
const source = `https://raw.githubusercontent.com/phosphor-icons/web/v${tag}`;
const weight = { folder: 'regular', font: 'Phosphor', name: 'Regular' };
const BOM = '﻿';

// The MDL2 names whose Phosphor glyph has another name, or whose same-named glyph is another icon: 'name' draws its regular
// and filled glyphs, 'name:filled' the filled one alone.
const named = {
    // The core's own glyphs (Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss).
    Accept: 'check', Add: 'plus', CalendarMirrored: 'calendar-blank', Cancel: 'x', ChevronDownSmall: 'caret-down',
    ChevronRight: 'caret-right', ChromeBackMirrored: 'arrow-right', Completed: 'check-circle', Delete: 'trash',
    DoubleChevronUp: 'caret-double-up', ErrorBadge: 'x-circle', FavoriteStar: 'star', FavoriteStarFill: 'star:filled',
    GotoToday: 'calendar-dot', Hide3: 'eye-slash', More: 'dots-three', Search: 'magnifying-glass', Sort: 'arrows-down-up',
    Up: 'arrow-up', View: 'eye',
    // The Extras', and those of the packages split out of it (fabric.mdl2.bit.blazoui.extras*.scss).
    ChevronLeftEnd6: 'caret-line-left', ChevronLeftSmall: 'caret-left', ClearFilter: 'funnel-x', ColumnOptions: 'columns',
    ColumnRightTwoThirds: 'sidebar-simple', ExcelDocument: 'file-xls', TextDocument: 'file-text',
    // The AI package's (fabric.mdl2.bit.blazoui.ai.scss).
    Attach: 'paperclip', AutoEnhanceOn: 'magic-wand', BackToWindow: 'arrows-in', Dislike: 'thumbs-down',
    DislikeSolid: 'thumbs-down:filled', Down: 'arrow-down', Download: 'download-simple', Edit: 'pencil-simple',
    FullScreen: 'arrows-out', Glimmer: 'sparkle', Like: 'thumbs-up', LikeSolid: 'thumbs-up:filled',
    MapLayers: 'stack-simple', Page: 'file', Photo2: 'image', ReadOutLoud: 'speaker-high', Refresh: 'arrow-clockwise',
    Repair: 'wrench', Send: 'paper-plane-right', StopSolid: 'stop:filled', Video: 'video-camera',
    // The other icons the components draw on their own (component-icons.mjs).
    ChevronRightEnd6: 'caret-line-right', GripperBarVertical: 'dots-six-vertical', MusicInCollection: 'music-notes',
    PowerPointDocument: 'file-ppt', StatusCircleInner: 'dot', WordDocument: 'file-doc', ZipFolder: 'file-zip',
    // Common ones an app names.
    AddFriend: 'user-plus', Back: 'arrow-left', Bold: 'text-b', CheckMark: 'check', Checkbox: 'square',
    CheckboxComposite: 'check-square', CheckboxFill: 'square:filled', ChevronDown: 'caret-down',
    ChevronDownMed: 'caret-down', ChevronLeft: 'caret-left', ChevronLeftMed: 'caret-left', ChevronRightMed: 'caret-right',
    ChevronRightSmall: 'caret-right', ChevronUp: 'caret-up', ChevronUpMed: 'caret-up', ChevronUpSmall: 'caret-up',
    Clear: 'x', CompletedSolid: 'check-circle:filled', Contact: 'user', Emoji2: 'smiley', Equalizer: 'sliders-horizontal',
    Error: 'warning-circle', Filter: 'funnel', Forward: 'arrow-right', GlobalNavButton: 'list', Help: 'question',
    Hide: 'eye-slash', History: 'clock-counter-clockwise', Home: 'house', Italic: 'text-italic', Light: 'sun',
    Mail: 'envelope-simple', OpenInNewWindow: 'arrow-square-out', Paste: 'clipboard', People: 'users', Pin: 'push-pin',
    Print: 'printer', Redo: 'arrow-u-up-right', Ringer: 'bell', Save: 'floppy-disk', Settings: 'gear', Share: 'export',
    Sync: 'arrows-clockwise', Underline: 'text-underline', Undo: 'arrow-u-up-left', Unknown: 'question',
    Unlock: 'lock-open', Upload: 'upload-simple', World: 'globe', ZoomIn: 'magnifying-glass-plus',
    ZoomOut: 'magnifying-glass-minus',
    // The ones bit Boilerplate names, in the projects made from it (src/Boilerplate of bitfoundation/bitfabric).
    Admin: 'user-gear', AlignCenter: 'text-align-center', AlignLeft: 'text-align-left', AlignRight: 'text-align-right',
    BarChartVertical: 'chart-bar', BarChartVerticalFill: 'chart-bar:filled', Blocked: 'prohibit', Blocked2: 'minus-circle',
    BlockedSite: 'globe-x', BoxAdditionSolid: 'plus-square:filled', BranchFork: 'git-branch', BranchFork2: 'git-fork',
    Breadcrumb: 'sort-ascending', Breakfast: 'bread', Build: 'hammer', BuildQueue: 'queue',
    BulletedList: 'list-bullets', Bullseye: 'target', CalculatorPercentage: 'percent', CellPhone: 'device-mobile',
    ChatBot: 'robot', CheckList: 'list-checks', CheckListCheck: 'check-square-offset', ChromeBack: 'arrow-left',
    ChromeClose: 'x', CircleHalfFull: 'circle-half', CircleRing: 'circle', CircleStop: 'stop-circle',
    ClearNight: 'moon', ClipboardList: 'clipboard-text', ClosePane: 'square-half', ClosePaneMirrored: 'sidebar-simple',
    CloudDownload: 'cloud-arrow-down', CloudUpload: 'cloud-arrow-up', CollapseMenu: 'list', Color: 'palette',
    Comment: 'chat-circle', ContactCard: 'identification-card', Contrast: 'circle-half', Cycling: 'person-simple-bike',
    DatabaseSync: 'database', DeclineCall: 'phone-disconnect', DeliveryTruck: 'truck', Deploy: 'rocket-launch',
    Design: 'pencil-ruler', DeveloperTools: 'terminal-window', Devices2: 'devices', Devices3: 'devices',
    Diagnostic: 'stethoscope', DiagnosticDataViewerApp: 'chart-line', DocumentApproval: 'seal-check',
    EditNote: 'note-pencil', Encryption: 'lock-key', EntityExtraction: 'scan', EventDate: 'calendar-check',
    FabricFolder: 'folder', Feedback: 'chat-circle-dots', FileSass: 'file-css', FlameSolid: 'fire:filled',
    Cut: 'scissors', FabricNewFolder: 'folder-plus', MoveToFolder: 'folder-notch-open', Rename: 'pencil-simple-line',
    Flow: 'flow-arrow', FullHistory: 'clock-counter-clockwise', FunnelChart: 'funnel',
    GripperDotsVertical: 'dots-six-vertical', Group: 'users-three', Header: 'browser', Health: 'heartbeat',
    Inbox: 'tray', JavaScriptLanguage: 'file-js', KeyboardClassic: 'keyboard', LaptopSelected: 'laptop',
    Leave: 'sign-out', Library: 'books', LightningBolt: 'lightning', LocaleLanguage: 'translate',
    MailReminder: 'bell-ringing', Message: 'chat-text', MiniExpand: 'arrows-out-simple',
    MobileSelected: 'device-mobile', NavigateForward: 'arrow-circle-right', Next: 'skip-forward', NumberSymbol: 'hash',
    OpenInNewTab: 'arrow-square-out', OpenPane: 'square-half', OpenPaneMirrored: 'sidebar-simple',
    Org: 'tree-structure', PageLock: 'file-lock', PartlyCloudyDay: 'cloud-sun', PasswordField: 'password',
    PaymentCard: 'credit-card', PDF: 'file-pdf', Permissions: 'key', PhotoCollection: 'images', Pinned: 'push-pin',
    PlugConnected: 'plugs-connected', PlugDisconnected: 'plugs', PowerButton: 'power', Previous: 'skip-back',
    Processing: 'arrows-clockwise', ProcessingRun: 'play-circle', Product: 'cube', ProductCatalog: 'book-open',
    ProgressRingDots: 'spinner', Puzzle: 'puzzle-piece', RainShowersDay: 'cloud-rain', ReadingMode: 'book-open-text',
    RecurringTask: 'repeat', RecycleBin: 'recycle', Remove: 'minus', RemoveFrom: 'minus-circle',
    ReportDocument: 'clipboard-text', Reset: 'arrow-counter-clockwise', ReturnToSession: 'arrow-u-up-right',
    RingerOff: 'bell-slash', Rotate: 'arrow-clockwise', Rotate90Clockwise: 'arrow-clockwise',
    Rotate90CounterClockwise: 'arrow-counter-clockwise', Running: 'person-simple-run',
    SearchData: 'list-magnifying-glass', SearchIssue: 'magnifying-glass', SecurityGroup: 'users-three',
    Server: 'hard-drives', SettingsAdd: 'gear', SettingsSecure: 'shield-check', Shop: 'shopping-bag',
    SkypeCircleCheck: 'check-circle:filled', SkypeCircleMinus: 'minus-circle:filled', SortDown: 'arrow-down',
    SortUp: 'arrow-up', SpeedHigh: 'gauge', Split: 'split-horizontal', Squalls: 'wind', Starburst: 'seal',
    StatusCircleBlock: 'prohibit', StatusCircleQuestionMark: 'question', StockDown: 'trend-down', StockUp: 'trend-up',
    Stopwatch: 'timer', Sunny: 'sun', Switch: 'arrows-left-right', SyncFolder: 'arrows-clockwise',
    Tablet: 'device-tablet', TaskList: 'list-checks', TestBeaker: 'flask', TestBeakerSolid: 'flask:filled',
    TextDocumentSettings: 'file-text', Tiles: 'squares-four', TimelineProgress: 'chart-bar-horizontal',
    ToDoLogoInverse: 'check-square:filled', ToDoLogoOutline: 'check-square', Touch: 'hand-tap',
    TouchPointer: 'hand-pointing', TVMonitor: 'monitor', TypeScriptLanguage: 'file-ts',
    UpdateRestore: 'arrow-counter-clockwise', UserWarning: 'user-circle-dashed', UserWindow: 'user-square',
    VideoOff: 'video-camera-slash', ViewAll: 'squares-four', ViewAll2: 'dots-nine', ViewDashboard: 'layout',
    Volume3: 'speaker-high', VolumeDisabled: 'speaker-slash', WebComponents: 'browsers', WebEnvironment: 'globe-simple',
    Website: 'browser', WorkforceManagement: 'users-three', WorldClock: 'clock',
};

// The MDL2 names whose same-named Phosphor glyph is another icon, and that have no other.
const none = new Set(['CaretRight', 'Diamond']);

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

// Each weight's stylesheet names its glyphs (.ph.ph-trash:before { content: "\e4a6"; }), at the same codepoints in all.
const codepointsOf = css => new Map([...css.toString('utf8').matchAll(/\.ph(?:-[a-z]+)?\.ph-([a-z0-9-]+):before\s*\{\s*content:\s*"\\([0-9a-f]+)"/g)].map(m => [m[1], parseInt(m[2], 16)]));
const phosphor = codepointsOf(await download(`src/${weight.folder}/style.css`));
const fillCodepoints = codepointsOf(await download('src/fill/style.css'));
if (phosphor.size === 0 || [...phosphor].some(([name, codepoint]) => fillCodepoints.get(name) !== codepoint)) throw new Error(`Phosphor ${tag}: the ${weight.name} and Fill weights do not draw each icon at the same codepoint.`);
const regularFont = await download(`src/${weight.folder}/${weight.font}.woff2`);
const fillFont = await download('src/fill/Phosphor-Fill.woff2');
const license = (await download('LICENSE')).toString('utf8').replace(/\r\n/g, '\n').trim();

const bySquashedName = new Map();
for (const name of phosphor.keys()) {
    const key = name.replaceAll('-', '');
    bySquashedName.set(key, bySquashedName.has(key) ? null : name);
}

// The Phosphor glyph of an MDL2 name, and whether it is the filled one alone - a Fill or Solid name only where the icon
// has a filled glyph (a Fill name drawn unfilled would say the opposite of its name).
function glyphOf(name) {
    if (none.has(name)) return null;
    if (named[name]) {
        const [glyph, style] = named[name].split(':');
        if (!phosphor.has(glyph)) throw new Error(`${name}: Phosphor ${tag} has no ${glyph}.`);
        if (style === 'filled' && !filledOf.has(phosphor.get(glyph))) throw new Error(`${name}: ${glyph} has no filled glyph of its own.`);
        return { glyph, filledOnly: style === 'filled' };
    }
    const same = bySquashedName.get(name.toLowerCase());
    if (same) return { glyph: same, filledOnly: false };
    const fill = /^(.+?)(?:Fill|Solid)$/.exec(name);
    const base = fill && glyphOf(fill[1]);
    return base && !base.filledOnly && filledOf.has(phosphor.get(base.glyph)) ? { glyph: base.glyph, filledOnly: true } : null;
}

// The fonttools a publish cuts the font with (Bit.BlazorUI.Build/fonttools), installed from its lockfile into a folder of
// its own, runs the Python below on Pyodide: both weights cut down to every glyph a name could map to, then the filled
// glyphs the rules draw added to the regular font at their plane 16 codepoints.
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'bit-phosphor-icons-'));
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

const candidates = new Set(Object.values(named).map(n => phosphor.get(n.split(':')[0])));
for (const name of mdl2) {
    const same = bySquashedName.get(name.toLowerCase()) ?? bySquashedName.get(name.replace(/(?:Fill|Solid)$/, '').toLowerCase());
    if (same) candidates.add(phosphor.get(same));
}
pyodide.FS.writeFile('regular.woff2', regularFont);
pyodide.FS.writeFile('fill.woff2', fillFont);
pyodide.globals.set('candidates', pyodide.toPy([...candidates].sort((a, b) => a - b)));
const filled = JSON.parse(pyodide.runPython(`
import io, json
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables._c_m_a_p import CmapSubtable

# recalcTimestamp=False keeps head.modified as upstream wrote it, so a run writes the same bytes again.
def cut(font, unicodes, flavor=None):
    options = subset.Options()
    options.layout_features = []
    options.drop_tables += ['GSUB', 'GPOS', 'GDEF', 'FFTM']
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=unicodes)
    subsetter.subset(font)
    data = io.BytesIO()
    font.flavor = flavor
    font.save(data)
    return data.getvalue()

regular = TTFont(io.BytesIO(cut(TTFont('regular.woff2', recalcTimestamp=False), list(candidates))), recalcTimestamp=False)
fill = TTFont(io.BytesIO(cut(TTFont('fill.woff2', recalcTimestamp=False), list(candidates))), recalcTimestamp=False)
cmap, fillCmap = regular.getBestCmap(), fill.getBestCmap()

def contours(font, glyph):
    glyph = font['glyf'][glyph]
    if glyph.isComposite(): raise Exception('A composite glyph, which the merge does not copy.')
    coordinates, ends, _ = glyph.getCoordinates(font['glyf'])
    boxes, start = [], 0
    for end in ends:
        xs, ys = [p[0] for p in coordinates[start:end + 1]], [p[1] for p in coordinates[start:end + 1]]
        boxes.append((min(xs), min(ys), max(xs), max(ys)))
        start = end + 1
    return boxes

def bounds(boxes):
    return (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))

# A glyph encloses an area where one of its contours lies inside another; a fill that fills it in keeps the regular
# glyph's bounds, to a few units, where one that sets it in a solid shape or draws it anew does not.
def fills(codepoint):
    boxes, filledBoxes = contours(regular, cmap[codepoint]), contours(fill, fillCmap[codepoint])
    if not boxes or not filledBoxes: return False
    encloses = any(a[0] < b[0] and a[1] < b[1] and a[2] > b[2] and a[3] > b[3] for a in boxes for b in boxes if a is not b)
    return encloses and max(abs(a - b) for a, b in zip(bounds(boxes), bounds(filledBoxes))) <= regular['head'].unitsPerEm / 128

json.dumps([c for c in candidates if fills(c)])
`));
const filledOf = new Map(filled.map(c => [c, 0x100000 | (c & 0xFFFF)]));
if (new Set(filledOf.values()).size !== filledOf.size || [...filledOf.values()].some(c => candidates.has(c))) throw new Error('Two glyphs fill one plane 16 codepoint.');

const mapped = mdl2.map(name => ({ name, ...glyphOf(name) })).filter(m => m.glyph);
const unmapped = [...new Set([...own.keys(), ...componentIcons])].filter(name => !mapped.some(m => m.name === name));
if (unmapped.length) throw new Error(`No Phosphor glyph for ${unmapped.join(', ')}, which bit BlazorUI's components draw: add them to the table.`);
const unused = Object.keys(named).filter(name => !mdl2.includes(name));
if (unused.length) throw new Error(`${unused.join(', ')}: no BitIconName.`);

// Each rule's codepoints: the regular glyph's, and the filled one's where it has one; a Fill or Solid name's, the filled alone.
for (const m of mapped) {
    const codepoint = phosphor.get(m.glyph);
    m.codepoints = m.filledOnly ? [filledOf.get(codepoint)] : [codepoint, filledOf.get(codepoint)].filter(Boolean);
}
const drawn = [...new Set(mapped.flatMap(m => m.codepoints))].sort((a, b) => a - b);

pyodide.globals.set('drawn', pyodide.toPy(drawn));
pyodide.globals.set('fills', pyodide.toPy([...filledOf].map(([regular, filled]) => [filled, regular])));
pyodide.runPython(`
unfilled = dict((f, r) for f, r in fills)
mapping = {}
order = list(regular.getGlyphOrder())
for codepoint in drawn:
    if codepoint not in unfilled:
        mapping[codepoint] = cmap[codepoint]
        continue
    name = cmap[unfilled[codepoint]] + '.filled'
    order.append(name)
    regular['glyf'].glyphs[name] = fill['glyf'][fillCmap[unfilled[codepoint]]]
    regular['hmtx'].metrics[name] = fill['hmtx'][fillCmap[unfilled[codepoint]]]
    mapping[codepoint] = name

regular.setGlyphOrder(order)
regular['glyf'].glyphOrder = order
bmp = CmapSubtable.newSubtable(4)
bmp.platformID, bmp.platEncID, bmp.language, bmp.cmap = 3, 1, 0, {c: g for c, g in mapping.items() if c <= 0xFFFF}
full = CmapSubtable.newSubtable(12)
full.platformID, full.platEncID, full.language, full.cmap = 3, 10, 0, mapping
regular['cmap'].tables = [bmp, full]

merged = io.BytesIO()
regular.save(merged)
with open('cut.woff2', 'wb') as f:
    f.write(cut(TTFont(io.BytesIO(merged.getvalue()), recalcTimestamp=False), list(drawn), 'woff2'))
`);
const cutFont = Buffer.from(pyodide.FS.readFile('cut.woff2'));
removeWork();

const fontFile = writeFont(packageDir, `Phosphor-${weight.name}`, tag, cutFont);

const hex = codepoint => `"\\${codepoint.toString(16).toUpperCase()}"`;
const scope = '[bit-icons="phosphor"]';
const family = 'bit Phosphor';
const rules = mapped.map(({ name, codepoints: [regular, filled] }) => {
    const classes = [...(own.get(name) ?? ['bit-icon--'])].map(prefix => `.${prefix}${name}`);
    const rule = `${classes.map(c => `${scope} ${c}::before`).join(', ')} { font-family: '${family}'; content: ${hex(regular)}; }`;
    if (!filled) return rule;
    return `${rule}\n${classes.map(c => `${scope} :is(.bit-icon-filled, .bit-icon-filled *)${c}::before`).join(', ')} { content: ${hex(filled)}; }`;
});

const generated = `Written by update-icons/phosphor.mjs from Phosphor Icons ${tag} (phosphor-icons/web v${tag}); run it again rather than edit this file.`;

fs.writeFileSync(path.join(packageDir, 'Styles', 'phosphor.icons.scss'), BOM + `// ${generated}

// Icons draw nothing until their font loads, rather than another font's character of the private use area.
@font-face {
    font-style: normal;
    font-display: block;
    font-weight: normal;
    font-family: '${family}';
    src: url('../fonts/${fontFile}') format("woff2");
}

// Inside bit-icons="phosphor", each BitIconName below is drawn by its Phosphor glyph, and by the filled one where the
// icon or an element around it has the bit-icon-filled class; a name not listed keeps its Fabric MDL2 glyph.
${rules.join('\n')}
`);

writeNotice(packageDir, 'phosphor', `This package ships glyphs of Phosphor Icons ${tag} (wwwroot/fonts/${fontFile}), from
https://github.com/phosphor-icons/web, release v${tag}, under the license below.
They are changed: the ${weight.name} and Fill weights are merged into one font, each filled glyph at its regular one's
codepoint in plane 16, and the font is cut down to the glyphs this package's stylesheet draws.

${license}
`);

console.log(`Phosphor ${tag}: ${mapped.length} of ${mdl2.length} BitIconName icons mapped (${mapped.filter(m => m.codepoints.length === 2).length} with a filled glyph), every one of the ${new Set([...own.keys(), ...componentIcons]).size} bit BlazorUI's components draw; ${fontFile}: ${drawn.length} glyphs, ${cutFont.length.toLocaleString('en-US')} of ${regularFont.length.toLocaleString('en-US')} + ${fillFont.length.toLocaleString('en-US')} bytes.`);
