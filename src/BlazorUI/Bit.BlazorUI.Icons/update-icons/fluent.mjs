// Writes this package's fluent icon set from a release of Fluent UI System Icons (https://github.com/microsoft/fluentui-system-icons): the
// rules that re-draw BitIconName's icons with its glyphs (Styles/fluent.system.icons.scss), the font cut down to those
// glyphs and the set's license notice (its section of THIRD-PARTY-NOTICES.txt).
//
//   node update-icons/fluent.mjs <release tag, e.g. 1.1.348>
//
// The glyphs come from the Resizable font: the 20px design of every icon, regular and filled, which Fluent UI React v9
// draws its unsized icons with and scales by the font size. A Fabric MDL2 name is mapped where the match is sure: the
// same name (Calendar = calendar, CheckMark = checkmark), the filled glyph of one for a Fill or Solid name (HeartFill),
// and the names in the table below - which covers every glyph bit BlazorUI's own components draw. Any other name keeps
// its MDL2 glyph.

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import { componentIcons } from './component-icons.mjs';
import { writeFont } from './fonts.mjs';
import { writeNotice } from './notices.mjs';

const tag = process.argv[2];
if (!/^\d+\.\d+\.\d+$/.test(tag ?? '')) {
    console.error('Usage: node update-icons/fluent.mjs <release tag, e.g. 1.1.348>');
    process.exit(1);
}

const packageDir = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const blazorUIDir = path.dirname(packageDir);
const source = `https://raw.githubusercontent.com/microsoft/fluentui-system-icons/${tag}`;
const BOM = '﻿';

// The MDL2 names whose Fluent glyph has another name: 'base' draws regular and filled, 'base:filled' the filled one alone.
const named = {
    // The core's own glyphs (Bit.BlazorUI/Styles/fabric.mdl2.bit.blazoui.scss).
    Accept: 'checkmark', CalendarMirrored: 'calendar', Cancel: 'dismiss', ChevronDownSmall: 'chevron_down',
    ChromeBackMirrored: 'arrow_right', Completed: 'checkmark_circle', DoubleChevronUp: 'chevron_double_up',
    ErrorBadge: 'dismiss_circle', FavoriteStar: 'star', FavoriteStarFill: 'star:filled', GotoToday: 'calendar_today',
    Hide3: 'eye_off', More: 'more_horizontal', Sort: 'arrow_sort', Up: 'arrow_up', View: 'eye',
    // The Extras', and those of the packages split out of it (fabric.mdl2.bit.blazoui.extras*.scss).
    ChevronLeftEnd6: 'arrow_previous', ChevronLeftSmall: 'chevron_left', ClearFilter: 'filter_dismiss',
    ColumnOptions: 'column_edit', ColumnRightTwoThirds: 'panel_left', ExcelDocument: 'document_table',
    TextDocument: 'document_text',
    // The AI package's (fabric.mdl2.bit.blazoui.ai.scss).
    AutoEnhanceOn: 'wand', BackToWindow: 'full_screen_minimize', Dislike: 'thumb_dislike',
    DislikeSolid: 'thumb_dislike:filled', Down: 'arrow_down', Download: 'arrow_download', FullScreen: 'full_screen_maximize',
    Glimmer: 'sparkle', Like: 'thumb_like', LikeSolid: 'thumb_like:filled', MapLayers: 'layer', Microphone: 'mic',
    Page: 'document', Photo2: 'image', ReadOutLoud: 'read_aloud', Refresh: 'arrow_clockwise', Repair: 'wrench',
    // The other icons the components draw on their own (component-icons.mjs).
    ChevronRightEnd6: 'arrow_next', FileImage: 'document_image', GripperBarVertical: 're_order_dots_vertical',
    MusicInCollection: 'music_note_2', PowerPointDocument: 'slide_text', StatusCircleInner: 'circle_small:filled',
    WordDocument: 'document_word', ZipFolder: 'folder_zip',
    // Common ones an app names.
    AddFriend: 'person_add', Back: 'arrow_left', Bold: 'text_bold', ChevronDownMed: 'chevron_down',
    ChevronLeftMed: 'chevron_left', ChevronRightMed: 'chevron_right', ChevronRightSmall: 'chevron_right',
    ChevronUpMed: 'chevron_up', ChevronUpSmall: 'chevron_up', Clear: 'dismiss', CompletedSolid: 'checkmark_circle:filled',
    Contact: 'person', Diamond: 'premium', Emoji2: 'emoji', Error: 'error_circle', Forward: 'arrow_right',
    GlobalNavButton: 'navigation',
    Help: 'question_circle', Hide: 'eye_off', Italic: 'text_italic', Lock: 'lock_closed', OpenInNewWindow: 'open',
    Paste: 'clipboard_paste', Redo: 'arrow_redo', Ringer: 'alert', ShoppingCart: 'cart', Sync: 'arrow_sync',
    Underline: 'text_underline', Undo: 'arrow_undo', Unlock: 'lock_open', Upload: 'arrow_upload', World: 'globe',
    // The ones bit Boilerplate names, in the projects made from it (src/Boilerplate of bitfoundation/bitfabric).
    Admin: 'shield_person', AlignCenter: 'text_align_center', AlignLeft: 'text_align_left',
    AlignRight: 'text_align_right', Bank: 'building_bank', BarChartVerticalFill: 'data_bar_vertical:filled',
    Blocked: 'prohibited', Blocked2: 'prohibited', BlockedSite: 'globe_prohibited',
    BoxAdditionSolid: 'add_square:filled', BranchFork2: 'branch_fork', Breadcrumb: 'arrow_sort_down_lines',
    Breakfast: 'food_egg', Build: 'toolbox', BuildQueue: 'document_queue', BulletedList: 'text_bullet_list_ltr',
    Bullseye: 'target', Cake: 'food_cake', CalculatorPercentage: 'calculator', Car: 'vehicle_car', CellPhone: 'phone',
    ChatBot: 'bot', Checkbox: 'checkbox_unchecked', CheckboxComposite: 'checkbox_checked', CheckList: 'task_list_ltr',
    CheckListCheck: 'clipboard_task', ChromeBack: 'arrow_left', ChromeClose: 'dismiss',
    CircleHalfFull: 'circle_half_fill', CircleRing: 'circle', CircleStop: 'record_stop', ClearNight: 'weather_moon',
    ClipboardList: 'clipboard_task_list_ltr', ClosePane: 'panel_right_contract',
    ClosePaneMirrored: 'panel_left_contract', CloudDownload: 'cloud_arrow_down', CloudUpload: 'cloud_arrow_up',
    Coffee: 'drink_coffee', CollapseMenu: 'navigation', Contrast: 'dark_theme', Cycling: 'vehicle_bicycle',
    DatabaseSync: 'database_switch', DeclineCall: 'call_end', DeliveryTruck: 'vehicle_truck_profile', Deploy: 'rocket',
    Design: 'design_ideas', DeveloperTools: 'window_dev_tools', Devices2: 'phone_tablet', Devices3: 'phone_laptop',
    Diagnostic: 'stethoscope', DiagnosticDataViewerApp: 'text_bullet_list_square_search',
    DocumentApproval: 'document_checkmark', EditNote: 'note_edit', Encryption: 'lock_closed_key',
    EntityExtraction: 'scan_text', Equalizer: 'options', EventDate: 'calendar_date', FabricFolder: 'folder',
    FabricNewFolder: 'folder_add', MoveToFolder: 'folder_arrow_right',
    Feedback: 'person_feedback', FileCode: 'document_code', FileHTML: 'document_code', FileSass: 'document_sass',
    FlameSolid: 'fire:filled', FullHistory: 'history', FunnelChart: 'data_funnel',
    GripperDotsVertical: 're_order_dots_vertical', Group: 'people_community', Header: 'document_header',
    Health: 'heart_pulse', Inbox: 'mail_inbox', Invoice: 'receipt', JavaScriptLanguage: 'javascript',
    KeyboardClassic: 'keyboard', LaptopSelected: 'laptop_checkmark', Leave: 'door_arrow_right', LightningBolt: 'flash',
    LocaleLanguage: 'local_language', MailReminder: 'mail_clock', Message: 'chat_empty', MiniExpand: 'arrow_maximize',
    MobileSelected: 'phone_checkmark', NavigateForward: 'arrow_right', OpenInNewTab: 'window_new',
    OpenPane: 'panel_right_expand', OpenPaneMirrored: 'panel_left_expand', Org: 'organization', Package: 'box',
    PageLock: 'document_lock', PartlyCloudyDay: 'weather_partly_cloudy_day', PasswordField: 'password',
    PaymentCard: 'payment', PDF: 'document_pdf', Permissions: 'key', Phone: 'call', PhotoCollection: 'image_multiple',
    Pinned: 'pin', Plug: 'plug_connected', PowerButton: 'power', Processing: 'arrow_sync_circle',
    ProcessingRun: 'play_circle', Product: 'cube', ProductCatalog: 'book_open', ProgressRingDots: 'spinner_ios',
    Puzzle: 'puzzle_piece', RainShowersDay: 'weather_rain_showers_day', ReadingMode: 'book_open',
    RecurringTask: 'arrow_repeat_all', RecycleBin: 'bin_recycle', Remove: 'subtract', RemoveFrom: 'subtract_square',
    ReportDocument: 'document_data', Reset: 'arrow_reset', ReturnToSession: 'arrow_hook_up_right',
    RingerOff: 'alert_off', Robot: 'bot', Rotate: 'arrow_rotate_clockwise', Rotate90Clockwise: 'arrow_rotate_clockwise',
    Rotate90CounterClockwise: 'arrow_rotate_counterclockwise', Running: 'person_running', SearchData: 'database_search',
    SearchIssue: 'search_info', SecurityGroup: 'people_lock', SettingsAdd: 'settings', SettingsSecure: 'shield_lock',
    Shop: 'building_shop', Signin: 'arrow_enter', SkypeCircleCheck: 'checkmark_circle',
    SkypeCircleMinus: 'subtract_circle', SortDown: 'arrow_sort_down', SortUp: 'arrow_sort_up', SpeedHigh: 'top_speed',
    Split: 'split_vertical', Squalls: 'weather_squalls', Starburst: 'star_emphasis', StatusCircleBlock: 'prohibited',
    StatusCircleQuestionMark: 'question_circle', StockDown: 'arrow_trending_down', StockUp: 'arrow_trending',
    Stopwatch: 'timer', Sunny: 'weather_sunny', Switch: 'arrow_swap', SyncFolder: 'folder_sync',
    TaskList: 'task_list_ltr', TestBeaker: 'beaker', TestBeakerSolid: 'beaker:filled',
    TextDocumentSettings: 'document_settings', Tiles: 'grid', TimelineProgress: 'timeline',
    ToDoLogoInverse: 'task_list_square_ltr:filled', ToDoLogoOutline: 'task_list_square_ltr', Touch: 'tap_single',
    TouchPointer: 'tap_single', TVMonitor: 'tv', TypeScriptLanguage: 'code', Unknown: 'question',
    UpdateRestore: 'arrow_counterclockwise', UserWarning: 'person_warning', UserWindow: 'person_square',
    ViewAll: 'grid', ViewAll2: 'grid_dots', ViewDashboard: 'board', Volume3: 'speaker_2',
    VolumeDisabled: 'speaker_mute', WebComponents: 'web_asset', WebEnvironment: 'globe_desktop', Website: 'web_asset',
    WindowsLogo: 'grid:filled', WorkforceManagement: 'people_team', WorldClock: 'globe_clock',
    // The ones bit Fabric names (src/Fabric of bitfoundation/bitfabric).
    AccessibilityChecker: 'accessibility_checkmark', AreaChart: 'data_area', BarChart4: 'data_bar_vertical:filled',
    BlockContact: 'person_prohibited', Blog: 'news', BranchCommit: 'branch', BrowserTab: 'tab_desktop',
    Brush: 'paint_brush', ButtonControl: 'button', CityNext: 'city', CommandPrompt: 'window_console',
    CompanyDirectory: 'book_contacts', ConstructionCone: 'road_cone', ConstructionConeSolid: 'road_cone:filled',
    DesktopScreenshot: 'screenshot', Documentation: 'book', Education: 'hat_graduation', FieldReadOnly: 'edit_lock',
    Lifesaver: 'person_support', MailCheck: 'mail_checkmark', NewFolder: 'folder_add', NUIFace: 'emoji',
    PieDouble: 'data_pie', PlayResume: 'play', PostUpdate: 'send', Preview: 'eye', ProductRelease: 'box_arrow_up',
    ProjectCollection: 'folder_open', Relationship: 'flowchart', ServerProcesses: 'server_play',
    ShieldAlert: 'shield_error', ShowGrid: 'grid', SiteScan: 'globe_search', StatusErrorFull: 'dismiss_circle:filled',
    SwitchUser: 'person_swap', SyncStatus: 'arrow_sync_checkmark', Task: 'clipboard_task', TaskManager: 'pulse',
    ThisPC: 'desktop', TimelineMatrixView: 'timeline', UnknownSolid: 'question_circle:filled',
    UserRemove: 'person_delete', VerifiedBrand: 'checkmark_starburst',
};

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

const codepoints = JSON.parse((await download('fonts/FluentSystemIcons-Resizable.json')).toString('utf8'));
const font = await download('fonts/FluentSystemIcons-Resizable.woff2');
const license = (await download('LICENSE')).toString('utf8').replace(/\r\n/g, '\n').trim();

const fluent = new Map();
for (const [glyph, codepoint] of Object.entries(codepoints)) {
    const match = /^ic_fluent_(.+)_20_(regular|filled)$/.exec(glyph);
    if (!match) continue;
    if (!fluent.has(match[1])) fluent.set(match[1], {});
    fluent.get(match[1])[match[2]] = codepoint;
}
const bySquashedName = new Map();
for (const base of fluent.keys()) {
    const key = base.replaceAll('_', '');
    bySquashedName.set(key, bySquashedName.has(key) ? null : base);
}

function glyphsOf(name) {
    if (named[name]) {
        const [base, style] = named[name].split(':');
        const glyph = fluent.get(base);
        if (!glyph?.regular || !glyph.filled) throw new Error(`${name}: Fluent UI System Icons ${tag} has no regular and filled ${base}.`);
        return style === 'filled' ? { regular: glyph.filled } : glyph;
    }
    const same = bySquashedName.get(name.toLowerCase());
    if (same) return fluent.get(same);
    const fill = /^(.+?)(?:Fill|Solid)$/.exec(name);
    const filled = fill && bySquashedName.get(fill[1].toLowerCase());
    return filled && fluent.get(filled).filled ? { regular: fluent.get(filled).filled } : null;
}

const mapped = mdl2.map(name => ({ name, glyph: glyphsOf(name) })).filter(m => m.glyph?.regular);
const unmapped = [...new Set([...own.keys(), ...componentIcons])].filter(name => !mapped.some(m => m.name === name));
if (unmapped.length) throw new Error(`No Fluent glyph for ${unmapped.join(', ')}, which bit BlazorUI's components draw: add them to the table.`);

// The font holds the glyphs the rules draw and nothing else, cut by the same fonttools a publish cuts it with.
const used = [...new Set(mapped.flatMap(m => [m.glyph.regular, m.glyph.filled].filter(Boolean)))].sort((a, b) => a - b);
const work = fs.mkdtempSync(path.join(os.tmpdir(), 'bit-fluent-icons-'));
// Removed however the script ends - a failed download, install or cut included - and a failure to remove it only warns,
// never taking the place of the error that ended the script.
const removeWork = () => {
    try { fs.rmSync(work, { recursive: true, force: true }); } catch (e) { console.warn(`Could not remove ${work}: ${e.message}`); }
};
process.on('exit', removeWork);
fs.writeFileSync(path.join(work, 'full.woff2'), font);
fs.writeFileSync(path.join(work, 'unicodes.txt'), used.map(c => `U+${c.toString(16).toUpperCase()}`).join('\n'));
const cut = spawnSync('npx --yes --package=@web-alchemy/fonttools@1.4.0 pyftsubset full.woff2 --unicodes-file=unicodes.txt --no-ignore-missing-unicodes --flavor=woff2 --output-file=cut.woff2',
                      { cwd: work, shell: true, stdio: 'inherit' });
if (cut.status !== 0) throw new Error(`pyftsubset exited with ${cut.status}.`);
const cutFont = fs.readFileSync(path.join(work, 'cut.woff2'));
removeWork();

const fontFile = writeFont(packageDir, 'FluentSystemIcons-Resizable', tag, cutFont);

const hex = codepoint => `"\\${codepoint.toString(16).toUpperCase()}"`;
const scope = '[bit-icons="fluent"]';
const rules = mapped.map(({ name, glyph }) => {
    const classes = [...(own.get(name) ?? ['bit-icon--'])].map(prefix => `.${prefix}${name}`);
    const regular = `${classes.map(c => `${scope} ${c}::before`).join(', ')} { font-family: 'bit Fluent System Icons'; content: ${hex(glyph.regular)}; }`;
    if (!glyph.filled) return regular;
    const filled = classes.map(c => `${scope} :is(.bit-icon-filled, .bit-icon-filled *)${c}::before`).join(', ');
    return `${regular}\n${filled} { content: ${hex(glyph.filled)}; }`;
});

const generated = `Written by update-icons/fluent.mjs from Fluent UI System Icons ${tag}; run it again rather than edit this file.`;

fs.writeFileSync(path.join(packageDir, 'Styles', 'fluent.system.icons.scss'), BOM + `// ${generated}

// Icons draw nothing until their font loads, rather than another font's character of the private use area.
@font-face {
    font-style: normal;
    font-display: block;
    font-weight: normal;
    font-family: 'bit Fluent System Icons';
    src: url('../fonts/${fontFile}') format("woff2");
}

// Inside bit-icons="fluent", each BitIconName below is drawn by its Fluent glyph, and by the filled one where the icon or
// an element around it has the bit-icon-filled class; a name not listed keeps its Fabric MDL2 glyph.
${rules.join('\n')}
`);

writeNotice(packageDir, 'fluent', `This package ships glyphs of Fluent UI System Icons ${tag} (wwwroot/fonts/${fontFile}), from
https://github.com/microsoft/fluentui-system-icons, under the license below.

${license}
`);

console.log(`Fluent UI System Icons ${tag}: ${mapped.length} of ${mdl2.length} BitIconName icons mapped (${mapped.filter(m => m.glyph.filled).length} with a filled glyph), every one of the ${new Set([...own.keys(), ...componentIcons]).size} bit BlazorUI's components draw; ${fontFile}: ${used.length} glyphs, ${cutFont.length.toLocaleString('en-US')} of ${font.length.toLocaleString('en-US')} bytes.`);
