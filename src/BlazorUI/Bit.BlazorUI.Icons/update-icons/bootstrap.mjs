// Writes this package's bootstrap icon set from a release of Bootstrap Icons (https://github.com/twbs/icons): the rules that re-draw
// BitIconName's icons with its glyphs (Styles/bootstrap.icons.scss), the font cut down to those glyphs and the set's
// license notice (its section of THIRD-PARTY-NOTICES.txt).
//
//   node update-icons/bootstrap.mjs <release tag, e.g. 1.13.2>
//
// Bootstrap Icons draws an icon as an outline, and many of them a second time as an icon of their own named -fill (star,
// star-fill), in the same font. The outline draws each icon, and its -fill glyph goes in the same static font at the
// outline's codepoint in plane 16 (U+F588 -> U+10F588): one static TrueType font, which either engine of the
// publish-time cut handles. An icon has a filled glyph only where its outline encloses an area and the fill keeps its
// bounds: a few -fill icons are drawn anew (key, printer, reply) or thicken a line icon (pause), which no selected item
// should draw. Bootstrap Icons draws each icon across the whole em, where Fluent's, Material's, Phosphor's and Font
// Awesome's fill 0.8em of it, so every glyph is scaled by 4/5 about the centre of the em: an icon of every set is drawn at
// the same size. A Fabric MDL2 name is mapped where the match is sure: the same name (Calendar = calendar, Lock = lock),
// the filled glyph of one for a Fill or Solid name (HeartFill), and the names in the table below - which covers every
// glyph bit BlazorUI's own components draw. Any other name keeps its MDL2 glyph.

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
    console.error('Usage: node update-icons/bootstrap.mjs <release tag, e.g. 1.13.2>');
    process.exit(1);
}

const packageDir = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const blazorUIDir = path.dirname(packageDir);
const source = `https://raw.githubusercontent.com/twbs/icons/v${tag}`;
const BOM = '﻿';

// The MDL2 names whose Bootstrap glyph has another name, or whose same-named glyph is another icon: 'name' draws its
// outline and filled glyphs, 'name:filled' the filled one alone.
const named = {
    // The core's own glyphs (Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss).
    Accept: 'check-lg', Add: 'plus-lg', CalendarMirrored: 'calendar', Cancel: 'x-lg', ChevronDownSmall: 'chevron-down',
    ChromeBackMirrored: 'arrow-right', Completed: 'check-circle', Delete: 'trash3', DoubleChevronUp: 'chevron-double-up',
    ErrorBadge: 'x-circle', FavoriteStar: 'star', FavoriteStarFill: 'star:filled', GotoToday: 'calendar-event',
    Hide3: 'eye-slash', Info: 'info-circle', More: 'three-dots', Sort: 'arrow-down-up', Up: 'arrow-up', View: 'eye',
    Warning: 'exclamation-triangle',
    // The Extras', and those of the packages split out of it (fabric.mdl2.bit.blazoui.extras*.scss).
    ChevronLeftEnd6: 'chevron-bar-left', ChevronLeftSmall: 'chevron-left', ClearFilter: 'funnel',
    ColumnOptions: 'layout-three-columns', ColumnRightTwoThirds: 'layout-sidebar',
    ExcelDocument: 'file-earmark-excel', TextDocument: 'file-earmark-text',
    // The AI package's (fabric.mdl2.bit.blazoui.ai.scss).
    Attach: 'paperclip', AutoEnhanceOn: 'magic', BackToWindow: 'fullscreen-exit', Dislike: 'hand-thumbs-down',
    DislikeSolid: 'hand-thumbs-down:filled', Down: 'arrow-down', Edit: 'pencil', Glimmer: 'stars',
    Like: 'hand-thumbs-up', LikeSolid: 'hand-thumbs-up:filled', MapLayers: 'layers', Microphone: 'mic',
    Page: 'file-earmark', Photo2: 'image', ReadOutLoud: 'volume-up', Refresh: 'arrow-clockwise', Repair: 'wrench',
    StopSolid: 'stop:filled', Video: 'camera-video',
    // The other icons the components draw on their own (component-icons.mjs).
    GripperBarVertical: 'grip-vertical', PowerPointDocument: 'file-earmark-ppt', StatusCircleInner: 'dot',
    WordDocument: 'file-earmark-word', ZipFolder: 'file-earmark-zip',
    // Common ones an app names.
    AddFriend: 'person-plus', AlignCenter: 'text-center', Back: 'arrow-left', Bold: 'type-bold', CheckMark: 'check-lg',
    Checkbox: 'square', CheckboxComposite: 'check-square', CheckboxFill: 'square:filled', ChevronDownMed: 'chevron-down',
    ChevronLeftMed: 'chevron-left', ChevronRightMed: 'chevron-right', ChevronRightSmall: 'chevron-right',
    ChevronUpMed: 'chevron-up', ChevronUpSmall: 'chevron-up', Clear: 'x-lg', CompletedSolid: 'check-circle:filled',
    Contact: 'person', Diamond: 'gem', Emoji2: 'emoji-smile', Equalizer: 'sliders', Error: 'exclamation-circle',
    Filter: 'funnel', Forward: 'arrow-right', GlobalNavButton: 'list', Help: 'question-lg', Hide: 'eye-slash',
    History: 'clock-history', Home: 'house', Italic: 'type-italic', Light: 'sun', List: 'list-ul', Mail: 'envelope',
    OpenInNewWindow: 'box-arrow-up-right', Paste: 'clipboard', Phone: 'telephone', Pin: 'pin-angle', Print: 'printer',
    Redo: 'arrow-clockwise', Ringer: 'bell', Save: 'floppy', Settings: 'gear', Share: 'box-arrow-up',
    Sync: 'arrow-repeat', Underline: 'type-underline', Undo: 'arrow-counterclockwise', Unknown: 'question-circle',
    World: 'globe',
    AcceptMedium: 'check-lg', AddBookmark: 'bookmark-plus', AddEvent: 'calendar-plus', AddHome: 'house-add',
    AddMedium: 'plus-lg', AddNotes: 'journal-plus', AddPhone: 'telephone-plus', AddTo: 'plus-square',
    AddToShoppingList: 'cart-plus', AlarmClock: 'alarm', AlignHorizontalCenter: 'align-center',
    AlignHorizontalLeft: 'align-start', AlignHorizontalRight: 'align-end', AlignJustify: 'justify',
    AlignVerticalBottom: 'align-bottom', AlignVerticalCenter: 'align-middle', AlignVerticalTop: 'align-top',
    ArrowTallDownLeft: 'arrow-down-left', ArrowTallDownRight: 'arrow-down-right', ArrowTallUpLeft: 'arrow-up-left',
    ArrowTallUpRight: 'arrow-up-right', BirthdayCake: 'cake2', BorderInside: 'border-inner',
    BoxCheckmarkSolid: 'check-square:filled', BucketColor: 'paint-bucket', Bus: 'bus-front', BusinessCard: 'person-vcard',
    CaretDownSolid8: 'caret-down:filled', CaretLeftSolid8: 'caret-left:filled', CaretRightSolid8: 'caret-right:filled',
    CaretSolidDown: 'caret-down:filled', CaretSolidLeft: 'caret-left:filled', CaretSolidRight: 'caret-right:filled',
    CaretSolidUp: 'caret-up:filled', CaretUpSolid8: 'caret-up:filled', CheckboxIndeterminate: 'dash-square',
    ChevronDownEnd: 'chevron-bar-down', ChevronDownEnd6: 'chevron-bar-down', ChevronRightEnd6: 'chevron-bar-right',
    ChevronUpEnd: 'chevron-bar-up', ChevronUpEnd6: 'chevron-bar-up', CircleAddition: 'plus-circle',
    CircleAdditionSolid: 'plus-circle:filled', CircleHalfFull: 'circle-half', CirclePause: 'pause-circle',
    CirclePauseSolid: 'pause-circle:filled', CirclePlus: 'plus-circle', CircleShape: 'circle',
    CircleShapeSolid: 'circle:filled', ClearFormatting: 'eraser', ClosedCaption: 'badge-cc', CloudAdd: 'cloud-plus',
    CollapseAll: 'arrows-collapse', CollapseContent: 'arrows-angle-contract', ContactLock: 'person-lock', Cut: 'scissors',
    Dialpad: 'grid-3x3-gap', Document: 'file-earmark-text', Door: 'door-closed', DownloadDocument: 'file-earmark-arrow-down',
    Dropdown: 'menu-button-wide', Emoji: 'emoji-smile', EmojiDisappointed: 'emoji-frown', Event: 'calendar-event',
    ExpandAll: 'arrows-expand', FileCSS: 'filetype-css', FileSQL: 'filetype-sql', FlowChart: 'diagram-2',
    Flower: 'flower1', Font: 'fonts', GIF: 'filetype-gif', Giftbox: 'gift', Glasses: 'eyeglasses', GridViewLarge: 'grid',
    GridViewSmall: 'grid-3x3', HeartBroken: 'heartbreak', Hide2: 'eye-slash', Highlight: 'highlighter',
    IDBadge: 'person-badge', Important: 'exclamation-lg', InkingTool: 'pen', Label: 'tag', LearningApp: 'mortarboard',
    LightSnow: 'cloud-snow', LineChart: 'graph-up', LineStyle: 'border-style', LineThickness: 'border-width',
    LowerCase: 'alphabet', MailAlert: 'envelope-exclamation', MailCheck: 'envelope-check', MailForward: 'forward',
    MailReply: 'reply', MailReplyAll: 'reply-all', MapPinSolid: 'geo-alt:filled', Medal: 'award', MicOff: 'mic-mute',
    MoreVertical: 'three-dots-vertical', Move: 'arrows-move', MusicInCollection: 'music-note-list', News: 'newspaper',
    PageAdd: 'file-earmark-plus', PageRemove: 'file-earmark-minus', PartlyCloudyNight: 'cloud-moon',
    PeopleAdd: 'person-add', PeopleSettings: 'person-gear', Photo: 'image', Picture: 'image', PictureLibrary: 'images',
    Pill: 'capsule', PlaylistMusic: 'music-note-list', Presentation: 'easel', Quotes: 'quote', RadioBtnOff: 'circle',
    RadioBtnOn: 'record-circle', Rain: 'cloud-rain', Rename: 'input-cursor-text', RepeatOne: 'repeat-1',
    RightDoubleQuote: 'quote', RssFeed: 'rss', Savings: 'piggy-bank', ScreenCast: 'cast', ShareiOS: 'box-arrow-up',
    Snowflake: 'snow', Speakers: 'speaker', SquareShape: 'square', SquareShapeSolid: 'square:filled', Squalls: 'wind',
    StatusCircleCheckmark: 'check-circle', StatusCircleErrorX: 'x-circle', StatusCircleExclamation: 'exclamation-circle',
    StatusCircleInfo: 'info-circle', StatusCircleRing: 'circle', StatusErrorFull: 'x-circle:filled',
    StatusTriangle: 'exclamation-triangle', StatusTriangleExclamation: 'exclamation-triangle',
    Strikethrough: 'type-strikethrough', Taxi: 'taxi-front', TextBox: 'textarea-t', TextField: 'input-cursor',
    Timer: 'stopwatch', ToggleLeft: 'toggle-off', Train: 'train-front', TurnRight: 'arrow-90deg-right',
    UpperCase: 'alphabet-uppercase', UserFollowed: 'person-check', UserRemove: 'person-dash', ViewInAR: 'badge-ar',
    Volume0: 'volume-off', Volume1: 'volume-down', Volume2: 'volume-up', Wheelchair: 'person-wheelchair',
    Work: 'briefcase', WorkFlow: 'diagram-3',
    // The ones bit Boilerplate names, in the projects made from it (src/Boilerplate of bitfoundation/bitfabric).
    Admin: 'person-gear', AlignLeft: 'text-left', AlignRight: 'text-right', BarChartVertical: 'bar-chart',
    BarChartVerticalFill: 'bar-chart:filled', Blocked: 'ban', Blocked2: 'dash-circle', BlockedSite: 'ban',
    BoxAdditionSolid: 'plus-square:filled', BranchFork: 'diagram-2', BranchFork2: 'diagram-2', Breadcrumb: 'sort-down',
    Breakfast: 'egg-fried', Broom: 'eraser', Build: 'hammer', BuildQueue: 'list-ol', BulletedList: 'list-ul',
    CalculatorPercentage: 'percent', Car: 'car-front', CellPhone: 'phone', ChatBot: 'robot', CheckList: 'list-check',
    CheckListCheck: 'clipboard-check', ChromeBack: 'arrow-left', ChromeClose: 'x-lg', CircleRing: 'circle',
    CircleStop: 'stop-circle', ClearNight: 'moon', ClipboardList: 'card-checklist', ClosePane: 'layout-sidebar-reverse',
    ClosePaneMirrored: 'layout-sidebar', Coffee: 'cup-hot', CollapseMenu: 'list', Color: 'palette',
    Comment: 'chat-left', ContactCard: 'person-vcard', Contrast: 'circle-half', Cycling: 'bicycle',
    DatabaseSync: 'database', DeclineCall: 'telephone-x', DeliveryTruck: 'truck', Deploy: 'rocket-takeoff',
    Design: 'vector-pen', DeveloperTools: 'tools', Devices2: 'pc-display-horizontal', Devices3: 'pc-display-horizontal',
    Diagnostic: 'activity', DiagnosticDataViewerApp: 'graph-up', DocumentApproval: 'file-earmark-check',
    Drop: 'droplet', EditNote: 'pencil-square', Encryption: 'shield-lock', EntityExtraction: 'bounding-box',
    EventDate: 'calendar-check', FabricFolder: 'folder', Feedback: 'chat-dots', FileHTML: 'filetype-html',
    FabricNewFolder: 'folder-plus', MoveToFolder: 'folder-symlink',
    FileSass: 'filetype-sass', FlameSolid: 'fire', Flow: 'diagram-3', FolderOpen: 'folder2-open',
    FullHistory: 'clock-history', FunnelChart: 'funnel', GripperDotsVertical: 'grip-vertical', Group: 'people',
    HardDrive: 'hdd', Header: 'card-heading', Health: 'heart-pulse', Invoice: 'receipt',
    JavaScriptLanguage: 'javascript', KeyboardClassic: 'keyboard', LaptopSelected: 'laptop', Leave: 'box-arrow-right',
    Library: 'bookshelf', LightningBolt: 'lightning', LocaleLanguage: 'translate', MailReminder: 'bell',
    MapPin: 'geo-alt', Message: 'chat-left-text', MiniExpand: 'arrows-angle-expand', MobileSelected: 'phone',
    Money: 'cash', NavigateForward: 'arrow-right-circle', Next: 'skip-end', NumberSymbol: 'hash',
    OpenInNewTab: 'box-arrow-up-right', OpenPane: 'layout-sidebar-reverse', OpenPaneMirrored: 'layout-sidebar',
    Org: 'diagram-3', Package: 'box-seam', PageLock: 'file-earmark-lock', PartlyCloudyDay: 'cloud-sun',
    PasswordField: 'key', PaymentCard: 'credit-card', PDF: 'file-earmark-pdf', Permissions: 'key',
    PhotoCollection: 'images', Pinned: 'pin', PlugConnected: 'plug', PlugDisconnected: 'cloud-slash',
    PowerButton: 'power', Previous: 'skip-start', Processing: 'gear-wide-connected',
    ProcessingRun: 'gear-wide-connected', Product: 'box', ProductCatalog: 'book', ProgressRingDots: 'hourglass-split',
    RainShowersDay: 'cloud-drizzle', ReadingMode: 'book-half', RecurringTask: 'repeat', RecycleBin: 'trash3',
    Remove: 'dash-lg', RemoveFrom: 'dash-circle', ReportDocument: 'clipboard-data', Reset: 'arrow-counterclockwise',
    ReturnToSession: 'arrow-return-right', RingerOff: 'bell-slash', Rotate: 'arrow-clockwise',
    Rotate90Clockwise: 'arrow-clockwise', Rotate90CounterClockwise: 'arrow-counterclockwise', Running: 'person-walking',
    SearchData: 'search', SearchIssue: 'search', SecurityGroup: 'people', SettingsAdd: 'gear',
    SettingsSecure: 'shield-check', ShoppingCart: 'cart', SignOut: 'box-arrow-right', Signin: 'box-arrow-in-right',
    SkypeCircleCheck: 'check-circle:filled', SkypeCircleMinus: 'dash-circle:filled', SpeedHigh: 'speedometer2',
    Split: 'layout-split', Starburst: 'patch-check', StatusCircleBlock: 'ban',
    StatusCircleQuestionMark: 'question-circle', StockDown: 'graph-down-arrow', StockUp: 'graph-up-arrow', Sunny: 'sun',
    Switch: 'arrow-left-right', SyncFolder: 'arrow-repeat', TaskList: 'list-task', TestBeaker: 'beaker',
    TestBeakerSolid: 'beaker:filled', TextDocumentSettings: 'file-earmark-text', Tiles: 'grid',
    TimelineProgress: 'bar-chart-steps', ToDoLogoInverse: 'check-square:filled', ToDoLogoOutline: 'check-square',
    ToggleRight: 'toggle-on', Touch: 'hand-index', TouchPointer: 'hand-index-thumb', TVMonitor: 'tv',
    TypeScriptLanguage: 'typescript', UpdateRestore: 'clock-history', UserWarning: 'person-exclamation',
    UserWindow: 'person-square', VideoOff: 'camera-video-off', ViewAll: 'grid', ViewAll2: 'grid-3x3-gap',
    ViewDashboard: 'grid-1x2', Volume3: 'volume-up', VolumeDisabled: 'volume-mute', WebComponents: 'window-stack',
    WebEnvironment: 'globe2', Website: 'window', WindowsLogo: 'windows', WorkforceManagement: 'people',
    WorldClock: 'clock',
};

// The MDL2 names whose same-named Bootstrap glyph is another icon, and that have no other: Line is LINE's logo.
const none = new Set(['Line']);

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

// The release names each glyph's codepoint (star: 62856); its stylesheet's head is the notice to keep.
const bootstrap = new Map(Object.entries(JSON.parse((await download('font/bootstrap-icons.json')).toString('utf8'))));
const font = await download('font/fonts/bootstrap-icons.woff2');
const license = (await download('LICENSE')).toString('utf8').replace(/\r\n/g, '\n').trim();
const years = /Copyright \(c\) ([\d-]+) The Bootstrap Authors/.exec(license)?.[1];
if (!years) throw new Error(`Bootstrap Icons ${tag}: LICENSE names no years of its copyright.`);
if (bootstrap.size === 0) throw new Error(`Bootstrap Icons ${tag}: font/bootstrap-icons.json names no glyph.`);

// Each glyph's codepoint here: its own in the private use area, where a screen reader reads nothing, and the first one
// free from U+E000 on for a glyph the release set past it (suitcase is U+F900, a CJK ideograph).
const privateUse = codepoint => codepoint >= 0xE000 && codepoint <= 0xF8FF;
const codepoints = new Map([...bootstrap].filter(([, c]) => privateUse(c)));
let free = 0xE000;
for (const [name, codepoint] of [...bootstrap].filter(([, c]) => !privateUse(c)).sort((a, b) => a[1] - b[1])) {
    while ([...codepoints.values()].includes(free)) free++;
    if (!privateUse(free)) throw new Error(`Bootstrap Icons ${tag}: no codepoint of the private use area is left for ${name}.`);
    codepoints.set(name, free++);
}

const bySquashedName = new Map();
for (const name of bootstrap.keys()) {
    const key = name.replaceAll('-', '');
    bySquashedName.set(key, bySquashedName.has(key) ? null : name);
}

// The fonttools a publish cuts the font with (Bit.BlazorUI.Build/fonttools), installed from its lockfile into a folder of
// its own, runs the Python below on Pyodide: which outlines their -fill glyph fills in, then the font cut down to the
// glyphs the rules draw, each filled one at its outline's codepoint in plane 16.
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'bit-bootstrap-icons-'));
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

pyodide.FS.writeFile('bootstrap.woff2', font);
pyodide.globals.set('pairs', pyodide.toPy([...bootstrap].filter(([name]) => bootstrap.has(`${name}-fill`)).map(([name, codepoint]) => [name, codepoint, bootstrap.get(`${name}-fill`)])));
const fills = new Set(JSON.parse(pyodide.runPython(`
import io, json
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.ttLib.tables._c_m_a_p import CmapSubtable

# recalcTimestamp=False keeps head.modified as upstream wrote it, so a run writes the same bytes again.
font = TTFont('bootstrap.woff2', recalcTimestamp=False)
cmap = font.getBestCmap()

def contours(glyph):
    glyph = font['glyf'][glyph]
    if glyph.isComposite(): raise Exception('A composite glyph, which the cut does not expect.')
    coordinates, ends, _ = glyph.getCoordinates(font['glyf'])
    boxes, start = [], 0
    for end in ends:
        xs, ys = [p[0] for p in coordinates[start:end + 1]], [p[1] for p in coordinates[start:end + 1]]
        boxes.append((min(xs), min(ys), max(xs), max(ys)))
        start = end + 1
    return boxes

def bounds(boxes):
    return (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))

# An outline encloses an area where one of its contours lies inside another; a fill that fills it in keeps its bounds to
# a third of a pixel at 16px, where one drawn anew does not.
def fills(outline, filled):
    boxes, filledBoxes = contours(cmap[outline]), contours(cmap[filled])
    if not boxes or not filledBoxes: return False
    encloses = any(a[0] < b[0] and a[1] < b[1] and a[2] > b[2] and a[3] > b[3] for a in boxes for b in boxes if a is not b)
    return encloses and max(abs(a - b) for a, b in zip(bounds(boxes), bounds(filledBoxes))) <= font['head'].unitsPerEm / 48

json.dumps([name for name, outline, filled in pairs if fills(outline, filled)])
`)));

// A -fill icon that fills its outline in is that outline's filled glyph.
const resolve = glyph => {
    const outline = glyph.endsWith('-fill') ? glyph.slice(0, -'-fill'.length) : null;
    return outline && fills.has(outline) ? { glyph: outline, filledOnly: true } : { glyph, filledOnly: false };
};

// The Bootstrap glyph of an MDL2 name, and whether it is the filled one alone - a Fill or Solid name only where the icon
// has a filled glyph (a Fill name drawn as an outline would say the opposite of its name).
function glyphOf(name) {
    if (none.has(name)) return null;
    if (named[name]) {
        const [glyph, style] = named[name].split(':');
        if (!bootstrap.has(glyph)) throw new Error(`${name}: Bootstrap Icons ${tag} has no ${glyph}.`);
        if (style === 'filled' && !fills.has(glyph)) throw new Error(`${name}: ${glyph} has no -fill glyph that fills it in.`);
        return style === 'filled' ? { glyph, filledOnly: true } : resolve(glyph);
    }
    const same = bySquashedName.get(name.toLowerCase());
    if (same) return resolve(same);
    const fill = /^(.+?)(?:Fill|Solid)$/.exec(name);
    const base = fill && glyphOf(fill[1]);
    return base && !base.filledOnly && fills.has(base.glyph) ? { glyph: base.glyph, filledOnly: true } : null;
}

const mapped = mdl2.map(name => ({ name, ...glyphOf(name) })).filter(m => m.glyph);
const unmapped = [...new Set([...own.keys(), ...componentIcons])].filter(name => !mapped.some(m => m.name === name));
if (unmapped.length) throw new Error(`No Bootstrap glyph for ${unmapped.join(', ')}, which bit BlazorUI's components draw: add them to the table.`);
const unused = Object.keys(named).filter(name => !mdl2.includes(name));
if (unused.length) throw new Error(`${unused.join(', ')}: no BitIconName.`);

// Each rule's codepoints: the outline's, and the filled one's where it has one; a Fill or Solid name's, the filled alone.
const filledPlane = 0x100000;
for (const m of mapped) {
    const codepoint = codepoints.get(m.glyph);
    const filled = fills.has(m.glyph) ? filledPlane | codepoint : undefined;
    m.codepoints = m.filledOnly ? [filled] : [codepoint, filled].filter(Boolean);
}

// What the font holds: each codepoint the rules draw, an outline at its own and a filled glyph at its outline's in plane
// 16, by the glyph's codepoint in the release's font.
const glyphs = new Map();
for (const m of mapped) {
    for (const codepoint of m.codepoints) glyphs.set(codepoint, bootstrap.get(codepoint >= filledPlane ? `${m.glyph}-fill` : m.glyph));
}
const drawn = [...glyphs.keys()].sort((a, b) => a - b);

// How much smaller each glyph is drawn than Bootstrap Icons draws it: its ink, the whole em, to the 0.8em of the other sets'
// - BitIconSetsTests measures every set's.
const scale = 4 / 5;

pyodide.globals.set('glyphs', pyodide.toPy(drawn.map(c => [c, glyphs.get(c)])));
pyodide.globals.set('scale', scale);
pyodide.runPython(`
mapping = {codepoint: cmap[source] for codepoint, source in glyphs}
bmp = CmapSubtable.newSubtable(4)
bmp.platformID, bmp.platEncID, bmp.language, bmp.cmap = 3, 1, 0, {c: g for c, g in mapping.items() if c <= 0xFFFF}
full = CmapSubtable.newSubtable(12)
full.platformID, full.platEncID, full.language, full.cmap = 3, 10, 0, mapping
font['cmap'].tables = [bmp, full]

options = subset.Options()
options.layout_features = []
options.drop_tables += ['GSUB', 'GPOS', 'GDEF', 'FFTM']
subsetter = subset.Subsetter(options)
subsetter.populate(unicodes=list(mapping))
subsetter.subset(font)

# Every glyph scaled about the centre of the em, so its ink stays centred in the advance and in the one-em line box: a simple
# glyph through its points, a composite through its components' offsets (its components are scaled as glyphs of their own).
upm = font['head'].unitsPerEm
centre = upm / 2
glyf = font['glyf']
order = font.getGlyphOrder()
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
    advance, _ = font['hmtx'].metrics[name]
    font['hmtx'].metrics[name] = (advance, glyph.xMin if glyph.numberOfContours != 0 else 0)

font.flavor = 'woff2'
data = io.BytesIO()
font.save(data)
with open('cut.woff2', 'wb') as f:
    f.write(data.getvalue())
`);
const cutFont = Buffer.from(pyodide.FS.readFile('cut.woff2'));
removeWork();

const fontFile = writeFont(packageDir, 'bootstrap-icons', tag, cutFont);

const hex = codepoint => `"\\${codepoint.toString(16).toUpperCase()}"`;
const scope = '[bit-icons="bootstrap"]';
const family = 'bit Bootstrap Icons';
const rules = mapped.map(({ name, codepoints: [outline, filled] }) => {
    const classes = [...(own.get(name) ?? ['bit-icon--'])].map(prefix => `.${prefix}${name}`);
    const rule = `${classes.map(c => `${scope} ${c}::before`).join(', ')} { font-family: '${family}'; content: ${hex(outline)}; }`;
    if (!filled) return rule;
    return `${rule}\n${classes.map(c => `${scope} :is(.bit-icon-filled, .bit-icon-filled *)${c}::before`).join(', ')} { content: ${hex(filled)}; }`;
});

const generated = `Written by update-icons/bootstrap.mjs from Bootstrap Icons ${tag} (twbs/icons v${tag}); run it again rather than edit this file.`;

fs.writeFileSync(path.join(packageDir, 'Styles', 'bootstrap.icons.scss'), BOM + `// ${generated}

/*! Bootstrap Icons v${tag} (https://icons.getbootstrap.com/)
    Copyright ${years} The Bootstrap Authors
    Licensed under MIT (https://github.com/twbs/icons/blob/main/LICENSE) */

// Icons draw nothing until their font loads, rather than another font's character of the private use area.
@font-face {
    font-style: normal;
    font-display: block;
    font-weight: normal;
    font-family: '${family}';
    src: url('../fonts/${fontFile}') format("woff2");
}

// Inside bit-icons="bootstrap", each BitIconName below is drawn by its Bootstrap glyph, and by its -fill glyph where the
// icon or an element around it has the bit-icon-filled class; a name not listed keeps its Fabric MDL2 glyph.
${rules.join('\n')}
`);

writeNotice(packageDir, 'bootstrap', `This package ships glyphs of Bootstrap Icons ${tag} (wwwroot/fonts/${fontFile}), from
https://github.com/twbs/icons, release v${tag}, under the license below.
They are changed: each -fill glyph the stylesheet draws is moved to its outline's codepoint in plane 16, a glyph set past
the private use area into it, each glyph is scaled by 4/5 about the centre of the em, and the font is cut down to the
glyphs this package's stylesheet draws.

${license}
`);

console.log(`Bootstrap Icons ${tag}: ${mapped.length} of ${mdl2.length} BitIconName icons mapped (${mapped.filter(m => m.codepoints.length === 2).length} with a filled glyph), every one of the ${new Set([...own.keys(), ...componentIcons]).size} bit BlazorUI's components draw; ${fontFile}: ${drawn.length} glyphs, ${cutFont.length.toLocaleString('en-US')} of ${font.length.toLocaleString('en-US')} bytes.`);
