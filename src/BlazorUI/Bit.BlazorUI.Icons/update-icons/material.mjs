// Writes this package's material icon set from a commit of Material Symbols (https://github.com/google/material-design-icons): the rules that
// re-draw BitIconName's icons with its glyphs (Styles/material.symbols.scss), the font cut down to those glyphs and the
// set's license notice (its section of THIRD-PARTY-NOTICES.txt).
//
//   node update-icons/material.mjs <commit of google/material-design-icons, 40 hex digits>
//
// The glyphs come from the Outlined variable font, the style m3.material.io draws its own icons in, fixed at weight 400,
// grade 0 and optical size 20 (the nearest to the 16 to 20px bit BlazorUI draws icons at, and Material 3's for dense
// desktop layouts), and instanced twice, unfilled and filled (FILL 0 and 1). Material Symbols keeps a wider margin
// around each icon than the other sets do - its ink fills 0.7em where Fluent's, Phosphor's and Font Awesome's fill 0.8em -
// so every glyph is scaled by 8/7 about the centre of the em, and the line box is one em tall (ascent 1em, descent 0), as
// theirs is: an icon of every set is drawn at the same size in the same box. An icon's filled glyph, where it differs, goes
// in the same static font at the icon's codepoint in plane 16 (U+E92E -> U+10E92E): one static TrueType font, which
// either engine of the publish-time cut handles. A Fabric MDL2 name is mapped where the match is sure: the same name
// (Delete = delete, Home = home), the filled glyph of one for a Fill or Solid name (HeartFill), and the names in the table
// below - which covers every glyph bit BlazorUI's own components draw. Any other name keeps its MDL2 glyph.

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createRequire } from 'node:module';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { componentIcons } from './component-icons.mjs';
import { writeFont } from './fonts.mjs';
import { writeNotice } from './notices.mjs';

const commit = process.argv[2];
if (!/^[0-9a-f]{40}$/.test(commit ?? '')) {
    console.error('Usage: node update-icons/material.mjs <commit of google/material-design-icons, 40 hex digits>');
    process.exit(1);
}

const packageDir = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const blazorUIDir = path.dirname(packageDir);
const source = `https://raw.githubusercontent.com/google/material-design-icons/${commit}`;
const variableFont = 'variablefont/MaterialSymbolsOutlined%5BFILL,GRAD,opsz,wght%5D';
const axes = { wght: 400, GRAD: 0, opsz: 20 };

// How much larger each glyph is drawn than Material Symbols draws it: its ink, 0.7em across, to the 0.8em of the other
// sets' (Fluent's 16 of 20px, Phosphor's, Font Awesome's 0.8 scale) - BitIconSetsTests measures every set's.
const scale = 8 / 7;
const BOM = '﻿';

// The MDL2 names whose Material glyph has another name, or whose same-named glyph is another icon (Tag = '#'):
// 'name' draws its unfilled and filled glyphs, 'name:filled' the filled one alone.
const named = {
    // The core's own glyphs (Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss).
    Accept: 'check', CalendarMirrored: 'calendar_today', Cancel: 'close', ChevronDownSmall: 'keyboard_arrow_down',
    ChromeBackMirrored: 'arrow_forward', Clock: 'schedule', Completed: 'check_circle', DoubleChevronUp: 'keyboard_double_arrow_up',
    ErrorBadge: 'error', FavoriteStar: 'star', GotoToday: 'today', Hide3: 'visibility_off', More: 'more_horiz',
    Play: 'play_arrow', Sort: 'swap_vert', Up: 'arrow_upward', View: 'visibility',
    // The Extras', and those of the packages split out of it (fabric.mdl2.bit.blazoui.extras*.scss).
    ChevronLeftEnd6: 'first_page', ChevronLeftSmall: 'chevron_left', ClearFilter: 'filter_alt_off',
    ColumnOptions: 'view_column', ColumnRightTwoThirds: 'side_navigation', Copy: 'content_copy', ExcelDocument: 'table_view',
    TextDocument: 'description',
    // The AI package's (fabric.mdl2.bit.blazoui.ai.scss).
    Attach: 'attach_file', AutoEnhanceOn: 'auto_fix_high', BackToWindow: 'fullscreen_exit', Dislike: 'thumb_down',
    Down: 'arrow_downward', Glimmer: 'auto_awesome', Like: 'thumb_up', MapLayers: 'layers', Microphone: 'mic', Page: 'draft',
    Photo2: 'image', ReadOutLoud: 'text_to_speech', Repair: 'build', Video: 'videocam',
    // The other icons the components draw on their own (component-icons.mjs).
    Airplane: 'flight', ChevronRightEnd6: 'last_page', Eyedropper: 'colorize', FileImage: 'image',
    GripperBarVertical: 'drag_indicator', MusicInCollection: 'music_note', PowerPointDocument: 'slideshow',
    StatusCircleInner: 'fiber_manual_record:filled', WordDocument: 'description', ZipFolder: 'folder_zip',
    // Common ones an app names.
    AddFriend: 'person_add', Album: 'photo_album', Back: 'arrow_back', Bold: 'format_bold', Calendar: 'calendar_today',
    Camera: 'photo_camera', Checkbox: 'check_box_outline_blank', CheckboxComposite: 'check_box',
    CheckboxFill: 'square:filled', CheckMark: 'check', ChevronDown: 'keyboard_arrow_down',
    ChevronDownMed: 'keyboard_arrow_down', ChevronLeftMed: 'chevron_left', ChevronRightMed: 'chevron_right',
    ChevronRightSmall: 'chevron_right', ChevronUp: 'keyboard_arrow_up', ChevronUpMed: 'keyboard_arrow_up',
    ChevronUpSmall: 'keyboard_arrow_up', Contact: 'person', Emoji2: 'mood', Equalizer: 'tune', Filter: 'filter_alt',
    Forward: 'arrow_forward', GlobalNavButton: 'menu', Heart: 'favorite', Hide: 'visibility_off',
    Italic: 'format_italic', Light: 'light_mode', Move: 'open_with', OpenInNewWindow: 'open_in_new',
    Paste: 'content_paste', Pin: 'push_pin', Pinned: 'push_pin', Priority: 'priority_high', Ringer: 'notifications',
    Room: 'meeting_room', Shop: 'storefront', Switch: 'swap_horiz', Tag: 'sell', Underline: 'format_underlined',
    Unknown: 'question_mark', Unlock: 'lock_open', World: 'public',
    // The ones bit Boilerplate names, in the projects made from it (src/Boilerplate of bitfoundation/bitfabric).
    Admin: 'admin_panel_settings', AlignCenter: 'format_align_center', AlignLeft: 'format_align_left',
    AlignRight: 'format_align_right', Bank: 'account_balance', BarChartVertical: 'bar_chart',
    BarChartVerticalFill: 'bar_chart', Blocked: 'block', Blocked2: 'do_not_disturb_on', BlockedSite: 'gpp_bad',
    BoxAdditionSolid: 'add_box:filled', BranchFork: 'call_split',
    BranchFork2: 'call_split', Breadcrumb: 'sort', Breakfast: 'breakfast_dining', Broom: 'mop', Bug: 'bug_report',
    BuildQueue: 'pending_actions', BulletedList: 'format_list_bulleted', Bullseye: 'target', Calculator: 'calculate',
    CalculatorPercentage: 'percent', Car: 'directions_car', CellPhone: 'smartphone', ChatBot: 'smart_toy',
    CheckListCheck: 'assignment_turned_in', ChromeBack: 'arrow_back', ChromeClose: 'close', CircleHalfFull: 'contrast',
    CircleRing: 'circle', CircleStop: 'stop_circle', Clipboard: 'content_paste', ClipboardList: 'assignment',
    ClosePane: 'right_panel_close', ClosePaneMirrored: 'left_panel_close', CollapseMenu: 'menu', Color: 'palette',
    ContactCard: 'contact_page', Cycling: 'directions_bike', DatabaseSync: 'database', DeclineCall: 'call_end',
    DeliveryTruck: 'local_shipping', Deploy: 'rocket_launch', Design: 'design_services', DeveloperTools: 'terminal',
    Devices2: 'devices', Devices3: 'devices', Diagnostic: 'stethoscope', DiagnosticDataViewerApp: 'monitoring',
    DocumentApproval: 'task', Drop: 'water_drop', Encryption: 'encrypted', EntityExtraction: 'document_scanner',
    EventDate: 'event', FabricFolder: 'folder', FileCode: 'code_blocks', FileHTML: 'html', FileSass: 'css',
    FabricNewFolder: 'create_new_folder', MoveToFolder: 'drive_file_move', Rename: 'drive_file_rename_outline',
    FlameSolid: 'local_fire_department:filled', Flow: 'schema', FullHistory: 'history', FunnelChart: 'filter_alt',
    GripperDotsVertical: 'drag_indicator', Header: 'page_header', Health: 'monitor_heart', Invoice: 'receipt_long',
    JavaScriptLanguage: 'javascript', KeyboardClassic: 'keyboard', LaptopSelected: 'laptop', Leave: 'logout',
    Library: 'library_books', LightningBolt: 'bolt', LocaleLanguage: 'translate', MailReminder: 'schedule_send',
    MapPin: 'location_on', Megaphone: 'campaign', MiniExpand: 'open_in_full', MobileSelected: 'mobile_friendly',
    NavigateForward: 'arrow_forward', Next: 'skip_next', NumberSymbol: 'tag', OpenInNewTab: 'open_in_new',
    OpenPane: 'right_panel_open', OpenPaneMirrored: 'left_panel_open', Org: 'account_tree', PageLock: 'encrypted',
    PasswordField: 'password', PDF: 'picture_as_pdf', Permissions: 'lock_person', PhotoCollection: 'photo_library',
    Plug: 'power', PlugConnected: 'power', PlugDisconnected: 'power_off', PowerButton: 'power_settings_new',
    Previous: 'skip_previous', Processing: 'autorenew', ProcessingRun: 'play_circle', Product: 'deployed_code',
    ProductCatalog: 'menu_book', ProgressRingDots: 'progress_activity', Puzzle: 'extension', RainShowersDay: 'rainy',
    ReadingMode: 'chrome_reader_mode', RecurringTask: 'event_repeat', RecycleBin: 'recycling',
    RemoveFrom: 'indeterminate_check_box', ReportDocument: 'summarize', Reset: 'restart_alt', ReturnToSession: 'redo',
    RingerOff: 'notifications_off', Rotate: 'rotate_right', Rotate90Clockwise: 'rotate_90_degrees_cw',
    Rotate90CounterClockwise: 'rotate_90_degrees_ccw', Running: 'directions_run', SearchData: 'database_search',
    SearchIssue: 'manage_search', SecurityGroup: 'shield_person', Server: 'dns', SettingsAdd: 'settings',
    SettingsSecure: 'shield_lock', SignOut: 'logout', Signin: 'login', SkypeCircleCheck: 'check_circle',
    SkypeCircleMinus: 'do_not_disturb_on', SortDown: 'arrow_downward', SortUp: 'arrow_upward', SpeedHigh: 'speed',
    Split: 'vertical_split', Squalls: 'air', Starburst: 'new_releases', StatusCircleBlock: 'block',
    StatusCircleQuestionMark: 'help', StockDown: 'trending_down', StockUp: 'trending_up', Stopwatch: 'timer',
    SyncFolder: 'directory_sync', TaskList: 'list_alt', TestBeaker: 'science', TextDocumentSettings: 'description',
    Tiles: 'grid_view', TimelineProgress: 'timeline', ToDoLogoInverse: 'fact_check:filled',
    ToDoLogoOutline: 'fact_check', ToggleRight: 'toggle_on', Touch: 'touch_app', TouchPointer: 'touch_app',
    TVMonitor: 'tv', TypeScriptLanguage: 'code', UpdateRestore: 'replay', UserWarning: 'person_alert',
    UserWindow: 'account_box', VideoOff: 'videocam_off', ViewAll: 'grid_view', ViewAll2: 'apps',
    ViewDashboard: 'dashboard', Volume3: 'volume_up', VolumeDisabled: 'volume_off', WebComponents: 'web_asset',
    WebEnvironment: 'language', Website: 'web', WindowsLogo: 'window', WorkforceManagement: 'groups',
    WorldClock: 'globe_clock',
};

// The MDL2 names whose same-named Material glyph is another icon (OpenWith is Material's move), and that have no other.
const none = new Set(['OpenWith', 'Script']);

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

const material = new Map();
for (const line of (await download(`${variableFont}.codepoints`)).toString('utf8').split('\n')) {
    const [name, hex] = line.trim().split(' ');
    if (name && !material.has(name)) material.set(name, parseInt(hex, 16));
}
const font = await download(`${variableFont}.woff2`);
const license = (await download('LICENSE')).toString('utf8').replace(/\r\n/g, '\n').replace(/^\n+|\s+$/g, '');

const bySquashedName = new Map();
for (const name of material.keys()) {
    const key = name.replaceAll('_', '');
    bySquashedName.set(key, bySquashedName.has(key) ? null : name);
}

// The Material glyph of an MDL2 name, and whether it is the filled one alone - a Fill or Solid name only where the glyph's
// filled design differs from its unfilled one (a Fill name drawn unfilled would say the opposite of its name).
function glyphOf(name) {
    if (none.has(name)) return null;
    if (named[name]) {
        const [glyph, style] = named[name].split(':');
        if (!material.has(glyph)) throw new Error(`${name}: Material Symbols at ${commit} has no ${glyph}.`);
        if (style === 'filled' && !filledOf.has(material.get(glyph))) throw new Error(`${name}: ${glyph} has no filled glyph of its own.`);
        return { glyph, filledOnly: style === 'filled' };
    }
    const same = bySquashedName.get(name.toLowerCase());
    if (same) return { glyph: same, filledOnly: false };
    const fill = /^(.+?)(?:Fill|Solid)$/.exec(name);
    const base = fill && glyphOf(fill[1]);
    return base && !base.filledOnly && filledOf.has(material.get(base.glyph)) ? { glyph: base.glyph, filledOnly: true } : null;
}

// The fonttools a publish cuts the font with (Bit.BlazorUI.Build/fonttools), installed from its lockfile into a folder of
// its own, runs the Python below on Pyodide: the variable font cut down to every glyph a name could map to and instanced
// unfilled and filled, then the filled glyphs the rules draw added to the unfilled font at their plane 16 codepoints.
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'bit-material-icons-'));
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

const candidates = new Set(Object.values(named).map(n => material.get(n.split(':')[0])));
for (const name of mdl2) {
    const same = bySquashedName.get(name.toLowerCase()) ?? bySquashedName.get(name.replace(/(?:Fill|Solid)$/, '').toLowerCase());
    if (same) candidates.add(material.get(same));
}
pyodide.FS.writeFile('full.woff2', font);
pyodide.globals.set('candidates', pyodide.toPy([...candidates].sort((a, b) => a - b)));
pyodide.globals.set('axes', pyodide.toPy(axes));
const instanced = JSON.parse(pyodide.runPython(`
import io, json
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables._c_m_a_p import CmapSubtable
from fontTools.varLib import instancer

# recalcTimestamp=False keeps head.modified as upstream wrote it, so a run writes the same bytes again.
def cut(font, unicodes, flavor=None):
    options = subset.Options()
    options.layout_features = []
    options.drop_tables += ['STAT', 'GSUB']
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=unicodes)
    subsetter.subset(font)
    data = io.BytesIO()
    font.flavor = flavor
    font.save(data)
    return data.getvalue()

variable = cut(TTFont('full.woff2', recalcTimestamp=False), list(candidates))
regular = instancer.instantiateVariableFont(TTFont(io.BytesIO(variable), recalcTimestamp=False), dict(axes, FILL=0))
filled = instancer.instantiateVariableFont(TTFont(io.BytesIO(variable), recalcTimestamp=False), dict(axes, FILL=1))
cmap = regular.getBestCmap()

def outline(font, glyph):
    coordinates, ends, flags = font['glyf'][glyph].getCoordinates(font['glyf'])
    return list(coordinates), list(ends), [f & 1 for f in flags], font['hmtx'][glyph]

json.dumps({ 'version': '%.3f' % regular['head'].fontRevision, 'filled': [c for c in candidates if outline(regular, cmap[c]) != outline(filled, cmap[c])] })
`));
const filledOf = new Map(instanced.filled.map(c => [c, 0x100000 | (c & 0xFFFF)]));
if (new Set(filledOf.values()).size !== filledOf.size || [...filledOf.values()].some(c => candidates.has(c))) throw new Error('Two glyphs fill one plane 16 codepoint.');

const mapped = mdl2.map(name => ({ name, ...glyphOf(name) })).filter(m => m.glyph);
const unmapped = [...new Set([...own.keys(), ...componentIcons])].filter(name => !mapped.some(m => m.name === name));
if (unmapped.length) throw new Error(`No Material Symbols glyph for ${unmapped.join(', ')}, which bit BlazorUI's components draw: add them to the table.`);

// Each rule's codepoints: the unfilled glyph's, and the filled one's where it differs; a Fill or Solid name's, the filled alone.
for (const m of mapped) {
    const codepoint = material.get(m.glyph);
    m.codepoints = m.filledOnly ? [filledOf.get(codepoint)] : [codepoint, filledOf.get(codepoint)].filter(Boolean);
}
const drawn = [...new Set(mapped.flatMap(m => m.codepoints))].sort((a, b) => a - b);

pyodide.globals.set('drawn', pyodide.toPy(drawn));
pyodide.globals.set('scale', scale);
pyodide.globals.set('fills', pyodide.toPy([...filledOf].map(([regular, filled]) => [filled, regular])));
pyodide.runPython(`
unfilled = dict((f, r) for f, r in fills)
mapping = {}
order = list(regular.getGlyphOrder())
for codepoint in drawn:
    if codepoint not in unfilled:
        mapping[codepoint] = cmap[codepoint]
        continue
    glyph = cmap[unfilled[codepoint]]
    name = glyph + '.filled'
    order.append(name)
    regular['glyf'].glyphs[name] = filled['glyf'][glyph]
    regular['hmtx'].metrics[name] = filled['hmtx'][glyph]
    mapping[codepoint] = name

regular.setGlyphOrder(order)
regular['glyf'].glyphOrder = order

# Every glyph scaled about the centre of the em, so its ink stays centred in the advance and in the line box: a simple glyph
# through its points, a composite through its components' offsets (its components are scaled as glyphs of their own).
upm = regular['head'].unitsPerEm
centre = upm / 2
glyf = regular['glyf']
for name in order:
    glyph = glyf[name]
    if glyph.isComposite():
        for component in glyph.components:
            component.x, component.y = round(component.x * scale), round(component.y * scale)
    elif glyph.numberOfContours > 0:
        glyph.coordinates.translate((-centre, -centre))
        glyph.coordinates.scale((scale, scale))
        glyph.coordinates.translate((centre, centre))
        glyph.coordinates.toInt()
for name in order:
    glyph = glyf[name]
    glyph.recalcBounds(glyf)
    advance, _ = regular['hmtx'].metrics[name]
    regular['hmtx'].metrics[name] = (advance, glyph.xMin if glyph.numberOfContours != 0 else 0)

# A line box of one em, from the baseline up, as the other sets' fonts have: the icon's box is the same height in every set.
top = max([upm] + [glyf[n].yMax for n in order if glyf[n].numberOfContours != 0])
bottom = min([0] + [glyf[n].yMin for n in order if glyf[n].numberOfContours != 0])
regular['hhea'].ascent, regular['hhea'].descent, regular['hhea'].lineGap = upm, 0, 0
os2 = regular['OS/2']
os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = upm, 0, 0
os2.usWinAscent, os2.usWinDescent = top, -bottom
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

const fontFile = writeFont(packageDir, 'MaterialSymbolsOutlined', instanced.version, cutFont);

const hex = codepoint => `"\\${codepoint.toString(16).toUpperCase()}"`;
const scope = '[bit-icons="material"]';
const family = 'bit Material Symbols';
const rules = mapped.map(({ name, codepoints: [regular, filled] }) => {
    const classes = [...(own.get(name) ?? ['bit-icon--'])].map(prefix => `.${prefix}${name}`);
    const rule = `${classes.map(c => `${scope} ${c}::before`).join(', ')} { font-family: '${family}'; content: ${hex(regular)}; }`;
    if (!filled) return rule;
    return `${rule}\n${classes.map(c => `${scope} :is(.bit-icon-filled, .bit-icon-filled *)${c}::before`).join(', ')} { content: ${hex(filled)}; }`;
});

const generated = `Written by update-icons/material.mjs from Material Symbols ${instanced.version} (google/material-design-icons ${commit}); run it again rather than edit this file.`;

fs.writeFileSync(path.join(packageDir, 'Styles', 'material.symbols.scss'), BOM + `// ${generated}

// Icons draw nothing until their font loads, rather than another font's character of the private use area.
@font-face {
    font-style: normal;
    font-display: block;
    font-weight: normal;
    font-family: '${family}';
    src: url('../fonts/${fontFile}') format("woff2");
}

// Inside bit-icons="material", each BitIconName below is drawn by its Material Symbols glyph, and by the filled one where
// the icon or an element around it has the bit-icon-filled class; a name not listed keeps its Fabric MDL2 glyph.
${rules.join('\n')}
`);

writeNotice(packageDir, 'material', `This package ships glyphs of Material Symbols Outlined ${instanced.version} (wwwroot/fonts/${fontFile}), from
https://github.com/google/material-design-icons, commit ${commit}, under the license below.
They are changed: the variable font is fixed at weight ${axes.wght}, grade ${axes.GRAD} and optical size ${axes.opsz}, each glyph is drawn
unfilled and filled, scaled by 8/7 about the centre of the em in a line box one em tall, and the font is cut down to the
glyphs this package's stylesheet draws.

${license}
`);

console.log(`Material Symbols ${instanced.version}: ${mapped.length} of ${mdl2.length} BitIconName icons mapped (${mapped.filter(m => m.codepoints.length === 2).length} with a filled glyph), every one of the ${new Set([...own.keys(), ...componentIcons]).size} bit BlazorUI's components draw; ${fontFile}: ${drawn.length} glyphs, ${cutFont.length.toLocaleString('en-US')} of ${font.length.toLocaleString('en-US')} bytes.`);
